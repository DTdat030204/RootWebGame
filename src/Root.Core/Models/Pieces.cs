using Root.Core.Enums;

namespace Root.Core.Models;

public sealed record Building(FactionId Owner, BuildingType Type);

public sealed record Token(FactionId Owner, TokenType Type);

/// <summary>Lá bài. Bài chất Bird là "wild" — khớp với mọi bãi trống.</summary>
public sealed record Card(int Id, Suit Suit, string Name)
{
    public bool Matches(Suit clearingSuit) => Suit == Suit.Bird || Suit == clearingSuit;
}

/// <summary>Lá bài nằm trong Decree. Vizier (cận thần trung thành) không bị bỏ khi Turmoil.</summary>
public sealed record DecreeCard(Card Card, bool IsVizier = false);
