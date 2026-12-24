using Root.Core.Enums;
using Root.Core.Models;
using Root.Core.Rules;

namespace Root.Core.Factions;

/// <summary>
/// Luật phe Chuột Chũi (Underground Duchy):
/// <list type="bullet">
/// <item>Birdsong (Gather Forces — tự động): tuyển 1 quân + 1 quân mỗi Citadel vào Hang ngầm (The Burrow).</item>
/// <item>Daylight: 2 hành động Quốc hội (Build lộ bài, Recruit vào Burrow, Move qua đường bộ hoặc Tunnel ↔ Burrow,
/// Battle, Dig bỏ bài đặt Tunnel &amp; đưa tối đa 4 quân từ Burrow trồi lên), sử dụng kỹ năng các Minister đã Sway,
/// và Sway tối đa 1 Minister mới (Squire/Noble/Lord) bằng cách lộ bài khớp chất bãi trống có hiện diện của Chuột Chũi.</item>
/// <item>Evening: thu hồi bài đã lộ về tay, rút 1 lá + 1 lá mỗi Market.</item>
/// <item>Price of Failure: mỗi khi mất Citadel/Market trên bản đồ → mất 1 Minister cấp cao nhất đã Sway và trừ VP tương ứng.</item>
/// </list>
/// </summary>
public sealed class UndergroundDuchyLogic : IFactionLogic
{
    public const int StartingWarriors = 20;
    public const int MaxDigWarriors = 4;

    public FactionId Id => FactionId.UndergroundDuchy;

    public FactionState CreateState() => new DuchyState { WarriorSupply = StartingWarriors };

    public bool OnBirdsong(GameEngine engine)
    {
        var duchy = engine.State.Duchy;
        int toRecruit = Math.Min(duchy.WarriorSupply, 1 + duchy.BuildingsPlaced[BuildingType.Citadel]);
        if (toRecruit > 0)
        {
            engine.Board.Burrow.Warriors[Id] += toRecruit;
            duchy.WarriorSupply -= toRecruit;
            engine.AddLog($"Chuột Chũi: tập hợp {toRecruit} quân tại Hang ngầm (Burrow).");
        }
        return true; // Birdsong tự động chuyển thẳng sang Daylight.
    }

    public void OnDaylight(GameEngine engine)
    {
        var duchy = engine.State.Duchy;
        duchy.ActionsRemaining = DuchyState.BaseAssemblyActions;
        duchy.FreeMoves = 0;
        duchy.FreeBattles = 0;
        duchy.FreeBuilds = 0;
        duchy.SwayedThisTurn = false;
        duchy.ExhaustedMinisters.Clear();
        duchy.RevealedCardIds.Clear();
    }

    public ActionResult TryExecute(GameEngine engine, GameAction action)
    {
        if (action is CraftAction craft)
        {
            if (engine.State.CurrentPhase is not (TurnPhase.Daylight or TurnPhase.Evening))
                return ActionResult.Fail("Chuột Chũi chỉ Craft trong buổi tối (hoặc Daylight khi chạy test nhanh).");
            return CraftResolver.TryCraft(engine, Id, craft.CardId);
        }

        if (engine.State.CurrentPhase != TurnPhase.Daylight)
            return ActionResult.Fail("Chuột Chũi chỉ hành động trong Daylight.");

        var duchy = engine.State.Duchy;
        return action switch
        {
            MoveAction m => Move(engine, duchy, m),
            BattleAction b => Battle(engine, duchy, b),
            RecruitAction => Recruit(engine, duchy),
            BuildAction b => Build(engine, duchy, b),
            DigAction d => Dig(engine, duchy, d),
            SwayMinisterAction s => SwayMinister(engine, duchy, s),
            UseMinisterAction u => UseMinister(engine, duchy, u),
            _ => ActionResult.Fail($"Chuột Chũi không hỗ trợ hành động {action.GetType().Name}.")
        };
    }

    public ActionResult TryEndPhase(GameEngine engine)
    {
        return ActionResult.Ok();
    }

    public void OnEvening(GameEngine engine)
    {
        var duchy = engine.State.Duchy;
        ResolveRevealedCardsAtEvening(engine);
        int cardsToDraw = 1 + duchy.BuildingsPlaced[BuildingType.Market];
        engine.DrawCards(Id, cardsToDraw);
    }

    /// <summary>Đầu buổi tối (trước khi Craft &amp; rút bài): bỏ các lá Chim đã lộ vào chồng bài bỏ, trả các lá còn lại về tay.</summary>
    public static void ResolveRevealedCardsAtEvening(GameEngine engine)
    {
        var duchy = engine.State.Duchy;
        if (duchy.RevealedCardIds.Count == 0) return;

        var discardedBirds = new List<Card>();
        foreach (int cardId in duchy.RevealedCardIds.ToList())
        {
            var card = duchy.Hand.FirstOrDefault(c => c.Id == cardId);
            if (card is not null && card.Suit == Suit.Bird)
            {
                duchy.Hand.Remove(card);
                engine.State.DiscardCard(card);
                discardedBirds.Add(card);
            }
        }
        duchy.RevealedCardIds.Clear();

        if (discardedBirds.Count > 0)
        {
            string birdNames = string.Join(", ", discardedBirds.Select(c => c.Name));
            engine.AddLog($"Chuột Chũi (Evening): bỏ {discardedBirds.Count} lá Chim đã lộ ({birdNames}) vào chồng bài bỏ; các lá còn lại đã trả về tay!");
        }
        else
        {
            engine.AddLog("Chuột Chũi (Evening): thu hồi toàn bộ bài đã lộ về tay.");
        }
    }

    // ---------------------------------------------------------------- Assembly Actions

    private ActionResult Move(GameEngine engine, DuchyState duchy, MoveAction m)
    {
        if (duchy.FreeMoves <= 0 && duchy.ActionsRemaining <= 0)
            return ActionResult.Fail("Đã hết hành động trong lượt.");

        var check = engine.Board.CanMove(Id, m.FromId, m.ToId, m.Count);
        if (!check) return check;

        engine.ExecuteMove(Id, m.FromId, m.ToId, m.Count);
        if (duchy.FreeMoves > 0) duchy.FreeMoves--;
        else duchy.ActionsRemaining--;
        return ActionResult.Ok();
    }

    private ActionResult Battle(GameEngine engine, DuchyState duchy, BattleAction b)
    {
        if (duchy.FreeBattles <= 0 && duchy.ActionsRemaining <= 0)
            return ActionResult.Fail("Đã hết hành động trong lượt.");

        var check = BattleResolver.Validate(engine.State, Id, b.ClearingId, b.Defender);
        if (!check) return check;

        engine.ResolveBattle(Id, b.ClearingId, b.Defender, BattleOptions.FromAction(b));
        if (duchy.FreeBattles > 0) duchy.FreeBattles--;
        else duchy.ActionsRemaining--;
        return ActionResult.Ok();
    }

    private ActionResult Recruit(GameEngine engine, DuchyState duchy)
    {
        if (duchy.ActionsRemaining <= 0) return ActionResult.Fail("Đã hết hành động trong lượt.");
        if (duchy.WarriorSupply <= 0) return ActionResult.Fail("Hết quân trong kho.");

        engine.Board.Burrow.Warriors[Id]++;
        duchy.WarriorSupply--;
        duchy.ActionsRemaining--;
        engine.State.RecordFeedbackPopup(FeedbackPopupKind.WarriorsRecruited, Id, 1, "Tuyển +1 quân vào Hang ngầm", engine.Board.Burrow.Id);
        engine.AddLog("Chuột Chũi: tuyển 1 quân vào Hang ngầm (Burrow).");
        return ActionResult.Ok();
    }

    private ActionResult Build(GameEngine engine, DuchyState duchy, BuildAction b)
    {
        if (duchy.FreeBuilds <= 0 && duchy.ActionsRemaining <= 0)
            return ActionResult.Fail("Đã hết hành động trong lượt.");
        if (!duchy.BuildingsPlaced.TryGetValue(b.Building, out int placed))
            return ActionResult.Fail("Chuột Chũi chỉ xây Citadel hoặc Market.");
        if (placed >= DuchyState.MaxBuildingsPerType)
            return ActionResult.Fail($"Đã xây tối đa {DuchyState.MaxBuildingsPerType} {b.Building}.");
        if (!engine.Board.TryGet(b.ClearingId, out var target))
            return ActionResult.Fail("Chỉ được xây công trình trên các bãi trống mặt đất.");
        if (!engine.Board.Rules(Id, b.ClearingId))
            return ActionResult.Fail("Phải kiểm soát bãi trống để xây công trình.");
        if (target.FreeSlots <= 0)
            return ActionResult.Fail("Bãi trống không còn ô xây.");

        var cardToReveal = FindMatchingUnrevealedCard(duchy, target.Suit, preferredCardId: b.CardId);
        if (cardToReveal is null)
            return ActionResult.Fail($"Cần lộ 1 lá bài khớp chất {target.Suit} chưa lộ trong lượt để xây.");

        duchy.RevealedCardIds.Add(cardToReveal.Id);
        target.Buildings.Add(new Building(Id, b.Building));
        duchy.BuildingsPlaced[b.Building]++;

        if (duchy.FreeBuilds > 0) duchy.FreeBuilds--;
        else duchy.ActionsRemaining--;

        engine.AddLog($"Chuột Chũi: lộ {cardToReveal.Name} xây {b.Building} tại bãi {b.ClearingId}.");
        engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicCard(Id, cardToReveal, PublicRevealKind.CardRevealed, $"Lộ bài xây {b.Building} tại bãi #{b.ClearingId}")));
        return ActionResult.Ok();
    }

    private ActionResult Dig(GameEngine engine, DuchyState duchy, DigAction d)
    {
        if (duchy.ActionsRemaining <= 0)
            return ActionResult.Fail("Đã hết hành động trong lượt.");
        if (d.WarriorsFromBurrow < 0 || d.WarriorsFromBurrow > MaxDigWarriors)
            return ActionResult.Fail($"Dig chỉ đưa tối đa {MaxDigWarriors} quân từ Burrow trồi lên.");
        if (!engine.Board.TryGet(d.ClearingId, out var target))
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (target.HasToken(Id, TokenType.Tunnel))
            return ActionResult.Fail("Bãi trống này đã có Tunnel.");
        if (duchy.TunnelSupply <= 0)
            return ActionResult.Fail("Đã đặt hết 3 Tunnel trên bản đồ.");

        var cardToSpend = FindMatchingUnrevealedCard(duchy, target.Suit, d.CardId);
        if (cardToSpend is null)
            return ActionResult.Fail($"Cần bỏ 1 lá bài khớp chất {target.Suit} (chưa dùng để lộ) để đào Tunnel.");

        duchy.Hand.Remove(cardToSpend);
        engine.State.DiscardCard(cardToSpend);

        target.Tokens.Add(new Token(Id, TokenType.Tunnel));
        duchy.TunnelSupply--;

        int moved = Math.Min(d.WarriorsFromBurrow, engine.Board.Burrow.Warriors[Id]);
        if (moved > 0)
        {
            engine.Board.Burrow.Warriors[Id] -= moved;
            target.Warriors[Id] += moved;
        }

        duchy.ActionsRemaining--;
        engine.AddLog($"Chuột Chũi: đào Tunnel tại bãi {target.Id} (bỏ {cardToSpend.Name}), đưa {moved} quân từ Burrow trồi lên.");
        engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicCard(Id, cardToSpend, PublicRevealKind.CardPlayed, $"Đào Tunnel bãi #{target.Id}")));
        engine.PublishEvent(new TunnelPlacedEvent(target.Id, moved));
        return ActionResult.Ok();
    }

    // ---------------------------------------------------------------- Ministers (Sway & Executive Abilities)

    private ActionResult SwayMinister(GameEngine engine, DuchyState duchy, SwayMinisterAction s)
    {
        if (duchy.SwayedThisTurn)
            return ActionResult.Fail("Mỗi lượt chỉ được Sway tối đa 1 Bộ trưởng.");
        if (duchy.SwayedMinisters.Contains(s.Minister))
            return ActionResult.Fail("Bộ trưởng này đã được Sway.");

        var info = MinisterCatalog.Get(s.Minister);
        if (duchy.CrownsRemaining[info.Rank] <= 0)
            return ActionResult.Fail($"Đã hết vương miện bậc {info.Rank}.");
        if (s.CardIds is null || s.CardIds.Count != info.RequiredCards || s.CardIds.Distinct().Count() != info.RequiredCards)
            return ActionResult.Fail($"Bậc {info.Rank} yêu cầu lộ đúng {info.RequiredCards} lá bài khác nhau.");

        var cards = new List<Card>(info.RequiredCards);
        foreach (int cardId in s.CardIds)
        {
            if (duchy.RevealedCardIds.Contains(cardId))
                return ActionResult.Fail("Không thể dùng lại lá bài đã lộ trong lượt này.");
            var card = duchy.Hand.FirstOrDefault(c => c.Id == cardId);
            if (card is null)
                return ActionResult.Fail("Có lá bài không nằm trên tay.");
            cards.Add(card);
        }

        // Kiểm tra điều kiện hiện diện trên bản đồ: với mỗi lá bài lộ ra, Chuột Chũi phải có quân/công trình/token
        // tại ít nhất 1 bãi trống mặt đất khớp chất với lá bài đó (lá Bird khớp mọi bãi trống có hiện diện).
        var occupiedClearings = engine.Board.Clearings.Where(c => c.HasAnyPiece(Id)).ToList();
        if (occupiedClearings.Count == 0)
            return ActionResult.Fail("Chuột Chũi cần có hiện diện trên bản đồ để Sway Bộ trưởng.");

        foreach (var card in cards)
        {
            if (!occupiedClearings.Any(c => card.Matches(c.Suit)))
                return ActionResult.Fail($"Không có bãi trống chất {card.Suit} nào có quân/công trình của Chuột Chũi cho lá {card.Name}.");
        }

        foreach (var card in cards)
            duchy.RevealedCardIds.Add(card.Id);
        duchy.SwayedMinisters.Add(s.Minister);
        duchy.CrownsRemaining[info.Rank]--;
        engine.AwardVictoryPoints(Id, info.CrownVictoryPoints, $"Sway {info.Name} ({info.Rank})");
        duchy.SwayedThisTurn = true;

        engine.AddLog($"Chuột Chũi: Sway {info.Name} ({info.Rank}) ⇒ +{info.CrownVictoryPoints} VP.");
        engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicMinister(Id, s.Minister, $"Bổ nhiệm Bộ trưởng {info.Name} (+{info.CrownVictoryPoints} VP)")));
        engine.PublishEvent(new MinisterSwayedEvent(s.Minister, info.Rank, info.CrownVictoryPoints));
        return ActionResult.Ok();
    }

    private ActionResult UseMinister(GameEngine engine, DuchyState duchy, UseMinisterAction u)
    {
        if (!duchy.SwayedMinisters.Contains(u.Minister))
            return ActionResult.Fail("Bộ trưởng này chưa được Sway.");
        if (duchy.ExhaustedMinisters.Contains(u.Minister))
            return ActionResult.Fail("Bộ trưởng này đã dùng kỹ năng trong lượt.");

        var effectiveId = u.Minister;
        if (u.Minister == MinisterId.Mayor)
        {
            if (u.CopiedMinister is not MinisterId copied || copied == MinisterId.Mayor)
                return ActionResult.Fail("Mayor phải chọn 1 Squire hoặc Noble khác đã Sway để sao chép.");
            if (!duchy.SwayedMinisters.Contains(copied))
                return ActionResult.Fail("Mayor chỉ sao chép được Bộ trưởng đã Sway.");
            if (MinisterCatalog.Get(copied).Rank == MinisterRank.Lord)
                return ActionResult.Fail("Mayor không thể sao chép kỹ năng của bậc Lord.");
            effectiveId = copied;
        }

        var res = ApplyMinisterEffect(engine, duchy, effectiveId, u.CardId);
        if (!res) return res;

        duchy.ExhaustedMinisters.Add(u.Minister);
        var info = MinisterCatalog.Get(u.Minister);
        string caption = u.Minister == MinisterId.Mayor && u.CopiedMinister is MinisterId cp
            ? $"Kích hoạt Mayor (sao chép {MinisterCatalog.Get(cp).Name})"
            : $"Kích hoạt Bộ trưởng {info.Name}";
        engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicMinister(Id, u.Minister, caption)));
        return ActionResult.Ok();
    }

    private ActionResult ApplyMinisterEffect(GameEngine engine, DuchyState duchy, MinisterId effectMinister, int? cardId)
    {
        switch (effectMinister)
        {
            case MinisterId.Foremole:
                duchy.FreeBuilds++;
                engine.AddLog("Chuột Chũi (Foremole): +1 lượt Build miễn phí.");
                return ActionResult.Ok();

            case MinisterId.Captain:
                duchy.FreeBattles++;
                engine.AddLog("Chuột Chũi (Captain): +1 lượt Battle miễn phí.");
                return ActionResult.Ok();

            case MinisterId.Marshal:
                duchy.FreeMoves++;
                engine.AddLog("Chuột Chũi (Marshal): +1 lượt Move miễn phí.");
                return ActionResult.Ok();

            case MinisterId.Brigadier:
                duchy.ActionsRemaining += 2;
                engine.AddLog("Chuột Chũi (Brigadier): +2 hành động trong lượt.");
                return ActionResult.Ok();

            case MinisterId.Banker:
                var spend = cardId.HasValue
                    ? duchy.Hand.FirstOrDefault(c => c.Id == cardId.Value && !duchy.RevealedCardIds.Contains(c.Id))
                    : duchy.Hand.FirstOrDefault(c => !duchy.RevealedCardIds.Contains(c.Id));
                if (spend is null)
                    return ActionResult.Fail("Banker cần bỏ 1 lá bài chưa lộ trên tay để ghi +1 VP.");
                duchy.Hand.Remove(spend);
                engine.State.DiscardCard(spend);
                engine.AwardVictoryPoints(Id, 1, "Banker");
                engine.AddLog($"Chuột Chũi (Banker): bỏ {spend.Name} ⇒ +1 VP.");
                return ActionResult.Ok();

            case MinisterId.DuchessOfMud:
                if (duchy.TunnelsOnMap < DuchyState.MaxTunnels)
                    return ActionResult.Fail("Duchess of Mud yêu cầu cả 3 Tunnel đang có trên bản đồ.");
                engine.AwardVictoryPoints(Id, 2, "Duchess of Mud (3 Tunnel)");
                engine.AddLog("Chuột Chũi (Duchess of Mud): cả 3 Tunnel trên bàn ⇒ +2 VP.");
                return ActionResult.Ok();

            case MinisterId.BaronOfDirt:
                int markets = duchy.BuildingsPlaced[BuildingType.Market];
                if (markets <= 0) return ActionResult.Fail("Chưa có Market nào trên bản đồ để Baron of Dirt ghi điểm.");
                engine.AwardVictoryPoints(Id, markets, $"Baron of Dirt ({markets} Market)");
                engine.AddLog($"Chuột Chũi (Baron of Dirt): +{markets} VP từ {markets} Market.");
                return ActionResult.Ok();

            case MinisterId.EarlOfStone:
                int citadels = duchy.BuildingsPlaced[BuildingType.Citadel];
                if (citadels <= 0) return ActionResult.Fail("Chưa có Citadel nào trên bản đồ để Earl of Stone ghi điểm.");
                engine.AwardVictoryPoints(Id, citadels, $"Earl of Stone ({citadels} Citadel)");
                engine.AddLog($"Chuột Chũi (Earl of Stone): +{citadels} VP từ {citadels} Citadel.");
                return ActionResult.Ok();

            default:
                return ActionResult.Fail("Kỹ năng Bộ trưởng không hợp lệ.");
        }
    }

    private static Card? FindMatchingUnrevealedCard(DuchyState duchy, Suit suit, int? preferredCardId)
    {
        if (preferredCardId.HasValue)
        {
            return duchy.Hand.FirstOrDefault(c =>
                c.Id == preferredCardId.Value &&
                !duchy.RevealedCardIds.Contains(c.Id) &&
                c.Matches(suit));
        }

        // Ưu tiên dùng lá đúng chất trước, giữ lại lá Bird (wild) nếu có thể.
        return duchy.Hand
            .Where(c => !duchy.RevealedCardIds.Contains(c.Id) && c.Matches(suit))
            .OrderBy(c => c.Suit == Suit.Bird ? 1 : 0)
            .FirstOrDefault();
    }

    // ---------------------------------------------------------------- UI / Board Query Helpers

    public static IReadOnlyList<int> GetValidBuildClearings(GameEngine engine, BuildingType building)
    {
        var duchy = engine.State.Duchy;
        if (!duchy.BuildingsPlaced.TryGetValue(building, out int placed) || placed >= DuchyState.MaxBuildingsPerType)
            return Array.Empty<int>();

        return engine.Board.Clearings
            .Where(c => c.FreeSlots > 0 &&
                        engine.Board.Rules(FactionId.UndergroundDuchy, c.Id) &&
                        FindMatchingUnrevealedCard(duchy, c.Suit, null) is not null)
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidDigClearings(GameEngine engine, int? selectedCardId = null)
    {
        var duchy = engine.State.Duchy;
        if (duchy.TunnelSupply <= 0) return Array.Empty<int>();

        return engine.Board.Clearings
            .Where(c => !c.HasToken(FactionId.UndergroundDuchy, TokenType.Tunnel) &&
                        FindMatchingUnrevealedCard(duchy, c.Suit, selectedCardId) is not null)
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidMoveOrigins(GameEngine engine)
    {
        var origins = new List<int>();
        if (engine.Board.Burrow.Warriors[FactionId.UndergroundDuchy] > 0 &&
            engine.Board.NeighborsFor(Clearing.BurrowId, FactionId.UndergroundDuchy)
                .Any(n => engine.Board.CanMove(FactionId.UndergroundDuchy, Clearing.BurrowId, n.Id, 1).Success))
        {
            origins.Add(Clearing.BurrowId);
        }

        origins.AddRange(engine.Board.Clearings
            .Where(c => c.Warriors[FactionId.UndergroundDuchy] > 0 &&
                        engine.Board.NeighborsFor(c.Id, FactionId.UndergroundDuchy)
                            .Any(n => engine.Board.CanMove(FactionId.UndergroundDuchy, c.Id, n.Id, 1).Success))
            .Select(c => c.Id));

        return origins;
    }

    public static IReadOnlyList<int> GetValidMoveTargets(GameEngine engine, int fromId, int count) =>
        engine.Board.NeighborsFor(fromId, FactionId.UndergroundDuchy)
            .Where(n => engine.Board.CanMove(FactionId.UndergroundDuchy, fromId, n.Id, Math.Max(1, count)).Success)
            .Select(n => n.Id)
            .ToList();

    public static IReadOnlyList<int> GetValidBattleClearings(GameEngine engine) =>
        engine.Board.Clearings
            .Where(c => engine.State.TurnOrder.Any(enemy =>
                enemy != FactionId.UndergroundDuchy &&
                BattleResolver.Validate(engine.State, FactionId.UndergroundDuchy, c.Id, enemy).Success))
            .Select(c => c.Id)
            .ToList();

    public static bool CanCardMatchDuchyPresence(GameEngine engine, Card card) =>
        engine.Board.Clearings.Any(c => c.HasAnyPiece(FactionId.UndergroundDuchy) && card.Matches(c.Suit));

    public static bool HasAnyReadyMinisterNow(GameEngine engine)
    {
        var duchy = engine.State.Duchy;
        return duchy.SwayedMinisters.Any(m =>
            !duchy.ExhaustedMinisters.Contains(m) &&
            CanExecuteMinisterEffect(duchy, m));
    }

    public static bool CanSwayAnyMinisterNow(GameEngine engine)
    {
        var duchy = engine.State.Duchy;
        if (duchy.SwayedThisTurn) return false;
        int eligibleCount = duchy.Hand.Count(c =>
            !duchy.RevealedCardIds.Contains(c.Id) &&
            CanCardMatchDuchyPresence(engine, c));
        if (eligibleCount == 0) return false;

        return MinisterCatalog.All.Values.Any(m =>
            !duchy.SwayedMinisters.Contains(m.Id) &&
            duchy.CrownsRemaining[m.Rank] > 0 &&
            eligibleCount >= m.RequiredCards);
    }

    /// <summary>Kiểm tra một Bộ trưởng đã Sway có đang đủ điều kiện kích hoạt ngay trong pha Daylight hiện tại không (để bật viền trắng sáng như Hình 9).</summary>
    public static bool CanActivateMinisterNow(GameEngine engine, MinisterId minister)
    {
        if (engine.MatchPhase != MatchPhase.InProgress ||
            engine.CurrentTurn != FactionId.UndergroundDuchy ||
            engine.CurrentPhase != TurnPhase.Daylight ||
            engine.State.IsGameOver)
        {
            return false;
        }

        if (engine.State.ManualPhaseFlow && engine.State.CurrentSubStep != TurnSubStep.DuchyMinisters)
            return false;

        var duchy = engine.State.Duchy;
        if (!duchy.SwayedMinisters.Contains(minister) || duchy.ExhaustedMinisters.Contains(minister))
            return false;

        return CanExecuteMinisterEffect(duchy, minister);
    }

    private static bool CanExecuteMinisterEffect(DuchyState duchy, MinisterId minister) => minister switch
    {
        MinisterId.Foremole => true,
        MinisterId.Captain => true,
        MinisterId.Marshal => true,
        MinisterId.Brigadier => true,
        MinisterId.Banker => duchy.Hand.Any(c => !duchy.RevealedCardIds.Contains(c.Id)),
        MinisterId.Mayor => duchy.SwayedMinisters.Any(m =>
            m != MinisterId.Mayor &&
            MinisterCatalog.Get(m).Rank != MinisterRank.Lord &&
            CanExecuteMinisterEffect(duchy, m)),
        MinisterId.DuchessOfMud => duchy.TunnelsOnMap >= DuchyState.MaxTunnels,
        MinisterId.BaronOfDirt => duchy.BuildingsPlaced[BuildingType.Market] > 0,
        MinisterId.EarlOfStone => duchy.BuildingsPlaced[BuildingType.Citadel] > 0,
        _ => false
    };
}
