using System.Text;
using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Web.Services;

/// <summary>
/// Quản lý đường dẫn tài nguyên giao diện 2D riêng của từng phe đặt ngay trong wwwroot/models/&lt;phe&gt;/ui/.
/// Khi người dùng chưa thêm file ảnh 2D nào, hệ thống tự động ẩn thẻ &lt;img&gt; lỗi hoặc dùng hình dự phòng để giao diện luôn sạch đẹp.
/// </summary>
public static class FactionTheme
{
    public static string Folder(FactionId f) => f switch
    {
        FactionId.MarquiseCat => "cat",
        FactionId.EyrieDynasty => "bird",
        FactionId.UndergroundDuchy => "duchy",
        FactionId.LordOfTheHundreds => "hundreds",
        FactionId.CorvidConspiracy => "corvid",
        FactionId.LizardCult => "lizard",
        _ => "cat"
    };

    // --- Đường dẫn 2D UI theo thư mục models/<phe>/ui/ (có fallback tự động) ---
    public static string UiAsset(FactionId f, string fileName) => $"models/{Folder(f)}/ui/{fileName}";

    public static string PortraitUrl(FactionId f) =>
        f == FactionId.MarquiseCat ? "models/cat/ui/cat_portrait.png" : $"models/{Folder(f)}/ui/portrait.png";

    public static string PanelUrl(FactionId f) =>
        f == FactionId.MarquiseCat ? "models/cat/ui/left_panel_bg.png" : $"models/{Folder(f)}/ui/left_panel_bg.png";

    public static string TrayUrl(FactionId f) =>
        f == FactionId.MarquiseCat ? "models/cat/ui/action_tray_bg.png" : $"models/{Folder(f)}/ui/action_tray_bg.png";

    public static string BoardUrl(FactionId f) =>
        f == FactionId.MarquiseCat ? "models/cat/ui/board_bg.png" : $"models/{Folder(f)}/ui/board_bg.png";

    // --- Các đường dẫn ảnh 2D chuyên biệt của phe Mèo (wwwroot/models/cat/ui/) ---
    public static class Cat
    {
        public const string LeftPanelBg = "models/cat/ui/left_panel_bg.png";
        public const string Portrait = "models/cat/ui/cat_portrait.png";
        public const string LaurelVp = "models/cat/ui/laurel_vp.png";
        public const string IconWarrior = "models/cat/ui/icon_warrior.png";
        public const string IconWood = "models/cat/ui/icon_wood.png";
        public const string IconCards = "models/cat/ui/icon_cards.png";

        public const string ActionTrayBg = "models/cat/ui/action_tray_bg.png";
        public const string DaylightSun = "models/cat/ui/daylight_sun.png";
        public const string ActMove = "models/cat/ui/act_move.png";
        public const string ActBuild = "models/cat/ui/act_build.png";
        public const string ActRecruit = "models/cat/ui/act_recruit.png";
        public const string ActBattle = "models/cat/ui/act_battle.png";
        public const string ActHawks = "models/cat/ui/act_hawks.png";
        public const string ActOverwork = "models/cat/ui/act_overwork.png";
        public const string ActEndTurn = "models/cat/ui/act_end_turn.png";
        public const string ActCancel = "models/cat/ui/act_cancel.png";

        public const string BuildPickerBg = "models/cat/ui/build_picker_bg.png";
        public const string BldWorkshop = "models/cat/ui/bld_workshop.png";
        public const string BldSawmill = "models/cat/ui/bld_sawmill.png";
        public const string BldRecruiter = "models/cat/ui/bld_recruiter.png";

        public const string BoardBg = "models/cat/ui/board_bg.png";
        public const string TraitFieldHospital = "models/cat/ui/trait_field_hospital.png";
        public const string TraitKeep = "models/cat/ui/trait_keep.png";

        public static string BuildingArt(BuildingType type) => type switch
        {
            BuildingType.Workshop => BldWorkshop,
            BuildingType.Sawmill => BldSawmill,
            BuildingType.Recruiter => BldRecruiter,
            _ => BldWorkshop
        };
    }

    /// <summary>Ảnh dự phòng khi chưa chép cat_portrait.png: dùng ảnh meeple sẵn có trong models/&lt;phe&gt;/.</summary>
    public static string FallbackPortraitUrl(FactionId f) => f switch
    {
        FactionId.MarquiseCat => "models/cat/Cat_meeple.png",
        FactionId.EyrieDynasty => "models/bird/Eyrie_meeple.png",
        FactionId.UndergroundDuchy => "models/duchy/Duchy_meeple.png",
        FactionId.LordOfTheHundreds => "models/hundreds/Warlord_meeple.png",
        FactionId.CorvidConspiracy => "models/corvid/Corvid_meeple.png",
        FactionId.LizardCult => "models/lizard/Lizard_meeple.png",
        _ => "icon-192.png"
    };

    public static string PortraitOnError(FactionId f) =>
        $"this.onerror=null;this.src='{FallbackPortraitUrl(f)}';this.classList.add('fallback');";

    public const string HideImgOnError = "this.style.display='none'";

    public static string ItemIconUrl(ItemType item) => $"models/common/ui/item_{item}.png";
    public static string CardBackUrl => "models/common/ui/card_back.png";

    public static string ItemEmoji(ItemType item) => item switch
    {
        ItemType.Sword => "🗡",
        ItemType.Boot => "🥾",
        ItemType.Bag => "🎒",
        ItemType.Tea => "🍵",
        ItemType.Coin => "🪙",
        ItemType.Crossbow => "🏹",
        ItemType.Hammer => "🔨",
        _ => "❔"
    };

    public static string CardArtUrl(Card card) => $"models/common/cards/{Slug(card.Name)}.png";

    public static string Slug(string name)
    {
        var sb = new StringBuilder();
        bool dash = false;
        foreach (var ch in name.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch)) { sb.Append(ch); dash = false; }
            else if (!dash && sb.Length > 0) { sb.Append('-'); dash = true; }
        }
        return sb.ToString().TrimEnd('-');
    }
}
