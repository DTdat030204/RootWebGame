using Root.Core.Enums;

namespace Root.Core.Models;

/// <summary>
/// Các bước trong một trận giao tranh theo đúng luật Root (hỗ trợ tạm dừng phản ứng Ambush!, Counter-Ambush &amp; lá bài Craft chiến đấu).
/// </summary>
public enum CombatStage
{
    /// <summary>Phe Thủ có lá Ambush! khớp chất bãi trống (và phe Công không có Scouting Party) — chờ phe Thủ chọn dùng hoặc bỏ qua.</summary>
    DefenderAmbush = 0,

    /// <summary>Phe Thủ vừa tung Ambush!, nhưng phe Công cũng có lá Ambush! khớp chất trên tay — chờ phe Công chọn Phản phục kích (Foil) hoặc chịu 2 Hit.</summary>
    AttackerCounterAmbush = 1,

    /// <summary>Đã tung 2 xúc xắc (0..3) — chờ phe Công quyết định bật Brutal Tactics (+1 Hit, địch +1 VP) hoặc bỏ Armorers chặn sát thương xúc xắc.</summary>
    AttackerModifiers = 2,

    /// <summary>Đã tung 2 xúc xắc (0..3) — chờ phe Thủ quyết định bỏ Sappers (+1 Hit thủ) hoặc bỏ Armorers chặn sát thương xúc xắc.</summary>
    DefenderModifiers = 3,

    /// <summary>Trận đánh đã giải quyết xong toàn bộ sát thương và cộng điểm VP.</summary>
    Resolved = 4,

    /// <summary>Đầu trận đánh của Chuột Lửa (Looters — Hình 5): Phe Thủ đang có trang bị, chờ Chuột Lửa chọn Yes (không gây Hit xúc xắc để cướp 1 trang bị nếu kiểm soát bãi sau trận) hoặc No.</summary>
    AttackerDeclareLooters = 5
}

/// <summary>
/// Một dòng hiệu ứng cộng/trừ sát thương hiển thị minh bạch trên giao diện Combat (Defenseless, Ambush, Brutal Tactics, Embedded Agents, Mood, v.v.).
/// </summary>
public sealed record CombatModifierTag(
    string Code,
    string Label,
    int DeltaHits,
    bool AppliesToAttackerOutput);

/// <summary>
/// Bản chụp đầy đủ của một trận giao tranh (đang chờ phản ứng hoặc vừa kết thúc) để UI render màn hình VS / Xúc xắc / Thanh gươm / Defenseless!
/// mà không cần tính lại bất kỳ luật nào ở tầng giao diện.
/// </summary>
public sealed class CombatSessionState
{
    public int BattleId { get; init; }
    public int ClearingId { get; init; }
    public Suit ClearingSuit { get; init; }
    public FactionId Attacker { get; init; }
    public FactionId Defender { get; init; }

    public CombatStage Stage { get; set; } = CombatStage.Resolved;
    public FactionId? AwaitingFaction { get; set; }

    /// <summary>Số lính hiệu dụng ban đầu lúc mở giao tranh (trước khi Ambush nổ).</summary>
    public int AttackerWarriorsInitial { get; init; }
    public int DefenderWarriorsInitial { get; init; }

    /// <summary>Số lính thực tế bước vào pha tung xúc xắc (sau khi trừ hao nếu bị Ambush).</summary>
    public int AttackerWarriorsAtRoll { get; set; }
    public int DefenderWarriorsAtRoll { get; set; }

    /// <summary>Trần giới hạn sát thương xúc xắc (mặc định = số lính trên sân; mở rộng cho Vagabond = số kiếm lành).</summary>
    public int AttackerRollCap { get; set; }
    public int DefenderRollCap { get; set; }

    /// <summary>Phe Thủ không có quân lính nào tại bãi trống (0 quân) ⇒ phe Công được +1 Hit (Defenseless!).</summary>
    public bool IsDefenseless { get; set; }

    public bool AttackerHasScoutingParty { get; init; }
    public string? DefenderAmbushCardName { get; set; }
    public string? AttackerCounterAmbushCardName { get; set; }
    public bool AmbushFoiled { get; set; }
    public int AmbushHitsOnAttacker { get; set; }
    public int AmbushDefenderVpScored { get; set; }

    public bool DiceRolled { get; set; }
    public int RollHigh { get; set; }
    public int RollLow { get; set; }

    /// <summary>Mặt xúc xắc được chia cho phe Công &amp; phe Thủ (mặc định Công lấy cao, Thủ lấy thấp; hỗ trợ đảo xúc xắc Guerrilla Warfare cho phe mới).</summary>
    public int AttackerDie { get; set; }
    public int DefenderDie { get; set; }

    /// <summary>Sát thương cơ bản từ xúc xắc sau khi kẹp trần theo số quân trên sân: min(Die, Warriors).</summary>
    public int AttackerRolledHits { get; set; }
    public int DefenderRolledHits { get; set; }

    /// <summary>Tổng điểm cộng/trừ phụ ngoài xúc xắc (Defenseless +1, Brutal Tactics +1, Sappers +1, Embedded Agents +1, Armorers, Stubborn...).</summary>
    public int AttackerExtraHits { get; set; }
    public int DefenderExtraHits { get; set; }

    /// <summary>Tổng sát thương cuối cùng trong pha đọ xúc xắc (hiển thị hai bên Thanh Gươm).</summary>
    public int FinalHitsOnDefender { get; set; }
    public int FinalHitsOnAttacker { get; set; }

    /// <summary>Tổng sát thương phe Công phải nhận tính cả 2 Hit Phục kích đầu trận (nếu có).</summary>
    public int TotalHitsTakenByAttacker => FinalHitsOnAttacker + AmbushHitsOnAttacker;

    public int AttackerVpScored { get; set; }
    public int DefenderVpScored { get; set; }

    // Các tuỳ chọn thẻ bài chiến đấu & Looters đã chốt giữa các bước
    public bool UseBrutalTactics { get; set; }
    public bool AttackerDiscardArmorers { get; set; }
    public bool DefenderDiscardArmorers { get; set; }
    public bool DefenderDiscardSappers { get; set; }
    public bool IsLootingDeclared { get; set; }
    public ItemType? ChosenLootItem { get; set; }
    public ItemType? LootedItemAwarded { get; set; }

    // Các lựa chọn khả dụng ở bước đang chờ hiện tại (UI chỉ đọc để bật nút)
    public List<int> CandidateAmbushCardIds { get; } = new();
    public List<ItemType> CandidateLootItems { get; } = new();
    public bool CanChooseBrutalTactics { get; set; }
    public bool CanChooseAttackerArmorers { get; set; }
    public bool CanChooseDefenderArmorers { get; set; }
    public bool CanChooseDefenderSappers { get; set; }

    public List<CombatModifierTag> Modifiers { get; } = new();
}
