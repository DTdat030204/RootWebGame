using Root.Core.Enums;
using Root.Core.Factions;
using Root.Core.Map;
using Root.Core.Models;
using Root.Core.Rules;
using Root.Core.Setup;

namespace Root.Core;

/// <summary>
/// State Machine điều phối toàn bộ vòng đời ván đấu:
/// Lobby (chọn phe, 1 hoặc 2 phe/người) → BoardSetup (đặt quân theo thứ tự luật Root) → InProgress (Birdsong → Daylight → Evening) → GameOver.
/// Mọi thay đổi trạng thái đều phải đi qua <see cref="TryApply"/> để được kiểm tra hợp lệ và phát GameEvent.
/// </summary>
public class GameEngine
{
    private const int StartingHandSize = 3;

    private readonly Dictionary<FactionId, IFactionLogic> _factions;
    private Random _rng;
    private readonly List<GameEvent> _lastEvents = new();

    public GameState State { get; }
    public BoardMap Board { get; }
    public IDiceRoller Dice { get; }

    public Dictionary<int, Clearing> Map => State.Clearings;
    public FactionId CurrentTurn => State.CurrentTurn;
    public TurnPhase CurrentPhase => State.CurrentPhase;
    public MatchPhase MatchPhase => State.MatchPhase;
    public IReadOnlyDictionary<FactionId, IFactionLogic> Factions => _factions;

    /// <summary>Danh sách Domain Events phát sinh trong lần gọi <see cref="TryApply"/> gần nhất.</summary>
    public IReadOnlyList<GameEvent> LastEvents => _lastEvents;

    /// <summary>Phát ra sau mỗi hành động thành công (UI dùng để render lại).</summary>
    public event Action? StateChanged;

    /// <summary>Phát ra cho từng thay đổi trạng thái chi tiết (State Diff / Event stream).</summary>
    public event Action<GameEvent>? DomainEventPublished;

    public static IFactionLogic[] DefaultFactions() =>
        new IFactionLogic[] { new MarquiseCatLogic(), new EyrieDynastyLogic() };

    public static IFactionLogic[] AllFactionLogics() => new IFactionLogic[]
    {
        new MarquiseCatLogic(),
        new EyrieDynastyLogic(),
        new UndergroundDuchyLogic(),
        new LordOfTheHundredsLogic(),
        new CorvidConspiracyLogic(),
        new LizardCultLogic(),
        new WoodlandAllianceLogic(),
        new KeepersInIronLogic()
    };

    public GameEngine(
        IEnumerable<Clearing> clearings,
        FactionId firstPlayer = FactionId.MarquiseCat,
        IDiceRoller? dice = null,
        int? seed = null,
        IEnumerable<FactionId>? activeFactions = null)
        : this(new GameState(clearings), firstPlayer, dice, seed, activeFactions) { }

    public GameEngine(
        GameState state,
        FactionId firstPlayer = FactionId.MarquiseCat,
        IDiceRoller? dice = null,
        int? seed = null,
        IEnumerable<FactionId>? activeFactions = null)
    {
        State = state;
        Board = new BoardMap(state.Clearings, state.Burrow);
        int effectiveSeed = seed ?? (state.DeckSeed != 0 ? state.DeckSeed : Random.Shared.Next(1, int.MaxValue));
        state.DeckSeed = effectiveSeed;
        _rng = new Random(effectiveSeed);
        Dice = dice ?? new RandomDiceRoller(effectiveSeed);
        _factions = AllFactionLogics().ToDictionary(f => f.Id);

        // Khởi tạo sẵn FactionState cho mọi phe đã cài đặt để tránh thiếu key khi tương tác chéo.
        foreach (var f in _factions.Values)
            if (!state.Factions.ContainsKey(f.Id)) state.Factions[f.Id] = f.CreateState();

        if (state.Deck.Count == 0 && state.DiscardPile.Count == 0)
        {
            state.Deck.AddRange(DeckFactory.CreateStandardDeck());
            DeckFactory.Shuffle(state.Deck, _rng);
        }

        // Nếu đang ở trạng thái Setup trước trận (Lobby / BoardSetup) thì CHƯA vào lượt Birdsong!
        if (state.MatchPhase is MatchPhase.Lobby or MatchPhase.BoardSetup)
        {
            if (state.MatchPhase == MatchPhase.Lobby && state.Setup.Slots.Count == 0)
                FactionSetupRules.ConfigureSlots(state.Setup, state.Setup.PlayerCount, state.Setup.FactionsPerPlayer);
            return;
        }

        if (activeFactions is not null)
        {
            state.TurnOrder.Clear();
            state.TurnOrder.AddRange(activeFactions.Where(_factions.ContainsKey));
        }
        else if (state.TurnOrder.Count == 0)
        {
            var defaultOrder = new List<FactionId> { FactionId.MarquiseCat, FactionId.EyrieDynasty };
            if (!defaultOrder.Contains(firstPlayer) && _factions.ContainsKey(firstPlayer))
                defaultOrder.Insert(0, firstPlayer);
            state.TurnOrder.AddRange(defaultOrder);
        }

        state.CurrentTurn = firstPlayer;
        BeginTurn();
    }

    // ------------------------------------------------------------------ Public API

    /// <summary>
    /// Thực thi hành động có kiểm tra định danh <paramref name="playerId"/>, quyền sở hữu ghế/phe và lượt đi hiện tại.
    /// </summary>
    public ActionResult TryApplyForPlayer(string playerId, GameAction action)
    {
        if (string.IsNullOrWhiteSpace(playerId))
            return ActionResult.Fail("Thiếu định danh PlayerId của người chơi.");
        if (State.IsGameOver)
            return ActionResult.Fail("Ván đấu đã kết thúc.");

        var auth = AuthorizePlayerAction(playerId, action);
        if (!auth.Success) return auth;

        return TryApply(action);
    }

    public ActionResult AuthorizePlayerAction(string playerId, GameAction action)
    {
        if (string.IsNullOrWhiteSpace(playerId))
            return ActionResult.Fail("Thiếu định danh PlayerId của người chơi.");

        // 1. Giai đoạn Lobby trước trận
        if (State.MatchPhase == MatchPhase.Lobby)
        {
            switch (action)
            {
                case ClaimSeatAction claim:
                    if (claim.PlayerId != playerId)
                        return ActionResult.Fail("Không thể mạo danh PlayerId của người chơi khác để nhận ghế.");
                    if (claim.PlayerNumber < 1 || claim.PlayerNumber > State.Setup.PlayerCount)
                        return ActionResult.Fail($"Ghế Người chơi {claim.PlayerNumber} nằm ngoài cấu hình hiện tại.");
                    if (State.SeatOwners.TryGetValue(claim.PlayerNumber, out var curOwner) && curOwner != playerId)
                        return ActionResult.Fail($"Ghế Người chơi {claim.PlayerNumber} đã có người nhận.");
                    return ActionResult.Ok();

                case ReleaseSeatAction rel:
                    if (State.SeatOwners.TryGetValue(rel.PlayerNumber, out var holder) &&
                        holder != playerId &&
                        State.HostPlayerId != playerId)
                    {
                        return ActionResult.Fail("Chỉ chủ ghế hoặc chủ phòng mới được nhường/giải phóng ghế này.");
                    }
                    return ActionResult.Ok();

                case ConfigureLobbyAction:
                    if (State.HostPlayerId is not null && State.HostPlayerId != playerId)
                        return ActionResult.Fail("Chỉ chủ phòng mới được thay đổi cấu hình số người chơi.");
                    return ActionResult.Ok();

                case AssignSlotFactionAction assign:
                    if (assign.SlotIndex < 0 || assign.SlotIndex >= State.Setup.Slots.Count)
                        return ActionResult.Fail("Vị trí slot không tồn tại.");
                    var targetSlot = State.Setup.Slots[assign.SlotIndex];
                    if (State.HostPlayerId is not null || State.SeatOwners.Count > 0)
                    {
                        bool canEditSlot =
                            (State.SeatOwners.TryGetValue(targetSlot.PlayerNumber, out var slotOwner) && slotOwner == playerId) ||
                            (!State.SeatOwners.ContainsKey(targetSlot.PlayerNumber) && State.HostPlayerId == playerId);

                        if (!canEditSlot)
                            return ActionResult.Fail($"Bạn không sở hữu ghế Người chơi {targetSlot.PlayerNumber} nên không thể đổi phe của họ.");

                        if (assign.ChosenFaction.HasValue)
                        {
                            var conflict = State.Setup.Slots.FirstOrDefault(s =>
                                s.SlotIndex != assign.SlotIndex && s.Faction == assign.ChosenFaction.Value);
                            if (conflict is not null &&
                                State.SeatOwners.TryGetValue(conflict.PlayerNumber, out var conflictOwner) &&
                                conflictOwner != playerId)
                            {
                                return ActionResult.Fail($"Phe {assign.ChosenFaction.Value} đã được Người chơi {conflict.PlayerNumber} chọn.");
                            }
                        }
                    }
                    return ActionResult.Ok();

                case StartMatchSetupAction:
                    if (State.HostPlayerId is not null && State.HostPlayerId != playerId)
                        return ActionResult.Fail("Chỉ chủ phòng mới được bấm bắt đầu trận đấu.");
                    if (State.HostPlayerId is not null)
                    {
                        for (int seat = 1; seat <= State.Setup.PlayerCount; seat++)
                        {
                            if (!State.SeatOwners.ContainsKey(seat))
                                return ActionResult.Fail($"Ghế Người chơi {seat} vẫn đang trống — cần đủ người nhận ghế trước khi bắt đầu.");
                        }
                    }
                    return ActionResult.Ok();

                default:
                    return ActionResult.Fail("Trận đấu đang ở màn hình chọn phe (Lobby) — chưa thể thực hiện hành động trong lượt chơi.");
            }
        }

        // 2. Giai đoạn đặt quân khởi đầu theo thứ tự luật (BoardSetup)
        if (State.MatchPhase == MatchPhase.BoardSetup)
        {
            switch (action)
            {
                case PlaceStartingPiecesAction place:
                    if (State.Setup.CurrentSetupFaction is not FactionId expected)
                        return ActionResult.Fail("Không còn phe nào cần đặt quân khởi đầu.");
                    if (place.Faction != expected)
                        return ActionResult.Fail($"Theo thứ tự luật Root, hiện đang tới bước đặt quân của {expected}.");
                    if (!State.CanPlayerControlFaction(playerId, place.Faction))
                        return ActionResult.Fail($"Bạn không sở hữu phe {place.Faction} (thuộc {State.GetSeatDisplayLabel(State.GetControllingPlayer(place.Faction))}).");
                    return ActionResult.Ok();

                case AutoCompleteRemainingSetupAction:
                    bool ownsAllRemaining = State.Setup.SetupQueue
                        .Skip(State.Setup.CurrentSetupIndex)
                        .All(f => State.CanPlayerControlFaction(playerId, f));
                    if (State.HostPlayerId is not null && State.HostPlayerId != playerId && !ownsAllRemaining)
                        return ActionResult.Fail("Chỉ chủ phòng mới được tự động đặt quân cho các phe còn lại.");
                    return ActionResult.Ok();

                default:
                    return ActionResult.Fail("Chưa hoàn tất bước đặt quân khởi đầu (BoardSetup) — chưa thể vào lượt Birdsong.");
            }
        }

        // 3. Giai đoạn đang trong trận (InProgress)
        if (action is ConfigureLobbyAction or AssignSlotFactionAction or StartMatchSetupAction
            or PlaceStartingPiecesAction or AutoCompleteRemainingSetupAction
            or ClaimSeatAction or ReleaseSeatAction)
        {
            return ActionResult.Fail("Trận đấu đã bắt đầu — không thể thực hiện lệnh nhận ghế hoặc Setup trước trận.");
        }
        if (!State.TurnOrder.Contains(action.Faction))
            return ActionResult.Fail($"Phe {action.Faction} không tham gia trận đấu này.");

        // Khi đang có trận giao tranh chờ phản ứng (Ambush / Counter-Ambush / thẻ Craft chiến đấu),
        // cho phép đúng chủ sở hữu của phe đang được hỏi (kể cả phe Thủ ngoài lượt) gửi RespondCombatAction.
        if (State.PendingCombat is { } pendingCombat)
        {
            if (action is not RespondCombatAction)
                return ActionResult.Fail("Đang có trận giao tranh chờ quyết định thẻ bài — hãy hoàn tất giao tranh trước.");
            if (pendingCombat.AwaitingFaction is not FactionId awaiting || action.Faction != awaiting)
                return ActionResult.Fail($"Hiện đang chờ quyết định chiến đấu từ phe {pendingCombat.AwaitingFaction}.");
            if (!State.CanPlayerControlFaction(playerId, awaiting))
                return ActionResult.Fail($"Bạn không có quyền điều khiển phe {awaiting}.");
            return ActionResult.Ok();
        }
        if (action is RespondCombatAction)
            return ActionResult.Fail("Hiện không có trận giao tranh nào đang chờ phản ứng.");

        if (State.PendingFieldHospital is not null)
        {
            if (action is not FieldHospitalAction)
                return ActionResult.Fail("Đang chờ Tộc Mèo quyết định dùng Bệnh viện dã chiến (Field Hospitals) để cứu quân!");
            if (action.Faction != FactionId.MarquiseCat)
                return ActionResult.Fail("Chỉ Tộc Mèo mới có thể dùng Bệnh viện dã chiến.");
            if (!State.CanPlayerControlFaction(playerId, FactionId.MarquiseCat))
                return ActionResult.Fail("Bạn không có quyền điều khiển Tộc Mèo.");
            return ActionResult.Ok();
        }
        if (action is FieldHospitalAction)
            return ActionResult.Fail("Hiện không có quân Mèo nào vừa mất cần cứu.");

        if (action is SelectEyrieLeaderAction selectLeader)
        {
            if (selectLeader.Faction != FactionId.EyrieDynasty)
                return ActionResult.Fail("Chỉ Tộc Chim mới có thể chọn Vua cầm quyền.");
            if (!State.CanPlayerControlFaction(playerId, FactionId.EyrieDynasty))
                return ActionResult.Fail($"Bạn không có quyền điều khiển phe {FactionId.EyrieDynasty} (thuộc {State.GetSeatDisplayLabel(State.GetControllingPlayer(FactionId.EyrieDynasty))}).");
            if (!State.Eyrie.NeedsLeaderSelection)
                return ActionResult.Fail("Tộc Chim hiện không cần chọn Vua mới.");
            return ActionResult.Ok();
        }

        if (!State.CanPlayerControlFaction(playerId, action.Faction))
            return ActionResult.Fail($"Bạn không có quyền điều khiển phe {action.Faction} (thuộc {State.GetSeatDisplayLabel(State.GetControllingPlayer(action.Faction))}).");
        if (action.Faction != State.CurrentTurn)
            return ActionResult.Fail($"Chưa tới lượt của phe {action.Faction} (đang là lượt của {State.CurrentTurn}).");

        return ActionResult.Ok();
    }

    public ActionResult TryApply(GameAction action)
    {
        if (State.IsGameOver) return ActionResult.Fail("Ván đấu đã kết thúc.");

        _lastEvents.Clear();

        if (State.MatchPhase == MatchPhase.Lobby)
        {
            var lobbyResult = HandleLobbyAction(action);
            if (lobbyResult.Success)
            {
                PublishEvent(new ActionAppliedEvent(action.Faction, action));
                StateChanged?.Invoke();
            }
            return lobbyResult;
        }

        if (State.MatchPhase == MatchPhase.BoardSetup)
        {
            var setupResult = HandleBoardSetupAction(action);
            if (setupResult.Success)
            {
                PublishEvent(new ActionAppliedEvent(action.Faction, action));
                StateChanged?.Invoke();
            }
            return setupResult;
        }

        // MatchPhase == InProgress
        if (action is ConfigureLobbyAction or AssignSlotFactionAction or StartMatchSetupAction
            or PlaceStartingPiecesAction or AutoCompleteRemainingSetupAction
            or ClaimSeatAction or ReleaseSeatAction)
        {
            return ActionResult.Fail("Trận đấu đã bắt đầu — không thể thực hiện lệnh Setup trước trận.");
        }

        if (State.PendingCombat is not null)
        {
            if (action is not RespondCombatAction combatReply)
                return ActionResult.Fail("Đang có trận giao tranh chờ quyết định thẻ bài — hãy hoàn tất giao tranh trước.");

            var combatRes = BattleResolver.RespondInteractive(State, Dice, combatReply, _factions, PublishEvent);
            if (combatRes.Success)
            {
                PublishEvent(new ActionAppliedEvent(action.Faction, action));
                CheckVictory();
                StateChanged?.Invoke();
            }
            return combatRes;
        }
        if (action is RespondCombatAction)
            return ActionResult.Fail("Hiện không có trận giao tranh nào đang chờ phản ứng.");

        if (State.PendingFieldHospital is { } fh)
        {
            if (action is not FieldHospitalAction fhAction)
                return ActionResult.Fail("Đang chờ Tộc Mèo quyết định dùng Bệnh viện dã chiến (Field Hospitals)!");

            var fhRes = ResolveFieldHospital(fh, fhAction);
            if (fhRes.Success)
            {
                PublishEvent(new ActionAppliedEvent(action.Faction, action));
                StateChanged?.Invoke();
            }
            return fhRes;
        }
        if (action is FieldHospitalAction)
            return ActionResult.Fail("Hiện không có quân Mèo nào vừa mất cần cứu.");

        if (action is SelectEyrieLeaderAction selLeader)
        {
            var leaderRes = EyrieDynastyLogic.TrySelectLeader(this, selLeader);
            if (leaderRes.Success)
            {
                PublishEvent(new ActionAppliedEvent(action.Faction, action));
                StateChanged?.Invoke();
            }
            return leaderRes;
        }

        if (action.Faction != State.CurrentTurn) return ActionResult.Fail("Chưa tới lượt của phe này.");
        if (!_factions.TryGetValue(action.Faction, out var logic))
            return ActionResult.Fail($"Phe {action.Faction} chưa được kích hoạt.");

        ActionResult result;
        if (action is EndPhaseAction)
        {
            if (State.CurrentPhase == TurnPhase.Evening &&
                State.Factions[State.CurrentTurn].Hand.Count > GameState.HandLimit)
            {
                int count = State.Factions[State.CurrentTurn].Hand.Count;
                return ActionResult.Fail($"Trên tay đang có {count}/{GameState.HandLimit} lá bài — hãy chọn lá bài muốn bỏ xuống còn {GameState.HandLimit} lá trước khi kết thúc lượt.");
            }

            if (State.ManualPhaseFlow && State.CurrentTurn == FactionId.CorvidConspiracy && State.CurrentPhase == TurnPhase.Birdsong)
            {
                if (State.CurrentSubStep == TurnSubStep.CraftWindow)
                {
                    State.CurrentSubStep = TurnSubStep.CorvidFlip;
                    AddLog("💥 Tộc Quạ: chuyển sang bước Lật Plot (Flip) trong Bình minh.");
                    PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Birdsong, State.RoundNumber));
                    result = ActionResult.Ok();
                }
                else if (State.CurrentSubStep == TurnSubStep.CorvidFlip)
                {
                    State.CurrentSubStep = TurnSubStep.CorvidRecruit;
                    AddLog("🐦‍⬛ Tộc Quạ: chuyển sang bước Tuyển quân (Recruit) trong Bình minh.");
                    PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Birdsong, State.RoundNumber));
                    result = ActionResult.Ok();
                }
                else
                {
                    result = logic.TryEndPhase(this);
                    if (result.Success) AdvancePhase();
                }
            }
            else if (State.ManualPhaseFlow && State.CurrentTurn == FactionId.UndergroundDuchy && State.CurrentPhase == TurnPhase.Daylight)
            {
                if (State.CurrentSubStep == TurnSubStep.Main)
                {
                    if (UndergroundDuchyLogic.HasAnyReadyMinisterNow(this))
                    {
                        State.CurrentSubStep = TurnSubStep.DuchyMinisters;
                        AddLog("🐾 Chuột Chũi: chuyển sang bước sử dụng Kỹ năng Bộ trưởng.");
                    }
                    else if (UndergroundDuchyLogic.CanSwayAnyMinisterNow(this))
                    {
                        State.CurrentSubStep = TurnSubStep.DuchySway;
                        AddLog("👑 Chuột Chũi: chuyển sang bước Thuyết phục Bộ trưởng (Sway Ministers).");
                    }
                    else
                    {
                        State.CurrentSubStep = TurnSubStep.CraftWindow;
                        AddLog($"🛠 Chuột Chũi: không đủ bài để Sway — chuyển sang giai đoạn Chế tạo (Craft) bằng {CraftResolver.GetCraftPiecesLabel(State.CurrentTurn)}.");
                    }
                    PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Daylight, State.RoundNumber));
                    result = ActionResult.Ok();
                }
                else if (State.CurrentSubStep == TurnSubStep.DuchyMinisters)
                {
                    if (UndergroundDuchyLogic.CanSwayAnyMinisterNow(this))
                    {
                        State.CurrentSubStep = TurnSubStep.DuchySway;
                        AddLog("👑 Chuột Chũi: chuyển sang bước Thuyết phục Bộ trưởng (Sway Ministers).");
                    }
                    else
                    {
                        State.CurrentSubStep = TurnSubStep.CraftWindow;
                        AddLog("🛠 Chuột Chũi: không đủ bài để Sway — bỏ qua bước Sway, chuyển sang Chế tạo (Craft).");
                    }
                    PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Daylight, State.RoundNumber));
                    result = ActionResult.Ok();
                }
                else if (State.CurrentSubStep == TurnSubStep.DuchySway)
                {
                    State.CurrentSubStep = TurnSubStep.CraftWindow;
                    AddLog($"🛠 Chuột Chũi: chuyển sang giai đoạn Chế tạo (Craft) bằng {CraftResolver.GetCraftPiecesLabel(State.CurrentTurn)}.");
                    PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Daylight, State.RoundNumber));
                    result = ActionResult.Ok();
                }
                else
                {
                    result = logic.TryEndPhase(this);
                    if (result.Success) AdvancePhase();
                }
            }
            else if (State.ManualPhaseFlow && State.CurrentPhase == TurnPhase.Daylight)
            {
                var sched = CraftResolver.GetFactionCraftSchedule(State.CurrentTurn);
                if (State.CurrentSubStep == TurnSubStep.CraftWindow && sched == (TurnPhase.Daylight, true))
                {
                    State.CurrentSubStep = TurnSubStep.Main;
                    AddLog($"✓ {State.CurrentTurn}: kết thúc giai đoạn Craft — chuyển sang hành động trong ngày.");
                    PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Daylight, State.RoundNumber));
                    result = ActionResult.Ok();
                }
                else if (State.CurrentSubStep == TurnSubStep.Main && sched == (TurnPhase.Daylight, false))
                {
                    State.CurrentSubStep = TurnSubStep.CraftWindow;
                    AddLog($"🛠 {State.CurrentTurn}: bước vào giai đoạn Chế tạo (Craft) bằng {CraftResolver.GetCraftPiecesLabel(State.CurrentTurn)}.");
                    PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Daylight, State.RoundNumber));
                    result = ActionResult.Ok();
                }
                else
                {
                    result = logic.TryEndPhase(this);
                    if (result.Success) AdvancePhase();
                }
            }
            else if (State.ManualPhaseFlow &&
                     State.CurrentPhase == TurnPhase.Evening &&
                     State.CurrentSubStep == TurnSubStep.CraftWindow &&
                     CraftResolver.GetFactionCraftSchedule(State.CurrentTurn) == (TurnPhase.Evening, true))
            {
                State.CurrentSubStep = TurnSubStep.Main;
                _factions[State.CurrentTurn].OnEvening(this);
                CheckVictory();
                PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Evening, State.RoundNumber));
                result = ActionResult.Ok();
            }
            else
            {
                result = logic.TryEndPhase(this);
                if (result.Success) AdvancePhase();
            }
        }
        else if (action is DiscardExcessCardAction discardExcess)
        {
            result = TryDiscardExcessCard(discardExcess);
        }
        else if (action is ExposePlotAction expose)
        {
            if (State.ManualPhaseFlow && State.CurrentSubStep == TurnSubStep.CraftWindow)
                return ActionResult.Fail("Đang ở giai đoạn Chế tạo (Craft) — hãy rèn bài hoặc bấm nút tiếp tục ở góc phải dưới để sang bước hành động.");
            result = CorvidConspiracyLogic.TryHandleExpose(this, expose);
        }
        else if (action is UseCraftedCardAction useCrafted)
        {
            result = CraftResolver.TryUseCraftedCard(this, useCrafted);
        }
        else
        {
            if (State.ManualPhaseFlow)
            {
                if (action is CraftAction && State.CurrentSubStep != TurnSubStep.CraftWindow)
                    return ActionResult.Fail("Hiện không phải giai đoạn Chế tạo (Craft) của phe bạn.");
                if (action is not CraftAction && State.CurrentSubStep == TurnSubStep.CraftWindow)
                    return ActionResult.Fail("Đang ở giai đoạn Chế tạo (Craft) — hãy rèn các lá bài có viền trắng trên tay hoặc bấm nút tiếp tục ở góc phải dưới để sang bước tiếp theo.");
                if (State.CurrentTurn == FactionId.CorvidConspiracy && State.CurrentPhase == TurnPhase.Birdsong)
                {
                    if (State.CurrentSubStep == TurnSubStep.CorvidFlip && action is not FlipPlotAction)
                        return ActionResult.Fail("Đang ở bước Lật Plot (Bình minh) — hãy bấm vào bãi có Plot úp để lật hoặc bấm tiếp tục sang bước Tuyển quân.");
                    if (State.CurrentSubStep == TurnSubStep.CorvidRecruit && action is not RecruitAction)
                        return ActionResult.Fail("Đang ở bước Tuyển quân (Bình minh) — hãy bấm nút Tuyển quân hoặc bấm tiếp tục để sang Ban ngày.");
                }
                if (State.CurrentTurn == FactionId.UndergroundDuchy && State.CurrentPhase == TurnPhase.Daylight)
                {
                    if (State.CurrentSubStep == TurnSubStep.Main)
                    {
                        if (action is UseMinisterAction)
                            return ActionResult.Fail("Hãy hoàn tất 2 hành động Quốc hội rồi bấm tiếp tục để sang bước Kỹ năng Bộ trưởng.");
                        if (action is SwayMinisterAction)
                            return ActionResult.Fail("Bước Thuyết phục Bộ trưởng (Sway) diễn ra sau bước Hành động & Kỹ năng Bộ trưởng.");
                    }
                    else if (State.CurrentSubStep == TurnSubStep.DuchyMinisters && action is SwayMinisterAction)
                    {
                        return ActionResult.Fail("Hãy hoàn tất bước Kỹ năng Bộ trưởng rồi bấm tiếp tục để sang bước Thuyết phục Bộ trưởng (Sway).");
                    }
                    else if (State.CurrentSubStep == TurnSubStep.DuchySway && action is not SwayMinisterAction)
                    {
                        return ActionResult.Fail("Đang ở bước Thuyết phục Bộ trưởng (Sway) — hãy chọn Bộ trưởng để bổ nhiệm hoặc bấm tiếp tục để sang Craft.");
                    }
                }
            }
            result = logic.TryExecute(this, action);
            if (result.Success &&
                State.ManualPhaseFlow &&
                State.CurrentTurn == FactionId.UndergroundDuchy &&
                State.CurrentPhase == TurnPhase.Daylight &&
                State.CurrentSubStep == TurnSubStep.DuchySway &&
                action is SwayMinisterAction)
            {
                State.CurrentSubStep = TurnSubStep.CraftWindow;
                AddLog($"🛠 Chuột Chũi: hoàn tất Sway — chuyển sang giai đoạn Chế tạo (Craft) bằng {CraftResolver.GetCraftPiecesLabel(State.CurrentTurn)}.");
                PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Daylight, State.RoundNumber));
            }
        }

        if (result.Success)
        {
            PublishEvent(new ActionAppliedEvent(action.Faction, action));
            CheckVictory();
            StateChanged?.Invoke();
        }
        return result;
    }

    /// <summary>Lối tắt cho hành động di chuyển.</summary>
    public bool TryMove(FactionId faction, int fromId, int toId, int warriorCount) =>
        TryApply(new MoveAction(faction, fromId, toId, warriorCount)).Success;

    public IReadOnlyList<int> GetValidSetupClearings() =>
        State.MatchPhase == MatchPhase.BoardSetup && State.Setup.CurrentSetupFaction is FactionId current
            ? FactionSetupRules.GetValidSetupClearings(State, Board, current)
            : Array.Empty<int>();

    public string GetSetupInstruction() =>
        State.MatchPhase == MatchPhase.BoardSetup && State.Setup.CurrentSetupFaction is FactionId current
            ? FactionSetupRules.DescribeSetupPrompt(State, Board, current)
            : "";

    /// <summary>
    /// Quyết định hình ảnh của nút vuông lớn góc phải dưới:
    /// - Nếu phía sau còn hoạt động khác trong cùng buổi (vd: xong Craft đầu ngày chuyển sang hành động ngày, hoặc xong hành động ngày chuyển sang Craft cuối ngày) hoặc hết buổi tối qua lượt kế → act_end_turn
    /// - Nếu đang ở hoạt động cuối cùng trước khi chuyển từ Birdsong sang Daylight → act_to_daylight
    /// - Nếu đang ở hoạt động cuối cùng trước khi chuyển từ Daylight sang Evening → act_to_evening
    /// </summary>
    public PhaseAdvanceVisual GetAdvanceButtonVisual()
    {
        if (State.CurrentPhase == TurnPhase.Birdsong)
        {
            if (State.ManualPhaseFlow &&
                State.CurrentTurn == FactionId.CorvidConspiracy &&
                State.CurrentSubStep is TurnSubStep.CraftWindow or TurnSubStep.CorvidFlip)
            {
                return PhaseAdvanceVisual.ContinueOrEndTurn;
            }
            return PhaseAdvanceVisual.ToDaylight;
        }

        if (State.CurrentPhase == TurnPhase.Daylight)
        {
            if (State.ManualPhaseFlow)
            {
                if (State.CurrentTurn == FactionId.UndergroundDuchy &&
                    State.CurrentSubStep is TurnSubStep.Main or TurnSubStep.DuchyMinisters or TurnSubStep.DuchySway)
                {
                    return PhaseAdvanceVisual.ContinueOrEndTurn;
                }
                var sched = CraftResolver.GetFactionCraftSchedule(State.CurrentTurn);
                if (State.CurrentSubStep == TurnSubStep.CraftWindow && sched == (TurnPhase.Daylight, true))
                    return PhaseAdvanceVisual.ContinueOrEndTurn;
                if (State.CurrentSubStep == TurnSubStep.Main && sched == (TurnPhase.Daylight, false))
                    return PhaseAdvanceVisual.ContinueOrEndTurn;
            }
            return PhaseAdvanceVisual.ToEvening;
        }

        return PhaseAdvanceVisual.ContinueOrEndTurn;
    }

    public string GetAdvanceButtonTooltip()
    {
        if (State.CurrentPhase == TurnPhase.Birdsong)
        {
            if (State.ManualPhaseFlow && State.CurrentTurn == FactionId.CorvidConspiracy)
            {
                return State.CurrentSubStep switch
                {
                    TurnSubStep.CraftWindow => "Xong giai đoạn Craft — Tiếp tục sang bước Lật Plot (Flip)",
                    TurnSubStep.CorvidFlip => "Xong bước Lật Plot — Tiếp tục sang bước Tuyển quân (Recruit)",
                    TurnSubStep.CorvidRecruit => "Xong bước Tuyển quân — Chuyển sang Ban ngày (Daylight)",
                    _ => "Sang Daylight: Kết thúc Birdsong và bắt đầu ban ngày"
                };
            }
            return "Sang Daylight: Kết thúc Birdsong và bắt đầu ban ngày";
        }

        if (State.CurrentPhase == TurnPhase.Daylight)
        {
            if (State.ManualPhaseFlow)
            {
                if (State.CurrentTurn == FactionId.UndergroundDuchy)
                {
                    return State.CurrentSubStep switch
                    {
                        TurnSubStep.Main => "Xong 2 hành động Quốc hội — Tiếp tục sang Kỹ năng Bộ trưởng / Sway",
                        TurnSubStep.DuchyMinisters => "Xong bước Kỹ năng Bộ trưởng — Tiếp tục sang Thuyết phục Bộ trưởng (Sway)",
                        TurnSubStep.DuchySway => "Bỏ qua / Xong bước Sway — Tiếp tục sang giai đoạn Chế tạo (Craft)",
                        TurnSubStep.CraftWindow => "Xong giai đoạn Craft — Chuyển sang buổi tối (Evening)",
                        _ => "Sang Evening: Kết thúc Daylight"
                    };
                }
                var sched = CraftResolver.GetFactionCraftSchedule(State.CurrentTurn);
                if (State.CurrentSubStep == TurnSubStep.CraftWindow && sched == (TurnPhase.Daylight, true))
                    return "Xong giai đoạn Craft — Tiếp tục sang các hành động trong ngày";
                if (State.CurrentSubStep == TurnSubStep.Main && sched == (TurnPhase.Daylight, false))
                    return "Tiếp tục sang giai đoạn Chế tạo (Craft) cuối ngày";
                if (State.CurrentSubStep == TurnSubStep.CraftWindow && sched == (TurnPhase.Daylight, false))
                    return "Xong giai đoạn Craft — Chuyển sang buổi tối (Evening)";
            }
            return "Sang Evening: Kết thúc Daylight, rút bài & tính điểm buổi tối";
        }

        return "Kết thúc lượt: Chuyển lượt sang phe kế tiếp";
    }

    // ------------------------------------------------------------------ Pre-Match Lobby & BoardSetup State Machine

    private ActionResult HandleLobbyAction(GameAction action)
    {
        switch (action)
        {
            case ConfigureLobbyAction cfg:
                var cfgRes = FactionSetupRules.ConfigureSlots(State.Setup, cfg.PlayerCount, cfg.FactionsPerPlayer);
                if (cfgRes.Success)
                {
                    foreach (var orphanSeat in State.SeatOwners.Keys.Where(k => k > cfg.PlayerCount).ToList())
                        State.SeatOwners.Remove(orphanSeat);
                    PublishEvent(new LobbyConfiguredEvent(cfg.PlayerCount, cfg.FactionsPerPlayer));
                }
                return cfgRes;

            case ClaimSeatAction claim:
                if (claim.PlayerNumber < 1 || claim.PlayerNumber > State.Setup.PlayerCount)
                    return ActionResult.Fail("Số ghế không hợp lệ.");
                if (State.SeatOwners.TryGetValue(claim.PlayerNumber, out var existingOwner) && existingOwner != claim.PlayerId)
                    return ActionResult.Fail($"Ghế Người chơi {claim.PlayerNumber} đã có người nhận.");
                State.SeatOwners[claim.PlayerNumber] = claim.PlayerId;
                State.PlayerNames[claim.PlayerId] = string.IsNullOrWhiteSpace(claim.DisplayName)
                    ? claim.PlayerId
                    : claim.DisplayName.Trim();
                AddLog($"👤 {State.PlayerNames[claim.PlayerId]} đã nhận ghế Người chơi {claim.PlayerNumber}.");
                return ActionResult.Ok();

            case ReleaseSeatAction rel:
                State.SeatOwners.Remove(rel.PlayerNumber);
                return ActionResult.Ok();

            case AssignSlotFactionAction assign:
                return FactionSetupRules.AssignSlotFaction(State.Setup, assign.SlotIndex, assign.ChosenFaction);

            case StartMatchSetupAction start:
                var ready = FactionSetupRules.ValidateLobbyReady(State.Setup);
                if (!ready) return ready;

                if (start.DeckSeed is int explicitDeckSeed && explicitDeckSeed != 0)
                    State.DeckSeed = explicitDeckSeed;
                ResetAndShuffleStandardDeck(State.DeckSeed);

                State.TurnOrder.Clear();
                State.FactionControllers.Clear();
                foreach (var slot in State.Setup.Slots)
                {
                    if (!slot.Faction.HasValue) continue;
                    var f = slot.Faction.Value;
                    State.TurnOrder.Add(f);
                    State.FactionControllers[f] = slot.PlayerNumber;
                }

                // Sắp xếp thứ tự đặt quân khởi đầu theo đúng thứ tự chuẩn của luật Root (A → B → F → H → I → J)
                State.Setup.SetupQueue.Clear();
                State.Setup.SetupQueue.AddRange(FactionSetupRules.OrderBySetupRules(State.TurnOrder));
                State.Setup.CurrentSetupIndex = 0;
                State.Setup.ClaimedCorners.Clear();
                State.Setup.CatKeepClearingId = null;

                State.MatchPhase = MatchPhase.BoardSetup;
                State.RoundNumber = 0;
                State.CurrentTurn = State.Setup.CurrentSetupFaction!.Value;
                AddLog($"=== Bắt đầu bày bàn theo thứ tự luật: {string.Join(" → ", State.Setup.SetupQueue)} ===");
                PublishEvent(new BoardSetupStartedEvent(State.Setup.SetupQueue.ToList(), State.TurnOrder.ToList()));

                if (start.AutoPlaceAll)
                    return AutoCompleteRemainingSetup();

                return ActionResult.Ok();

            default:
                return ActionResult.Fail("Trận đấu đang ở màn hình chọn phe (Lobby) — chưa thể thực hiện hành động trong lượt chơi.");
        }
    }

    private ActionResult HandleBoardSetupAction(GameAction action)
    {
        switch (action)
        {
            case PlaceStartingPiecesAction place:
                if (State.Setup.CurrentSetupFaction is not FactionId expected)
                    return ActionResult.Fail("Không còn phe nào cần đặt quân khởi đầu.");
                if (place.Faction != expected)
                    return ActionResult.Fail($"Theo thứ tự luật Root, hiện đang tới bước đặt quân của {expected}.");

                var res = FactionSetupRules.ApplyFactionSetup(State, Board, expected, place.ClearingId, PublishEvent);
                if (!res) return res;

                AdvanceBoardSetupQueue();
                return ActionResult.Ok();

            case AutoCompleteRemainingSetupAction:
                return AutoCompleteRemainingSetup();

            default:
                return ActionResult.Fail("Chưa hoàn tất bước đặt quân khởi đầu (BoardSetup) — chưa thể vào lượt Birdsong.");
        }
    }

    private ActionResult AutoCompleteRemainingSetup()
    {
        while (State.MatchPhase == MatchPhase.BoardSetup && State.Setup.CurrentSetupFaction is FactionId next)
        {
            var res = FactionSetupRules.ApplyFactionSetup(State, Board, next, chosenClearingId: null, PublishEvent);
            if (!res) return res;
            AdvanceBoardSetupQueue();
        }
        return ActionResult.Ok();
    }

    private void AdvanceBoardSetupQueue()
    {
        State.Setup.CurrentSetupIndex++;
        if (!State.Setup.IsSetupComplete)
        {
            State.CurrentTurn = State.Setup.CurrentSetupFaction!.Value;
            return;
        }

        // Toàn bộ phe đã đặt quân xong → phát trang bị phế tích, chia bài vòng tròn (Round-Robin) từ bộ 50 lá và vào lượt 1!
        if (State.TurnOrder.Contains(FactionId.LordOfTheHundreds) || State.TurnOrder.Count >= 4)
            SeedRuinItemsIfEmpty();

        var dealtMap = DeckFactory.DealRoundRobin(State.Deck, State.TurnOrder, State.Factions, StartingHandSize);
        AddLog($"🃏 Đã chia bài khởi đầu ({StartingHandSize} lá/phe) từ bộ bài 50 lá — chồng bài chung còn {State.Deck.Count} lá.");
        PublishEvent(new CardsDealtEvent(
            dealtMap.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<int>)kv.Value),
            State.Deck.Count,
            State.DeckSeed));

        State.MatchPhase = MatchPhase.InProgress;
        State.RoundNumber = 1;
        State.CurrentTurn = State.TurnOrder[0];
        AddLog("=== Hoàn tất Setup! Trận đấu chính thức bắt đầu ===");
        PublishEvent(new MatchStartedEvent(State.TurnOrder.ToList(), State.CurrentTurn));
        BeginTurn();
    }

    private void SeedRuinItemsIfEmpty()
    {
        if (State.Clearings.Values.Any(c => c.Items.Count > 0)) return;
        var ruinItems = new[] { ItemType.Bag, ItemType.Boot, ItemType.Hammer, ItemType.Sword };
        var ruinTargets = State.Clearings.Values
            .OrderByDescending(c => c.HasRuinSlot)
            .ThenByDescending(c => c.BuildingSlots)
            .ThenBy(c => c.Id)
            .Take(ruinItems.Length)
            .ToList();

        for (int i = 0; i < ruinTargets.Count; i++)
            ruinTargets[i].Items.Add(ruinItems[i]);
    }

    // ------------------------------------------------------------------ Helpers cho các phe

    public void PublishEvent(GameEvent gameEvent)
    {
        _lastEvents.Add(gameEvent);
        DomainEventPublished?.Invoke(gameEvent);
    }

    /// <summary>Thực thi di chuyển (đã kiểm tra hợp lệ trước), hỗ trợ cả Burrow và Warlord.</summary>
    public void ExecuteMove(FactionId faction, int fromId, int toId, int count, bool includeWarlord = false)
    {
        var from = Board[fromId];
        var to = Board[toId];

        bool moveWarlord = faction == FactionId.LordOfTheHundreds &&
                           from.HasWarlord &&
                           (includeWarlord || count > from.Warriors[faction]);

        int regularCount = moveWarlord ? count - 1 : count;
        if (regularCount > 0)
        {
            from.Warriors[faction] -= regularCount;
            to.Warriors[faction] += regularCount;
        }

        if (moveWarlord)
        {
            from.HasWarlord = false;
            to.HasWarlord = true;
            State.Hundreds.WarlordClearingId = toId;
        }

        string fromName = from.IsBurrow ? "Burrow" : fromId.ToString();
        string toName = to.IsBurrow ? "Burrow" : toId.ToString();
        string warlordNote = moveWarlord ? " (kèm Warlord)" : "";
        AddLog($"{faction}: di chuyển {count} quân{warlordNote} {fromName} → {toName}.");
        State.RecordMoveAnimation(faction, fromId, toId, count, moveWarlord);
        PublishEvent(new MovedEvent(faction, fromId, toId, count, moveWarlord));

        if (faction != FactionId.WoodlandAlliance && to.HasToken(FactionId.WoodlandAlliance, TokenType.Sympathy))
        {
            WoodlandAllianceLogic.TriggerOutrage(State, faction, to, PublishEvent);
        }
    }

    public BattleResult ResolveBattle(FactionId attacker, int clearingId, FactionId defender, BattleOptions? options = null)
    {
        return BattleResolver.BeginOrResolve(State, Dice, attacker, clearingId, defender, _factions, PublishEvent, options);
    }

    public int NextRandomIndex(int maxExclusive) => _rng.Next(maxExclusive);

    private void ResetAndShuffleStandardDeck(int deckSeed)
    {
        _rng = new Random(deckSeed);
        State.Deck.Clear();
        State.DiscardPile.Clear();
        State.ItemSupply.Clear();
        foreach (var kv in GameState.CreateDefaultItemSupply())
            State.ItemSupply[kv.Key] = kv.Value;

        foreach (var fs in State.Factions.Values)
        {
            fs.Hand.Clear();
            fs.Items.Clear();
            fs.CraftedCards.Clear();
            fs.UsedCraftedCardIdsThisTurn.Clear();
            fs.InspectedHandsThisTurn.Clear();
            if (fs is HundredsState hs)
            {
                hs.CommandHoard.Clear();
                hs.ProwessHoard.Clear();
                hs.ActiveMood = null;
                hs.PreviousMood = null;
                hs.MoodChosenThisTurn = false;
                hs.MobDieRollSequence = 0;
                hs.LastMobDieSuit = null;
                hs.LastMobDiePlacedClearingId = null;
            }
        }
        State.Deck.AddRange(DeckFactory.CreateStandardDeck());
        DeckFactory.Shuffle(State.Deck, _rng);
    }

    public void DrawCards(FactionId faction, int count)
    {
        if (count <= 0) return;
        var hand = State.Factions[faction].Hand;
        var drawnIds = new List<int>(count);
        bool reshuffled = false;

        for (int i = 0; i < count; i++)
        {
            if (State.Deck.Count == 0)
            {
                if (State.DiscardPile.Count == 0) break;
                State.Deck.AddRange(State.DiscardPile);
                State.DiscardPile.Clear();
                DeckFactory.Shuffle(State.Deck, _rng);
                reshuffled = true;
            }
            var card = State.Deck[^1];
            State.Deck.RemoveAt(State.Deck.Count - 1);
            hand.Add(card);
            drawnIds.Add(card.Id);
        }

        if (drawnIds.Count > 0)
        {
            AddLog($"🃏 {faction}: rút +{drawnIds.Count} lá bài{(reshuffled ? " (đã xáo lại chồng bài bỏ)" : "")}.");
            State.RecordFeedbackPopup(
                FeedbackPopupKind.CardsDrawn,
                faction,
                drawnIds.Count,
                $"+{drawnIds.Count} lá bài{(reshuffled ? " (xáo lại bộ bài)" : "")}");
            PublishEvent(new CardsDrawnEvent(faction, drawnIds, State.Deck.Count, reshuffled));
        }
    }

    public void AwardVictoryPoints(FactionId faction, int points, string reason, int? clearingId = null)
    {
        if (points <= 0) return;
        State.Factions[faction].VictoryPoints += points;
        State.RecordFeedbackPopup(
            FeedbackPopupKind.VictoryPoints,
            faction,
            points,
            $"+{points} VP · {reason}",
            clearingId);
        PublishEvent(new VictoryPointsScoredEvent(faction, points, reason, clearingId));
    }

    public void AddLog(string message)
    {
        State.Log.Add(message);
        if (State.Log.Count > 200) State.Log.RemoveAt(0);
    }

    // ------------------------------------------------------------------ State machine

    private void BeginTurn()
    {
        State.CurrentPhase = TurnPhase.Birdsong;
        State.CraftsPerformedThisTurn = 0;
        State.CurrentSubStep = State.ManualPhaseFlow &&
                               CraftResolver.GetFactionCraftSchedule(State.CurrentTurn) == (TurnPhase.Birdsong, true)
            ? TurnSubStep.CraftWindow
            : TurnSubStep.Main;
        State.CraftedClearingsThisTurn.Clear();
        State.CraftedPiecesUsedThisTurn.Clear();
        if (State.Factions.TryGetValue(State.CurrentTurn, out var curFs))
        {
            curFs.UsedCraftedCardIdsThisTurn.Clear();
            curFs.InspectedHandsThisTurn.Clear();
        }
        AddLog($"— Vòng {State.RoundNumber}: lượt của {State.CurrentTurn} —");
        PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Birdsong, State.RoundNumber));
        bool autoFinished = _factions[State.CurrentTurn].OnBirdsong(this);
        // Ở luồng thủ công, Birdsong luôn dừng lại để người chơi thấy pha Birdsong và tự bấm "Sang Daylight".
        if (autoFinished && !State.ManualPhaseFlow) EnterDaylight();
    }

    private void EnterDaylight()
    {
        State.CurrentPhase = TurnPhase.Daylight;
        State.CurrentSubStep = State.ManualPhaseFlow &&
                               CraftResolver.GetFactionCraftSchedule(State.CurrentTurn) == (TurnPhase.Daylight, true)
            ? TurnSubStep.CraftWindow
            : TurnSubStep.Main;
        PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Daylight, State.RoundNumber));
        _factions[State.CurrentTurn].OnDaylight(this);
    }

    private void AdvancePhase()
    {
        switch (State.CurrentPhase)
        {
            case TurnPhase.Birdsong:
                EnterDaylight();
                break;

            case TurnPhase.Daylight:
                State.CurrentPhase = TurnPhase.Evening;
                bool eveningCraftFirst = State.ManualPhaseFlow &&
                                         CraftResolver.GetFactionCraftSchedule(State.CurrentTurn) == (TurnPhase.Evening, true);
                State.CurrentSubStep = eveningCraftFirst ? TurnSubStep.CraftWindow : TurnSubStep.Main;
                PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Evening, State.RoundNumber));
                if (!eveningCraftFirst)
                {
                    _factions[State.CurrentTurn].OnEvening(this);
                }
                else
                {
                    // Thu hồi bài đã lộ về tay trước bước Craft ở Evening
                    if (State.CurrentTurn == FactionId.LizardCult)
                        State.Lizard.RevealedCardIds.Clear();
                    AddLog($"🛠 {State.CurrentTurn}: bước vào giai đoạn Chế tạo (Craft) bằng {CraftResolver.GetCraftPiecesLabel(State.CurrentTurn)}.");
                }
                // Khi chạy giao diện thật (ManualPhaseFlow = true), KHÔNG tự ý vứt bài cuối tay mà hỏi người chơi tự chọn lá muốn bỏ!
                if (!State.ManualPhaseFlow)
                    EnforceHandLimit(State.CurrentTurn);
                CheckVictory();
                if (State.IsGameOver) return;
                // Ở luồng thủ công, dừng lại ở Evening; bấm thêm 1 lần nữa mới kết thúc lượt.
                if (!State.ManualPhaseFlow) NextFaction();
                break;

            case TurnPhase.Evening:
                NextFaction();
                break;
        }
    }

    private void NextFaction()
    {
        int idx = State.TurnOrder.IndexOf(State.CurrentTurn);
        int next = (idx + 1) % State.TurnOrder.Count;
        if (next == 0) State.RoundNumber++;
        State.CurrentTurn = State.TurnOrder[next];
        BeginTurn();
    }

    private ActionResult ResolveFieldHospital(PendingFieldHospitalPrompt fh, FieldHospitalAction action)
    {
        if (action.Faction != FactionId.MarquiseCat)
            return ActionResult.Fail("Chỉ Tộc Mèo mới có thể dùng Bệnh viện dã chiến.");

        var cat = State.Marquise;
        if (action.CardId is int cid)
        {
            var card = cat.Hand.FirstOrDefault(c => c.Id == cid);
            if (card is null)
                return ActionResult.Fail("Lá bài không có trên tay Tộc Mèo.");
            if (!card.Matches(fh.ClearingSuit))
                return ActionResult.Fail($"Lá {card.Name} ({card.Suit}) không khớp chất {fh.ClearingSuit} của bãi #{fh.ClearingId}.");

            cat.Hand.Remove(card);
            State.DiscardCard(card);
            int rescued = Math.Min(fh.WarriorsRemoved, cat.WarriorSupply);
            if (rescued > 0 && State.Clearings.TryGetValue(fh.KeepClearingId, out var keepClearing))
            {
                cat.WarriorSupply -= rescued;
                keepClearing.Warriors[FactionId.MarquiseCat] += rescued;
            }
            State.PendingFieldHospital = null;
            AddLog($"🏥 Mèo (Field Hospitals): bỏ {card.Name} cứu {rescued} quân về Pháo đài Keep (Bãi #{fh.KeepClearingId})!");
            PublishEvent(new PublicRevealEvent(State.AnnouncePublicCard(FactionId.MarquiseCat, card, PublicRevealKind.CardPlayed, $"Field Hospitals · Cứu {rescued} quân về Keep")));
            return ActionResult.Ok();
        }

        State.PendingFieldHospital = null;
        AddLog("Mèo: bỏ qua Bệnh viện dã chiến (Field Hospitals).");
        return ActionResult.Ok();
    }

    private ActionResult TryDiscardExcessCard(DiscardExcessCardAction action)
    {
        if (State.CurrentPhase != TurnPhase.Evening)
            return ActionResult.Fail("Chỉ bỏ bài vượt giới hạn 5 lá ở pha Evening.");
        var hand = State.Factions[action.Faction].Hand;
        if (hand.Count <= GameState.HandLimit)
            return ActionResult.Fail("Số bài trên tay không vượt quá 5 lá.");
        var card = hand.FirstOrDefault(c => c.Id == action.CardId);
        if (card is null)
            return ActionResult.Fail("Lá bài không có trên tay.");

        hand.Remove(card);
        State.DiscardCard(card);
        AddLog($"{action.Faction}: bỏ lá {card.Name} (giới hạn 5 lá cuối lượt).");
        var rev = State.AnnouncePublicCard(action.Faction, card, PublicRevealKind.CardPlayed, $"Bỏ bài cuối lượt ({card.Name})");
        PublishEvent(new PublicRevealEvent(rev));
        return ActionResult.Ok();
    }

    private void EnforceHandLimit(FactionId faction)
    {
        var hand = State.Factions[faction].Hand;
        while (hand.Count > GameState.HandLimit)
        {
            State.DiscardCard(hand[^1]);
            hand.RemoveAt(hand.Count - 1);
        }
    }

    private void CheckVictory()
    {
        if (State.IsGameOver) return;
        var winner = State.Factions.Values
            .Where(f => State.TurnOrder.Contains(f.Id) && f.VictoryPoints >= GameState.VictoryPointsToWin)
            .OrderByDescending(f => f.Id == State.CurrentTurn)
            .FirstOrDefault();
        if (winner is null) return;
        State.Winner = winner.Id;
        State.MatchPhase = MatchPhase.GameOver;
        AddLog($"🏆 {winner.Id} chiến thắng với {winner.VictoryPoints} VP!");
    }
}
