using Root.Core.Enums;

namespace Root.Core.Models;

/// <summary>
/// Sự kiện miền (State Diff / Domain Event) phát ra từ lõi game để UI lắng nghe cập nhật mà không chứa logic.
/// </summary>
public abstract record GameEvent;

public sealed record ActionAppliedEvent(FactionId Faction, GameAction Action) : GameEvent;

public sealed record PhaseChangedEvent(FactionId Faction, TurnPhase Phase, int RoundNumber) : GameEvent;

public sealed record MovedEvent(FactionId Faction, int FromId, int ToId, int Count, bool IncludedWarlord) : GameEvent;

public sealed record BattleResolvedEvent(
    FactionId Attacker,
    FactionId Defender,
    int ClearingId,
    int RollHigh,
    int RollLow,
    int HitsOnDefender,
    int HitsOnAttacker) : GameEvent;

public sealed record BuildingDestroyedEvent(FactionId Owner, BuildingType Building, int ClearingId) : GameEvent;

public sealed record ItemCraftedEvent(FactionId Faction, ItemType Item, int PointsScored) : GameEvent;

public sealed record TunnelPlacedEvent(int ClearingId, int WarriorsMovedFromBurrow) : GameEvent;

public sealed record MinisterSwayedEvent(MinisterId Minister, MinisterRank Rank, int PointsScored) : GameEvent;

public sealed record PriceOfFailureEvent(MinisterId DismissedMinister, MinisterRank Rank, int PointsLost) : GameEvent;

public sealed record MoodSelectedEvent(MoodType Mood) : GameEvent;

public sealed record WarlordAnointedEvent(int ClearingId) : GameEvent;

public sealed record MobRazedEvent(
    int ClearingId,
    int BuildingsDestroyed,
    int TokensDestroyed,
    IReadOnlyList<ItemType> LootedItems) : GameEvent;

public sealed record OppressScoredEvent(int OppressedClearings, int PointsScored) : GameEvent;
