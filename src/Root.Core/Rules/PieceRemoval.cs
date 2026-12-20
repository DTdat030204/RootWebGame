using Root.Core.Enums;
using Root.Core.Factions;
using Root.Core.Models;

namespace Root.Core.Rules;

/// <summary>
/// Xử lý tập trung việc loại bỏ công trình, token và Plot trên bản đồ (dùng chung cho BattleResolver, Mob Raze, Bomb, Sanctify, Expose)
/// để mọi trigger liên phe (Price of Failure của Chuột Chũi, Raid của Quạ, Fear of the Faithful của Thằn Lằn) luôn kích hoạt nhất quán.
/// </summary>
public static class PieceRemoval
{
    public static void DestroyBuilding(GameState state, Clearing clearing, Building building, Action<GameEvent>? emit = null)
    {
        if (!clearing.Buildings.Remove(building)) return;

        var fs = state.Factions[building.Owner];
        switch (fs)
        {
            case MarquiseState m when m.BuildingsPlaced.ContainsKey(building.Type):
                m.BuildingsPlaced[building.Type]--;
                break;
            case EyrieState e when building.Type == BuildingType.Roost:
                e.RoostsPlaced--;
                break;
            case DuchyState d when d.BuildingsPlaced.ContainsKey(building.Type):
                d.BuildingsPlaced[building.Type]--;
                break;
            case HundredsState h when building.Type == BuildingType.Stronghold:
                h.StrongholdsPlaced--;
                break;
            case LizardState l when building.Type == BuildingType.Garden && l.GardensPlaced.ContainsKey(clearing.Suit):
                l.GardensPlaced[clearing.Suit] = Math.Max(0, l.GardensPlaced[clearing.Suit] - 1);
                break;
            case AllianceState a when building.Type == BuildingType.Base && a.BasesPlaced.ContainsKey(clearing.Suit):
                a.BasesPlaced[clearing.Suit] = false;
                break;
            case KeepersState k when building.Type == BuildingType.Waystation:
                var placedSuit = k.WaystationsPlaced.FirstOrDefault(kv => kv.Value).Key;
                if (k.WaystationsPlaced.ContainsKey(placedSuit))
                    k.WaystationsPlaced[placedSuit] = false;
                break;
        }

        emit?.Invoke(new BuildingDestroyedEvent(building.Owner, building.Type, clearing.Id));

        if (building.Owner == FactionId.WoodlandAlliance &&
            building.Type == BuildingType.Base &&
            fs is AllianceState alliance)
        {
            // Phá Base Liên Minh: bỏ toàn bộ Supporters khớp chất (kể cả Bird) và mất một nửa Officers (làm tròn lên)
            var lostSupporters = alliance.Supporters.Where(c => c.Matches(clearing.Suit)).ToList();
            foreach (var c in lostSupporters)
            {
                alliance.Supporters.Remove(c);
                state.DiscardCard(c);
            }
            int lostOfficers = (alliance.Officers + 1) / 2;
            alliance.Officers = Math.Max(0, alliance.Officers - lostOfficers);
            alliance.WarriorSupply += lostOfficers;
            state.Log.Add($"💥 Căn cứ Liên Minh ({clearing.Suit}) bị phá: bỏ {lostSupporters.Count} Supporters và mất {lostOfficers} Sĩ quan!");
        }

        if (building.Owner == FactionId.UndergroundDuchy &&
            building.Type is BuildingType.Citadel or BuildingType.Market)
        {
            MinisterCatalog.ApplyPriceOfFailure(state, emit);
        }

        if (building.Owner == FactionId.LizardCult &&
            building.Type == BuildingType.Garden &&
            fs is LizardState lizard)
        {
            ApplyLizardGardenLostReaction(state, lizard, clearing, emit);
        }
    }

    public static void DestroyToken(GameState state, Clearing clearing, Token token)
    {
        if (!clearing.Tokens.Remove(token)) return;

        var fs = state.Factions[token.Owner];
        switch (fs)
        {
            case MarquiseState m when token.Type == TokenType.Wood:
                m.WoodSupply++;
                break;
            case DuchyState d when token.Type == TokenType.Tunnel:
                d.TunnelSupply = Math.Min(DuchyState.MaxTunnels, d.TunnelSupply + 1);
                break;
            case HundredsState h when token.Type == TokenType.Mob:
                h.MobSupply = Math.Min(HundredsState.MaxMobs, h.MobSupply + 1);
                break;
            case AllianceState a when token.Type == TokenType.Sympathy:
                a.SympathySupply = Math.Min(AllianceState.MaxSympathy, a.SympathySupply + 1);
                WoodlandAllianceLogic.TriggerOutrage(state, state.CurrentTurn, clearing);
                break;
        }
    }

    public static void TryTriggerFieldHospital(GameState state, Clearing clearing, int warriorsRemoved)
    {
        if (!state.ManualPhaseFlow || warriorsRemoved <= 0 || clearing.IsBurrow) return;
        if (!state.TurnOrder.Contains(FactionId.MarquiseCat) ||
            !state.Factions.TryGetValue(FactionId.MarquiseCat, out var fs) ||
            fs is not MarquiseState cat)
        {
            return;
        }

        var keepClearing = state.Clearings.Values.FirstOrDefault(c => c.HasToken(FactionId.MarquiseCat, TokenType.Keep));
        if (keepClearing is null) return;
        if (!cat.Hand.Any(c => c.Matches(clearing.Suit))) return;

        if (state.PendingFieldHospital is { } existing && existing.ClearingId == clearing.Id)
        {
            state.PendingFieldHospital = existing with { WarriorsRemoved = existing.WarriorsRemoved + warriorsRemoved };
        }
        else
        {
            state.PendingFieldHospital = new PendingFieldHospitalPrompt(
                ++state.FieldHospitalSequence,
                clearing.Id,
                clearing.Suit,
                warriorsRemoved,
                keepClearing.Id);
        }
    }

    /// <summary>
    /// Loại bỏ 1 Plot token của Tộc Quạ khỏi bãi trống và trả về kho Plot.
    /// Nếu là Plot Raid bị phá huỷ KHÔNG phải do Expose (vd: bị đánh sập trong Battle / Raze),
    /// tự động đặt 1 quân Quạ vào mỗi bãi trống kề.
    /// </summary>
    public static void DestroyPlot(
        GameState state,
        Clearing clearing,
        PlotToken plot,
        bool byExposure = false,
        Action<GameEvent>? emit = null)
    {
        if (!clearing.Plots.Remove(plot)) return;

        if (state.Factions.TryGetValue(FactionId.CorvidConspiracy, out var fs) && fs is CorvidState corvid)
        {
            corvid.PlotSupply[plot.Type] = Math.Min(CorvidState.PlotsPerType, corvid.PlotSupply[plot.Type] + 1);

            if (plot.Type == PlotType.Raid && !byExposure)
            {
                int spawned = 0;
                foreach (int adjId in clearing.ConnectedClearings)
                {
                    if (corvid.WarriorSupply <= 0) break;
                    if (!state.Clearings.TryGetValue(adjId, out var adj) || adj.IsBurrow) continue;
                    if (adj.IsLockedBySnareFor(FactionId.CorvidConspiracy)) continue;
                    adj.Warriors[FactionId.CorvidConspiracy]++;
                    corvid.WarriorSupply--;
                    spawned++;
                }
                if (spawned > 0)
                    state.Log.Add($"Tộc Quạ (Raid): Plot Raid bị phá tại bãi {clearing.Id} ⇒ gọi {spawned} quân Quạ ở các bãi kề!");
            }
        }

        emit?.Invoke(new PlotRemovedEvent(clearing.Id, plot.Type, plot.IsRevealed, byExposure));
    }

    private static void ApplyLizardGardenLostReaction(
        GameState state,
        LizardState lizard,
        Clearing clearing,
        Action<GameEvent>? emit)
    {
        int? discardedCardId = null;
        if (lizard.Hand.Count > 0)
        {
            var lostCard = lizard.Hand[^1];
            lizard.Hand.RemoveAt(lizard.Hand.Count - 1);
            lizard.RevealedCardIds.Remove(lostCard.Id);
            state.DiscardCard(lostCard);
            discardedCardId = lostCard.Id;
        }

        int bonusAcolytes = 0;
        if (lizard.IsHatedOutcast && clearing.Suit == lizard.OutcastSuit && lizard.WarriorSupply > 0)
        {
            lizard.WarriorSupply--;
            lizard.Acolytes++;
            bonusAcolytes = 1;
            emit?.Invoke(new AcolytesGainedEvent(1, lizard.Acolytes, "Mất Garden tại bãi Hated Outcast"));
        }

        state.Log.Add($"Tộc Thằn Lằn (Fear of the Faithful): mất Garden tại bãi {clearing.Id} ({clearing.Suit})" +
                      $"{(discardedCardId.HasValue ? ", mất 1 lá bài trên tay" : "")}" +
                      $"{(bonusAcolytes > 0 ? $", +{bonusAcolytes} Acolyte tử đạo" : "")}.");
        emit?.Invoke(new GardenLostReactionEvent(clearing.Id, clearing.Suit, discardedCardId, bonusAcolytes));
    }
}
