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

/// <summary>Mèo: bỏ qua ClearingId (tuyển ở mọi Recruiter). Chim: bắt buộc ClearingId có Roost. Chuột Chũi: tuyển vào Burrow.</summary>
public sealed record RecruitAction(FactionId Faction, int? ClearingId = null) : GameAction(Faction);

/// <summary>Chế tạo trang bị từ lá bài trên tay (áp dụng cho cả 4 phe).</summary>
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

/// <summary>Kết thúc pha hiện tại (Birdsong → Daylight → Evening → lượt kế tiếp).</summary>
public sealed record EndPhaseAction(FactionId Faction) : GameAction(Faction);

public readonly record struct ActionResult(bool Success, string? Error)
{
    public static ActionResult Ok() => new(true, null);
    public static ActionResult Fail(string error) => new(false, error);
    public static implicit operator bool(ActionResult r) => r.Success;
}
