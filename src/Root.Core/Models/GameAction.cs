using Root.Core.Enums;

namespace Root.Core.Models;

/// <summary>Các hành động người chơi gửi vào engine. Engine kiểm tra hợp lệ rồi mới thực thi.</summary>
public abstract record GameAction(FactionId Faction);

public sealed record MoveAction(FactionId Faction, int FromId, int ToId, int Count) : GameAction(Faction);

public sealed record BattleAction(FactionId Faction, int ClearingId, FactionId Defender) : GameAction(Faction);

public sealed record BuildAction(FactionId Faction, int ClearingId, BuildingType Building) : GameAction(Faction);

/// <summary>Mèo: bỏ qua ClearingId (tuyển ở mọi Recruiter). Chim: bắt buộc ClearingId có Roost.</summary>
public sealed record RecruitAction(FactionId Faction, int? ClearingId = null) : GameAction(Faction);

/// <summary>Chim (Birdsong): đặt 1 lá bài từ tay vào 1 cột Decree.</summary>
public sealed record AddToDecreeAction(FactionId Faction, int CardId, DecreeColumn Column) : GameAction(Faction);

/// <summary>Kết thúc pha hiện tại (Birdsong → Daylight → Evening → lượt kế tiếp).</summary>
public sealed record EndPhaseAction(FactionId Faction) : GameAction(Faction);

public readonly record struct ActionResult(bool Success, string? Error)
{
    public static ActionResult Ok() => new(true, null);
    public static ActionResult Fail(string error) => new(false, error);
    public static implicit operator bool(ActionResult r) => r.Success;
}
