using Root.Core.Enums;

namespace Root.Core.Models;

/// <summary>Trạng thái chung của mọi phe.</summary>
public abstract class FactionState
{
    public abstract FactionId Id { get; }
    public int VictoryPoints { get; set; }
    public List<Card> Hand { get; } = new();
    public int WarriorSupply { get; set; }
}

public sealed class MarquiseState : FactionState
{
    public const int ActionsPerTurn = 3;
    public const int BuildingsPerType = 6;

    public override FactionId Id => FactionId.MarquiseCat;

    /// <summary>Số công trình mỗi loại đã đặt trên bàn (dùng để tra bảng giá/điểm).</summary>
    public Dictionary<BuildingType, int> BuildingsPlaced { get; } = new()
    {
        { BuildingType.Sawmill, 0 }, { BuildingType.Workshop, 0 }, { BuildingType.Recruiter, 0 }
    };

    public int WoodSupply { get; set; } = 8;
    public int ActionsRemaining { get; set; }
    public bool RecruitedThisTurn { get; set; }

    /// <summary>Mèo "March": 1 hành động = tối đa 2 lần di chuyển. True khi còn 1 lần di chuyển miễn phí.</summary>
    public bool HasPendingMarchMove { get; set; }
}

public sealed class EyrieState : FactionState
{
    public const int MaxRoosts = 7;

    public override FactionId Id => FactionId.EyrieDynasty;

    public Dictionary<DecreeColumn, List<DecreeCard>> Decree { get; } =
        Enum.GetValues<DecreeColumn>().ToDictionary(c => c, _ => new List<DecreeCard>());

    public int RoostsPlaced { get; set; }

    // --- Birdsong ---
    public int CardsAddedThisTurn { get; set; }
    public int BirdCardsAddedThisTurn { get; set; }

    // --- Daylight: con trỏ giải quyết Decree (cột, vị trí lá trong cột) ---
    public DecreeColumn CursorColumn { get; set; }
    public int CursorIndex { get; set; }
    public bool DecreeCompleted { get; set; }

    public int BirdCardsInDecree => Decree.Values.Sum(col => col.Count(d => d.Card.Suit == Suit.Bird));

    public IEnumerable<DecreeCard> AllDecreeCards => Decree.Values.SelectMany(c => c);
}

/// <summary>Toàn bộ trạng thái ván đấu hiện tại.</summary>
public sealed class GameState
{
    public const int VictoryPointsToWin = 30;
    public const int HandLimit = 5;

    public Dictionary<int, Clearing> Clearings { get; }
    public Dictionary<FactionId, FactionState> Factions { get; } = new();
    public List<FactionId> TurnOrder { get; } = new();

    public FactionId CurrentTurn { get; set; }
    public TurnPhase CurrentPhase { get; set; } = TurnPhase.Birdsong;
    public int RoundNumber { get; set; } = 1;

    public List<Card> Deck { get; } = new();
    public List<Card> DiscardPile { get; } = new();

    public FactionId? Winner { get; set; }
    public bool IsGameOver => Winner.HasValue;

    public List<string> Log { get; } = new();

    public GameState(IEnumerable<Clearing> clearings)
    {
        Clearings = clearings.ToDictionary(c => c.Id);
    }

    public MarquiseState Marquise => (MarquiseState)Factions[FactionId.MarquiseCat];
    public EyrieState Eyrie => (EyrieState)Factions[FactionId.EyrieDynasty];
}
