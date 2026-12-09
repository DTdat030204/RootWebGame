using System.Text;
using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Web.Services;

/// <summary>
/// Quản lý đồng bộ toàn bộ đường dẫn tài nguyên 2D UI:
/// - Dùng chung toàn bàn cờ: wwwroot/models/common/ui/ (4 icon tròn chất bài, icon xấp bài, vòng nguyệt quế VP, chiếc ủng Move, thanh kiếm Battle...)
/// - Riêng từng phe: wwwroot/models/&lt;phe&gt;/ui/ (Mèo: models/cat/ui/, Chim: models/bird/ui/, ...)
/// Nếu file ảnh chưa được người dùng thêm vào, giao diện tự động fallback mượt mà không bị lỗi ảnh vỡ.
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

    // =========================================================================
    // 1. TÀI NGUYÊN DÙNG CHUNG TOÀN GAME (wwwroot/models/common/ui/)
    // =========================================================================
    public static class Common
    {
        public const string SuitFox = "models/common/ui/suit_fox.png";
        public const string SuitRabbit = "models/common/ui/suit_rabbit.png";
        public const string SuitMouse = "models/common/ui/suit_mouse.png";
        public const string SuitBird = "models/common/ui/suit_bird.png";

        public const string IconCards = "models/common/ui/icon_cards.png";
        public const string LaurelVp = "models/common/ui/laurel_vp.png";
        public const string ActMove = "models/common/ui/act_move.png";
        public const string ActBattle = "models/common/ui/act_battle.png";
        public const string ActEndTurn = "models/common/ui/act_end_turn.png";
        public const string ActCancel = "models/common/ui/act_cancel.png";
        public const string DaylightSun = "models/common/ui/daylight_sun.png";
        public const string CardBack = "models/common/ui/card_back.png";

        public static string SuitIconUrl(Suit suit) => suit switch
        {
            Suit.Fox => SuitFox,
            Suit.Rabbit => SuitRabbit,
            Suit.Mouse => SuitMouse,
            Suit.Bird => SuitBird,
            _ => SuitBird
        };
    }

    /// <summary>Nếu phe chưa có file riêng trong models/&lt;phe&gt;/ui/, tự động thử tiếp file dùng chung trong models/common/ui/ rồi mới ẩn.</summary>
    public static string FallbackToCommonOrHide(string commonUrl) =>
        $"if(!this.dataset.triedCommon){{this.dataset.triedCommon='1';this.src='{commonUrl}';}}else{{this.style.display='none';}}";

    public const string HideImgOnError = "this.style.display='none'";

    // =========================================================================
    // 2. TÀI NGUYÊN RIÊNG CỦA PHE MÈO (wwwroot/models/cat/ui/)
    // =========================================================================
    public static class Cat
    {
        public const string LeftPanelBg = "models/cat/ui/left_panel_bg.png";
        public const string Portrait = "models/cat/ui/cat_portrait.png";
        public const string LaurelVp = "models/cat/ui/laurel_vp.png";
        public const string IconWarrior = "models/cat/ui/icon_warrior.png";
        public const string IconWood = "models/cat/ui/icon_wood.png";
        public const string IconCards = Common.IconCards;

        public const string ActionTrayBg = "models/cat/ui/action_tray_bg.png";
        public const string DaylightSun = Common.DaylightSun;
        public const string ActMove = Common.ActMove;
        public const string ActBuild = "models/cat/ui/act_build.png";
        public const string ActRecruit = "models/cat/ui/act_recruit.png";
        public const string ActBattle = Common.ActBattle;
        public const string ActHawks = "models/cat/ui/act_hawks.png";
        public const string ActOverwork = "models/cat/ui/act_overwork.png";
        public const string ActEndTurn = Common.ActEndTurn;
        public const string ActCancel = Common.ActCancel;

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

    // =========================================================================
    // 3. TÀI NGUYÊN RIÊNG CỦA TỘC CHIM (wwwroot/models/bird/ui/)
    // =========================================================================
    public static class Bird
    {
        public const string LeftPanelBg = "models/bird/ui/left_panel_bg.png";
        public const string Portrait = "models/bird/ui/bird_portrait.png";
        public const string IconWarrior = "models/bird/ui/icon_warrior.png";
        public const string ActBuildRoost = "models/bird/ui/act_build_roost.png";

        public const string MiniDecreeBg = "models/bird/ui/mini_decree_bg.png";
        public const string SealBg = "models/bird/ui/seal_bg.png";
        public const string ParchmentColBg = "models/bird/ui/parchment_col_bg.png";
        public const string FullDecreeBg = "models/bird/ui/full_decree_bg.png";
        public const string DecreeScroll = "models/bird/ui/decree_scroll.png";

        public const string BoardBg = "models/bird/ui/board_bg.png";
        public const string RoostArt = "models/bird/ui/roost.png";
        public const string TraitLords = "models/bird/ui/trait_lords.png";
        public const string TraitDisdain = "models/bird/ui/trait_disdain.png";

        public static string ColumnIconUrl(DecreeColumn col) => col switch
        {
            DecreeColumn.Recruit => IconWarrior,        // Đầu chim dùng chung với số quân
            DecreeColumn.Move => Common.ActMove,        // Chiếc ủng dùng chung với Mèo
            DecreeColumn.Battle => Common.ActBattle,    // Thanh kiếm dùng chung
            DecreeColumn.Build => ActBuildRoost,        // Chiếc búa với cành cây xây tổ
            _ => IconWarrior
        };

        public static string ColumnFallbackEmoji(DecreeColumn col) => col switch
        {
            DecreeColumn.Recruit => "🦅",
            DecreeColumn.Move => "🥾",
            DecreeColumn.Battle => "⚔",
            DecreeColumn.Build => "🔨🌿",
            _ => "?"
        };
    }

    // =========================================================================
    // 4. TÀI NGUYÊN RIÊNG CỦA PHE QUẠ (wwwroot/models/corvid/ui/)
    // =========================================================================
    public static class Corvid
    {
        public const string LeftPanelBg = "models/corvid/ui/left_panel_bg.png";
        public const string Portrait = "models/corvid/ui/corvid_portrait.png";
        public const string IconWarrior = "models/corvid/ui/icon_warrior.png";

        public const string PlotBomb = "models/corvid/ui/plot_bomb.png";
        public const string PlotExtortion = "models/corvid/ui/plot_extortion.png";
        public const string PlotRaid = "models/corvid/ui/plot_raid.png";
        public const string PlotSnare = "models/corvid/ui/plot_snare.png";

        public const string ActionTrayBg = "models/corvid/ui/action_tray_bg.png";
        public const string ActionCounterBg = "models/corvid/ui/action_counter_bg.png";
        public const string ActPlot = "models/corvid/ui/act_plot.png";
        public const string ActTrick = "models/corvid/ui/act_trick.png";
        public const string ActExert = "models/corvid/ui/act_exert.png";

        public const string BoardBg = "models/corvid/ui/board_bg.png";
        public const string TraitExposure = "models/corvid/ui/trait_exposure.png";
        public const string TraitEmbeddedAgents = "models/corvid/ui/trait_embedded_agents.png";
        public const string TraitNimble = "models/corvid/ui/trait_nimble.png";

        public static string PlotIconUrl(PlotType type) => type switch
        {
            PlotType.Bomb => PlotBomb,
            PlotType.Extortion => PlotExtortion,
            PlotType.Raid => PlotRaid,
            PlotType.Snare => PlotSnare,
            _ => PlotBomb
        };

        public static string PlotFallbackEmoji(PlotType type) => type switch
        {
            PlotType.Bomb => "💣",
            PlotType.Extortion => "💰",
            PlotType.Raid => "⚔",
            PlotType.Snare => "🪤",
            _ => "🎭"
        };
    }

    // =========================================================================
    // 5. TRA CỨU ĐA HÌNH THEO FACTION
    // =========================================================================
    public static string PortraitUrl(FactionId f) => f switch
    {
        FactionId.MarquiseCat => Cat.Portrait,
        FactionId.EyrieDynasty => Bird.Portrait,
        FactionId.CorvidConspiracy => Corvid.Portrait,
        _ => $"models/{Folder(f)}/ui/portrait.png"
    };

    public static string PanelUrl(FactionId f) => $"models/{Folder(f)}/ui/left_panel_bg.png";
    public static string TrayUrl(FactionId f) => $"models/{Folder(f)}/ui/action_tray_bg.png";
    public static string BoardUrl(FactionId f) => $"models/{Folder(f)}/ui/board_bg.png";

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

    public static string ItemIconUrl(ItemType item) => $"models/common/ui/item_{item}.png";
    public static string CardBackUrl => Common.CardBack;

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
