using Root.Core.Enums;

namespace Root.Core.Models;

/// <summary>Các hành động người chơi gửi vào engine. Engine kiểm tra hợp lệ rồi mới thực thi.</summary>
public abstract record GameAction(FactionId Faction);

public sealed record MoveAction(
    FactionId Faction,
    int FromId,
    int ToId,
    int Count,
    bool IncludeWarlord = false) : GameAction(Faction);

public sealed record BattleAction(FactionId Faction, int ClearingId, FactionId Defender) : GameAction(Faction);

public sealed record BuildAction(FactionId Faction, int ClearingId, BuildingType Building) : GameAction(Faction);

/// <summary>
/// Tuyển quân theo từng phe:
/// Mèo (tại mọi Recruiter), Chim (tại Roost chỉ định), Chuột Chũi (vào Burrow),
/// Quạ (bỏ bài tuyển ở mọi bãi cùng chất), Thằn Lằn (lộ bài tuyển 1 quân tại bãi khớp chất).
/// </summary>
public sealed record RecruitAction(
    FactionId Faction,
    int? ClearingId = null,
    int? CardId = null) : GameAction(Faction);

/// <summary>Chế tạo trang bị từ lá bài trên tay.</summary>
public sealed record CraftAction(FactionId Faction, int CardId) : GameAction(Faction);

/// <summary>Chim (Birdsong): đặt 1 lá bài từ tay vào 1 cột Decree.</summary>
public sealed record AddToDecreeAction(FactionId Faction, int CardId, DecreeColumn Column) : GameAction(Faction);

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

/// <summary>Tộc Quạ: hy sinh số quân Quạ tương ứng tại bãi trống để đặt 1 Plot token úp mặt (IsRevealed = false).</summary>
public sealed record PlacePlotAction(
    FactionId Faction,
    int ClearingId,
    PlotType PlotType) : GameAction(Faction);

/// <summary>Tộc Quạ: lật ngửa 1 Plot úp mặt tại bãi đang có quân Quạ (IsRevealed = true), ghi điểm và kích hoạt hiệu ứng.</summary>
public sealed record FlipPlotAction(FactionId Faction, int ClearingId) : GameAction(Faction);

/// <summary>Tộc Quạ (Trick): tráo đổi vị trí 2 Plot cùng trạng thái (cùng úp hoặc cùng ngửa) trên bản đồ.</summary>
public sealed record TrickAction(
    FactionId Faction,
    int ClearingIdA,
    int ClearingIdB) : GameAction(Faction);

/// <summary>
/// Phe đối thủ thực hiện Expose 1 Plot úp mặt của Tộc Quạ tại bãi có quân/nhà/token của mình kèm 1 lá bài khớp chất:
/// đoán đúng ⇒ gỡ Plot (+1 VP, giữ bài); đoán sai ⇒ phải đưa lá bài đó cho Tộc Quạ.
/// </summary>
public sealed record ExposePlotAction(
    FactionId Faction,
    int ClearingId,
    PlotType GuessedPlot,
    int CardId) : GameAction(Faction);

// --- Lizard Cult Actions ---

/// <summary>
/// Tộc Thằn Lằn (Crusade Ritual): tốn Acolytes tại bãi thuộc OutcastSuit để đánh trận tại chỗ
/// hoặc di chuyển sang bãi kề (kèm tuỳ chọn đánh trận luôn tại bãi đích).
/// </summary>
public sealed record CrusadeAction(
    FactionId Faction,
    int FromClearingId,
    int? MoveToClearingId = null,
    int MoveCount = 0,
    FactionId? BattleDefender = null) : GameAction(Faction);

/// <summary>Tộc Thằn Lằn (Convert Ritual): tốn Acolytes tại bãi thuộc OutcastSuit để cải đạo 1 lính địch thành lính Thằn Lằn.</summary>
public sealed record ConvertAction(
    FactionId Faction,
    int ClearingId,
    FactionId TargetEnemy) : GameAction(Faction);

/// <summary>Tộc Thằn Lằn (Sanctify Ritual): tốn Acolytes tại bãi thuộc OutcastSuit để biến 1 công trình địch thành Garden.</summary>
public sealed record SanctifyAction(
    FactionId Faction,
    int ClearingId,
    FactionId TargetEnemy) : GameAction(Faction);

/// <summary>Tộc Thằn Lằn (Sacrifice Ritual): lộ 1 lá bài Bird để đưa 1 chiến binh từ kho sang hộp Acolytes.</summary>
public sealed record SacrificeAction(FactionId Faction, int CardId) : GameAction(Faction);

/// <summary>Tộc Thằn Lằn (Score Ritual): bỏ 1 lá bài chất Fox/Rabbit/Mouse để ghi VP theo số Garden chất đó.</summary>
public sealed record ScoreGardensAction(FactionId Faction, int CardId) : GameAction(Faction);

/// <summary>Kết thúc pha hiện tại (Birdsong → Daylight → Evening → lượt kế tiếp).</summary>
public sealed record EndPhaseAction(FactionId Faction) : GameAction(Faction);

// --- Pre-Match Lobby & Rule-Ordered Board Setup Actions ---

/// <summary>Cấu hình số người chơi và số phe mỗi người điều khiển (1 hoặc 2) tại màn hình Lobby.</summary>
public sealed record ConfigureLobbyAction(
    int PlayerCount,
    int FactionsPerPlayer) : GameAction(FactionId.MarquiseCat);

/// <summary>Gán phe cho một slot người chơi tại màn hình Lobby.</summary>
public sealed record AssignSlotFactionAction(
    int SlotIndex,
    FactionId? ChosenFaction) : GameAction(FactionId.MarquiseCat);

/// <summary>Chốt danh sách phe tại Lobby và bắt đầu bước bày bàn theo thứ tự luật Root (có thể chọn đặt tự động toàn bộ).</summary>
public sealed record StartMatchSetupAction(
    bool AutoPlaceAll = false) : GameAction(FactionId.MarquiseCat);

/// <summary>Đặt quân/công trình/token khởi đầu cho phe đang tới lượt Setup (ClearingId = null sẽ đặt mặc định theo luật).</summary>
public sealed record PlaceStartingPiecesAction(
    FactionId Faction,
    int? ClearingId = null) : GameAction(Faction);

/// <summary>Tự động đặt quân khởi đầu theo luật chuẩn cho toàn bộ các phe còn lại trong hàng đợi Setup rồi vào trận.</summary>
public sealed record AutoCompleteRemainingSetupAction() : GameAction(FactionId.MarquiseCat);

public readonly record struct ActionResult(bool Success, string? Error)
{
    public static ActionResult Ok() => new(true, null);
    public static ActionResult Fail(string error) => new(false, error);
    public static implicit operator bool(ActionResult r) => r.Success;
}
