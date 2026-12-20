using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Rules;

/// <summary>
/// Hệ thống chế tạo (Craft) đầy đủ cho bộ bài chuẩn 50 lá trên cả 6 phe:
/// - Chế tạo Trang bị (20 lá Item Cards)
/// - Chế tạo Bạo động quét sạch bãi cùng chất (3 lá Favor of the Foxes / Rabbits / Mice)
/// - Chế tạo Kỹ năng vĩnh viễn đặt lên bảng phe (22 lá Persistent Improvements: Royal Claim, Tax Collector, Stand and Deliver!, Better Burrow Bank, Command Warren, Cobbler, Codebreakers, Armorers, Sappers, Brutal Tactics, Scouting Party)
/// </summary>
public static class CraftResolver
{
    /// <summary>
    /// Thời điểm Giai đoạn Craft riêng của từng tộc theo luật Root:
    /// - Quạ (Corvid Conspiracy): Birdsong (hoạt động cuối trước khi chuyển sang Daylight → nút act_to_daylight)
    /// - Mèo (Marquise de Cat), Chim (Eyrie Dynasties), Chuột Đỏ (Lord of the Hundreds): Đầu Daylight trước các hành động trong ngày (→ nút act_end_turn)
    /// - Chuột Chũi (Underground Duchy), Thằn Lằn (Lizard Cult): Cuối Daylight sau các hành động trong ngày, ngay trước khi chuyển sang Evening (→ nút act_to_evening)
    /// </summary>
    public static (TurnPhase Phase, bool AtStartOfPhase) GetFactionCraftSchedule(FactionId faction) => faction switch
    {
        FactionId.CorvidConspiracy => (TurnPhase.Birdsong, true),
        FactionId.MarquiseCat => (TurnPhase.Daylight, true),
        FactionId.EyrieDynasty => (TurnPhase.Daylight, true),
        FactionId.LordOfTheHundreds => (TurnPhase.Daylight, true),
        FactionId.UndergroundDuchy => (TurnPhase.Daylight, false),
        FactionId.LizardCult => (TurnPhase.Daylight, false),
        FactionId.WoodlandAlliance => (TurnPhase.Daylight, true),
        FactionId.KeepersInIron => (TurnPhase.Daylight, true),
        _ => (TurnPhase.Daylight, true)
    };

    public static string GetCraftPiecesLabel(FactionId faction) => faction switch
    {
        FactionId.MarquiseCat => "xưởng Workshop",
        FactionId.EyrieDynasty => "tổ Roost",
        FactionId.UndergroundDuchy => "Citadel / Market",
        FactionId.LordOfTheHundreds => "Stronghold / token Mob",
        FactionId.CorvidConspiracy => "token Plot",
        FactionId.LizardCult => "khu vườn Garden (khớp Outcast)",
        FactionId.WoodlandAlliance => "token Sympathy",
        FactionId.KeepersInIron => "trạm Waystation",
        _ => "xưởng chế tạo"
    };

    public static IReadOnlyList<int> GetCraftableCardIdsNow(GameEngine engine, FactionId faction)
    {
        if (!engine.State.Factions.TryGetValue(faction, out var fs) || fs.Hand.Count == 0)
            return Array.Empty<int>();

        return fs.Hand
            .Where(card => CanCraft(engine, faction, card))
            .Select(card => card.Id)
            .ToList();
    }

    public static int CountCraftingPieces(GameState state, Clearing clearing, FactionId faction) => faction switch
    {
        FactionId.MarquiseCat => clearing.Buildings.Count(b => b.Owner == faction && b.Type == BuildingType.Workshop),
        FactionId.EyrieDynasty => clearing.Buildings.Count(b => b.Owner == faction && b.Type == BuildingType.Roost),
        FactionId.UndergroundDuchy => clearing.Buildings.Count(b =>
            b.Owner == faction && b.Type is BuildingType.Market or BuildingType.Citadel),
        FactionId.LordOfTheHundreds =>
            clearing.Buildings.Count(b => b.Owner == faction && b.Type == BuildingType.Stronghold) +
            clearing.CountTokens(faction, TokenType.Mob),
        FactionId.CorvidConspiracy => clearing.Plots.Count,
        FactionId.LizardCult => clearing.Suit == state.Lizard.OutcastSuit
            ? clearing.Buildings.Count(b => b.Owner == faction && b.Type == BuildingType.Garden)
            : 0,
        FactionId.WoodlandAlliance => clearing.CountTokens(faction, TokenType.Sympathy),
        FactionId.KeepersInIron => clearing.Buildings.Count(b => b.Owner == faction && b.Type == BuildingType.Waystation),
        _ => 0
    };

    public static bool CanCraft(GameEngine engine, FactionId faction, Card card) =>
        ValidateCraft(engine, faction, card, out _).Success;

    public static ActionResult TryCraft(
        GameEngine engine,
        FactionId faction,
        int cardId,
        bool takePointsInsteadOfHoard = false)
    {
        var state = engine.State;
        if (state.ManualPhaseFlow && state.CurrentSubStep != TurnSubStep.CraftWindow)
            return ActionResult.Fail("Hiện không phải giai đoạn Chế tạo (Craft) của phe bạn.");

        var fs = state.Factions[faction];
        var card = fs.Hand.FirstOrDefault(c => c.Id == cardId);
        if (card is null) return ActionResult.Fail("Lá bài không có trên tay.");

        var check = ValidateCraft(engine, faction, card, out var allocatedClearings);
        if (!check.Success) return check;

        if (fs is HundredsState hundredsCheck &&
            card.CraftItem.HasValue &&
            !takePointsInsteadOfHoard &&
            !hundredsCheck.CanAddAnyItemToHoard)
        {
            return ActionResult.Fail("Kho Hoard đã đầy (tối đa 4 Command + 4 Prowess) — hãy chọn nhận điểm VP!");
        }

        // Đánh dấu tiêu thụ các xưởng chế tạo đã phân bổ
        foreach (int cid in allocatedClearings)
        {
            int used = state.CraftedPiecesUsedThisTurn.GetValueOrDefault(cid, 0) + 1;
            state.CraftedPiecesUsedThisTurn[cid] = used;
            if (used >= CountCraftingPieces(state, engine.Map[cid], faction))
                state.CraftedClearingsThisTurn.Add(cid);
            if (fs is DuchyState duchy)
                duchy.CraftedClearingIds.Add(cid);
        }

        fs.Hand.Remove(card);
        state.CraftsPerformedThisTurn++;
        if (fs is DuchyState ds) ds.RevealedCardIds.Remove(card.Id);
        if (fs is LizardState ls) ls.RevealedCardIds.Remove(card.Id);

        // 1. Lá chế tạo Trang bị (Item Craft)
        if (card.CraftItem is ItemType item)
        {
            state.DiscardCard(card);
            state.ItemSupply[item]--;

            int pointsScored = 0;
            string revealCaption = $"Rèn trang bị {item}";
            if (fs is HundredsState hundreds)
            {
                if (takePointsInsteadOfHoard)
                {
                    pointsScored = card.CraftPoints;
                    engine.AwardVictoryPoints(faction, pointsScored, $"Contempt for Trade ({item})");
                    revealCaption = $"Contempt for Trade · Bỏ {item} lấy +{pointsScored} VP";
                    engine.AddLog($"Chuột Lửa (Contempt for Trade): chế tạo {item} từ lá {card.Name} và bỏ trang bị để nhận +{pointsScored} VP.");
                }
                else
                {
                    hundreds.AddItemToHoard(item);
                    revealCaption = $"Rèn {item} đưa vào The Hoard";
                    engine.AddLog($"Chuột Lửa: chế tạo {item} từ lá {card.Name} đưa vào Hoard (Command={hundreds.Command}, Prowess={hundreds.Prowess}).");
                }
            }
            else
            {
                fs.Items.Add(item);
                pointsScored = faction == FactionId.EyrieDynasty && state.Eyrie.ActiveLeader != EyrieLeader.Builder
                    ? Math.Min(1, card.CraftPoints)
                    : card.CraftPoints;
                engine.AwardVictoryPoints(faction, pointsScored, $"Chế tạo {item}");
                engine.AddLog($"{faction}: chế tạo {item} từ lá {card.Name} (+{pointsScored} VP).");
            }

            var rev = state.AnnouncePublicCard(faction, card, PublicRevealKind.CardCrafted, revealCaption);
            engine.PublishEvent(new PublicRevealEvent(rev));
            engine.PublishEvent(new ItemCraftedEvent(faction, item, pointsScored));
            return ActionResult.Ok();
        }

        // 2. Lá Bạo động tức thời (Favor of the Foxes / Rabbits / Mice)
        if (card.IsImmediateFavor)
        {
            state.DiscardCard(card);
            Suit targetSuit = card.Effect switch
            {
                CardEffectType.FavorOfTheFoxes => Suit.Fox,
                CardEffectType.FavorOfTheRabbits => Suit.Rabbit,
                CardEffectType.FavorOfTheMice => Suit.Mouse,
                _ => card.Suit
            };

            int vpGained = ResolveFavorCard(engine, faction, targetSuit);
            engine.AwardVictoryPoints(faction, vpGained, card.Name);
            engine.AddLog($"{faction}: chế tạo {card.Name} — quét sạch quân cờ đối phương tại mọi bãi {targetSuit} (+{vpGained} VP)!");
            var rev = state.AnnouncePublicCard(faction, card, PublicRevealKind.CardCrafted, $"Rèn {card.Name} (+{vpGained} VP)");
            engine.PublishEvent(new PublicRevealEvent(rev));
            engine.PublishEvent(new CardCraftedEvent(faction, card.Id, card.Name, card.Effect, IsPersistent: false, vpGained));
            return ActionResult.Ok();
        }

        // 3. Lá Kỹ năng vĩnh viễn đặt lên khu Crafted Cards của bảng phe
        fs.CraftedCards.Add(card);
        engine.AddLog($"{faction}: chế tạo lá kỹ năng [{card.Name}] đặt lên bảng phe.");
        var revPersist = state.AnnouncePublicCard(faction, card, PublicRevealKind.CardCrafted, $"Rèn kỹ năng {card.Name}");
        engine.PublishEvent(new PublicRevealEvent(revPersist));
        engine.PublishEvent(new CardCraftedEvent(faction, card.Id, card.Name, card.Effect, IsPersistent: true, 0));
        return ActionResult.Ok();
    }

    public static ActionResult TryUseCraftedCard(GameEngine engine, UseCraftedCardAction use)
    {
        var state = engine.State;
        var fs = state.Factions[use.Faction];
        var card = fs.CraftedCards.FirstOrDefault(c => c.Id == use.CardId);
        if (card is null)
            return ActionResult.Fail("Lá bài kỹ năng không có trên bảng Crafted Cards của bạn.");

        switch (card.Effect)
        {
            case CardEffectType.RoyalClaim:
            {
                if (state.CurrentPhase != TurnPhase.Birdsong)
                    return ActionResult.Fail("Royal Claim chỉ được kích hoạt trong pha Birdsong.");
                int ruled = engine.Board.Clearings.Count(c => c.GetRuler() == use.Faction);
                fs.CraftedCards.Remove(card);
                state.DiscardCard(card);
                engine.AwardVictoryPoints(use.Faction, ruled, "Royal Claim");
                engine.AddLog($"{use.Faction}: kích hoạt & bỏ Royal Claim ⇒ +{ruled} VP ({ruled} bãi đang kiểm soát).");
                engine.PublishEvent(new PublicRevealEvent(state.AnnouncePublicCard(use.Faction, card, PublicRevealKind.CardPlayed, $"Kích hoạt Royal Claim (+{ruled} VP)")));
                return ActionResult.Ok();
            }

            case CardEffectType.BetterBurrowBank:
            {
                if (state.CurrentPhase != TurnPhase.Birdsong)
                    return ActionResult.Fail("Better Burrow Bank chỉ kích hoạt trong pha Birdsong.");
                if (fs.UsedCraftedCardIdsThisTurn.Contains(card.Id))
                    return ActionResult.Fail("Better Burrow Bank đã được dùng trong lượt này.");
                var partner = use.TargetFaction ?? state.TurnOrder.FirstOrDefault(f => f != use.Faction);
                if (partner == use.Faction || !state.TurnOrder.Contains(partner))
                    return ActionResult.Fail("Phải chọn một phe khác cùng rút bài.");
                fs.UsedCraftedCardIdsThisTurn.Add(card.Id);
                engine.DrawCards(use.Faction, 1);
                engine.DrawCards(partner, 1);
                engine.AddLog($"{use.Faction}: kích hoạt Better Burrow Bank ⇒ {use.Faction} và {partner} mỗi bên rút +1 lá bài.");
                engine.PublishEvent(new PublicRevealEvent(state.AnnouncePublicCard(use.Faction, card, PublicRevealKind.CardPlayed, "Kích hoạt Better Burrow Bank")));
                return ActionResult.Ok();
            }

            case CardEffectType.StandAndDeliver:
            {
                if (state.CurrentPhase != TurnPhase.Birdsong)
                    return ActionResult.Fail("Stand and Deliver! chỉ kích hoạt trong pha Birdsong.");
                if (fs.UsedCraftedCardIdsThisTurn.Contains(card.Id))
                    return ActionResult.Fail("Stand and Deliver! đã được dùng trong lượt này.");
                var victim = use.TargetFaction ?? state.TurnOrder.FirstOrDefault(f => f != use.Faction && state.Factions[f].Hand.Count > 0);
                if (victim == use.Faction || !state.TurnOrder.Contains(victim) || state.Factions[victim].Hand.Count == 0)
                    return ActionResult.Fail("Phe mục tiêu không có lá bài nào trên tay để lấy.");
                fs.UsedCraftedCardIdsThisTurn.Add(card.Id);
                var victimHand = state.Factions[victim].Hand;
                int pickIdx = engine.NextRandomIndex(victimHand.Count);
                var stolen = victimHand[pickIdx];
                victimHand.RemoveAt(pickIdx);
                fs.Hand.Add(stolen);
                engine.AwardVictoryPoints(victim, 1, "Stand and Deliver!");
                engine.AddLog($"{use.Faction}: kích hoạt Stand and Deliver! lấy ngẫu nhiên 1 lá từ {victim} ({victim} +1 VP).");
                engine.PublishEvent(new PublicRevealEvent(state.AnnouncePublicCard(use.Faction, card, PublicRevealKind.CardPlayed, "Kích hoạt Stand and Deliver!")));
                return ActionResult.Ok();
            }

            case CardEffectType.TaxCollector:
            {
                if (state.CurrentPhase != TurnPhase.Daylight)
                    return ActionResult.Fail("Tax Collector chỉ kích hoạt trong pha Daylight.");
                if (fs.UsedCraftedCardIdsThisTurn.Contains(card.Id))
                    return ActionResult.Fail("Tax Collector đã được dùng trong lượt này.");
                Clearing? cl = use.ClearingId.HasValue && engine.Board.TryGet(use.ClearingId.Value, out var chosen)
                    ? chosen
                    : engine.Board.Clearings.FirstOrDefault(c => c.Warriors[use.Faction] > 0);
                if (cl is null || cl.Warriors[use.Faction] <= 0)
                    return ActionResult.Fail("Cần có ít nhất 1 quân lính trên bản đồ để thu thuế rút bài.");
                fs.UsedCraftedCardIdsThisTurn.Add(card.Id);
                cl.Warriors[use.Faction]--;
                fs.WarriorSupply++;
                engine.DrawCards(use.Faction, 1);
                engine.AddLog($"{use.Faction}: kích hoạt Tax Collector rút 1 quân tại bãi {cl.Id} để rút +1 lá bài.");
                engine.PublishEvent(new PublicRevealEvent(state.AnnouncePublicCard(use.Faction, card, PublicRevealKind.CardPlayed, "Kích hoạt Tax Collector")));
                return ActionResult.Ok();
            }

            case CardEffectType.Codebreakers:
            {
                if (state.CurrentPhase != TurnPhase.Daylight)
                    return ActionResult.Fail("Codebreakers chỉ kích hoạt trong pha Daylight.");
                if (fs.UsedCraftedCardIdsThisTurn.Contains(card.Id))
                    return ActionResult.Fail("Codebreakers đã được dùng trong lượt này.");
                var target = use.TargetFaction ?? state.TurnOrder.FirstOrDefault(f => f != use.Faction);
                if (target == use.Faction || !state.TurnOrder.Contains(target))
                    return ActionResult.Fail("Phải chọn một phe đối thủ để xem bài.");
                fs.UsedCraftedCardIdsThisTurn.Add(card.Id);
                fs.InspectedHandsThisTurn.Add(target);
                engine.AddLog($"{use.Faction}: kích hoạt Codebreakers xem bài trên tay của {target}.");
                engine.PublishEvent(new PublicRevealEvent(state.AnnouncePublicCard(use.Faction, card, PublicRevealKind.CardPlayed, $"Codebreakers (xem bài {target})")));
                return ActionResult.Ok();
            }

            case CardEffectType.CommandWarren:
            {
                if (state.CurrentPhase != TurnPhase.Daylight)
                    return ActionResult.Fail("Command Warren chỉ kích hoạt trong pha Daylight.");
                if (fs.UsedCraftedCardIdsThisTurn.Contains(card.Id))
                    return ActionResult.Fail("Command Warren đã được dùng trong lượt này.");
                if (!use.ClearingId.HasValue || !use.TargetFaction.HasValue)
                    return ActionResult.Fail("Cần chọn bãi chiến trường và phe phòng thủ cho Command Warren.");
                var val = BattleResolver.Validate(state, use.Faction, use.ClearingId.Value, use.TargetFaction.Value);
                if (!val.Success) return val;
                fs.UsedCraftedCardIdsThisTurn.Add(card.Id);
                engine.PublishEvent(new PublicRevealEvent(state.AnnouncePublicCard(use.Faction, card, PublicRevealKind.CardPlayed, "Kích hoạt Command Warren")));
                engine.ResolveBattle(use.Faction, use.ClearingId.Value, use.TargetFaction.Value);
                return ActionResult.Ok();
            }

            case CardEffectType.Cobbler:
            {
                if (fs.UsedCraftedCardIdsThisTurn.Contains(card.Id))
                    return ActionResult.Fail("Cobbler đã được dùng trong lượt này.");
                if (!use.ClearingId.HasValue || !use.ToClearingId.HasValue)
                    return ActionResult.Fail("Cần chọn bãi đi và bãi đến cho Cobbler.");
                var canMove = engine.Board.CanMove(use.Faction, use.ClearingId.Value, use.ToClearingId.Value, use.Count);
                if (!canMove.Success) return canMove;
                fs.UsedCraftedCardIdsThisTurn.Add(card.Id);
                engine.PublishEvent(new PublicRevealEvent(state.AnnouncePublicCard(use.Faction, card, PublicRevealKind.CardPlayed, "Kích hoạt Cobbler")));
                engine.ExecuteMove(use.Faction, use.ClearingId.Value, use.ToClearingId.Value, use.Count);
                return ActionResult.Ok();
            }

            default:
                return ActionResult.Fail($"Lá {card.Name} là hiệu ứng bị động trong giao tranh.");
        }
    }

    private static ActionResult ValidateCraft(
        GameEngine engine,
        FactionId faction,
        Card card,
        out List<int> allocatedClearings)
    {
        allocatedClearings = new List<int>();
        var state = engine.State;
        if (state.ManualPhaseFlow && state.CurrentSubStep != TurnSubStep.CraftWindow)
            return ActionResult.Fail("Hiện không phải giai đoạn Chế tạo (Craft) của phe bạn.");

        var fs = state.Factions[faction];

        if (!card.IsCraftable)
            return ActionResult.Fail($"Lá {card.Name} không thể chế tạo (chỉ dùng cho chất bài hoặc phục kích).");

        if (card.CraftItem is ItemType item)
        {
            if (!state.ItemSupply.TryGetValue(item, out int remaining) || remaining <= 0)
                return ActionResult.Fail($"Kho chung đã hết trang bị {item}.");
        }
        else if (card.IsPersistentImprovement)
        {
            if (fs.CraftedCards.Any(x => x.Effect == card.Effect))
                return ActionResult.Fail($"Bạn đã có lá [{card.Name}] trên bảng phe (không được giữ 2 bản trùng nhau).");
        }

        // Tính danh sách các xưởng chế tạo còn rảnh theo từng bãi trống
        var availableSlots = new List<(int ClearingId, Suit ClearingSuit)>();
        foreach (var c in engine.Board.Clearings)
        {
            int totalPieces = CountCraftingPieces(state, c, faction);
            if (totalPieces <= 0) continue;

            int used = state.CraftedPiecesUsedThisTurn.TryGetValue(c.Id, out int u)
                ? u
                : (state.CraftedClearingsThisTurn.Contains(c.Id) ? totalPieces : 0);

            int free = Math.Max(0, totalPieces - used);
            for (int i = 0; i < free; i++)
                availableSlots.Add((c.Id, c.Suit));
        }

        var costs = card.EffectiveCraftCostSuits;
        // Cấp phát ưu tiên các chất cụ thể (Fox/Rabbit/Mouse) trước, sau đó mới đến chất bất kỳ (Suit.Bird = ?)
        foreach (var reqSuit in costs.OrderBy(s => s == Suit.Bird ? 1 : 0))
        {
            int matchIdx = availableSlots.FindIndex(slot => reqSuit == Suit.Bird || slot.ClearingSuit == reqSuit);
            if (matchIdx < 0)
            {
                string costDesc = reqSuit == Suit.Bird ? "bất kỳ chất nào" : $"chất {reqSuit}";
                return ActionResult.Fail($"Chưa đủ xưởng chế tạo ({costDesc}) chưa dùng trong lượt để chế tạo {card.Name}.");
            }
            allocatedClearings.Add(availableSlots[matchIdx].ClearingId);
            availableSlots.RemoveAt(matchIdx);
        }

        return ActionResult.Ok();
    }

    private static int ResolveFavorCard(GameEngine engine, FactionId crafter, Suit targetSuit)
    {
        var state = engine.State;
        int vp = 0;

        foreach (var c in engine.Board.Clearings.Where(cl => cl.Suit == targetSuit))
        {
            foreach (var enemy in Enum.GetValues<FactionId>().Where(f => f != crafter))
            {
                int w = c.Warriors[enemy];
                if (w > 0)
                {
                    c.Warriors[enemy] = 0;
                    state.Factions[enemy].WarriorSupply += w;
                }
            }

            if (crafter != FactionId.LordOfTheHundreds && c.HasWarlord)
            {
                c.HasWarlord = false;
                state.Hundreds.WarlordClearingId = null;
            }

            foreach (var b in c.Buildings.Where(b => b.Owner != crafter).ToList())
            {
                PieceRemoval.DestroyBuilding(state, c, b, engine.PublishEvent);
                vp++;
            }

            foreach (var t in c.Tokens.Where(t => t.Owner != crafter).ToList())
            {
                PieceRemoval.DestroyToken(state, c, t);
                vp++;
            }

            if (crafter != FactionId.CorvidConspiracy)
            {
                foreach (var p in c.Plots.ToList())
                {
                    PieceRemoval.DestroyPlot(state, c, p, byExposure: false, engine.PublishEvent);
                    vp++;
                }
            }
        }

        return vp;
    }
}
