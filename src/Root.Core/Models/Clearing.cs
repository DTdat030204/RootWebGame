using Root.Core.Enums;

namespace Root.Core.Models;

/// <summary>Thông tin 1 bãi trống: chất, số ô xây, quân lính, công trình, token.</summary>
public class Clearing
{
    public int Id { get; init; }
    public Suit Suit { get; init; }
    public int BuildingSlots { get; init; }
    public List<int> ConnectedClearings { get; init; } = new();

    /// <summary>Toạ độ bố cục 2D (0..100) — chỉ là dữ liệu, không phụ thuộc engine vẽ.</summary>
    public double X { get; init; }
    public double Y { get; init; }

    /// <summary>Số lượng quân lính theo từng phe tại bãi trống này.</summary>
    public Dictionary<FactionId, int> Warriors { get; } =
        Enum.GetValues<FactionId>().ToDictionary(f => f, _ => 0);

    /// <summary>Công trình đang có (tối đa bằng BuildingSlots).</summary>
    public List<Building> Buildings { get; } = new();

    public List<Token> Tokens { get; } = new();

    public int FreeSlots => BuildingSlots - Buildings.Count;

    public int CountBuildings(FactionId faction) => Buildings.Count(b => b.Owner == faction);

    public int CountTokens(FactionId faction, TokenType type) =>
        Tokens.Count(t => t.Owner == faction && t.Type == type);

    public bool HasBuilding(BuildingType type) => Buildings.Any(b => b.Type == type);

    /// <summary>Hiện diện = quân lính + công trình (token KHÔNG tính).</summary>
    public int Presence(FactionId faction) => Warriors[faction] + CountBuildings(faction);

    public bool HasAnyPiece(FactionId faction) =>
        Warriors[faction] > 0 || CountBuildings(faction) > 0 || Tokens.Any(t => t.Owner == faction);

    /// <summary>
    /// Luật Root: phe có tổng (quân lính + công trình) lớn nhất kiểm soát (Rule) bãi trống.
    /// Hoà thì không ai kiểm soát — trừ phe Chim (Lords of the Forest) thắng khi hoà.
    /// </summary>
    public FactionId? GetRuler()
    {
        int best = 0;
        var leaders = new List<FactionId>();
        foreach (var faction in Enum.GetValues<FactionId>())
        {
            int p = Presence(faction);
            if (p == 0) continue;
            if (p > best) { best = p; leaders.Clear(); leaders.Add(faction); }
            else if (p == best) leaders.Add(faction);
        }

        if (leaders.Count == 1) return leaders[0];
        if (leaders.Contains(FactionId.EyrieDynasty)) return FactionId.EyrieDynasty;
        return null;
    }
}
