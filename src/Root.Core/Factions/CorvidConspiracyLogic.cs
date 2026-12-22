using Root.Core.Enums;
using Root.Core.Models;
using Root.Core.Rules;

namespace Root.Core.Factions;

/// <summary>
/// Luật phe Tộc Quạ (Corvid Conspiracy):
/// <list type="bullet">
/// <item>Nội tại Nimble (di chuyển không cần Rule) và Embedded Agents (+1 Hit khi phòng thủ ở bãi có Plot úp mặt).</item>
/// <item>Plot Tokens (Bomb, Snare, Extortion, Raid): đặt ở trạng thái úp mặt (IsRevealed = false) với chi phí quân Quạ tăng dần trong lượt;
/// lật ngửa (Flip) ở đầu pha Daylight khi có quân Quạ đứng cùng để ghi VP theo tổng số Plot ngửa trên bàn và kích hoạt hiệu ứng.</item>
/// <item>Expose: phe đối thủ có hiện diện tại bãi có Plot úp mặt được dùng lá bài khớp chất để đoán loại Plot —
/// đoán đúng gỡ Plot (+1 VP, không kích hoạt Raid); đoán sai phải nộp lá bài đó cho Tộc Quạ.</item>
/// <item>Daylight: Flip Plot, Craft bằng Plot, Recruit (bỏ 1 lá bài đặt quân ở mọi bãi cùng chất), và 3 hành động (Move, Battle, PlacePlot, Trick).</item>
/// <item>Evening: rút 1 lá + 1 lá mỗi Plot Extortion đang ngửa trên bản đồ.</item>
/// </list>
/// </summary>
public sealed class CorvidConspiracyLogic : IFactionLogic
{
    public const int StartingWarriors = 15;

    public FactionId Id => FactionId.CorvidConspiracy;

    public FactionState CreateState() => new CorvidState { WarriorSupply = StartingWarriors };

    public BattleModifiers GetBattleModifiers(GameState state, int clearingId, bool isAttacker)
    {
        // Embedded Agents: phòng thủ tại bãi có Plot úp mặt gây thêm +1 Hit.
        if (!isAttacker &&
            state.Clearings.TryGetValue(clearingId, out var c) &&
            c.HasPlot(isRevealed: false))
        {
            return new BattleModifiers(BonusHitsDealt: 1, BonusLabel: "Embedded Agents");
        }
        return default;
    }

    public bool OnBirdsong(GameEngine engine)
    {
        var corvid = engine.State.Corvid;
        corvid.PlotsPlacedThisTurn = 0;
        corvid.RecruitedThisTurn = false;
        corvid.ExertedThisTurn = false;
        return true; // Chuyển sang Daylight để người chơi chủ động Flip Plot, Recruit, Craft & thực hiện 3 hành động.
    }

    public void OnDaylight(GameEngine engine)
    {
        engine.State.Corvid.ActionsRemaining = CorvidState.ActionsPerTurn;
    }

    public ActionResult TryExecute(GameEngine engine, GameAction action)
    {
        if (action is CraftAction craft && engine.State.CurrentPhase is TurnPhase.Birdsong or TurnPhase.Daylight)
            return CraftResolver.TryCraft(engine, Id, craft.CardId);

        var corvid = engine.State.Corvid;
        bool manual = engine.State.ManualPhaseFlow;

        if (action is FlipPlotAction f)
        {
            if (manual ? engine.State.CurrentPhase != TurnPhase.Birdsong : engine.State.CurrentPhase is not (TurnPhase.Birdsong or TurnPhase.Daylight))
                return ActionResult.Fail("Lật Plot (Flip) chỉ thực hiện được ở pha Bình minh (Birdsong).");
            return FlipPlot(engine, corvid, f);
        }

        if (action is RecruitAction r)
        {
            if (manual ? engine.State.CurrentPhase != TurnPhase.Birdsong : engine.State.CurrentPhase is not (TurnPhase.Birdsong or TurnPhase.Daylight))
                return ActionResult.Fail("Tuyển quân Quạ chỉ thực hiện được ở pha Bình minh (Birdsong), không được tuyển ở Ban ngày.");
            return Recruit(engine, corvid, r);
        }

        if (action is ExertAction)
        {
            if (manual ? engine.State.CurrentPhase != TurnPhase.Evening : engine.State.CurrentPhase is not (TurnPhase.Daylight or TurnPhase.Evening))
                return ActionResult.Fail("Exert chỉ thực hiện được khi đã sang Buổi tối (Evening).");
            return Exert(engine, corvid);
        }

        bool canTactical = engine.State.CurrentPhase == TurnPhase.Daylight ||
                           (engine.State.CurrentPhase == TurnPhase.Evening && corvid.ExertedThisTurn);
        if (!canTactical)
            return ActionResult.Fail("Hành động này chỉ thực hiện trong Ban ngày (Daylight) hoặc trong Buổi tối sau khi đã Exert.");

        return action switch
        {
            PlacePlotAction p => PlacePlot(engine, corvid, p),
            TrickAction t => Trick(engine, corvid, t),
            MoveAction m => Move(engine, corvid, m),
            BattleAction b => Battle(engine, corvid, b),
            _ => ActionResult.Fail($"Tộc Quạ không hỗ trợ hành động {action.GetType().Name}.")
        };
    }

    public ActionResult TryEndPhase(GameEngine engine)
    {
        if (engine.State.ManualPhaseFlow && engine.State.CurrentPhase == TurnPhase.Evening)
        {
            DrawEveningCardsIfNotExerted(engine);
        }
        return ActionResult.Ok();
    }

    public void OnEvening(GameEngine engine)
    {
        if (engine.State.ManualPhaseFlow) return; // Ở chế độ thủ công, chờ hết Evening để người chơi có thể chọn Exert trước khi rút bài.
        DrawEveningCardsIfNotExerted(engine);
    }

    private void DrawEveningCardsIfNotExerted(GameEngine engine)
    {
        if (engine.State.Corvid.ExertedThisTurn)
        {
            engine.AddLog("Tộc Quạ đã Exert trong lượt nên không rút bài ở Evening.");
            return;
        }
        int faceUpExtortions = engine.Board.Clearings.Sum(c =>
            c.Plots.Count(p => p.IsRevealed && p.Type == PlotType.Extortion));
        engine.DrawCards(Id, 1 + faceUpExtortions);
    }

    private ActionResult Exert(GameEngine engine, CorvidState corvid)
    {
        if (corvid.ExertedThisTurn)
            return ActionResult.Fail("Tộc Quạ chỉ được Exert 1 lần mỗi lượt.");

        corvid.ExertedThisTurn = true;
        corvid.ActionsRemaining++;
        engine.AddLog($"Tộc Quạ (Exert): gắng sức nhận +1 hành động (còn {corvid.ActionsRemaining}, bỏ qua rút bài Evening).");
        return ActionResult.Ok();
    }

    // ---------------------------------------------------------------- Plot: Place, Flip, Trick & Expose

    private ActionResult PlacePlot(GameEngine engine, CorvidState corvid, PlacePlotAction p)
    {
        if (corvid.ActionsRemaining <= 0)
            return ActionResult.Fail("Đã hết hành động trong lượt.");
        if (!engine.Board.TryGet(p.ClearingId, out var c))
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (c.Plots.Count > 0)
            return ActionResult.Fail("Mỗi bãi trống chỉ được đặt tối đa 1 Plot token.");
        if (!corvid.PlotSupply.TryGetValue(p.PlotType, out int remaining) || remaining <= 0)
            return ActionResult.Fail($"Không còn Plot {p.PlotType} trong kho.");

        int warriorCost = corvid.PlotsPlacedThisTurn + 1;
        if (c.Warriors[Id] < warriorCost)
            return ActionResult.Fail($"Cần hy sinh {warriorCost} quân Quạ tại bãi {c.Id} để đặt Plot thứ {warriorCost} trong lượt.");

        c.Warriors[Id] -= warriorCost;
        corvid.WarriorSupply += warriorCost;
        corvid.PlotSupply[p.PlotType]--;
        c.Plots.Add(new PlotToken(p.PlotType, isRevealed: false));

        corvid.PlotsPlacedThisTurn++;
        corvid.ActionsRemaining--;

        engine.AddLog($"Tộc Quạ: hy sinh {warriorCost} quân đặt 1 Plot úp mặt tại bãi {c.Id}.");
        engine.PublishEvent(new PlotPlacedEvent(c.Id, p.PlotType, warriorCost));
        return ActionResult.Ok();
    }

    private ActionResult FlipPlot(GameEngine engine, CorvidState corvid, FlipPlotAction f)
    {
        if (!engine.Board.TryGet(f.ClearingId, out var c))
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (c.Warriors[Id] <= 0)
            return ActionResult.Fail("Phải có ít nhất 1 quân Tộc Quạ tại bãi trống để lật Plot.");

        var plot = c.Plots.FirstOrDefault(p => !p.IsRevealed);
        if (plot is null)
            return ActionResult.Fail("Không có Plot úp mặt nào tại bãi trống này để lật.");

        plot.IsRevealed = true;

        // Ghi +1 VP cho mỗi Plot đang ngửa mặt trên toàn bản đồ (tính cả Plot vừa lật).
        int flipPoints = engine.Board.Clearings.Sum(cl => cl.Plots.Count(p => p.IsRevealed));
        engine.AwardVictoryPoints(Id, flipPoints, $"Lật Plot {plot.Type} tại Bãi #{c.Id}", c.Id);

        engine.AddLog($"Tộc Quạ: lật Plot {plot.Type} tại bãi {c.Id} (+{flipPoints} VP).");
        ResolveFlippedPlotEffect(engine, corvid, c, plot);
        engine.PublishEvent(new PlotFlippedEvent(c.Id, plot.Type, flipPoints));
        return ActionResult.Ok();
    }

    private void ResolveFlippedPlotEffect(GameEngine engine, CorvidState corvid, Clearing c, PlotToken plot)
    {
        var state = engine.State;
        switch (plot.Type)
        {
            case PlotType.Bomb:
                // Phá sạch toàn bộ quân, Warlord, công trình & token của đối phương tại bãi trống, rồi tự tháo Bomb về kho.
                foreach (var enemy in Enum.GetValues<FactionId>().Where(f => f != Id))
                {
                    int w = c.Warriors[enemy];
                    if (w > 0)
                    {
                        c.Warriors[enemy] = 0;
                        state.Factions[enemy].WarriorSupply += w;
                        if (enemy == FactionId.MarquiseCat)
                            PieceRemoval.TryTriggerFieldHospital(state, c, w);
                    }
                }
                if (c.HasWarlord)
                {
                    c.HasWarlord = false;
                    state.Hundreds.WarlordClearingId = null;
                }

                int destroyedPoints = 0;
                foreach (var b in c.Buildings.Where(b => b.Owner != Id).ToList())
                {
                    PieceRemoval.DestroyBuilding(state, c, b, engine.PublishEvent);
                    destroyedPoints++;
                }
                foreach (var t in c.Tokens.Where(t => t.Owner != Id).ToList())
                {
                    PieceRemoval.DestroyToken(state, c, t);
                    destroyedPoints++;
                }
                engine.AwardVictoryPoints(Id, destroyedPoints, $"Bomb phá huỷ tại Bãi #{c.Id}", c.Id);

                // Bomb tự thu hồi về kho sau khi phát nổ.
                c.Plots.Remove(plot);
                corvid.PlotSupply[PlotType.Bomb] = Math.Min(CorvidState.PlotsPerType, corvid.PlotSupply[PlotType.Bomb] + 1);
                engine.AddLog($"Tộc Quạ (Bomb): phát nổ tại bãi {c.Id}, quét sạch quân địch (+{destroyedPoints} VP phá huỷ)!");
                break;

            case PlotType.Extortion:
                // Cướp ngẫu nhiên 1 lá bài từ tay mỗi phe địch có hiện diện tại bãi trống này (đúng luật Root).
                int stolenCount = 0;
                foreach (var enemy in Enum.GetValues<FactionId>().Where(f => f != Id && c.HasAnyPiece(f)))
                {
                    var enemyHand = state.Factions[enemy].Hand;
                    if (enemyHand.Count == 0) continue;
                    int pickIdx = engine.NextRandomIndex(enemyHand.Count);
                    var stolenCard = enemyHand[pickIdx];
                    enemyHand.RemoveAt(pickIdx);
                    corvid.Hand.Add(stolenCard);
                    stolenCount++;
                }
                if (stolenCount > 0)
                    engine.AddLog($"Tộc Quạ (Extortion): tống tiền cướp ngẫu nhiên {stolenCount} lá bài tại bãi {c.Id}.");
                break;

            case PlotType.Snare:
                engine.AddLog($"Tộc Quạ (Snare): khoá di chuyển của địch ra khỏi bãi {c.Id}.");
                break;

            case PlotType.Raid:
                engine.AddLog($"Tộc Quạ (Raid): gài phục kích tại bãi {c.Id} (sẽ gọi quân ở các bãi kề nếu bị phá).");
                break;
        }
    }

    private ActionResult Trick(GameEngine engine, CorvidState corvid, TrickAction t)
    {
        if (corvid.ActionsRemaining <= 0)
            return ActionResult.Fail("Đã hết hành động trong lượt.");
        if (t.ClearingIdA == t.ClearingIdB)
            return ActionResult.Fail("Phải chọn 2 bãi trống khác nhau để tráo Plot.");
        if (!engine.Board.TryGet(t.ClearingIdA, out var cA) || !engine.Board.TryGet(t.ClearingIdB, out var cB))
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (cA.Plots.Count == 0 || cB.Plots.Count == 0)
            return ActionResult.Fail("Cả hai bãi trống đều phải đang có Plot để thực hiện Trick.");

        var plotA = cA.Plots[0];
        var plotB = cB.Plots[0];
        if (plotA.IsRevealed != plotB.IsRevealed)
            return ActionResult.Fail("Chỉ được tráo 2 Plot có cùng trạng thái (cùng úp hoặc cùng ngửa).");

        cA.Plots[0] = plotB;
        cB.Plots[0] = plotA;
        corvid.ActionsRemaining--;

        engine.AddLog($"Tộc Quạ (Trick): tráo đổi Plot giữa bãi {cA.Id} và bãi {cB.Id}.");
        engine.PublishEvent(new PlotsSwappedEvent(cA.Id, cB.Id));
        return ActionResult.Ok();
    }

    /// <summary>
    /// Xử lý cơ chế Expose cho phép bất kỳ phe đối thủ nào đoán loại Plot úp mặt của Tộc Quạ trong pha Daylight của phe đó.
    /// </summary>
    public static ActionResult TryHandleExpose(GameEngine engine, ExposePlotAction expose)
    {
        if (expose.Faction == FactionId.CorvidConspiracy)
            return ActionResult.Fail("Tộc Quạ không thể tự Expose Plot của chính mình.");
        if (engine.CurrentPhase != TurnPhase.Daylight)
            return ActionResult.Fail("Chỉ được thực hiện Expose trong pha Daylight.");
        if (!engine.Board.TryGet(expose.ClearingId, out var c))
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (!c.HasAnyPiece(expose.Faction))
            return ActionResult.Fail("Phe thực hiện Expose phải có ít nhất 1 quân cờ tại bãi trống đó.");

        var facedownPlot = c.Plots.FirstOrDefault(p => !p.IsRevealed);
        if (facedownPlot is null)
            return ActionResult.Fail("Bãi trống này không có Plot úp mặt nào của Tộc Quạ để Expose.");

        var exposerState = engine.State.Factions[expose.Faction];
        var card = exposerState.Hand.FirstOrDefault(x => x.Id == expose.CardId);
        if (card is null)
            return ActionResult.Fail("Lá bài dùng để Expose không có trên tay.");
        if (!card.Matches(c.Suit))
            return ActionResult.Fail($"Lá bài {card.Name} ({card.Suit}) không khớp chất với bãi {c.Id} ({c.Suit}).");

        if (facedownPlot.Type == expose.GuessedPlot)
        {
            PieceRemoval.DestroyPlot(engine.State, c, facedownPlot, byExposure: true, engine.PublishEvent);
            engine.AwardVictoryPoints(expose.Faction, 1, $"Expose đúng {expose.GuessedPlot} tại Bãi #{c.Id}", c.Id);
            engine.AddLog($"{expose.Faction} Expose ĐÚNG Plot {expose.GuessedPlot} tại bãi {c.Id} ⇒ gỡ Plot (+1 VP)!");
            engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicCard(expose.Faction, card, PublicRevealKind.CardRevealed, $"Phán đoán ĐÚNG {expose.GuessedPlot} tại bãi #{c.Id} (+1 VP)")));
            engine.PublishEvent(new PlotExposedEvent(expose.Faction, c.Id, expose.GuessedPlot, GuessedCorrectly: true));
        }
        else
        {
            exposerState.Hand.Remove(card);
            engine.State.Corvid.Hand.Add(card);
            engine.AddLog($"{expose.Faction} Expose SAI ({expose.GuessedPlot}) tại bãi {c.Id} ⇒ phải nộp lá {card.Name} cho Tộc Quạ.");
            engine.PublishEvent(new PlotExposedEvent(expose.Faction, c.Id, expose.GuessedPlot, GuessedCorrectly: false));
        }

        return ActionResult.Ok();
    }

    // ---------------------------------------------------------------- Recruit, Move & Battle

    private ActionResult Recruit(GameEngine engine, CorvidState corvid, RecruitAction r)
    {
        if (corvid.RecruitedThisTurn)
            return ActionResult.Fail("Tộc Quạ chỉ được Recruit 1 lần mỗi lượt.");
        if (corvid.WarriorSupply <= 0)
            return ActionResult.Fail("Hết quân Quạ trong kho.");

        Card? card;
        Suit targetSuit;

        if (r.CardId.HasValue)
        {
            card = corvid.Hand.FirstOrDefault(c => c.Id == r.CardId.Value);
            if (card is null) return ActionResult.Fail("Lá bài không có trên tay.");
            if (r.ClearingId.HasValue && engine.Board.TryGet(r.ClearingId.Value, out var cl))
            {
                if (!card.Matches(cl.Suit))
                    return ActionResult.Fail($"Lá {card.Name} không khớp chất {cl.Suit}.");
                targetSuit = cl.Suit;
            }
            else
            {
                targetSuit = card.Suit == Suit.Bird ? Suit.Fox : card.Suit;
            }
        }
        else if (r.ClearingId.HasValue && engine.Board.TryGet(r.ClearingId.Value, out var targetClearing))
        {
            targetSuit = targetClearing.Suit;
            card = corvid.Hand
                .Where(c => c.Matches(targetSuit))
                .OrderBy(c => c.Suit == Suit.Bird ? 1 : 0)
                .FirstOrDefault();
            if (card is null)
                return ActionResult.Fail($"Cần 1 lá bài khớp chất {targetSuit} để Recruit.");
        }
        else
        {
            card = corvid.Hand.FirstOrDefault();
            if (card is null) return ActionResult.Fail("Cần bỏ 1 lá bài trên tay để Recruit.");
            targetSuit = card.Suit == Suit.Bird ? Suit.Fox : card.Suit;
        }

        corvid.Hand.Remove(card);
        engine.State.DiscardCard(card);

        int placed = 0;
        foreach (var c in engine.Board.Clearings.Where(c => c.Suit == targetSuit).OrderBy(c => c.Id))
        {
            if (corvid.WarriorSupply <= 0) break;
            c.Warriors[Id]++;
            corvid.WarriorSupply--;
            placed++;
            engine.State.RecordFeedbackPopup(FeedbackPopupKind.WarriorsRecruited, Id, 1, $"Tuyển +1 quân Quạ tại Bãi #{c.Id}", c.Id);
        }

        corvid.RecruitedThisTurn = true;
        engine.AddLog($"Tộc Quạ: bỏ {card.Name} tuyển {placed} quân tại các bãi chất {targetSuit}.");
        engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicCard(Id, card, PublicRevealKind.CardPlayed, $"Tuyển quân Quạ tại các bãi {targetSuit}")));
        return ActionResult.Ok();
    }

    private ActionResult Move(GameEngine engine, CorvidState corvid, MoveAction m)
    {
        if (corvid.ActionsRemaining <= 0)
            return ActionResult.Fail("Đã hết hành động trong lượt.");

        var check = engine.Board.CanMove(Id, m.FromId, m.ToId, m.Count);
        if (!check) return check;

        engine.ExecuteMove(Id, m.FromId, m.ToId, m.Count);
        corvid.ActionsRemaining--;
        return ActionResult.Ok();
    }

    private ActionResult Battle(GameEngine engine, CorvidState corvid, BattleAction b)
    {
        if (corvid.ActionsRemaining <= 0)
            return ActionResult.Fail("Đã hết hành động trong lượt.");

        var check = BattleResolver.Validate(engine.State, Id, b.ClearingId, b.Defender);
        if (!check) return check;

        engine.ResolveBattle(Id, b.ClearingId, b.Defender, BattleOptions.FromAction(b));
        corvid.ActionsRemaining--;
        return ActionResult.Ok();
    }

    // ---------------------------------------------------------------- UI / Board Query Helpers

    public static int GetNextPlotWarriorCost(CorvidState corvid) => corvid.PlotsPlacedThisTurn + 1;

    public static IReadOnlyList<int> GetValidPlacePlotClearings(GameEngine engine, PlotType? plotType = null)
    {
        var corvid = engine.State.Corvid;
        if (plotType.HasValue && (!corvid.PlotSupply.TryGetValue(plotType.Value, out int rem) || rem <= 0))
            return Array.Empty<int>();
        if (!plotType.HasValue && corvid.PlotSupply.Values.All(v => v <= 0))
            return Array.Empty<int>();

        int cost = GetNextPlotWarriorCost(corvid);
        return engine.Board.Clearings
            .Where(c => c.Plots.Count == 0 && c.Warriors[FactionId.CorvidConspiracy] >= cost)
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidFlipPlotClearings(GameEngine engine) =>
        engine.Board.Clearings
            .Where(c => c.Warriors[FactionId.CorvidConspiracy] > 0 && c.Plots.Any(p => !p.IsRevealed))
            .Select(c => c.Id)
            .ToList();

    public static IReadOnlyList<int> GetValidTrickClearings(GameEngine engine, int? selectedFirstPlotId = null)
    {
        if (selectedFirstPlotId is int firstId &&
            engine.Board.TryGet(firstId, out var firstNode) &&
            firstNode.Plots.Count > 0)
        {
            bool revealed = firstNode.Plots[0].IsRevealed;
            return engine.Board.Clearings
                .Where(c => c.Id != firstId && c.Plots.Count > 0 && c.Plots[0].IsRevealed == revealed)
                .Select(c => c.Id)
                .ToList();
        }

        int facedownCount = engine.Board.Clearings.Count(c => c.Plots.Count > 0 && !c.Plots[0].IsRevealed);
        int faceupCount = engine.Board.Clearings.Count(c => c.Plots.Count > 0 && c.Plots[0].IsRevealed);

        return engine.Board.Clearings
            .Where(c => c.Plots.Count > 0 &&
                        (c.Plots[0].IsRevealed ? faceupCount >= 2 : facedownCount >= 2))
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidMoveOrigins(GameEngine engine) =>
        engine.Board.Clearings
            .Where(c => c.Warriors[FactionId.CorvidConspiracy] > 0 &&
                        engine.Board.NeighborsFor(c.Id, FactionId.CorvidConspiracy)
                            .Any(n => engine.Board.CanMove(FactionId.CorvidConspiracy, c.Id, n.Id, 1).Success))
            .Select(c => c.Id)
            .ToList();

    public static IReadOnlyList<int> GetValidMoveTargets(GameEngine engine, int fromId, int count) =>
        engine.Board.NeighborsFor(fromId, FactionId.CorvidConspiracy)
            .Where(n => engine.Board.CanMove(FactionId.CorvidConspiracy, fromId, n.Id, Math.Max(1, count)).Success)
            .Select(n => n.Id)
            .ToList();

    public static IReadOnlyList<int> GetValidBattleClearings(GameEngine engine) =>
        engine.Board.Clearings
            .Where(c => engine.State.TurnOrder.Any(enemy =>
                enemy != FactionId.CorvidConspiracy &&
                BattleResolver.Validate(engine.State, FactionId.CorvidConspiracy, c.Id, enemy).Success))
            .Select(c => c.Id)
            .ToList();

    /// <summary>Danh sách bãi trống mà <paramref name="exposer"/> có thể thực hiện Phán đoán (Exposure) một Plot úp của Quạ.</summary>
    public static IReadOnlyList<int> GetValidExposeClearings(GameEngine engine, FactionId exposer, int? selectedCardId = null)
    {
        if (exposer == FactionId.CorvidConspiracy || engine.CurrentPhase != TurnPhase.Daylight)
            return Array.Empty<int>();
        if (!engine.State.Factions.TryGetValue(exposer, out var fs) || fs.Hand.Count == 0)
            return Array.Empty<int>();

        Card? chosen = selectedCardId.HasValue ? fs.Hand.FirstOrDefault(c => c.Id == selectedCardId.Value) : null;
        return engine.Board.Clearings
            .Where(c => c.HasAnyPiece(exposer) &&
                        c.Plots.Any(p => !p.IsRevealed) &&
                        (chosen is not null ? chosen.Matches(c.Suit) : fs.Hand.Any(card => card.Matches(c.Suit))))
            .Select(c => c.Id)
            .ToList();
    }
}
