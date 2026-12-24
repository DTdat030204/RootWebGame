namespace Root.Core.Enums;

public enum TurnPhase { Birdsong, Daylight, Evening }

/// <summary>
/// Bước con trong một pha khi chạy luồng thủ công trên giao diện (ManualPhaseFlow = true),
/// tách riêng giai đoạn Chế tạo (Craft) đúng theo thứ tự luật Root của từng tộc.
/// </summary>
public enum TurnSubStep
{
    Main = 0,
    CraftWindow = 1,
    CorvidFlip = 2,
    CorvidRecruit = 3,
    DuchyMinisters = 4,
    DuchySway = 5
}

/// <summary>
/// Loại biểu tượng cho nút lớn góc phải dưới:
/// - Nếu còn hoạt động khác trong cùng buổi (hoặc hết buổi tối qua lượt tiếp theo) → act_end_turn
/// - Nếu đang ở hoạt động cuối cùng trước khi chuyển từ Birdsong sang Daylight → act_to_daylight
/// - Nếu đang ở hoạt động cuối cùng trước khi chuyển từ Daylight sang Evening → act_to_evening
/// </summary>
public enum PhaseAdvanceVisual
{
    ToDaylight = 0,
    ToEvening = 1,
    ContinueOrEndTurn = 2
}
