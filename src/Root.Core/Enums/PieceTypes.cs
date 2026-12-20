namespace Root.Core.Enums;

/// <summary>Loại công trình chiếm 1 ô xây (building slot) trong bãi trống.</summary>
public enum BuildingType
{
    Sawmill,
    Workshop,
    Recruiter,
    Roost,
    Citadel,
    Market,
    Stronghold,
    Garden,
    Base,
    Waystation
}

/// <summary>Token không chiếm ô xây và không tính vào quyền kiểm soát (Rule).</summary>
public enum TokenType
{
    Wood,
    Keep,
    Tunnel,
    Mob,
    Sympathy
}

/// <summary>4 loại Plot (Âm mưu) của Tộc Quạ (Corvid Conspiracy).</summary>
public enum PlotType
{
    Bomb,
    Snare,
    Extortion,
    Raid
}

/// <summary>Trang bị có thể chế tạo (Craft) hoặc cướp vào Hoard của Chuột Lửa.</summary>
public enum ItemType
{
    Sword,
    Boot,
    Bag,
    Tea,
    Coin,
    Crossbow,
    Hammer
}

/// <summary>4 cột của Decree (Sắc lệnh) phe Chim, giải quyết từ trái sang phải.</summary>
public enum DecreeColumn { Recruit, Move, Battle, Build }

/// <summary>3 loại Di tích (Relics) của Lửng Mật (Keepers in Iron).</summary>
public enum RelicType { Tablet, Jewel, Idol }

/// <summary>3 cột trong Retinue của Lửng Mật (Keepers in Iron).</summary>
public enum RetinueColumn { Move, Battle, Delve }

/// <summary>4 vị Vua cầm quyền (Leaders) của Vương triều Chim (Eyrie Dynasties).</summary>
public enum EyrieLeader
{
    Builder = 0,
    Charismatic = 1,
    Commander = 2,
    Despot = 3
}

/// <summary>3 cấp bậc Hội đồng Bộ trưởng (Underground Duchy). Giá trị số = số lá bài cần lộ để Sway.</summary>
public enum MinisterRank
{
    Squire = 2,
    Noble = 3,
    Lord = 4
}

/// <summary>Danh sách 9 Bộ trưởng của Chuột Chũi chia theo 3 cấp bậc.</summary>
public enum MinisterId
{
    // Squires (2 cards, 1 VP)
    Foremole,
    Captain,
    Marshal,

    // Nobles (3 cards, 2 VP)
    Brigadier,
    Banker,
    Mayor,

    // Lords (4 cards, 3 VP)
    DuchessOfMud,
    BaronOfDirt,
    EarlOfStone
}

/// <summary>8 thẻ tâm lý (Moods) của Warlord phe Chuột Lửa (Lord of the Hundreds).</summary>
public enum MoodType
{
    Grandiose,
    Stubborn,
    Bitter,
    Lavish,
    Relentless,
    Rowdy,
    Wrathful,
    Jubilant
}

/// <summary>Hiệu ứng của các lá bài trong bộ bài chuẩn 50 lá (ngoài các lá chế tạo Trang bị).</summary>
public enum CardEffectType
{
    None = 0,
    Ambush,
    Armorers,
    Sappers,
    BrutalTactics,
    RoyalClaim,
    StandAndDeliver,
    TaxCollector,
    FavorOfTheFoxes,
    FavorOfTheRabbits,
    FavorOfTheMice,
    CommandWarren,
    BetterBurrowBank,
    Cobbler,
    ScoutingParty,
    Codebreakers
}
