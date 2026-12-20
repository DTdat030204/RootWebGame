using System.Text.Json.Serialization;
using Root.Core.Enums;

namespace Root.Core.Models;

/// <summary>
/// Các hành động người chơi gửi vào engine. Hỗ trợ JSON đa hình để đồng bộ lệnh qua phòng chơi Online.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(MoveAction), "move")]
[JsonDerivedType(typeof(BattleAction), "battle")]
[JsonDerivedType(typeof(BuildAction), "build")]
[JsonDerivedType(typeof(RecruitAction), "recruit")]
[JsonDerivedType(typeof(HawksForHireAction), "hawksForHire")]
[JsonDerivedType(typeof(OverworkAction), "overwork")]
[JsonDerivedType(typeof(CraftAction), "craft")]
[JsonDerivedType(typeof(UseCraftedCardAction), "useCraftedCard")]
[JsonDerivedType(typeof(AddToDecreeAction), "addToDecree")]
[JsonDerivedType(typeof(SelectEyrieLeaderAction), "selectEyrieLeader")]
[JsonDerivedType(typeof(DigAction), "dig")]
[JsonDerivedType(typeof(SwayMinisterAction), "swayMinister")]
[JsonDerivedType(typeof(UseMinisterAction), "useMinister")]
[JsonDerivedType(typeof(SelectMoodAction), "selectMood")]
[JsonDerivedType(typeof(AnointAction), "anoint")]
[JsonDerivedType(typeof(InciteMobAction), "inciteMob")]
[JsonDerivedType(typeof(PlacePlotAction), "placePlot")]
[JsonDerivedType(typeof(FlipPlotAction), "flipPlot")]
[JsonDerivedType(typeof(TrickAction), "trick")]
[JsonDerivedType(typeof(ExertAction), "exert")]
[JsonDerivedType(typeof(ExposePlotAction), "exposePlot")]
[JsonDerivedType(typeof(CrusadeAction), "crusade")]
[JsonDerivedType(typeof(ConvertAction), "convert")]
[JsonDerivedType(typeof(SanctifyAction), "sanctify")]
[JsonDerivedType(typeof(SacrificeAction), "sacrifice")]
[JsonDerivedType(typeof(ScoreGardensAction), "scoreGardens")]
[JsonDerivedType(typeof(SelectInitialOutcastAction), "selectInitialOutcast")]
[JsonDerivedType(typeof(RevoltAction), "revolt")]
[JsonDerivedType(typeof(SpreadSympathyAction), "spreadSympathy")]
[JsonDerivedType(typeof(MobilizeAction), "mobilize")]
[JsonDerivedType(typeof(TrainAction), "train")]
[JsonDerivedType(typeof(OrganizeAction), "organize")]
[JsonDerivedType(typeof(EncampAction), "encamp")]
[JsonDerivedType(typeof(DecampAction), "decamp")]
[JsonDerivedType(typeof(DelveAction), "delve")]
[JsonDerivedType(typeof(RecoverRelicAction), "recoverRelic")]
[JsonDerivedType(typeof(AddToRetinueAction), "addToRetinue")]
[JsonDerivedType(typeof(EndPhaseAction), "endPhase")]
[JsonDerivedType(typeof(ConfigureLobbyAction), "configureLobby")]
[JsonDerivedType(typeof(AssignSlotFactionAction), "assignSlotFaction")]
[JsonDerivedType(typeof(ClaimSeatAction), "claimSeat")]
[JsonDerivedType(typeof(ReleaseSeatAction), "releaseSeat")]
[JsonDerivedType(typeof(StartMatchSetupAction), "startMatchSetup")]
[JsonDerivedType(typeof(PlaceStartingPiecesAction), "placeStartingPieces")]
[JsonDerivedType(typeof(AutoCompleteRemainingSetupAction), "autoCompleteSetup")]
[JsonDerivedType(typeof(RespondCombatAction), "respondCombat")]
[JsonDerivedType(typeof(DiscardExcessCardAction), "discardExcessCard")]
[JsonDerivedType(typeof(FieldHospitalAction), "fieldHospital")]
public abstract record GameAction(FactionId Faction);

public sealed record MoveAction(
    FactionId Faction,
    int FromId,
    int ToId,
    int Count,
    bool IncludeWarlord = false) : GameAction(Faction);

public sealed record BattleAction(
    FactionId Faction,
    int ClearingId,
    FactionId Defender,
    bool UseBrutalTactics = false,
    bool DiscardArmorers = false,
    bool DefenderDiscardArmorers = false,
    bool DefenderDiscardSappers = false,
    bool PlayDefenderAmbush = false,
    bool UseLooters = false,
    ItemType? TargetLootItem = null) : GameAction(Faction);

/// <summary>
/// Quyết định phản ứng của phe Công hoặc phe Thủ trong một trận đánh đa bước (<see cref="CombatSessionState"/>):
/// chọn cướp trang bị Looters (Chuột Lửa), dùng/bỏ qua Ambush!, Phản phục kích (Counter-Ambush), hoặc bật/tắt lá bài Craft chiến đấu sau khi thấy kết quả xúc xắc.
/// </summary>
public sealed record RespondCombatAction(
    FactionId Faction,
    int? AmbushCardId = null,
    bool UseBrutalTactics = false,
    bool DiscardArmorers = false,
    bool DiscardSappers = false,
    bool? DeclareLooters = null,
    ItemType? TargetLootItem = null) : GameAction(Faction);

public sealed record BuildAction(
    FactionId Faction,
    int ClearingId,
    BuildingType Building,
    int? CardId = null) : GameAction(Faction);

/// <summary>Người chơi chủ động chọn lá bài muốn bỏ khi cuối lượt (Evening) cầm nhiều hơn 5 lá bài.</summary>
public sealed record DiscardExcessCardAction(FactionId Faction, int CardId) : GameAction(Faction);

/// <summary>Mèo dùng Bệnh viện dã chiến (Field Hospitals): bỏ 1 lá bài khớp chất bãi vừa mất quân để cứu toàn bộ quân mất về Pháo đài Keep (hoặc CardId = null để bỏ qua).</summary>
public sealed record FieldHospitalAction(FactionId Faction, int? CardId = null) : GameAction(Faction);

/// <summary>
/// Tuyển quân theo từng phe:
/// Mèo (tại mọi Recruiter), Chim (tại Roost chỉ định), Chuột Chũi (vào Burrow),
/// Quạ (bỏ bài tuyển ở mọi bãi cùng chất), Thằn Lằn (lộ bài tuyển 1 quân tại bãi khớp chất).
/// </summary>
public sealed record RecruitAction(
    FactionId Faction,
    int? ClearingId = null,
    int? CardId = null) : GameAction(Faction);

/// <summary>Mèo (Hawks for Hire): bỏ 1 lá bài Chim (Bird) trên tay trong Daylight để nhận thêm +1 hành động.</summary>
public sealed record HawksForHireAction(
    FactionId Faction,
    int? CardId = null) : GameAction(Faction);

/// <summary>Mèo (Overwork): tốn 1 hành động + bỏ 1 lá bài khớp chất bãi có Sawmill của Mèo để đặt 1 mảnh gỗ tại đó.</summary>
public sealed record OverworkAction(
    FactionId Faction,
    int ClearingId,
    int? CardId = null) : GameAction(Faction);

/// <summary>Chế tạo trang bị hoặc lá bài kỹ năng từ lá bài trên tay.</summary>
public sealed record CraftAction(
    FactionId Faction,
    int CardId,
    bool? TakePointsInsteadOfHoard = null) : GameAction(Faction);

/// <summary>Kích hoạt một lá bài kỹ năng vĩnh viễn đã chế tạo (<see cref="FactionState.CraftedCards"/>).</summary>
public sealed record UseCraftedCardAction(
    FactionId Faction,
    int CardId,
    FactionId? TargetFaction = null,
    int? ClearingId = null,
    int? ToClearingId = null,
    int Count = 1) : GameAction(Faction);

/// <summary>Chim (Birdsong): đặt 1 lá bài từ tay vào 1 cột Decree.</summary>
public sealed record AddToDecreeAction(FactionId Faction, int CardId, DecreeColumn Column) : GameAction(Faction);

/// <summary>Chim: chọn 1 trong 4 vị Vua (Builder, Charismatic, Commander, Despot) lên cầm quyền đầu ván hoặc sau Turmoil.</summary>
public sealed record SelectEyrieLeaderAction(FactionId Faction, EyrieLeader Leader) : GameAction(Faction);

/// <summary>Chuột Chũi: bỏ 1 lá bài khớp chất để đào Tunnel lên bãi trống và đưa tối đa 4 quân từ Burrow trồi lên.</summary>
public sealed record DigAction(
    FactionId Faction,
    int ClearingId,
    int? CardId = null,
    int WarriorsFromBurrow = 4) : GameAction(Faction);

/// <summary>Chuột Chũi: lộ các lá bài trên tay khớp chất các bãi có quân/công trình để lật (Sway) 1 Bộ trưởng.</summary>
public sealed record SwayMinisterAction(
    FactionId Faction,
    MinisterId Minister,
    IReadOnlyList<int> CardIds) : GameAction(Faction);

/// <summary>Chuột Chũi: kích hoạt kỹ năng của 1 Bộ trưởng đã Sway (mỗi Bộ trưởng 1 lần/lượt).</summary>
public sealed record UseMinisterAction(
    FactionId Faction,
    MinisterId Minister,
    int? CardId = null,
    MinisterId? CopiedMinister = null) : GameAction(Faction);

/// <summary>Chuột Lửa (Birdsong): chọn thẻ tâm lý (Mood) cho Warlord trong lượt này.</summary>
public sealed record SelectMoodAction(FactionId Faction, MoodType Mood) : GameAction(Faction);

/// <summary>Chuột Lửa (Birdsong): phong tướng mới (Anoint) khi Warlord không có mặt trên bản đồ.</summary>
public sealed record AnointAction(FactionId Faction, int ClearingId) : GameAction(Faction);

/// <summary>Chuột Lửa: bỏ 1 lá bài khớp chất để đặt token Mob tại bãi trống có hiện diện quân sự của Chuột Lửa.</summary>
public sealed record InciteMobAction(
    FactionId Faction,
    int ClearingId,
    int? CardId = null) : GameAction(Faction);

// --- Corvid Conspiracy Actions ---

public sealed record PlacePlotAction(
    FactionId Faction,
    int ClearingId,
    PlotType PlotType) : GameAction(Faction);

public sealed record FlipPlotAction(FactionId Faction, int ClearingId) : GameAction(Faction);

public sealed record TrickAction(
    FactionId Faction,
    int ClearingIdA,
    int ClearingIdB) : GameAction(Faction);

/// <summary>Tộc Quạ (Exert): nhận thêm +1 hành động trong Daylight đổi lại không rút bài ở pha Evening (1 lần/lượt).</summary>
public sealed record ExertAction(FactionId Faction) : GameAction(Faction);

public sealed record ExposePlotAction(
    FactionId Faction,
    int ClearingId,
    PlotType GuessedPlot,
    int CardId) : GameAction(Faction);

// --- Lizard Cult Actions ---

public sealed record CrusadeAction(
    FactionId Faction,
    int FromClearingId,
    int? MoveToClearingId = null,
    int MoveCount = 0,
    FactionId? BattleDefender = null) : GameAction(Faction);

public sealed record ConvertAction(
    FactionId Faction,
    int ClearingId,
    FactionId TargetEnemy) : GameAction(Faction);

public sealed record SanctifyAction(
    FactionId Faction,
    int ClearingId,
    FactionId TargetEnemy) : GameAction(Faction);

public sealed record SacrificeAction(FactionId Faction, int CardId) : GameAction(Faction);

public sealed record ScoreGardensAction(FactionId Faction, int CardId) : GameAction(Faction);

public sealed record SelectInitialOutcastAction(FactionId Faction, Suit OutcastSuit) : GameAction(Faction);

// --- Woodland Alliance Actions ---

public sealed record RevoltAction(FactionId Faction, int ClearingId) : GameAction(Faction);

public sealed record SpreadSympathyAction(FactionId Faction, int ClearingId) : GameAction(Faction);

public sealed record MobilizeAction(FactionId Faction, int CardId) : GameAction(Faction);

public sealed record TrainAction(FactionId Faction, int CardId) : GameAction(Faction);

public sealed record OrganizeAction(FactionId Faction, int ClearingId) : GameAction(Faction);

// --- Keepers in Iron Actions ---

public sealed record EncampAction(FactionId Faction, int ClearingId, Suit? WaystationSuit = null) : GameAction(Faction);

public sealed record DecampAction(FactionId Faction, int ClearingId) : GameAction(Faction);

public sealed record DelveAction(FactionId Faction, int ClearingId, int? RelicId = null) : GameAction(Faction);

public sealed record RecoverRelicAction(FactionId Faction, int ClearingId, int? RelicId = null) : GameAction(Faction);

public sealed record AddToRetinueAction(FactionId Faction, int CardId, RetinueColumn Column) : GameAction(Faction);

/// <summary>Kết thúc pha hiện tại (Birdsong → Daylight → Evening → lượt kế tiếp).</summary>
public sealed record EndPhaseAction(FactionId Faction) : GameAction(Faction);

// --- Pre-Match Lobby, Seat Claim & Rule-Ordered Board Setup Actions ---

public sealed record ConfigureLobbyAction(
    int PlayerCount,
    int FactionsPerPlayer) : GameAction(FactionId.MarquiseCat);

public sealed record AssignSlotFactionAction(
    int SlotIndex,
    FactionId? ChosenFaction) : GameAction(FactionId.MarquiseCat);

/// <summary>Người chơi nhận quyền điều khiển ghế Người chơi (1..PlayerCount) trong phòng Online.</summary>
public sealed record ClaimSeatAction(
    string PlayerId,
    string DisplayName,
    int PlayerNumber) : GameAction(FactionId.MarquiseCat);

/// <summary>Người chơi nhường lại ghế đang giữ (hoặc chủ phòng giải phóng ghế).</summary>
public sealed record ReleaseSeatAction(
    int PlayerNumber) : GameAction(FactionId.MarquiseCat);

public sealed record StartMatchSetupAction(
    bool AutoPlaceAll = false,
    int? DeckSeed = null) : GameAction(FactionId.MarquiseCat);

public sealed record PlaceStartingPiecesAction(
    FactionId Faction,
    int? ClearingId = null) : GameAction(Faction);

public sealed record AutoCompleteRemainingSetupAction() : GameAction(FactionId.MarquiseCat);

public readonly record struct ActionResult(bool Success, string? Error)
{
    public static ActionResult Ok() => new(true, null);
    public static ActionResult Fail(string error) => new(false, error);
    public static implicit operator bool(ActionResult r) => r.Success;
}
