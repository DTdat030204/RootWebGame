using Root.Core.Enums;

namespace Root.Core.Models;

/// <summary>Trạng thái chung của mọi phe.</summary>
public abstract class FactionState
{
    public abstract FactionId Id { get; }
    public int VictoryPoints { get; set; }
    public List<Card> Hand { get; } = new();
    public int WarriorSupply { get; set; }

    /// <summary>Trang bị phe này đã chế tạo được (hoặc giữ trên bảng phe).</summary>
    public List<ItemType> Items { get; } = new();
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

public sealed class DuchyState : FactionState
{
    public const int BaseAssemblyActions = 2;
    public const int MaxBuildingsPerType = 3;
    public const int MaxTunnels = 3;

    public override FactionId Id => FactionId.UndergroundDuchy;

    public Dictionary<BuildingType, int> BuildingsPlaced { get; } = new()
    {
        { BuildingType.Citadel, 0 },
        { BuildingType.Market, 0 }
    };

    public int TunnelSupply { get; set; } = MaxTunnels;

    /// <summary>Số vương miện (Crowns) còn lại cho từng bậc Bộ trưởng.</summary>
    public Dictionary<MinisterRank, int> CrownsRemaining { get; } = new()
    {
        { MinisterRank.Squire, 3 },
        { MinisterRank.Noble, 3 },
        { MinisterRank.Lord, 3 }
    };

    /// <summary>Các Bộ trưởng đang được lật (Swayed) trong Hội đồng.</summary>
    public List<MinisterId> SwayedMinisters { get; } = new();

    /// <summary>Các Bộ trưởng đã sử dụng kỹ năng trong lượt hiện tại.</summary>
    public HashSet<MinisterId> ExhaustedMinisters { get; } = new();

    /// <summary>Các lá bài đã lộ (Reveal) trong lượt hiện tại — được trả lại về tay ở Evening.</summary>
    public HashSet<int> RevealedCardIds { get; } = new();

    /// <summary>Các bãi trống đã kích hoạt công trình để Craft trong lượt này.</summary>
    public HashSet<int> CraftedClearingIds { get; } = new();

    public int ActionsRemaining { get; set; }
    public int FreeMoves { get; set; }
    public int FreeBattles { get; set; }
    public int FreeBuilds { get; set; }
    public bool SwayedThisTurn { get; set; }

    public int TunnelsOnMap => MaxTunnels - TunnelSupply;
}

public sealed class HundredsState : FactionState
{
    public const int MaxStrongholds = 4;
    public const int MaxMobs = 5;
    public const int MaxHoardTrackCapacity = 4;

    public override FactionId Id => FactionId.LordOfTheHundreds;

    public int? WarlordClearingId { get; set; }
    public WarlordPiece Warlord => new(WarlordClearingId);

    public int StrongholdsPlaced { get; set; }
    public int MobSupply { get; set; } = MaxMobs;

    /// <summary>Nhánh trang bị Command trên Hoard (Tea, Boot, Bag).</summary>
    public List<ItemType> CommandHoard { get; } = new();

    /// <summary>Nhánh trang bị Prowess trên Hoard (Sword, Crossbow, Hammer, Coin).</summary>
    public List<ItemType> ProwessHoard { get; } = new();

    /// <summary>Số hành động Command (1..4) tỷ lệ thuận với số Item trong CommandHoard.</summary>
    public int Command => Math.Clamp(1 + CommandHoard.Count, 1, 4);

    /// <summary>Sức tuyển quân Prowess (1..4) tỷ lệ thuận với số Item trong ProwessHoard.</summary>
    public int Prowess => Math.Clamp(1 + ProwessHoard.Count, 1, 4);

    public MoodType? ActiveMood { get; set; }
    public MoodType? PreviousMood { get; set; }
    public bool MoodChosenThisTurn { get; set; }

    public int CommandActionsRemaining { get; set; }
    public int WarlordActionsRemaining { get; set; }

    public static bool IsCommandItem(ItemType item) =>
        item is ItemType.Tea or ItemType.Boot or ItemType.Bag;

    public bool AddItemToHoard(ItemType item)
    {
        var primary = IsCommandItem(item) ? CommandHoard : ProwessHoard;
        var secondary = IsCommandItem(item) ? ProwessHoard : CommandHoard;

        if (primary.Count < MaxHoardTrackCapacity)
        {
            primary.Add(item);
            Items.Add(item);
            return true;
        }
        if (secondary.Count < MaxHoardTrackCapacity)
        {
            secondary.Add(item);
            Items.Add(item);
            return true;
        }
        return false;
    }
}

/// <summary>Toàn bộ trạng thái ván đấu hiện tại.</summary>
public sealed class GameState
{
    public const int VictoryPointsToWin = 30;
    public const int HandLimit = 5;

    public Dictionary<int, Clearing> Clearings { get; }

    /// <summary>Node đặc biệt ngoài bản đồ chính: Hang ngầm (The Burrow) của Underground Duchy.</summary>
    public Clearing Burrow { get; } = Clearing.CreateBurrow();

    public Dictionary<FactionId, FactionState> Factions { get; } = new();
    public List<FactionId> TurnOrder { get; } = new();

    /// <summary>
    /// Ánh xạ Phe → Người chơi (1 hoặc 2), hỗ trợ chế độ 2 người chơi mỗi người điều khiển 2 phe.
    /// </summary>
    public Dictionary<FactionId, int> FactionControllers { get; } = new();

    /// <summary>Kho trang bị chung trên bàn cờ phục vụ hành động Craft.</summary>
    public Dictionary<ItemType, int> ItemSupply { get; } =
        Enum.GetValues<ItemType>().ToDictionary(i => i, _ => 2);

    /// <summary>Các bãi trống đã dùng để Craft trong lượt hiện tại (reset mỗi lượt).</summary>
    public HashSet<int> CraftedClearingsThisTurn { get; } = new();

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

    public int GetControllingPlayer(FactionId faction) =>
        FactionControllers.TryGetValue(faction, out int p) ? p : ((int)faction % 2) + 1;

    public MarquiseState Marquise => (MarquiseState)Factions[FactionId.MarquiseCat];
    public EyrieState Eyrie => (EyrieState)Factions[FactionId.EyrieDynasty];
    public DuchyState Duchy => (DuchyState)Factions[FactionId.UndergroundDuchy];
    public HundredsState Hundreds => (HundredsState)Factions[FactionId.LordOfTheHundreds];
}
