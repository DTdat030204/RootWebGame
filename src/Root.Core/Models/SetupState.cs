using Root.Core.Enums;

namespace Root.Core.Models;

/// <summary>Một vị trí chọn phe trong màn hình chờ trước trận (gắn với Người chơi 1..N).</summary>
public sealed class PlayerFactionSlot
{
    public int SlotIndex { get; init; }
    public int PlayerNumber { get; set; }
    public int FactionSlotOfPlayer { get; set; }
    public FactionId? Faction { get; set; }
}

/// <summary>
/// Trạng thái in-memory của luồng Setup trước trận:
/// quản lý cấu hình chọn phe (1 hoặc 2 phe mỗi người chơi) và hàng đợi đặt quân khởi đầu theo thứ tự luật Root.
/// </summary>
public sealed class SetupState
{
    public int PlayerCount { get; set; } = 2;

    /// <summary>Số phe mỗi người chơi điều khiển (1 hoặc 2).</summary>
    public int FactionsPerPlayer { get; set; } = 1;

    /// <summary>Danh sách các slot chọn phe (được sắp xen kẽ theo thứ tự người chơi P1, P2..., rồi vòng 2 P1, P2...).</summary>
    public List<PlayerFactionSlot> Slots { get; } = new();

    /// <summary>Hàng đợi các phe thực hiện đặt quân ban đầu theo đúng thứ tự chuẩn trong luật Root.</summary>
    public List<FactionId> SetupQueue { get; } = new();

    public int CurrentSetupIndex { get; set; }

    /// <summary>Các góc bản đồ đã được các phe đi trước chiếm đóng trong quá trình bày bàn.</summary>
    public List<int> ClaimedCorners { get; } = new();

    /// <summary>Bãi góc đặt Keep của Mèo (nếu Mèo có tham gia trận đấu).</summary>
    public int? CatKeepClearingId { get; set; }

    /// <summary>Danh sách 4 góc ưu tiên của bản đồ hiện tại (nếu có từ MapDefinition).</summary>
    public List<int> MapCornerClearings { get; } = new();

    public bool IsSetupComplete => SetupQueue.Count > 0 && CurrentSetupIndex >= SetupQueue.Count;

    public FactionId? CurrentSetupFaction =>
        CurrentSetupIndex >= 0 && CurrentSetupIndex < SetupQueue.Count
            ? SetupQueue[CurrentSetupIndex]
            : null;
}
