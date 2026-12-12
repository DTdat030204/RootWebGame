using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Factions;

public sealed record MoodDefinition(
    MoodType Mood,
    string Name,
    ItemType AssociatedItem,
    string Description);

/// <summary>
/// State Machine quản lý trạng thái tâm lý (Mood) của Warlord phe Lord of the Hundreds.
/// Đầu mỗi Birdsong chuyển ActiveMood → PreviousMood; người chơi phải chọn 1 Mood mới không trùng
/// với PreviousMood (trừ khi tất cả các Mood khác đều đã bị khoá bởi trang bị trong Hoard — "đã cạn").
/// </summary>
public static class MoodStateMachine
{
    public static readonly IReadOnlyDictionary<MoodType, MoodDefinition> Definitions =
        new MoodDefinition[]
        {
            new(MoodType.Wrathful, "Wrathful", ItemType.Sword, "Warlord gây thêm +1 Hit khi tấn công."),
            new(MoodType.Stubborn, "Stubborn", ItemType.Tea, "Bỏ qua Hit đầu tiên nhận vào tại bãi trống của Warlord."),
            new(MoodType.Relentless, "Relentless", ItemType.Boot, "Nhận thêm +1 hành động Command trong Daylight."),
            new(MoodType.Bitter, "Bitter", ItemType.Crossbow, "Đặt ngay 1 token Mob tại bãi trống của Warlord cuối Birdsong."),
            new(MoodType.Rowdy, "Rowdy", ItemType.Bag, "Rút thêm +2 lá bài trong pha Evening."),
            new(MoodType.Lavish, "Lavish", ItemType.Coin, "Nhận thêm +1 hành động Warlord trong Daylight.")
        }.ToDictionary(d => d.Mood);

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
        var allMoods = Enum.GetValues<MoodType>();

        var unlockedByHoard = allMoods
            .Where(m => !state.Items.Contains(Definitions[m].AssociatedItem))
            .ToList();

        var pool = unlockedByHoard.Count > 0 ? unlockedByHoard : allMoods.ToList();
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
