using Root.Core.Enums;

namespace Root.Core.Models;

public sealed record Building(FactionId Owner, BuildingType Type);

public sealed record Token(FactionId Owner, TokenType Type);

/// <summary>
/// Token Âm mưu (Plot) của Tộc Quạ đặt tại Clearing: có trạng thái úp mặt (IsRevealed = false) hoặc ngửa mặt (true).
/// </summary>
public sealed class PlotToken
{
    public PlotType Type { get; set; }
    public bool IsRevealed { get; set; }

    public PlotToken(PlotType type, bool isRevealed = false)
    {
        Type = type;
        IsRevealed = isRevealed;
    }
}

/// <summary>
/// Thực thể tướng lĩnh đặc biệt của phe Lord of the Hundreds.
/// Tính là 1 Warrior trong chiến đấu & kiểm soát vùng (Rule), có thể hồi sinh qua cơ chế Anoint.
/// </summary>
public sealed record WarlordPiece(int? ClearingId)
{
    public FactionId Owner => FactionId.LordOfTheHundreds;
    public bool IsOnMap => ClearingId.HasValue;
}

/// <summary>Lá bài. Bài chất Bird là "wild" — khớp với mọi bãi trống.</summary>
public sealed record Card(
    int Id,
    Suit Suit,
    string Name,
    ItemType? CraftItem = null,
    Suit? CraftCostSuit = null,
    int CraftCostCount = 0,
    int CraftPoints = 0)
{
    public bool Matches(Suit clearingSuit) => Suit == Suit.Bird || Suit == clearingSuit;
}

/// <summary>Lá bài nằm trong Decree. Vizier (cận thần trung thành) không bị bỏ khi Turmoil.</summary>
public sealed record DecreeCard(Card Card, bool IsVizier = false);

/// <summary>Thông tin cấu hình cố định của từng Bộ trưởng (Underground Duchy).</summary>
public sealed record MinisterCard(MinisterId Id, string Name, MinisterRank Rank, string AbilitySummary)
{
    public int RequiredCards => (int)Rank;

    public int CrownVictoryPoints => Rank switch
    {
        MinisterRank.Squire => 1,
        MinisterRank.Noble => 2,
        MinisterRank.Lord => 3,
        _ => 1
    };
}
