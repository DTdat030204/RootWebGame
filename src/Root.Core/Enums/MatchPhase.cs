namespace Root.Core.Enums;

/// <summary>Vòng đời tổng thể của 1 trận đấu (chặn vào Birdsong khi chưa xong Setup).</summary>
public enum MatchPhase
{
    /// <summary>Màn hình chờ trước trận: cấu hình số người chơi, số phe mỗi người (1 hoặc 2) và chọn phe.</summary>
    Lobby,

    /// <summary>Bước bày bàn khởi đầu theo đúng thứ tự luật Root cho từng phe đã chọn.</summary>
    BoardSetup,

    /// <summary>Trận đấu đang diễn ra (Birdsong → Daylight → Evening).</summary>
    InProgress,

    /// <summary>Trận đấu đã kết thúc (có phe chạm 30 VP).</summary>
    GameOver
}
