using Root.Core.Enums;

namespace Root.Core.Models;

public sealed record Building(FactionId Owner, BuildingType Type);

public sealed record Token(FactionId Owner, TokenType Type);

/// <summary>
/// Di tích (Relic) nằm trên bản đồ hoặc được Lửng Mật (Keepers in Iron) thu hồi.
/// </summary>
public sealed class RelicPiece
{
    public int Id { get; init; }
    public RelicType Type { get; init; }
    public int Value { get; init; }
    public bool IsRevealed { get; set; }

    public RelicPiece(int id, RelicType type, int value, bool isRevealed = false)
    {
        Id = id;
        Type = type;
        Value = value;
        IsRevealed = isRevealed;
    }
}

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

/// <summary>Lá bài trong bộ bài chuẩn 50 lá. Bài chất Bird là "wild" — khớp với mọi bãi trống.</summary>
public sealed record Card(
    int Id,
    Suit Suit,
    string Name,
    ItemType? CraftItem = null,
    Suit? CraftCostSuit = null,
    int CraftCostCount = 0,
    int CraftPoints = 0,
    CardEffectType Effect = CardEffectType.None,
    IReadOnlyList<Suit>? CraftCostSuits = null,
    string? Description = null)
{
    public bool Matches(Suit clearingSuit) => Suit == Suit.Bird || Suit == clearingSuit;

    /// <summary>Danh sách đầy đủ các biểu tượng xưởng chế tạo cần dùng để Craft lá bài này.</summary>
    public IReadOnlyList<Suit> EffectiveCraftCostSuits =>
        CraftCostSuits is { Count: > 0 }
            ? CraftCostSuits
            : CraftCostCount > 0
                ? Enumerable.Repeat(CraftCostSuit ?? Suit, CraftCostCount).ToArray()
                : Array.Empty<Suit>();

    public bool IsImmediateFavor =>
        Effect is CardEffectType.FavorOfTheFoxes or CardEffectType.FavorOfTheRabbits or CardEffectType.FavorOfTheMice;

    public bool IsPersistentImprovement =>
        Effect is not (CardEffectType.None or CardEffectType.Ambush) && !IsImmediateFavor;

    public bool IsCraftable =>
        EffectiveCraftCostSuits.Count > 0 && (CraftItem.HasValue || IsImmediateFavor || IsPersistentImprovement);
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
