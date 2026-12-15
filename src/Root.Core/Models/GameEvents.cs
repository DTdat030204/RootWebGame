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

public sealed record CombatPromptedEvent(
    int BattleId,
    int ClearingId,
    FactionId Attacker,
    FactionId Defender,
    CombatStage Stage,
    FactionId AwaitingFaction) : GameEvent;

public sealed record BuildingDestroyedEvent(FactionId Owner, BuildingType Building, int ClearingId) : GameEvent;

public sealed record ItemCraftedEvent(FactionId Faction, ItemType Item, int PointsScored) : GameEvent;

public sealed record CardCraftedEvent(
    FactionId Faction,
    int CardId,
    string CardName,
    CardEffectType Effect,
    bool IsPersistent,
    int PointsScored) : GameEvent;

public sealed record CardsDealtEvent(
    IReadOnlyDictionary<FactionId, IReadOnlyList<int>> DealtCardIdsByFaction,
    int RemainingDeckCount,
    int DeckSeed) : GameEvent;

public sealed record CardsDrawnEvent(
    FactionId Faction,
    IReadOnlyList<int> DrawnCardIds,
    int RemainingDeckCount,
    bool ReshuffledDiscard) : GameEvent;

public sealed record TunnelPlacedEvent(int ClearingId, int WarriorsMovedFromBurrow) : GameEvent;

public sealed record MinisterSwayedEvent(MinisterId Minister, MinisterRank Rank, int PointsScored) : GameEvent;

public sealed record PriceOfFailureEvent(MinisterId DismissedMinister, MinisterRank Rank, int PointsLost) : GameEvent;

public sealed record MoodSelectedEvent(MoodType Mood) : GameEvent;

public sealed record EyrieLeaderSelectedEvent(EyrieLeader Leader) : GameEvent;

public sealed record WarlordAnointedEvent(int ClearingId) : GameEvent;

public sealed record MobRazedEvent(
    int ClearingId,
    int BuildingsDestroyed,
    int TokensDestroyed,
    IReadOnlyList<ItemType> LootedItems) : GameEvent;

public sealed record OppressScoredEvent(int OppressedClearings, int PointsScored) : GameEvent;

public sealed record MobDieRolledEvent(Suit RolledSuit, int? PlacedClearingId) : GameEvent;

public sealed record LootersStolenEvent(FactionId Defender, ItemType Item, int ClearingId) : GameEvent;

// --- Corvid Conspiracy Events ---
public sealed record PlotPlacedEvent(int ClearingId, PlotType PlotType, int WarriorsSacrificed) : GameEvent;

public sealed record PlotFlippedEvent(int ClearingId, PlotType PlotType, int FlipPointsScored) : GameEvent;

public sealed record PlotExposedEvent(
    FactionId Exposer,
    int ClearingId,
    PlotType GuessedPlot,
    bool GuessedCorrectly) : GameEvent;

public sealed record PlotRemovedEvent(
    int ClearingId,
    PlotType PlotType,
    bool WasRevealed,
    bool ByExposure) : GameEvent;

public sealed record PlotsSwappedEvent(int ClearingIdA, int ClearingIdB) : GameEvent;

// --- Lizard Cult Events ---
public sealed record OutcastChangedEvent(
    Suit PreviousSuit,
    bool PreviousHated,
    Suit NewSuit,
    bool IsHated) : GameEvent;

public sealed record LizardRitualPerformedEvent(
    string RitualName,
    int? ClearingId,
    int AcolytesSpent,
    int PointsScored) : GameEvent;

public sealed record AcolytesGainedEvent(int Count, int TotalAcolytes, string Reason) : GameEvent;

public sealed record GardenLostReactionEvent(
    int ClearingId,
    Suit ClearingSuit,
    int? DiscardedCardId,
    int BonusAcolytesGained) : GameEvent;

// --- Pre-Match Setup & Board Placement Events ---
public sealed record LobbyConfiguredEvent(int PlayerCount, int FactionsPerPlayer) : GameEvent;

public sealed record BoardSetupStartedEvent(
    IReadOnlyList<FactionId> SetupOrder,
    IReadOnlyList<FactionId> TurnOrder) : GameEvent;

public sealed record FactionSetupCompletedEvent(FactionId Faction, int ClearingId) : GameEvent;

public sealed record MatchStartedEvent(
    IReadOnlyList<FactionId> TurnOrder,
    FactionId FirstTurnFaction) : GameEvent;

public sealed record PublicRevealEvent(PublicRevealEntry Reveal) : GameEvent;

public sealed record VictoryPointsScoredEvent(
    FactionId Faction,
    int Points,
    string Reason,
    int? ClearingId = null) : GameEvent;

public sealed record WoodProducedEvent(
    FactionId Faction,
    int ClearingId,
    int Amount,
    string Source) : GameEvent;
