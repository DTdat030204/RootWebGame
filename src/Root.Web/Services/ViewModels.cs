using Root.Core.Enums;
using Root.Core.Map;
using Root.Core.Models;

namespace Root.Web.Services;

// DTO gửi sang JS: chỉ chứa dữ liệu cần để VẼ — không có logic.

public sealed record MapView(IReadOnlyList<ClearingDefView> Clearings);

public sealed record ClearingDefView(int Id, string Suit, int Slots, double X, double Y, IReadOnlyList<int> Connections);

public sealed record BuildingView(string Owner, string Type);

public sealed record ClearingStateView(
    int Id, int Cat, int Eyrie, IReadOnlyList<BuildingView> Buildings, int Wood, bool Keep, string? Ruler);

public sealed record BoardSnapshot(IReadOnlyList<ClearingStateView> Clearings);

public static class ViewMapper
{
    public static MapView ToView(IEnumerable<Clearing> clearings) => new(
        clearings.Select(c => new ClearingDefView(c.Id, c.Suit.ToString(), c.BuildingSlots, c.X, c.Y, c.ConnectedClearings))
                 .ToList());

    public static BoardSnapshot ToSnapshot(GameState state) => new(
        state.Clearings.Values.Select(c => new ClearingStateView(
            c.Id,
            c.Warriors[FactionId.MarquiseCat],
            c.Warriors[FactionId.EyrieDynasty],
            c.Buildings.Select(b => new BuildingView(b.Owner.ToString(), b.Type.ToString())).ToList(),
            c.Tokens.Count(t => t.Type == TokenType.Wood),
            c.Tokens.Any(t => t.Type == TokenType.Keep),
            c.GetRuler()?.ToString()
        )).ToList());
}
