using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Factions;

public sealed record MoodDefinition(
    MoodType Mood,
    string Name,
    ItemType? AssociatedItem,
    string EnglishRuleText,
    string Description);

/// <summary>
/// State Machine quản lý 8 thẻ tâm lý (Moods) của Warlord phe Lord of the Hundreds (chia 2 trang 4 thẻ như Hình 3,
/// và dãy 8 ô trên bảng phe như Hình 4).
/// Đầu mỗi Birdsong chuyển ActiveMood → PreviousMood; người chơi phải chọn 1 Mood mới không trùng
/// với PreviousMood và chưa bị khoá bởi trang bị tương ứng trong Hoard (trừ khi tất cả các Mood khác đều đã cạn).
/// </summary>
public static class MoodStateMachine
{
    public static readonly IReadOnlyList<MoodDefinition> OrderedList = new MoodDefinition[]
    {
        // Trang 1 (Hình 3: Grandiose, Bitter, Lavish, Relentless)
        new(
            MoodType.Grandiose,
            "Grandiose",
            ItemType.Tea,
            "Swap your Advance the Warlord step and Command the Hundreds step (+1 command flexibility).",
            "Đổi thứ tự Hành quân Warlord & Chỉ huy Quân đoàn (nhận thêm +1 hành động Command linh hoạt trong Daylight)."),
        new(
            MoodType.Bitter,
            "Bitter",
            ItemType.Hammer,
            "At end of Birdsong, place a mob token in your warlord's clearing.",
            "Đặt ngay 1 token Mob tại bãi trống của Warlord khi kết thúc Birdsong."),
        new(
            MoodType.Lavish,
            "Lavish",
            null,
            "Gain an extra Warlord action in Daylight to advance your warlord.",
            "Nhận thêm +1 hành động riêng cho Warlord trong pha Daylight."),
        new(
            MoodType.Relentless,
            "Relentless",
            ItemType.Bag,
            "Whenever you advance your warlord, gain +1 extra Command action in Daylight.",
            "Nhận thêm +1 hành động Command trong pha Daylight."),

        // Trang 2 (Stubborn, Rowdy, Wrathful, Jubilant)
        new(
            MoodType.Stubborn,
            "Stubborn",
            null,
            "In battle in your warlord's clearing, ignore the first hit you take.",
            "Trong giao tranh tại bãi trống của Warlord, bỏ qua sát thương (Hit) đầu tiên nhận vào."),
        new(
            MoodType.Rowdy,
            "Rowdy",
            ItemType.Boot,
            "In Evening, draw two additional cards.",
            "Rút thêm +2 lá bài trong pha Evening."),
        new(
            MoodType.Wrathful,
            "Wrathful",
            ItemType.Sword,
            "As attacker in battle with your warlord, you deal an extra hit.",
            "Khi tấn công cùng Warlord, gây thêm +1 sát thương (Hit)."),
        new(
            MoodType.Jubilant,
            "Jubilant",
            ItemType.Crossbow,
            "Whenever you incite a mob, roll the Mob Die to spread another mob.",
            "Mỗi khi bạn kích động (Incite) đặt Mob, tự động đổ xúc xắc Mob Die để lan rộng thêm Mob.")
    };

    /// <summary>Thứ tự 8 ô chân dung Mood trên Bảng phe Lord of the Hundreds (Hình 4).</summary>
    public static readonly IReadOnlyList<MoodType> BoardOrder = new[]
    {
        MoodType.Grandiose,
        MoodType.Stubborn,
        MoodType.Bitter,
        MoodType.Lavish,
        MoodType.Relentless,
        MoodType.Rowdy,
        MoodType.Wrathful,
        MoodType.Jubilant
    };

    public static readonly IReadOnlyDictionary<MoodType, MoodDefinition> Definitions =
        OrderedList.ToDictionary(d => d.Mood);

    public static bool IsLockedByHoard(HundredsState state, MoodType mood) =>
        Definitions[mood].AssociatedItem is ItemType item && state.Items.Contains(item);

    public static void BeginBirdsong(HundredsState state)
    {
        state.PreviousMood = state.ActiveMood;
        state.ActiveMood = null;
        state.MoodChosenThisTurn = false;
    }

    /// <summary>
    /// Danh sách các Mood hợp lệ có thể chọn ở lượt hiện tại:
    /// Ưu tiên các Mood chưa bị khoá bởi Item tương ứng trong Hoard và khác PreviousMood;
    /// nếu không còn lựa chọn nào khác ("đã cạn"), cho phép dùng lại Mood còn sót (kể cả PreviousMood).
    /// </summary>
    public static IReadOnlyList<MoodType> GetAvailableMoods(HundredsState state)
    {
        var allMoods = OrderedList.Select(d => d.Mood).ToList();

        var unlockedByHoard = allMoods
            .Where(m => !IsLockedByHoard(state, m))
            .ToList();

        var pool = unlockedByHoard.Count > 0 ? unlockedByHoard : allMoods;
        var nonRepeating = pool.Where(m => m != state.PreviousMood).ToList();

        return nonRepeating.Count > 0 ? nonRepeating : pool;
    }

    public static ActionResult TryTransition(HundredsState state, MoodType nextMood)
    {
        if (state.MoodChosenThisTurn)
            return ActionResult.Fail("Đã chọn Mood cho lượt này rồi.");

        var available = GetAvailableMoods(state);
        if (!available.Contains(nextMood))
        {
            if (nextMood == state.PreviousMood)
                return ActionResult.Fail($"Không được chọn lại Mood {nextMood} vừa dùng ở lượt trước khi vẫn còn Mood khác.");
            return ActionResult.Fail($"Mood {nextMood} hiện đang bị khoá bởi trang bị {Definitions[nextMood].AssociatedItem} trong Hoard.");
        }

        state.ActiveMood = nextMood;
        state.MoodChosenThisTurn = true;
        return ActionResult.Ok();
    }

    public static BattleModifiers GetBattleModifiers(HundredsState state, Clearing clearing, bool isAttacker)
    {
        if (!clearing.HasWarlord || state.ActiveMood is null)
            return default;

        int bonusHits = state.ActiveMood == MoodType.Wrathful && isAttacker ? 1 : 0;
        int ignoredHits = state.ActiveMood == MoodType.Stubborn ? 1 : 0;
        return new BattleModifiers(
            BonusHitsDealt: bonusHits,
            HitsIgnored: ignoredHits,
            BonusLabel: bonusHits > 0 ? "Mood: Wrathful" : null,
            IgnoreLabel: ignoredHits > 0 ? "Mood: Stubborn" : null);
    }
}
