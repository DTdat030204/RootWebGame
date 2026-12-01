using Root.Core.Enums;
using Root.Core.Factions;
using Root.Core.Map;
using Root.Core.Models;
using Root.Core.Rules;

namespace Root.Core;

/// <summary>
/// State Machine điều phối lượt: Birdsong → Daylight → Evening → phe kế tiếp.
/// Mọi thay đổi trạng thái đều phải đi qua <see cref="TryApply"/> để được kiểm tra hợp lệ.
/// </summary>
public class GameEngine
{
    private readonly Dictionary<FactionId, IFactionLogic> _factions;
    private readonly Random _rng;

    public GameState State { get; }
    public BoardMap Board { get; }
    public IDiceRoller Dice { get; }

    public Dictionary<int, Clearing> Map => State.Clearings;
    public FactionId CurrentTurn => State.CurrentTurn;
    public TurnPhase CurrentPhase => State.CurrentPhase;
    public IReadOnlyDictionary<FactionId, IFactionLogic> Factions => _factions;

    /// <summary>Phát ra sau mỗi hành động thành công (UI dùng để render lại).</summary>
    public event Action? StateChanged;

    public static IFactionLogic[] DefaultFactions() => new IFactionLogic[] { new MarquiseCatLogic(), new EyrieDynastyLogic() };

    public GameEngine(IEnumerable<Clearing> clearings, FactionId firstPlayer = FactionId.MarquiseCat,
        IDiceRoller? dice = null, int? seed = null)
        : this(new GameState(clearings), firstPlayer, dice, seed) { }

    public GameEngine(GameState state, FactionId firstPlayer = FactionId.MarquiseCat,
        IDiceRoller? dice = null, int? seed = null)
    {
        State = state;
        Board = new BoardMap(state.Clearings);
        _rng = seed.HasValue ? new Random(seed.Value) : new Random();
        Dice = dice ?? new RandomDiceRoller(seed);
        _factions = DefaultFactions().ToDictionary(f => f.Id);

        foreach (var f in _factions.Values)
            if (!state.Factions.ContainsKey(f.Id)) state.Factions[f.Id] = f.CreateState();

        if (state.TurnOrder.Count == 0) state.TurnOrder.AddRange(_factions.Keys);

        if (state.Deck.Count == 0 && state.DiscardPile.Count == 0)
        {
            state.Deck.AddRange(DeckFactory.CreateStandardDeck());
            DeckFactory.Shuffle(state.Deck, _rng);
        }

        state.CurrentTurn = firstPlayer;
        BeginTurn();
    }

    // ------------------------------------------------------------------ Public API

    public ActionResult TryApply(GameAction action)
    {
        if (State.IsGameOver) return ActionResult.Fail("Ván đấu đã kết thúc.");
        if (action.Faction != State.CurrentTurn) return ActionResult.Fail("Chưa tới lượt của phe này.");

        var logic = _factions[action.Faction];
        ActionResult result;

        if (action is EndPhaseAction)
        {
            result = logic.TryEndPhase(this);
            if (result.Success) AdvancePhase();
        }
        else
        {
            result = logic.TryExecute(this, action);
        }

        if (result.Success)
        {
            CheckVictory();
            StateChanged?.Invoke();
        }
        return result;
    }

    /// <summary>Lối tắt cho hành động di chuyển.</summary>
    public bool TryMove(FactionId faction, int fromId, int toId, int warriorCount) =>
        TryApply(new MoveAction(faction, fromId, toId, warriorCount)).Success;

    // ------------------------------------------------------------------ Helpers cho các phe

    /// <summary>Thực thi di chuyển (đã được kiểm tra hợp lệ trước).</summary>
    public void ExecuteMove(FactionId faction, int fromId, int toId, int count)
    {
        State.Clearings[fromId].Warriors[faction] -= count;
        State.Clearings[toId].Warriors[faction] += count;
        AddLog($"{faction}: di chuyển {count} quân {fromId} → {toId}.");
    }

    public BattleResult ResolveBattle(FactionId attacker, int clearingId, FactionId defender)
    {
        var r = BattleResolver.Resolve(State, Dice, attacker, clearingId, defender);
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
        AddLog($"— Vòng {State.RoundNumber}: lượt của {State.CurrentTurn} —");
        if (_factions[State.CurrentTurn].OnBirdsong(this)) EnterDaylight();
    }

    private void EnterDaylight()
    {
        State.CurrentPhase = TurnPhase.Daylight;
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
            State.DiscardPile.Add(hand[^1]);
            hand.RemoveAt(hand.Count - 1);
        }
    }

    private void CheckVictory()
    {
        if (State.IsGameOver) return;
        var winner = State.Factions.Values
            .Where(f => f.VictoryPoints >= GameState.VictoryPointsToWin)
            .OrderByDescending(f => f.Id == State.CurrentTurn)
            .FirstOrDefault();
        if (winner is null) return;
        State.Winner = winner.Id;
        AddLog($"🏆 {winner.Id} chiến thắng với {winner.VictoryPoints} VP!");
    }
}
