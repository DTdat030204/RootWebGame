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
    private readonly Random _rng;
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
        new LizardCultLogic()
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
        _rng = seed.HasValue ? new Random(seed.Value) : new Random();
        Dice = dice ?? new RandomDiceRoller(seed);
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
            or PlaceStartingPiecesAction or AutoCompleteRemainingSetupAction)
        {
            return ActionResult.Fail("Trận đấu đã bắt đầu — không thể thực hiện lệnh Setup trước trận.");
        }

        if (action.Faction != State.CurrentTurn) return ActionResult.Fail("Chưa tới lượt của phe này.");
        if (!_factions.TryGetValue(action.Faction, out var logic))
            return ActionResult.Fail($"Phe {action.Faction} chưa được kích hoạt.");

        ActionResult result;
        if (action is EndPhaseAction)
        {
            result = logic.TryEndPhase(this);
            if (result.Success) AdvancePhase();
        }
        else if (action is ExposePlotAction expose)
        {
            result = CorvidConspiracyLogic.TryHandleExpose(this, expose);
        }
        else
        {
            result = logic.TryExecute(this, action);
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

    // ------------------------------------------------------------------ Pre-Match Lobby & BoardSetup State Machine

    private ActionResult HandleLobbyAction(GameAction action)
    {
        switch (action)
        {
            case ConfigureLobbyAction cfg:
                var cfgRes = FactionSetupRules.ConfigureSlots(State.Setup, cfg.PlayerCount, cfg.FactionsPerPlayer);
                if (cfgRes.Success)
                    PublishEvent(new LobbyConfiguredEvent(cfg.PlayerCount, cfg.FactionsPerPlayer));
                return cfgRes;

            case AssignSlotFactionAction assign:
                return FactionSetupRules.AssignSlotFaction(State.Setup, assign.SlotIndex, assign.ChosenFaction);

            case StartMatchSetupAction start:
                var ready = FactionSetupRules.ValidateLobbyReady(State.Setup);
                if (!ready) return ready;

                State.TurnOrder.Clear();
                State.FactionControllers.Clear();
                foreach (var slot in State.Setup.Slots)
                {
                    var f = slot.Faction!.Value;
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

        // Toàn bộ phe đã đặt quân xong → phát trang bị phế tích, chia bài khởi đầu và vào lượt 1 (Birdsong)!
        if (State.TurnOrder.Contains(FactionId.LordOfTheHundreds) || State.TurnOrder.Count >= 4)
            SeedRuinItemsIfEmpty();

        foreach (var factionId in State.TurnOrder)
        {
            int needed = Math.Max(0, StartingHandSize - State.Factions[factionId].Hand.Count);
            if (needed > 0) DrawCards(factionId, needed);
        }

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
        var centerClearings = State.Clearings.Values
            .Where(c => c.BuildingSlots >= 2)
            .OrderByDescending(c => c.BuildingSlots)
            .ThenBy(c => c.Id)
            .Take(ruinItems.Length)
            .ToList();

        for (int i = 0; i < centerClearings.Count; i++)
            centerClearings[i].Items.Add(ruinItems[i]);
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
        PublishEvent(new MovedEvent(faction, fromId, toId, count, moveWarlord));
    }

    public BattleResult ResolveBattle(FactionId attacker, int clearingId, FactionId defender)
    {
        var r = BattleResolver.Resolve(State, Dice, attacker, clearingId, defender, _factions, PublishEvent);
        AddLog($"{attacker} tấn công {defender} tại bãi {clearingId}: xúc xắc {r.RollHigh}/{r.RollLow}, " +
               $"gây {r.HitsOnDefender} hit, nhận {r.HitsOnAttacker} hit.");
        return r;
    }

    public void DrawCards(FactionId faction, int count)
    {
        var hand = State.Factions[faction].Hand;
        for (int i = 0; i < count; i++)
        {
            if (State.Deck.Count == 0)
            {
                if (State.DiscardPile.Count == 0) return;
                State.Deck.AddRange(State.DiscardPile);
                State.DiscardPile.Clear();
                DeckFactory.Shuffle(State.Deck, _rng);
            }
            hand.Add(State.Deck[^1]);
            State.Deck.RemoveAt(State.Deck.Count - 1);
        }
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
        State.CraftedClearingsThisTurn.Clear();
        AddLog($"— Vòng {State.RoundNumber}: lượt của {State.CurrentTurn} —");
        PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Birdsong, State.RoundNumber));
        if (_factions[State.CurrentTurn].OnBirdsong(this)) EnterDaylight();
    }

    private void EnterDaylight()
    {
        State.CurrentPhase = TurnPhase.Daylight;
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
                PublishEvent(new PhaseChangedEvent(State.CurrentTurn, TurnPhase.Evening, State.RoundNumber));
                _factions[State.CurrentTurn].OnEvening(this);
                EnforceHandLimit(State.CurrentTurn);
                CheckVictory();
                if (State.IsGameOver) return;
                NextFaction();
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
