using System.Text;
using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Web.Services;

// DTO gửi sang JS: chỉ chứa dữ liệu cần để VẼ — tuyệt đối không chứa logic game.

public sealed record MapView(IReadOnlyList<ClearingDefView> Clearings);

public sealed record ClearingDefView(
    int Id,
    string Suit,
    int Slots,
    double X,
    double Y,
    IReadOnlyList<int> Connections,
    bool IsBurrow = false,
    bool HasRuin = false);

public sealed record BuildingView(string Owner, string Type);

public sealed record PlotView(string Type, bool IsRevealed, bool IsKnownToViewer = false);

public sealed record ClearingStateView(
    int Id,
    int Cat,
    int Eyrie,
    int Duchy,
    int Hundreds,
    int Corvid,
    int Lizard,
    int Alliance,
    int Keepers,
    bool HasWarlord,
    IReadOnlyList<BuildingView> Buildings,
    IReadOnlyList<PlotView> Plots,
    int Wood,
    bool Keep,
    bool Tunnel,
    bool Mob,
    bool Sympathy,
    int RelicsCount,
    int RuinItems,
    string? Ruler);

public sealed record BoardSnapshot(
    IReadOnlyList<ClearingStateView> Clearings,
    bool MatchStarted = true,
    string Phase = "Daylight");

public sealed record BoardPopupView(
    string Kind,
    string Faction,
    int Amount,
    int ClearingId,
    bool OnSawmill);

public sealed record BoardMoveAnimView(
    string Faction,
    int FromId,
    int ToId,
    int Count,
    bool IncludeWarlord = false);

public static class ViewMapper
{
    public static MapView ToView(IEnumerable<Clearing> clearings, Clearing burrow) => new(
        clearings
            .Select(c => new ClearingDefView(c.Id, c.Suit.ToString(), c.BuildingSlots, c.X, c.Y, c.ConnectedClearings, false, c.HasRuinSlot))
            .Append(new ClearingDefView(burrow.Id, "Burrow", 0, burrow.X, burrow.Y, Array.Empty<int>(), true, false))
            .ToList());

    public static BoardSnapshot ToSnapshot(GameState state, bool viewerCanSeeHiddenPlots = false) => new(
        state.Clearings.Values
            .Append(state.Burrow)
            .Select(c => new ClearingStateView(
                c.Id,
                c.Warriors[FactionId.MarquiseCat],
                c.Warriors[FactionId.EyrieDynasty],
                c.Warriors[FactionId.UndergroundDuchy],
                c.Warriors[FactionId.LordOfTheHundreds],
                c.Warriors[FactionId.CorvidConspiracy],
                c.Warriors[FactionId.LizardCult],
                c.Warriors[FactionId.WoodlandAlliance],
                c.Warriors[FactionId.KeepersInIron],
                c.HasWarlord,
                c.Buildings.Select(b => new BuildingView(b.Owner.ToString(), b.Type.ToString())).ToList(),
                c.Plots.Select(p =>
                    p.IsRevealed
                        ? new PlotView(p.Type.ToString(), IsRevealed: true, IsKnownToViewer: true)
                        : viewerCanSeeHiddenPlots
                            ? new PlotView(p.Type.ToString(), IsRevealed: false, IsKnownToViewer: true)
                            : new PlotView("Hidden", IsRevealed: false, IsKnownToViewer: false)).ToList(),
                c.Tokens.Count(t => t.Type == TokenType.Wood),
                c.Tokens.Any(t => t.Type == TokenType.Keep),
                c.Tokens.Any(t => t.Type == TokenType.Tunnel),
                c.Tokens.Any(t => t.Type == TokenType.Mob),
                c.Tokens.Any(t => t.Type == TokenType.Sympathy),
                c.Relics.Count,
                c.Items.Count,
                c.GetRuler()?.ToString()
            )).ToList(),
        state.MatchPhase == Root.Core.Enums.MatchPhase.InProgress,
        state.MatchPhase == Root.Core.Enums.MatchPhase.InProgress
            ? state.CurrentPhase.ToString()
            : "Daylight");

    /// <summary>
    /// Sinh khoá định danh toàn vẹn 100% mọi trường trong <see cref="BoardSnapshot"/> (không bỏ sót bất kỳ quân cờ,
    /// công trình, token, Plot ẩn/lộ, tàn tích, hầm hay pha ánh sáng nào) để chỉ gọi JS Interop khi bàn cờ 3D thực sự đổi.
    /// </summary>
    public static string BuildSnapshotKey(BoardSnapshot s)
    {
        var sb = new StringBuilder(512);
        sb.Append(s.MatchStarted ? '1' : '0').Append('|').Append(s.Phase);
        foreach (var c in s.Clearings)
        {
            sb.Append('#').Append(c.Id).Append(':')
              .Append(c.Cat).Append(',').Append(c.Eyrie).Append(',').Append(c.Duchy).Append(',')
              .Append(c.Hundreds).Append(',').Append(c.Corvid).Append(',').Append(c.Lizard).Append(',')
              .Append(c.Alliance).Append(',').Append(c.Keepers).Append(',')
              .Append(c.HasWarlord ? '1' : '0').Append(',').Append(c.Wood).Append(',')
              .Append(c.Keep ? '1' : '0').Append(c.Tunnel ? '1' : '0')
              .Append(c.Mob ? '1' : '0').Append(c.Sympathy ? '1' : '0').Append(',')
              .Append(c.RelicsCount).Append(',').Append(c.RuinItems).Append(',').Append(c.Ruler);

            foreach (var b in c.Buildings)
                sb.Append(";B:").Append(b.Owner).Append('/').Append(b.Type);
            foreach (var p in c.Plots)
                sb.Append(";P:").Append(p.Type).Append(p.IsRevealed ? 'R' : 'H').Append(p.IsKnownToViewer ? 'K' : 'U');
        }
        return sb.ToString();
    }
}
