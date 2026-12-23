using Root.Core.Enums;

namespace Root.Core.Models;

/// <summary>Loại thông báo hiển thị lá bài / thẻ Bộ trưởng công khai giữa màn hình (~2 giây) cho toàn bộ người chơi.</summary>
public enum PublicRevealKind
{
    CardPlayed = 0,
    CardRevealed = 1,
    CardCrafted = 2,
    MinisterActivated = 3,
    CardIncited = 4,
    LizardSacrifice = 5
}

public sealed record PublicRevealEntry(
    int Sequence,
    PublicRevealKind Kind,
    FactionId Faction,
    int? CardId,
    MinisterId? Minister,
    string Caption);

public enum FeedbackPopupKind
{
    VictoryPoints = 0,
    WoodProduced = 1,
    CardsDrawn = 2,
    LizardConvert = 3,
    WarriorsRecruited = 4
}

public sealed record BoardFeedbackPopup(
    int Sequence,
    FeedbackPopupKind Kind,
    FactionId Faction,
    int Amount,
    int? ClearingId,
    string Message,
    bool OnSawmill = false);

public sealed record PendingFieldHospitalPrompt(
    int Sequence,
    int ClearingId,
    Suit ClearingSuit,
    int WarriorsRemoved,
    int KeepClearingId);

public sealed record MoveAnimationEntry(
    int Sequence,
    FactionId Faction,
    int FromId,
    int ToId,
    int Count,
    bool IncludedWarlord);

/// <summary>Trạng thái chung của mọi phe.</summary>
public abstract class FactionState
{
    public abstract FactionId Id { get; }
    public int VictoryPoints { get; set; }
    public List<Card> Hand { get; } = new();
    public int WarriorSupply { get; set; }

    /// <summary>Trang bị phe này đã chế tạo được (hoặc giữ trên bảng phe).</summary>
    public List<ItemType> Items { get; } = new();

    /// <summary>Các lá bài kỹ năng vĩnh viễn đã chế tạo (Crafted Improvements) đang đặt trên bảng phe.</summary>
    public List<Card> CraftedCards { get; } = new();

    /// <summary>Các lá bài trong <see cref="CraftedCards"/> đã kích hoạt hiệu ứng trong lượt hiện tại.</summary>
    public HashSet<int> UsedCraftedCardIdsThisTurn { get; } = new();

    /// <summary>Các phe đối thủ bị lộ bài trong lượt này nhờ lá Codebreakers.</summary>
    public HashSet<FactionId> InspectedHandsThisTurn { get; } = new();

    public bool HasCraftedEffect(CardEffectType effect) => CraftedCards.Any(c => c.Effect == effect);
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

    /// <summary>Vị Vua Chim đang cầm quyền hiện tại (quyết định 2 Vizier, kỹ năng nội tại và giao diện/chân dung Tộc Chim).</summary>
    public EyrieLeader ActiveLeader { get; set; } = EyrieLeader.Builder;

    /// <summary>Các vị Vua đã từng cầm quyền trước đó (khi cả 4 đều đã dùng qua Turmoil thì làm mới lại).</summary>
    public HashSet<EyrieLeader> UsedLeaders { get; } = new();

    /// <summary>Đánh dấu Tộc Chim đang cần người chơi chọn Vua mới (đầu ván hoặc ngay sau khi Vỡ trận Turmoil).</summary>
    public bool NeedsLeaderSelection { get; set; }

    public int RoostsPlaced { get; set; }

    // --- Birdsong ---
    public int CardsAddedThisTurn { get; set; }
    public int BirdCardsAddedThisTurn { get; set; }

    // --- Daylight: con trỏ giải quyết Decree (cột hiện tại + tập chỉ số các lá đã giải quyết trong cột) ---
    public DecreeColumn CursorColumn { get; set; }
    public int CursorIndex { get; set; }
    public HashSet<int> ResolvedColumnIndices { get; } = new();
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

    /// <summary>Đếm số lần Price of Failure xảy ra để giao diện bật thông báo bãi nhiệm Bộ trưởng đồng bộ ở mọi client.</summary>
    public int PriceOfFailureCount { get; set; }
    public MinisterId? LastDismissedMinister { get; set; }
    public int LastPriceOfFailureVpLost { get; set; }

    public int TunnelsOnMap => MaxTunnels - TunnelSupply;
}

public sealed class HundredsState : FactionState
{
    public const int MaxStrongholds = 6;
    public const int MaxMobs = 5;
    public const int MaxHoardTrackCapacity = 4;

    public override FactionId Id => FactionId.LordOfTheHundreds;

    public int? WarlordClearingId { get; set; }
    public WarlordPiece Warlord => new(WarlordClearingId);

    public int StrongholdsPlaced { get; set; }
    public int MobSupply { get; set; } = MaxMobs;
    public int StrongholdSupply => Math.Max(0, MaxStrongholds - StrongholdsPlaced);

    /// <summary>Nhánh trang bị Command trên Hoard (Tea, Boot, Bag).</summary>
    public List<ItemType> CommandHoard { get; } = new();

    /// <summary>Nhánh trang bị Prowess trên Hoard (Sword, Crossbow, Hammer, Coin).</summary>
    public List<ItemType> ProwessHoard { get; } = new();

    /// <summary>Số hành động Command (1..4) dựa trên số trang bị trong dòng Command của Hoard.</summary>
    public int Command => Math.Clamp(1 + CommandHoard.Count, 1, 4);

    /// <summary>Sức tuyển quân Prowess (1..4) dựa trên số trang bị trong dòng Prowess của Hoard.</summary>
    public int Prowess => Math.Clamp(1 + ProwessHoard.Count, 1, 4);

    public bool CanAddAnyItemToHoard =>
        CommandHoard.Count < MaxHoardTrackCapacity || ProwessHoard.Count < MaxHoardTrackCapacity;

    public MoodType? ActiveMood { get; set; }
    public MoodType? PreviousMood { get; set; }
    public bool MoodChosenThisTurn { get; set; }

    /// <summary>Mood hiển thị đại diện cho chân dung Warlord trên giao diện (mới vào game mặc định là Stubborn).</summary>
    public MoodType DisplayMood => ActiveMood ?? PreviousMood ?? MoodType.Stubborn;

    public int CommandActionsRemaining { get; set; }
    public int WarlordActionsRemaining { get; set; }

    /// <summary>Thông tin lần quay xúc xắc Mob Die gần nhất (Hình 6) để đồng bộ hiển thị ở mọi người chơi.</summary>
    public int MobDieRollSequence { get; set; }
    public Suit? LastMobDieSuit { get; set; }
    public int? LastMobDiePlacedClearingId { get; set; }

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

public sealed class CorvidState : FactionState
{
    public const int ActionsPerTurn = 3;
    public const int PlotsPerType = 2;

    public override FactionId Id => FactionId.CorvidConspiracy;

    /// <summary>Kho chứa 8 Plot token (mỗi loại Bomb, Snare, Extortion, Raid có 2 token).</summary>
    public Dictionary<PlotType, int> PlotSupply { get; } =
        Enum.GetValues<PlotType>().ToDictionary(p => p, _ => PlotsPerType);

    public int ActionsRemaining { get; set; }
    public int PlotsPlacedThisTurn { get; set; }
    public bool RecruitedThisTurn { get; set; }
    public bool ExertedThisTurn { get; set; }
}

public sealed class LizardState : FactionState
{
    public const int MaxGardensPerSuit = 5;

    public override FactionId Id => FactionId.LizardCult;

    /// <summary>Số công trình Garden đã xây theo từng chất (Fox, Rabbit, Mouse).</summary>
    public Dictionary<Suit, int> GardensPlaced { get; } = new()
    {
        { Suit.Fox, 0 },
        { Suit.Rabbit, 0 },
        { Suit.Mouse, 0 }
    };

    /// <summary>Chất Kẻ Bị Ruồng Bỏ (Outcast) hiện tại của Tộc Thằn Lằn.</summary>
    public Suit OutcastSuit { get; set; } = Suit.Fox;

    /// <summary>True sau khi người chơi chọn chất Outcast khởi đầu (Hình 5).</summary>
    public bool InitialOutcastChosen { get; set; }

    /// <summary>True nếu Outcast hiện đang ở trạng thái Hated Outcast (giảm 1 Acolyte cho mọi Conspiracy).</summary>
    public bool IsHatedOutcast { get; set; }

    public Suit? HatedOutcastSuit => IsHatedOutcast ? OutcastSuit : null;

    /// <summary>Số tín đồ tử đạo (Acolytes) dùng để thực thi các nghi thức Crusade / Convert / Sanctify.</summary>
    public int Acolytes { get; set; }

    /// <summary>Chồng bài Tử Sĩ (Lost Souls) dùng để tính OutcastSuit vào đầu lượt kế tiếp.</summary>
    public List<Card> LostSouls { get; } = new();

    /// <summary>Các lá bài đã lộ (Reveal) trong lượt hiện tại để thực hiện Ritual — trả về tay ở Evening.</summary>
    public HashSet<int> RevealedCardIds { get; } = new();

    /// <summary>Các chất Garden đã ghi điểm (Score Gardens) trong lượt hiện tại (mỗi chất tối đa 1 lần/lượt).</summary>
    public HashSet<Suit> ScoredSuitsThisTurn { get; } = new();
}

public sealed class AllianceState : FactionState
{
    public const int MaxSympathy = 10;
    public static readonly int[] SympathyVpTrack = { 0, 1, 1, 1, 2, 2, 3, 4, 4, 4 };

    public override FactionId Id => FactionId.WoodlandAlliance;

    /// <summary>Chồng bài Ủng hộ (Supporters) để Revolt và Spread Sympathy.</summary>
    public List<Card> Supporters { get; } = new();

    /// <summary>Số token Sympathy còn trong kho (tối đa 10).</summary>
    public int SympathySupply { get; set; } = MaxSympathy;

    public int SympathyPlaced => MaxSympathy - SympathySupply;

    /// <summary>3 Căn cứ (Base) theo từng chất (Fox, Rabbit, Mouse).</summary>
    public Dictionary<Suit, bool> BasesPlaced { get; } = new()
    {
        { Suit.Fox, false },
        { Suit.Rabbit, false },
        { Suit.Mouse, false }
    };

    public int BasesPlacedCount => BasesPlaced.Values.Count(v => v);

    /// <summary>Số Sĩ quan (Officers) — quy định số lượt Military Operations ở pha Evening.</summary>
    public int Officers { get; set; }

    public int OperationsRemaining { get; set; }

    public int SupporterLimit => BasesPlacedCount > 0 ? int.MaxValue : 5;

    public int NextSympathyCost => SympathyPlaced switch
    {
        < 3 => 1,
        < 6 => 2,
        _ => 3
    };
}

public sealed class KeepersState : FactionState
{
    public const int MaxRetinueSize = 10;
    public const int MaxCardsAddedPerEvening = 3;

    public override FactionId Id => FactionId.KeepersInIron;

    /// <summary>3 Trạm tiền đồn (Waystation) theo từng chất (Fox, Rabbit, Mouse).</summary>
    public Dictionary<Suit, bool> WaystationsPlaced { get; } = new()
    {
        { Suit.Fox, false },
        { Suit.Rabbit, false },
        { Suit.Mouse, false }
    };

    public int WaystationsPlacedCount => WaystationsPlaced.Values.Count(v => v);

    /// <summary>Hộ vệ (Retinue) gồm 3 cột: Move, Battle, Delve (tương tự Decree của Chim).</summary>
    public Dictionary<RetinueColumn, List<DecreeCard>> Retinue { get; } = new()
    {
        { RetinueColumn.Move, new() },
        { RetinueColumn.Battle, new() },
        { RetinueColumn.Delve, new() }
    };

    public RetinueColumn CursorColumn { get; set; } = RetinueColumn.Move;
    public int CursorIndex { get; set; }
    public bool RetinueCompleted { get; set; }

    /// <summary>Các Di tích (Relics) đã thu hồi thành công về bảng cá nhân để tính điểm.</summary>
    public List<RelicPiece> RecoveredRelics { get; } = new();

    public int CardsAddedToRetinueThisTurn { get; set; }
    public bool RecruitedThisTurn { get; set; }

    public int RetinueTotalCount => Retinue.Values.Sum(l => l.Count);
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
    /// Ánh xạ Phe → Số ghế Người chơi (1..N), hỗ trợ mỗi người điều khiển 1 hoặc nhiều phe.
    /// </summary>
    public Dictionary<FactionId, int> FactionControllers { get; } = new();

    /// <summary>
    /// Trong phòng chơi nhiều người: ánh xạ Số ghế Người chơi (1..N) → PlayerId sở hữu ghế đó.
    /// </summary>
    public Dictionary<int, string> SeatOwners { get; } = new();

    /// <summary>Tên hiển thị của từng PlayerId đang tham gia phiên phòng chơi.</summary>
    public Dictionary<string, string> PlayerNames { get; } = new();

    /// <summary>PlayerId của chủ phòng (null nếu đang chơi chế độ Local Hot-Seat trên 1 máy).</summary>
    public string? HostPlayerId { get; set; }

    /// <summary>Số lượng trang bị tối đa trong kho chế tạo chung trên bàn cờ theo luật chuẩn Root (tổng 12 trang bị: Crossbow &amp; Hammer mỗi loại 1, các loại còn lại mỗi loại 2).</summary>
    public static int GetInitialItemSupply(ItemType item) =>
        item is ItemType.Crossbow or ItemType.Hammer ? 1 : 2;

    public static Dictionary<ItemType, int> CreateDefaultItemSupply() =>
        Enum.GetValues<ItemType>().ToDictionary(i => i, GetInitialItemSupply);

    /// <summary>Kho trang bị chung trên bàn cờ phục vụ hành động Craft (hết item nào thì không phe nào được craft thêm item đó).</summary>
    public Dictionary<ItemType, int> ItemSupply { get; } = CreateDefaultItemSupply();

    /// <summary>Các bãi trống đã dùng để Craft trong lượt hiện tại (reset mỗi lượt).</summary>
    public HashSet<int> CraftedClearingsThisTurn { get; } = new();

    /// <summary>Số xưởng/công trình chế tạo đã tiêu thụ tại từng bãi trống trong lượt hiện tại.</summary>
    public Dictionary<int, int> CraftedPiecesUsedThisTurn { get; } = new();

    /// <summary>Hạt giống xáo bài (Deck Seed) tất định để đồng bộ chia bài giữa mọi người chơi trong phòng.</summary>
    public int DeckSeed { get; set; }

    public FactionId CurrentTurn { get; set; }
    public TurnPhase CurrentPhase { get; set; } = TurnPhase.Birdsong;
    public TurnSubStep CurrentSubStep { get; set; } = TurnSubStep.Main;
    public int CraftsPerformedThisTurn { get; set; }
    public MatchPhase MatchPhase { get; set; } = MatchPhase.InProgress;

    public bool IsInCraftWindow =>
        ManualPhaseFlow
            ? CurrentSubStep == TurnSubStep.CraftWindow
            : CurrentPhase == TurnPhase.Daylight;

    /// <summary>
    /// Bật luồng pha thủ công (dùng cho giao diện chơi thật):
    /// - Birdsong luôn dừng lại (hiệu ứng tự động như Sawmill sinh gỗ vẫn chạy) cho tới khi người chơi bấm "Sang Daylight".
    /// - Kết thúc Daylight chỉ chuyển sang Evening (rút bài, ghi điểm) và dừng lại; bấm thêm 1 lần nữa mới qua lượt phe kế tiếp.
    /// Tắt (mặc định) thì giữ hành vi tự động cũ để các bài test nhanh không bị ảnh hưởng.
    /// </summary>
    public bool ManualPhaseFlow { get; set; }

    /// <summary>Bộ đếm định danh tăng dần cho từng trận đánh trong ván (giúp UI biết khi nào có trận mới để phát hiệu ứng xúc xắc).</summary>
    public int CombatSequenceId { get; set; }

    /// <summary>Trận đánh đang tạm dừng chờ phe Thủ hoặc phe Công chọn thẻ phản ứng (Ambush! / Counter-Ambush / Brutal Tactics / Armorers / Sappers).</summary>
    public CombatSessionState? PendingCombat { get; set; }

    /// <summary>Bản chụp chi tiết của trận đánh hiện tại hoặc vừa kết thúc để giao diện Combat VS hiển thị đầy đủ.</summary>
    public CombatSessionState? LastCombat { get; set; }

    /// <summary>Lời nhắc Bệnh viện dã chiến (Field Hospitals) khi Mèo mất quân ở 1 ô đất và có bài khớp chất để cứu quân về Keep.</summary>
    public int FieldHospitalSequence { get; set; }
    public PendingFieldHospitalPrompt? PendingFieldHospital { get; set; }

    /// <summary>Hàng đợi hiệu ứng di chuyển quân trên bản đồ 3D.</summary>
    public int MoveAnimationSequence { get; set; }
    public List<MoveAnimationEntry> RecentMoveAnimations { get; } = new();

    public void RecordMoveAnimation(FactionId faction, int fromId, int toId, int count, bool includedWarlord)
    {
        RecentMoveAnimations.Add(new MoveAnimationEntry(++MoveAnimationSequence, faction, fromId, toId, count, includedWarlord));
        if (RecentMoveAnimations.Count > 12)
            RecentMoveAnimations.RemoveAt(0);
    }

    /// <summary>Bộ đếm tăng dần và thông tin lá bài / Bộ trưởng vừa được dùng công khai để mọi client hiện nổi ~2 giây.</summary>
    public int PublicRevealSequence { get; set; }
    public PublicRevealEntry? LastPublicReveal { get; set; }

    public PublicRevealEntry AnnouncePublicCard(FactionId faction, Card card, PublicRevealKind kind, string caption)
    {
        var entry = new PublicRevealEntry(++PublicRevealSequence, kind, faction, card.Id, null, caption);
        LastPublicReveal = entry;
        return entry;
    }

    public PublicRevealEntry AnnouncePublicMinister(FactionId faction, MinisterId minister, string caption)
    {
        var entry = new PublicRevealEntry(++PublicRevealSequence, PublicRevealKind.MinisterActivated, faction, null, minister, caption);
        LastPublicReveal = entry;
        return entry;
    }

    /// <summary>Hàng đợi thông báo nổi (+VP vòng nguyệt quế, +Gỗ trên Sawmill, +Bài rút) đồng bộ tất định cho mọi client.</summary>
    public int FeedbackPopupSequence { get; set; }
    public List<BoardFeedbackPopup> RecentFeedbackPopups { get; } = new();

    public BoardFeedbackPopup RecordFeedbackPopup(
        FeedbackPopupKind kind,
        FactionId faction,
        int amount,
        string message,
        int? clearingId = null,
        bool onSawmill = false)
    {
        var entry = new BoardFeedbackPopup(
            ++FeedbackPopupSequence,
            kind,
            faction,
            amount,
            clearingId,
            message,
            onSawmill);
        RecentFeedbackPopups.Add(entry);
        if (RecentFeedbackPopups.Count > 24)
            RecentFeedbackPopups.RemoveAt(0);
        return entry;
    }

    public SetupState Setup { get; } = new();
    public int RoundNumber { get; set; } = 1;

    public List<Card> Deck { get; } = new();
    public List<Card> DiscardPile { get; } = new();

    public FactionId? Winner { get; set; }
    public bool IsGameOver => Winner.HasValue || MatchPhase == MatchPhase.GameOver;

    public List<string> Log { get; } = new();

    public GameState(IEnumerable<Clearing> clearings)
    {
        Clearings = clearings.ToDictionary(c => c.Id);
    }

    /// <summary>
    /// Bỏ 1 lá bài: nếu ván đấu có mặt Lizard Cult thì bài đi vào chồng LostSouls trước khi xả sang DiscardPile ở Birdsong;
    /// ngược lại đi thẳng vào DiscardPile.
    /// </summary>
    public void DiscardCard(Card card)
    {
        if (TurnOrder.Contains(FactionId.LizardCult) &&
            Factions.TryGetValue(FactionId.LizardCult, out var fs) &&
            fs is LizardState lizard)
        {
            lizard.LostSouls.Add(card);
        }
        else
        {
            DiscardPile.Add(card);
        }
    }

    public int GetControllingPlayer(FactionId faction) =>
        FactionControllers.TryGetValue(faction, out int p) ? p : ((int)faction % 2) + 1;

    public string? GetFactionOwnerPlayerId(FactionId faction) =>
        SeatOwners.TryGetValue(GetControllingPlayer(faction), out var owner) ? owner : null;

    /// <summary>
    /// Kiểm tra một PlayerId có quyền điều khiển <paramref name="faction"/> không.
    /// Ở chế độ Local Hot-Seat (HostPlayerId == null và chưa gán SeatOwners) thì cho phép điều khiển trên cùng máy.
    /// </summary>
    public bool CanPlayerControlFaction(string playerId, FactionId faction)
    {
        if (string.IsNullOrWhiteSpace(playerId)) return false;
        if (HostPlayerId is null && SeatOwners.Count == 0) return true;
        return GetFactionOwnerPlayerId(faction) == playerId;
    }

    public string GetSeatDisplayLabel(int playerNumber)
    {
        if (SeatOwners.TryGetValue(playerNumber, out var ownerId) &&
            PlayerNames.TryGetValue(ownerId, out var name) &&
            !string.IsNullOrWhiteSpace(name))
        {
            return $"P{playerNumber} ({name})";
        }
        return $"Người chơi {playerNumber}";
    }

    /// <summary>
    /// Mã băm tất định (FNV-1a) phản ánh toàn bộ trạng thái bộ bài chung, bài bỏ, bài trên tay từng phe và điểm số.
    /// Dùng để kiểm chứng đồng bộ chia bài/rút bài tuyệt đối giữa Host và tất cả người chơi trong phòng.
    /// </summary>
    public int ComputeCardSyncHash()
    {
        unchecked
        {
            uint hash = 2166136261u;
            void Mix(int v)
            {
                hash ^= (uint)v;
                hash *= 16777619u;
            }

            Mix((int)MatchPhase);
            Mix(RoundNumber);
            Mix((int)CurrentTurn);
            Mix((int)CurrentPhase);
            Mix((int)CurrentSubStep);

            Mix(Deck.Count);
            foreach (var c in Deck) Mix(c.Id);

            Mix(DiscardPile.Count);
            foreach (var c in DiscardPile) Mix(c.Id);

            foreach (var f in TurnOrder)
            {
                if (!Factions.TryGetValue(f, out var fs)) continue;
                Mix((int)f);
                Mix(fs.VictoryPoints);
                Mix(fs.Hand.Count);
                foreach (var c in fs.Hand) Mix(c.Id);
                Mix(fs.CraftedCards.Count);
                foreach (var c in fs.CraftedCards) Mix(c.Id);
                Mix(fs.Items.Count);
                foreach (var it in fs.Items) Mix((int)it);
            }

            foreach (var it in Enum.GetValues<ItemType>())
            {
                Mix((int)it);
                Mix(ItemSupply.GetValueOrDefault(it, 0));
            }

            return (int)hash;
        }
    }

    public MarquiseState Marquise => (MarquiseState)Factions[FactionId.MarquiseCat];
    public EyrieState Eyrie => (EyrieState)Factions[FactionId.EyrieDynasty];
    public DuchyState Duchy => (DuchyState)Factions[FactionId.UndergroundDuchy];
    public HundredsState Hundreds => (HundredsState)Factions[FactionId.LordOfTheHundreds];
    public CorvidState Corvid => (CorvidState)Factions[FactionId.CorvidConspiracy];
    public LizardState Lizard => (LizardState)Factions[FactionId.LizardCult];
    public AllianceState Alliance => (AllianceState)Factions[FactionId.WoodlandAlliance];
    public KeepersState Keepers => (KeepersState)Factions[FactionId.KeepersInIron];
}
