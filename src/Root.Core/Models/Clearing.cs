using Root.Core.Enums;

namespace Root.Core.Models;

/// <summary>Thông tin 1 bãi trống (hoặc node đặc biệt The Burrow): chất, số ô xây, quân lính, công trình, token.</summary>
public class Clearing
{
    public const int BurrowId = 0;

    public int Id { get; init; }
    public Suit Suit { get; init; }
    public int BuildingSlots { get; init; }
    public List<int> ConnectedClearings { get; init; } = new();

    /// <summary>True nếu đây là Hang ngầm (The Burrow) ngoài bản đồ chính của Underground Duchy.</summary>
    public bool IsBurrow { get; init; }

    /// <summary>Toạ độ bố cục 2D (0..100) — chỉ là dữ liệu, không phụ thuộc engine vẽ.</summary>
    public double X { get; init; }
    public double Y { get; init; }

    /// <summary>Số lượng quân lính thường theo từng phe tại bãi trống này.</summary>
    public Dictionary<FactionId, int> Warriors { get; } =
        Enum.GetValues<FactionId>().ToDictionary(f => f, _ => 0);

    /// <summary>True nếu tướng lĩnh Warlord (Lord of the Hundreds) đang đứng tại bãi trống này.</summary>
    public bool HasWarlord { get; set; }

    /// <summary>Công trình đang có (tối đa bằng BuildingSlots).</summary>
    public List<Building> Buildings { get; } = new();

    public List<Token> Tokens { get; } = new();

    /// <summary>Trang bị nằm tại bãi trống (vd: phế tích Ruin), có thể bị Mob cướp khi Raze.</summary>
    public List<ItemType> Items { get; } = new();

    public static Clearing CreateBurrow() => new()
    {
        Id = BurrowId,
        Suit = Suit.Bird,
        BuildingSlots = 0,
        IsBurrow = true,
        X = -14,
        Y = 50
    };

    public int FreeSlots => BuildingSlots - Buildings.Count;

    /// <summary>Tổng số quân chiến đấu tại ô này (quân thường + Warlord nếu là Chuột Lửa).</summary>
    public int EffectiveWarriors(FactionId faction) =>
        Warriors[faction] + (faction == FactionId.LordOfTheHundreds && HasWarlord ? 1 : 0);

    public int CountBuildings(FactionId faction) => Buildings.Count(b => b.Owner == faction);

    public int CountTokens(FactionId faction, TokenType type) =>
        Tokens.Count(t => t.Owner == faction && t.Type == type);

    public bool HasToken(FactionId faction, TokenType type) =>
        Tokens.Any(t => t.Owner == faction && t.Type == type);

    public bool HasBuilding(BuildingType type) => Buildings.Any(b => b.Type == type);

    public bool HasBuilding(FactionId owner, BuildingType type) =>
        Buildings.Any(b => b.Owner == owner && b.Type == type);

    /// <summary>Hiện diện = quân lính hiệu lực (kể cả Warlord) + công trình (token KHÔNG tính).</summary>
    public int Presence(FactionId faction) => EffectiveWarriors(faction) + CountBuildings(faction);

    public bool HasAnyPiece(FactionId faction) =>
        EffectiveWarriors(faction) > 0 || CountBuildings(faction) > 0 || Tokens.Any(t => t.Owner == faction);

    /// <summary>
    /// Luật Root: phe có tổng (quân lính + công trình) lớn nhất kiểm soát (Rule) bãi trống.
    /// Hoà thì không ai kiểm soát — trừ phe Chim (Lords of the Forest) thắng khi hoà.
    /// Riêng Hang ngầm (The Burrow) luôn thuộc quyền kiểm soát tuyệt đối của Underground Duchy.
    /// </summary>
    public FactionId? GetRuler()
    {
        if (IsBurrow) return FactionId.UndergroundDuchy;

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
