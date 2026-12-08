using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Tests.Fixtures;

/// <summary>Tạo nhanh bản đồ giả lập để chạy test trong ~1ms.</summary>
public static class TestMapFactory
{
    /// <summary>
    /// Bản đồ thẳng hàng: 1 (Fox) — 2 (Rabbit) — 3 (Mouse) — 4 (Fox). Mỗi bãi có 2 ô xây.
    /// </summary>
    public static List<Clearing> Line(int length = 4, int slots = 2)
    {
        var suits = new[] { Suit.Fox, Suit.Rabbit, Suit.Mouse };
        return Enumerable.Range(1, length).Select(id => new Clearing
        {
            Id = id,
            Suit = suits[(id - 1) % 3],
            BuildingSlots = slots,
            ConnectedClearings = new[] { id - 1, id + 1 }.Where(n => n >= 1 && n <= length).ToList()
        }).ToList();
    }

    public static Clearing Get(this IEnumerable<Clearing> clearings, int id) => clearings.Single(c => c.Id == id);

    public static Clearing With(this Clearing c, FactionId faction, int warriors = 0, params BuildingType[] buildings)
    {
        c.Warriors[faction] += warriors;
        foreach (var b in buildings) c.Buildings.Add(new Building(faction, b));
        return c;
    }

    public static Clearing WithWood(this Clearing c, int count)
    {
        for (int i = 0; i < count; i++) c.Tokens.Add(new Token(FactionId.MarquiseCat, TokenType.Wood));
        return c;
    }

    public static Clearing WithToken(this Clearing c, FactionId owner, TokenType type, int count = 1)
    {
        for (int i = 0; i < count; i++) c.Tokens.Add(new Token(owner, type));
        return c;
    }

    public static Clearing WithPlot(this Clearing c, PlotType type, bool isRevealed = false)
    {
        c.Plots.Add(new PlotToken(type, isRevealed));
        return c;
    }

    /// <summary>Engine với Mèo đi trước (Birdsong tự động → đang ở Daylight).</summary>
    public static GameEngine CatEngine(List<Clearing> map, params (int, int)[] dice) =>
        new(map, FactionId.MarquiseCat, dice.Length > 0 ? new Rules.FixedDiceRoller(dice) : null, seed: 42);

    /// <summary>Engine với Chim đi trước (đang ở Birdsong, chờ thêm bài vào Decree).</summary>
    public static GameEngine EyrieEngine(List<Clearing> map, params (int, int)[] dice) =>
        new(map, FactionId.EyrieDynasty, dice.Length > 0 ? new Rules.FixedDiceRoller(dice) : null, seed: 42);

    /// <summary>Engine với Chuột Chũi đi trước (Gather Forces ở Birdsong tự động → đang ở Daylight).</summary>
    public static GameEngine DuchyEngine(List<Clearing> map, params (int, int)[] dice) =>
        new(map, FactionId.UndergroundDuchy, dice.Length > 0 ? new Rules.FixedDiceRoller(dice) : null, seed: 42,
            activeFactions: new[] { FactionId.UndergroundDuchy, FactionId.MarquiseCat });

    /// <summary>Engine với Chuột Lửa đi trước (đang ở Birdsong, chờ chọn Mood).</summary>
    public static GameEngine HundredsEngine(List<Clearing> map, params (int, int)[] dice) =>
        new(map, FactionId.LordOfTheHundreds, dice.Length > 0 ? new Rules.FixedDiceRoller(dice) : null, seed: 42,
            activeFactions: new[] { FactionId.LordOfTheHundreds, FactionId.MarquiseCat, FactionId.UndergroundDuchy });

    /// <summary>Engine với Tộc Quạ đi trước (Birdsong tự động → đang ở Daylight).</summary>
    public static GameEngine CorvidEngine(List<Clearing> map, params (int, int)[] dice) =>
        new(map, FactionId.CorvidConspiracy, dice.Length > 0 ? new Rules.FixedDiceRoller(dice) : null, seed: 42,
            activeFactions: new[] { FactionId.CorvidConspiracy, FactionId.MarquiseCat });

    /// <summary>Engine với Tộc Thằn Lằn đi trước (Birdsong cập nhật Outcast tự động → đang ở Daylight).</summary>
    public static GameEngine LizardEngine(List<Clearing> map, params (int, int)[] dice) =>
        new(map, FactionId.LizardCult, dice.Length > 0 ? new Rules.FixedDiceRoller(dice) : null, seed: 42,
            activeFactions: new[] { FactionId.LizardCult, FactionId.MarquiseCat });
}
