using System.Text;
using Root.Core.Enums;
using Root.Core.Factions;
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
        FactionId.WoodlandAlliance => "alliance",
        FactionId.KeepersInIron => "keepers",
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
        public const string ActToDaylight = "models/common/ui/act_to_daylight.png";
        public const string ActToEvening = "models/common/ui/act_to_evening.png";
        public const string ActCancel = "models/common/ui/act_cancel.png";
        public const string DaylightSun = "models/common/ui/daylight_sun.png";
        public const string PhaseBirdsong = "models/common/ui/phase_birdsong.png";
        public const string PhaseDaylight = "models/common/ui/phase_daylight.png";
        public const string PhaseEvening = "models/common/ui/phase_evening.png";
        public const string CardBack = "models/common/ui/card_back.png";
        public const string RuinIcon = "models/common/ui/ruin_icon.png";
        public const string WhiteLine = "models/common/ui/white_line.png";
        public const string ScoreTileBg = "models/common/ui/score_tile_bg.png";
        public const string ScoreLaurel = "models/common/ui/score_laurel.png";
        public const string ScoreCurrentFrame = "models/common/ui/score_current_frame.png";
        public const string CardCraftableFrame = "models/common/ui/card_craftable_frame.png";
        public const string ScoreBonusCard = "models/common/ui/score_bonus_card.png";
        public const string BannerScrollBg = "models/common/ui/banner_scroll_bg.png";
        public const string TooltipParchmentBg = "models/common/ui/tooltip_parchment_bg.png";

        // Giao diện chọn số lượng quân di chuyển dùng chung mọi phe (Hình 11)
        public const string MoveCounterBg = "models/common/ui/move_counter_bg.png";
        public const string MoveBtnMinus = "models/common/ui/move_btn_minus.png";
        public const string MoveBtnPlus = "models/common/ui/move_btn_plus.png";
        public const string MoveConfirmBg = "models/common/ui/move_confirm_bg.png";
        public const string MoveBootIcon = "models/common/ui/move_boot_icon.png";

        // Cây búa đập vào lá bài khi rèn / Craft (Hình 12), nút túi Trang bị chung & nút dưới các hộp thoại
        public const string CraftHammer = "models/common/ui/craft_hammer.png";
        public const string ModalBtnBg = "models/common/ui/modal_btn_bg.png";
        public const string ModalPeekBtn = "models/common/ui/modal_peek_btn.png";
        public const string ItemsModalBg = "models/common/ui/items_modal_bg.png";
        public const string BtnItemsBag = "models/common/ui/btn_items_bag.png";

        public static string SuitIconUrl(Suit suit) => suit switch
        {
            Suit.Fox => SuitFox,
            Suit.Rabbit => SuitRabbit,
            Suit.Mouse => SuitMouse,
            Suit.Bird => SuitBird,
            _ => SuitBird
        };
    }

    /// <summary>Khi ảnh PNG (kể cả nền trong suốt) tải xong: giữ ẩn fallback, xoá cờ artErr (nếu trước đó thử bước 1 thất bại), gắn data-art-ok='1' lên &lt;img&gt; và gắn class has-art lên phần tử cha.</summary>
    public const string HideFallbackOnLoad =
        "delete this.dataset.artErr;this.style.display='';this.dataset.artOk='1';if(this.parentElement){this.parentElement.classList.remove('has-art-err');}if(this.previousElementSibling&&this.previousElementSibling.tagName==='SPAN'){this.previousElementSibling.style.display='none';if(this.parentElement)this.parentElement.classList.add('has-art');}else if(this.parentElement){this.parentElement.classList.add('has-deco-art');}";

    /// <summary>Nếu phe chưa có file riêng trong models/&lt;phe&gt;/ui/, tự động thử tiếp file dùng chung; chỉ khi cả hai đều 404 mới gắn data-art-err='1' để bật fallback lên.</summary>
    public static string FallbackToCommonOrHide(string commonUrl) =>
        $"if(!this.dataset.triedCommon){{this.dataset.triedCommon='1';this.src='{commonUrl}';}}else{{delete this.dataset.artOk;this.dataset.artErr='1';this.style.display='none';if(this.parentElement){{this.parentElement.classList.remove('has-art','has-deco-art');this.parentElement.classList.add('has-art-err');}}if(this.previousElementSibling&&this.previousElementSibling.tagName==='SPAN')this.previousElementSibling.style.display='';}}";

    /// <summary>Chỉ khi ảnh báo lỗi 404 mới gắn data-art-err='1' để hiển thị chữ/emoji/nền fallback dự phòng.</summary>
    public const string HideImgOnError =
        "delete this.dataset.artOk;this.dataset.artErr='1';this.style.display='none';if(this.parentElement){this.parentElement.classList.remove('has-art','has-deco-art');this.parentElement.classList.add('has-art-err');}if(this.previousElementSibling&&this.previousElementSibling.tagName==='SPAN')this.previousElementSibling.style.display='';";

    // =========================================================================
    // 2. TÀI NGUYÊN RIÊNG CỦA PHE MÈO (wwwroot/models/cat/ui/)
    // =========================================================================
    public static class Cat
    {
        public const string LeftPanelBg = "models/cat/ui/left_panel_bg.png";
        public const string Portrait = "models/cat/ui/cat_portrait.png";
        public const string LaurelVp = Common.LaurelVp;
        public const string IconWarrior = "models/cat/ui/icon_warrior.png";
        public const string IconWood = "models/cat/ui/icon_wood.png";
        public const string IconCards = Common.IconCards;

        public const string ActionTrayBg = "models/cat/ui/action_tray_bg.png";
        public const string DaylightSun = Common.DaylightSun;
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

    // =========================================================================
    // 3. TÀI NGUYÊN RIÊNG CỦA TỘC CHIM (wwwroot/models/bird/ui/)
    //    Hỗ trợ đầy đủ 4 vị Vua cầm quyền: builder, charismatic, commander, despot
    // =========================================================================
    public static class Bird
    {
        public const string LeftPanelBg = "models/bird/ui/left_panel_bg.png";
        public const string Portrait = "models/bird/ui/leader_charismatic.png";
        public const string IconWarrior = "models/bird/ui/icon_warrior.png";
        public const string ScoreTileBg = "models/bird/ui/score_tile_bg.png";

        // 4 con dấu tròn riêng của Tộc Chim trên 4 cột Decree (không lấy của chung nữa)
        public const string ActRecruit = "models/bird/ui/act_recruit.png";
        public const string ActMove = "models/bird/ui/act_move.png";
        public const string ActBattle = "models/bird/ui/act_battle.png";
        public const string ActBuildRoost = "models/bird/ui/act_build_roost.png";

        // 4 icon chất bài tròn riêng của Tộc Chim khi đưa thẻ bài vào cột Decree
        public const string SuitFox = "models/bird/ui/suit_fox.png";
        public const string SuitRabbit = "models/bird/ui/suit_rabbit.png";
        public const string SuitMouse = "models/bird/ui/suit_mouse.png";
        public const string SuitBird = "models/bird/ui/suit_bird.png";
        public const string SuitSlash = "models/bird/ui/suit_slash.png";

        public const string MiniDecreeBg = "models/bird/ui/mini_decree_bg.png";
        public const string SealBg = "models/bird/ui/seal_bg.png";
        public const string ParchmentColBg = "models/bird/ui/parchment_col_bg.png";
        public const string FullDecreeBg = "models/bird/ui/full_decree_bg.png";
        public const string DecreeScroll = "models/bird/ui/decree_scroll.png";
        /// <summary>Viền trắng (nền trong suốt) của 4 ô lớn trong bảng Decree đầy đủ.</summary>
        public const string DecreeBoxFrame = "models/bird/ui/decree_box_frame.png";

        // Các asset chi tiết trong bảng lớn Eyrie Dynasties (Hình 2)
        public const string BoardBg = "models/bird/ui/board_bg.png";
        public const string LeaderBannerBg = "models/bird/ui/leader_banner_bg.png";
        public const string DecreeParchmentBg = "models/bird/ui/decree_parchment_bg.png";
        public const string DecreeQuill = "models/bird/ui/decree_quill.png";
        public const string CraftedSlotBg = "models/bird/ui/crafted_slot_bg.png";
        public const string StatPlaqueBg = "models/bird/ui/stat_plaque_bg.png";
        public const string RoostArt = "models/bird/ui/roost.png";
        public const string TraitLords = "models/bird/ui/trait_lords.png";
        public const string TraitDisdain = "models/bird/ui/trait_disdain.png";

        // 4 chân dung Vua Chim
        public const string LeaderBuilder = "models/bird/ui/leader_builder.png";
        public const string LeaderCharismatic = "models/bird/ui/leader_charismatic.png";
        public const string LeaderCommander = "models/bird/ui/leader_commander.png";
        public const string LeaderDespot = "models/bird/ui/leader_despot.png";

        public static string LeaderSlug(EyrieLeader leader) => leader switch
        {
            EyrieLeader.Builder => "builder",
            EyrieLeader.Charismatic => "charismatic",
            EyrieLeader.Commander => "commander",
            EyrieLeader.Despot => "despot",
            _ => "builder"
        };

        public static string LeaderPortraitUrl(EyrieLeader leader) =>
            $"models/bird/ui/leader_{LeaderSlug(leader)}.png";

        public static string LeaderPortraitOnError() =>
            $"if(!this.dataset.triedBirdBase){{this.dataset.triedBirdBase='1';this.src='{Portrait}';}}else{{this.onerror=null;this.src='models/bird/Eyrie_meeple.png';this.classList.add('fallback');}}";

        public static string LeftPanelBgFor(EyrieLeader leader) =>
            $"models/bird/ui/left_panel_bg_{LeaderSlug(leader)}.png";

        public static string MiniDecreeBgFor(EyrieLeader leader) =>
            $"models/bird/ui/mini_decree_bg_{LeaderSlug(leader)}.png";

        public static string FullDecreeBgFor(EyrieLeader leader) =>
            $"models/bird/ui/full_decree_bg_{LeaderSlug(leader)}.png";

        public static string BoardBgFor(EyrieLeader leader) =>
            $"models/bird/ui/board_bg_{LeaderSlug(leader)}.png";

        public static string ColumnIconUrl(DecreeColumn col) => col switch
        {
            DecreeColumn.Recruit => ActRecruit,         // Đầu chim riêng của cột Recruit (tự fallback về icon_warrior.png nếu chưa tạo act_recruit.png)
            DecreeColumn.Move => ActMove,               // Chiếc ủng riêng của Tộc Chim
            DecreeColumn.Battle => ActBattle,           // Hai thanh kiếm chéo riêng của Tộc Chim
            DecreeColumn.Build => ActBuildRoost,        // Chiếc búa với cành cây xây tổ riêng của Tộc Chim
            _ => IconWarrior
        };

        public static string ColumnIconOnError(DecreeColumn col) => col switch
        {
            DecreeColumn.Recruit => FallbackToCommonOrHide(IconWarrior),
            _ => HideImgOnError
        };

        public static string SuitIconUrl(Suit suit) => suit switch
        {
            Suit.Fox => SuitFox,
            Suit.Rabbit => SuitRabbit,
            Suit.Mouse => SuitMouse,
            Suit.Bird => SuitBird,
            _ => SuitBird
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
        public const string PlotHiddenFeather = "models/corvid/ui/plot_hidden_feather.png";

        public const string PlotModalBg = "models/corvid/ui/plot_modal_bg.png";
        public const string BtnExposePlot = "models/corvid/ui/btn_expose_plot.png";
        public const string ExposureMascot = "models/corvid/ui/exposure_mascot.png";

        public const string ActionTrayBg = "models/corvid/ui/action_tray_bg.png";
        public const string ActionCounterBg = "models/corvid/ui/action_counter_bg.png";
        public const string ActPlot = "models/corvid/ui/act_plot.png";
        public const string ActTrick = "models/corvid/ui/act_trick.png";
        public const string ActExert = "models/corvid/ui/act_exert.png";
        public const string ActCorvid = "models/corvid/ui/act_corvid.png";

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
    // 5. TÀI NGUYÊN RIÊNG CỦA PHE CHUỘT CHŨI (wwwroot/models/duchy/ui/)
    // =========================================================================
    public static class Duchy
    {
        public const string LeftPanelBg = "models/duchy/ui/left_panel_bg.png";
        public const string Portrait = "models/duchy/ui/duchy_portrait.png";
        public const string IconCrownPillow = "models/duchy/ui/icon_crown_pillow.png";
        public const string IconMarket = "models/duchy/ui/icon_market.png";
        public const string IconTunnel = "models/duchy/ui/icon_tunnel.png";
        public const string IconWarrior = "models/duchy/ui/icon_warrior.png";
        public const string IconCitadel = "models/duchy/ui/icon_citadel.png";
        public const string BtnRevealedCards = "models/duchy/ui/btn_revealed_cards.png";
        public const string BtnUnswayedMinisters = "models/duchy/ui/btn_unswayed_ministers.png";

        public const string ActionTrayBg = "models/duchy/ui/action_tray_bg.png";
        public const string ActBuild = "models/duchy/ui/act_build.png";
        public const string ActRecruit = "models/duchy/ui/act_recruit.png";
        public const string ActDig = "models/duchy/ui/act_dig.png";

        public const string BuildPickerBg = "models/duchy/ui/build_picker_bg.png";
        public const string BuildPickerArrow = "models/duchy/ui/build_picker_arrow.png";
        public const string BldCitadel = "models/duchy/ui/bld_citadel.png";
        public const string BldMarket = "models/duchy/ui/bld_market.png";

        // Hình 7: 6 icon chọn xây Citadel (#1, #2, #3) & Market (#1, #2, #3) có gắn sẵn con số trên icon
        public const string PickCitadel1 = "models/duchy/ui/pick_citadel_1.png";
        public const string PickCitadel2 = "models/duchy/ui/pick_citadel_2.png";
        public const string PickCitadel3 = "models/duchy/ui/pick_citadel_3.png";
        public const string PickMarket1 = "models/duchy/ui/pick_market_1.png";
        public const string PickMarket2 = "models/duchy/ui/pick_market_2.png";
        public const string PickMarket3 = "models/duchy/ui/pick_market_3.png";

        // Hình 6: 3 icon khác nhau trong mục Buildings của Bảng trò chơi Chuột Chũi
        public const string BoardCitadel1 = "models/duchy/ui/board_citadel_1.png";
        public const string BoardCitadel2 = "models/duchy/ui/board_citadel_2.png";
        public const string BoardMarket = "models/duchy/ui/board_market.png";
        public const string BoardBuildingSlotBg = "models/duchy/ui/board_building_slot_bg.png";

        // Hình 9 & Hình 10: Khung Bộ trưởng đang có ở trên khung góc trái dưới + viền trắng sẵn sàng + 9 lá bài Bộ trưởng
        public const string SwayedMinistersBg = "models/duchy/ui/swayed_ministers_bg.png";
        public const string MinisterReadyFrame = "models/duchy/ui/minister_ready_frame.png";
        public const string MinisterCardFrame = "models/duchy/ui/minister_card_frame.png";

        public const string BoardBg = "models/duchy/ui/board_bg.png";
        public const string TraitBurrow = "models/duchy/ui/trait_burrow.png";
        public const string IconBurrow = "models/duchy/ui/icon_burrow.png";
        public const string TraitPriceOfFailure = "models/duchy/ui/trait_price_of_failure.png";
        public const string CrownIcon = "models/duchy/ui/crown_icon.png";
        public const string PriceOfFailureBg = "models/duchy/ui/price_of_failure_bg.png";

        public static string MinisterArt(MinisterId id) => $"models/duchy/ui/min_{id}.png";
        public static string MinisterCardArt(MinisterId id) => $"models/duchy/ui/minister_card_{id}.png";
        public static string MinisterCardFallbackArt(MinisterId id) =>
            $"models/duchy/ui/minister_card_{MinisterCatalog.Get(id).Name}.png";

        /// <summary>Hình 7: Trả về đúng 1 trong 6 link icon xây nhà theo loại công trình và thứ tự cái số mấy (1..3).</summary>
        public static string BuildPickerIndexedArt(BuildingType type, int number1To3)
        {
            int idx = Math.Clamp(number1To3, 1, 3);
            return (type, idx) switch
            {
                (BuildingType.Citadel, 1) => PickCitadel1,
                (BuildingType.Citadel, 2) => PickCitadel2,
                (BuildingType.Citadel, _) => PickCitadel3,
                (BuildingType.Market, 1) => PickMarket1,
                (BuildingType.Market, 2) => PickMarket2,
                _ => PickMarket3
            };
        }

        public static string BuildPickerIndexedOnError(BuildingType type) =>
            FallbackToCommonOrHide(type == BuildingType.Citadel ? BldCitadel : BldMarket);

        /// <summary>Hình 6: 3 icon khác nhau trong khu Buildings trên bảng phe Chuột Chũi (Citadel ô 1 = 1 chuột, Citadel ô 2-3 = 2 chuột, Market ô 1-3 = thùng bài).</summary>
        public static string BoardTrackBuildingArt(BuildingType type, int zeroBasedSlotIndex) => (type, zeroBasedSlotIndex) switch
        {
            (BuildingType.Citadel, 0) => BoardCitadel1,
            (BuildingType.Citadel, _) => BoardCitadel2,
            _ => BoardMarket
        };

        public static string BoardTrackBuildingOnError(BuildingType type) =>
            FallbackToCommonOrHide(type == BuildingType.Citadel ? BldCitadel : BldMarket);

        public static string MinisterFallbackEmoji(MinisterId id) => id switch
        {
            MinisterId.Foremole => "👷",
            MinisterId.Captain => "⚔",
            MinisterId.Marshal => "🥾",
            MinisterId.Brigadier => "🛡",
            MinisterId.Banker => "💰",
            MinisterId.Mayor => "🎩",
            MinisterId.DuchessOfMud => "👸",
            MinisterId.BaronOfDirt => "🫅",
            MinisterId.EarlOfStone => "🏰",
            _ => "🐾"
        };
    }

    // =========================================================================
    // 6. TÀI NGUYÊN RIÊNG CỦA TỘC THẰN LẰN (LIZARD CULT — wwwroot/models/lizard/ui/)
    // =========================================================================
    public static class Lizard
    {
        // Hình 1 & 6 & 8: Khung góc trái dưới + Chân dung + Outcast + Lost Souls + Revealed Eye
        public const string LeftPanelBg = "models/lizard/ui/left_panel_bg.png";
        public const string Portrait = "models/lizard/ui/lizard_portrait.png";
        public const string IconWarrior = "models/lizard/ui/icon_warrior.png";
        public const string IconHand = "models/lizard/ui/icon_hand.png";
        public const string IconAcolyte = "models/lizard/ui/icon_acolyte.png";
        public const string IconSuitMouse = "models/lizard/ui/icon_suit_mouse.png";
        public const string IconSuitRabbit = "models/lizard/ui/icon_suit_rabbit.png";
        public const string IconSuitFox = "models/lizard/ui/icon_suit_fox.png";
        public const string OutcastFrame = "models/lizard/ui/outcast_frame.png";
        public const string OutcastFrameFox = "models/lizard/ui/outcast_frame_fox.png";
        public const string OutcastFrameRabbit = "models/lizard/ui/outcast_frame_rabbit.png";
        public const string OutcastFrameMouse = "models/lizard/ui/outcast_frame_mouse.png";
        public const string OutcastHatedFire = "models/lizard/ui/outcast_hated_fire.png";
        public const string OutcastHatedFox = "models/lizard/ui/outcast_hated_fox.png";
        public const string OutcastHatedRabbit = "models/lizard/ui/outcast_hated_rabbit.png";
        public const string OutcastHatedMouse = "models/lizard/ui/outcast_hated_mouse.png";
        public const string LostSoulsBg = "models/lizard/ui/lost_souls_bg.png";
        public const string LostSoulsFox = "models/lizard/ui/lost_souls_fox.png";
        public const string LostSoulsRabbit = "models/lizard/ui/lost_souls_rabbit.png";
        public const string LostSoulsMouse = "models/lizard/ui/lost_souls_mouse.png";
        public const string RevealedEyeBg = "models/lizard/ui/revealed_eye_bg.png";

        // Hình 2: Khay hành động góc phải dưới (8 ô + 1 ô lớn)
        // 4 nút Birdsong có 2 phiên bản: thường (tốn 2/2/2/3) và Hated Outcast (tốn 1/1/1/2)
        public const string ActionTrayBg = "models/lizard/ui/action_tray_bg.png";
        public const string ActCrusadeBattle = "models/lizard/ui/act_crusade_battle.png";
        public const string ActCrusadeBattleHated = "models/lizard/ui/act_crusade_battle_hated.png";
        public const string ActCrusadeMove = "models/lizard/ui/act_crusade_move.png";
        public const string ActCrusadeMoveHated = "models/lizard/ui/act_crusade_move_hated.png";
        public const string ActConvert = "models/lizard/ui/act_convert.png";
        public const string ActConvertHated = "models/lizard/ui/act_convert_hated.png";
        public const string ActSanctify = "models/lizard/ui/act_sanctify.png";
        public const string ActSanctifyHated = "models/lizard/ui/act_sanctify_hated.png";
        public const string ActBuild = "models/lizard/ui/act_build.png";
        public const string ActRecruit = "models/lizard/ui/act_recruit.png";
        public const string ActScore = "models/lizard/ui/act_score.png";
        public const string ActSacrifice = "models/lizard/ui/act_sacrifice.png";

        public static string OutcastBoxUrl(Suit suit, bool isHated) => (suit, isHated) switch
        {
            (Suit.Fox, true) => OutcastHatedFox,
            (Suit.Rabbit, true) => OutcastHatedRabbit,
            (Suit.Mouse, true) => OutcastHatedMouse,
            (Suit.Fox, false) => OutcastFrameFox,
            (Suit.Rabbit, false) => OutcastFrameRabbit,
            (Suit.Mouse, false) => OutcastFrameMouse,
            _ => OutcastFrame
        };

        public static string LostSoulsUrl(Suit? leadingSuit) => leadingSuit switch
        {
            Suit.Fox => LostSoulsFox,
            Suit.Rabbit => LostSoulsRabbit,
            Suit.Mouse => LostSoulsMouse,
            _ => LostSoulsBg
        };

        public static string ConspiracyIconUrl(string normalUrl, string hatedUrl, bool isHated) =>
            isHated ? hatedUrl : normalUrl;

        // Hình 3: Bảng chơi chính The Lizard Cult
        public const string BoardBg = "models/lizard/ui/board_bg.png";
        public const string TraitRevenge = "models/lizard/ui/trait_revenge.png";
        public const string TraitHatred = "models/lizard/ui/trait_hatred.png";
        public const string TraitPilgrims = "models/lizard/ui/trait_pilgrims.png";

        // Hình 5 & 7: Bảng chọn Outcast khởi đầu & Hiệu ứng Sacrifice!
        public const string OutcastSelectBg = "models/lizard/ui/outcast_select_bg.png";
        public const string OutcastSelectRabbit = "models/lizard/ui/outcast_select_rabbit.png";
        public const string OutcastSelectFox = "models/lizard/ui/outcast_select_fox.png";
        public const string OutcastSelectMouse = "models/lizard/ui/outcast_select_mouse.png";
        public const string SacrificeAcolyte = "models/lizard/ui/sacrifice_acolyte.png";
        public const string SacrificeCloud = "models/lizard/ui/sacrifice_cloud.png";

        public static string SuitIconUrl(Suit suit) => suit switch
        {
            Suit.Mouse => IconSuitMouse,
            Suit.Rabbit => IconSuitRabbit,
            Suit.Fox => IconSuitFox,
            _ => IconSuitMouse
        };

        public static string OutcastSelectUrl(Suit suit) => suit switch
        {
            Suit.Rabbit => OutcastSelectRabbit,
            Suit.Fox => OutcastSelectFox,
            Suit.Mouse => OutcastSelectMouse,
            _ => OutcastSelectRabbit
        };
    }

    // =========================================================================
    // 7. TÀI NGUYÊN RIÊNG CỦA LOÀI CHUỘT (LORD OF THE HUNDREDS — wwwroot/models/hundreds/ui/)
    // =========================================================================
    public static class Hundreds
    {
        // Hình 1: Khung góc trái dưới + Chân dung mặc định + 6 icon chỉ số
        public const string LeftPanelBg = "models/hundreds/ui/left_panel_bg.png";
        public const string Portrait = "models/hundreds/ui/hundreds_portrait.png";
        public const string IconWarrior = "models/hundreds/ui/icon_warrior.png";
        public const string IconOppress = "models/hundreds/ui/icon_oppress.png";
        public const string IconStronghold = "models/hundreds/ui/icon_stronghold.png";
        public const string IconMob = "models/hundreds/ui/icon_mob.png";
        public const string IconCommand = "models/hundreds/ui/icon_command.png";
        public const string IconProwess = "models/hundreds/ui/icon_prowess.png";

        // Hình 2: Khung hành động góc phải dưới (Move, Battle, Build Stronghold + Incite ở Evening)
        public const string ActionTrayBg = "models/hundreds/ui/action_tray_bg.png";
        public const string ActMove = "models/hundreds/ui/act_move.png";
        public const string ActBattle = "models/hundreds/ui/act_battle.png";
        public const string ActBuild = "models/hundreds/ui/act_build.png";
        public const string ActIncite = "models/hundreds/ui/act_incite.png";

        // Hình 3: Giao diện Choose Mood (2 trang × 4 thẻ bài Mood)
        public const string MoodModalBg = "models/hundreds/ui/mood_modal_bg.png";
        public const string MoodPageArrow = "models/hundreds/ui/mood_page_arrow.png";
        public const string MoodMascotRage = "models/hundreds/ui/mood_mascot_rage.png";

        // Hình 4: Bảng chơi chung Lord of the Hundreds (3 kỹ năng + 8 ô Mood + The Hoard)
        public const string BoardBg = "models/hundreds/ui/board_bg.png";
        public const string TraitWarlord = "models/hundreds/ui/trait_warlord.png";
        public const string TraitContempt = "models/hundreds/ui/trait_contempt.png";
        public const string TraitLooters = "models/hundreds/ui/trait_looters.png";
        public const string HoardCommandSlot = "models/hundreds/ui/hoard_command_slot.png";
        public const string HoardProwessSlot = "models/hundreds/ui/hoard_prowess_slot.png";

        // Hình 5: Khung cướp trang bị trong Battle (Loot the Defender?)
        public const string LootModalBg = "models/hundreds/ui/loot_modal_bg.png";
        public const string LootBtnCheck = "models/hundreds/ui/loot_btn_check.png";

        // Hình 6 & Hình 7: Khung quay xúc xắc Mob Die & hiệu ứng Incite bỏ bài ở pha Evening
        public const string MobDieBg = "models/hundreds/ui/mob_die_bg.png";
        public const string MobTorch = "models/hundreds/ui/mob_torch.png";
        public const string MobMascot = "models/hundreds/ui/mob_mascot.png";
        public const string MobDieFox = "models/hundreds/ui/mob_die_fox.png";
        public const string MobDieRabbit = "models/hundreds/ui/mob_die_rabbit.png";
        public const string MobDieMouse = "models/hundreds/ui/mob_die_mouse.png";
        public const string InciteRedCross = "models/hundreds/ui/incite_red_cross.png";

        public static string MoodSlug(MoodType mood) => mood switch
        {
            MoodType.Grandiose => "grandiose",
            MoodType.Stubborn => "stubborn",
            MoodType.Bitter => "bitter",
            MoodType.Lavish => "lavish",
            MoodType.Relentless => "relentless",
            MoodType.Rowdy => "rowdy",
            MoodType.Wrathful => "wrathful",
            MoodType.Jubilant => "jubilant",
            _ => "stubborn"
        };

        /// <summary>8 ảnh chân dung con Chuột theo tính cách: models/hundreds/ui/mood_portrait_&lt;mood&gt;.png</summary>
        public static string MoodPortraitUrl(MoodType mood) =>
            $"models/hundreds/ui/mood_portrait_{MoodSlug(mood)}.png";

        /// <summary>8 lá bài đầy đủ trong bảng Choose Mood (Hình 3): models/hundreds/ui/mood_card_&lt;mood&gt;.png</summary>
        public static string MoodCardUrl(MoodType mood) =>
            $"models/hundreds/ui/mood_card_{MoodSlug(mood)}.png";

        public static string MoodPortraitOnError() =>
            $"if(!this.dataset.triedRatBase){{this.dataset.triedRatBase='1';this.src='{Portrait}';}}else{{this.onerror=null;this.src='models/hundreds/Warlord_meeple.png';this.classList.add('fallback');}}";

        public static string MobDieFaceUrl(Suit suit) => suit switch
        {
            Suit.Fox => MobDieFox,
            Suit.Rabbit => MobDieRabbit,
            Suit.Mouse => MobDieMouse,
            _ => MobDieFox
        };
    }

    // =========================================================================
    // 7. TRA CỨU ĐA HÌNH THEO FACTION
    // =========================================================================
    public static string PortraitUrl(FactionId f) => f switch
    {
        FactionId.MarquiseCat => Cat.Portrait,
        FactionId.EyrieDynasty => Bird.Portrait,
        FactionId.UndergroundDuchy => Duchy.Portrait,
        FactionId.LordOfTheHundreds => Hundreds.MoodPortraitUrl(MoodType.Stubborn),
        FactionId.CorvidConspiracy => Corvid.Portrait,
        FactionId.LizardCult => Lizard.Portrait,
        FactionId.WoodlandAlliance => "models/alliance/ui/alliance_portrait.png",
        FactionId.KeepersInIron => "models/keepers/ui/keepers_portrait.png",
        _ => $"models/{Folder(f)}/ui/portrait.png"
    };

    public static string PortraitUrl(GameState? state, FactionId f) => f switch
    {
        FactionId.EyrieDynasty when state is not null => Bird.LeaderPortraitUrl(state.Eyrie.ActiveLeader),
        FactionId.LordOfTheHundreds when state is not null => Hundreds.MoodPortraitUrl(state.Hundreds.DisplayMood),
        _ => PortraitUrl(f)
    };

    public static string PortraitUrl(FactionState fs) => fs switch
    {
        EyrieState ey => Bird.LeaderPortraitUrl(ey.ActiveLeader),
        HundredsState hs => Hundreds.MoodPortraitUrl(hs.DisplayMood),
        _ => PortraitUrl(fs.Id)
    };

    public static string PanelUrl(FactionId f) => $"models/{Folder(f)}/ui/left_panel_bg.png";
    public static string TrayUrl(FactionId f) => $"models/{Folder(f)}/ui/action_tray_bg.png";
    public static string BoardUrl(FactionId f) => $"models/{Folder(f)}/ui/board_bg.png";

    public static string WarriorIconUrl(FactionId f) => $"models/{Folder(f)}/ui/icon_warrior.png";
    public static string ScoreTileBgUrl(FactionId f) => $"models/{Folder(f)}/ui/score_tile_bg.png";
    public static string ScoreLaurelUrl(FactionId f) => $"models/{Folder(f)}/ui/score_laurel.png";
    public static string ScoreCurrentFrameUrl(FactionId f) => $"models/{Folder(f)}/ui/score_current_frame.png";
    public static string SunIconUrl(FactionId _) => Common.DaylightSun;
    public static string PhaseSunIconUrl(FactionId _, TurnPhase phase) => PhaseSunCommonUrl(phase);
    public static string PhaseSunCommonUrl(TurnPhase phase) => phase switch
    {
        TurnPhase.Birdsong => Common.PhaseBirdsong,
        TurnPhase.Evening => Common.PhaseEvening,
        _ => Common.PhaseDaylight
    };
    public static string CancelIconUrl(FactionId _) => Common.ActCancel;
    public static string PhaseAdvanceIconUrl(FactionId _, TurnPhase phase) => PhaseAdvanceCommonUrl(phase);

    public static string PhaseAdvanceCommonUrl(TurnPhase phase) => phase switch
    {
        TurnPhase.Birdsong => Common.ActToDaylight,
        TurnPhase.Daylight => Common.ActToEvening,
        _ => Common.ActEndTurn
    };

    public static string PhaseAdvanceAlt(TurnPhase phase) => phase switch
    {
        TurnPhase.Birdsong => "Sang Daylight: Kết thúc Birdsong và bắt đầu hành động ban ngày",
        TurnPhase.Daylight => "Sang Evening: Kết thúc Daylight, rút bài & tính điểm buổi tối",
        _ => "Kết thúc lượt: Chuyển lượt sang phe kế tiếp"
    };

    /// <summary>Emoji tạm cho nút lớn chuyển pha khi chưa có ảnh.</summary>
    public static string PhaseAdvanceEmoji(TurnPhase phase) => phase switch
    {
        TurnPhase.Birdsong => "☀️",
        TurnPhase.Daylight => "🌙",
        _ => "⏭"
    };

    public static string WarriorFallbackEmoji(FactionId f) => f switch
    {
        FactionId.MarquiseCat => "🐱",
        FactionId.EyrieDynasty => "🦅",
        FactionId.UndergroundDuchy => "🐾",
        FactionId.LordOfTheHundreds => "🐀",
        FactionId.CorvidConspiracy => "🐦‍⬛",
        FactionId.LizardCult => "🦎",
        FactionId.WoodlandAlliance => "✊",
        FactionId.KeepersInIron => "🦡",
        _ => "🪖"
    };

    public static string FallbackPortraitUrl(FactionId f) => f switch
    {
        FactionId.MarquiseCat => "models/cat/Cat_meeple.png",
        FactionId.EyrieDynasty => "models/bird/Eyrie_meeple.png",
        FactionId.UndergroundDuchy => "models/duchy/Duchy_meeple.png",
        FactionId.LordOfTheHundreds => "models/hundreds/Warlord_meeple.png",
        FactionId.CorvidConspiracy => "models/corvid/Corvid_meeple.png",
        FactionId.LizardCult => "models/lizard/Lizard_meeple.png",
        FactionId.WoodlandAlliance => "models/alliance/Alliance_meeple.png",
        FactionId.KeepersInIron => "models/keepers/Keepers_meeple.png",
        _ => "icon-192.png"
    };

    public static string PortraitOnError(FactionId f) =>
        $"this.onerror=null;this.src='{FallbackPortraitUrl(f)}';this.classList.add('fallback');";

    public static string PortraitOnError(GameState? state, FactionId f) => f switch
    {
        FactionId.EyrieDynasty => Bird.LeaderPortraitOnError(),
        FactionId.LordOfTheHundreds => Hundreds.MoodPortraitOnError(),
        _ => PortraitOnError(f)
    };

    public static string PortraitOnError(FactionState fs) => fs switch
    {
        EyrieState => Bird.LeaderPortraitOnError(),
        HundredsState => Hundreds.MoodPortraitOnError(),
        _ => PortraitOnError(fs.Id)
    };

    public static string ItemIconUrl(ItemType item) => $"models/common/ui/item_{item.ToString().ToLowerInvariant()}.png";

    /// <summary>Tự động dò đủ các quy ước đặt tên ảnh Item: item_sword.png → item_Sword.png → ui/common/items/Sword.png → sword.png.</summary>
    public static string ItemIconOnError(ItemType item)
    {
        string pascalUrl = $"models/common/ui/item_{item}.png";
        string legacyUiUrl = $"ui/common/items/{item}.png";
        string shortLowerUrl = $"models/common/ui/{item.ToString().ToLowerInvariant()}.png";
        return $"if(!this.dataset.triedItemP){{this.dataset.triedItemP='1';this.src='{pascalUrl}';}}" +
               $"else if(!this.dataset.triedItemLegacy){{this.dataset.triedItemLegacy='1';this.src='{legacyUiUrl}';}}" +
               $"else if(!this.dataset.triedItemShort){{this.dataset.triedItemShort='1';this.src='{shortLowerUrl}';}}" +
               $"else{{{HideImgOnError}}}";
    }

    public static string ItemNameVi(ItemType item) => item switch
    {
        ItemType.Bag => "Túi (Bag)",
        ItemType.Boot => "Giày (Boot)",
        ItemType.Crossbow => "Nỏ (Crossbow)",
        ItemType.Hammer => "Búa (Hammer)",
        ItemType.Sword => "Kiếm (Sword)",
        ItemType.Tea => "Bình trà (Tea)",
        ItemType.Coin => "Tiền vàng (Coin)",
        _ => item.ToString()
    };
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

    public static string CardArtUrl(Card card) =>
        card.Id is >= 1 and <= 50
            ? $"ui/cards/{card.Id}.png"
            : $"ui/cards/{Slug(card.Name)}.png";

    public static string CardArtOnError(Card card)
    {
        string slugUrl = $"ui/cards/{Slug(card.Name)}.png";
        return $"if(!this.dataset.triedSlug){{this.dataset.triedSlug='1';this.src='{slugUrl}';}}else{{this.dataset.artErr='1';this.style.display='none';if(this.parentElement)this.parentElement.classList.add('card-art-err');}}";
    }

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

    // =========================================================================
    // 7. TÀI NGUYÊN GIAO DIỆN COMBAT RIÊNG (wwwroot/models/combat/)
    //    Thiết kế mở rộng theo Folder(f) để thêm phe mới (Vagabond, Otter...) vẫn tự nhận!
    // =========================================================================
    public static class Combat
    {
        public const string VsBadge = "models/combat/vs_badge.png";
        public const string SwordDivider = "models/combat/sword_divider.png";

        public const string ArrowAttacker = "models/combat/arrow_attacker.png";
        public const string ArrowDefender = "models/combat/arrow_defender.png";

        public const string WarriorCountFrame = "models/combat/warrior_count_frame.png";
        public const string BonusHitFrame = "models/combat/bonus_hit_frame.png";
        public const string ScoreTotalFrame = "models/combat/score_total_frame.png";

        public const string DefenselessShield = "models/combat/defenseless_shield.png";
        public const string DefenselessBannerBg = "models/combat/defenseless_banner_bg.png";

        /// <summary>4 ảnh mặt xúc xắc 12 mặt của Root: dice_0.png, dice_1.png, dice_2.png, dice_3.png.</summary>
        public static string DiceFaceUrl(int value) =>
            $"models/combat/dice_{Math.Clamp(value, 0, 3)}.png";

        /// <summary>Khung nền theme bảng VS của từng phe (vd: models/combat/theme_bird.png hoặc theme_bird_despot.png).</summary>
        public static string FactionBannerThemeUrl(FactionId f) =>
            $"models/combat/theme_{Folder(f)}.png";

        public static string FactionBannerThemeUrl(GameState? state, FactionId f) =>
            f == FactionId.EyrieDynasty && state is not null
                ? $"models/combat/theme_bird_{Bird.LeaderSlug(state.Eyrie.ActiveLeader)}.png"
                : FactionBannerThemeUrl(f);

        /// <summary>Khung nền ô tổng điểm sát thương theo từng phe (tuỳ chọn, vd: models/combat/score_bg_bird.png hoặc score_bg_bird_despot.png).</summary>
        public static string FactionScoreThemeUrl(FactionId f) =>
            $"models/combat/score_bg_{Folder(f)}.png";

        public static string FactionScoreThemeUrl(GameState? state, FactionId f) =>
            f == FactionId.EyrieDynasty && state is not null
                ? $"models/combat/score_bg_bird_{Bird.LeaderSlug(state.Eyrie.ActiveLeader)}.png"
                : FactionScoreThemeUrl(f);

        /// <summary>Ảnh nhân vật trong màn hình VS (ưu tiên models/combat/portrait_&lt;phe&gt;.png hoặc portrait_bird_&lt;leader&gt;.png, tự lùi về chân dung phe/Vua sẵn có).</summary>
        public static string CombatPortraitUrl(FactionId f) =>
            $"models/combat/portrait_{Folder(f)}.png";

        public static string CombatPortraitUrl(GameState? state, FactionId f) => f switch
        {
            FactionId.EyrieDynasty when state is not null => $"models/combat/portrait_bird_{Bird.LeaderSlug(state.Eyrie.ActiveLeader)}.png",
            FactionId.LordOfTheHundreds when state is not null => $"models/combat/portrait_hundreds_{Hundreds.MoodSlug(state.Hundreds.DisplayMood)}.png",
            _ => CombatPortraitUrl(f)
        };

        public static string CombatPortraitOnError(FactionId f) =>
            $"if(!this.dataset.triedMain){{this.dataset.triedMain='1';this.src='{PortraitUrl(f)}';}}else{{this.onerror=null;this.src='{FallbackPortraitUrl(f)}';this.classList.add('fallback');}}";

        public static string CombatPortraitOnError(GameState? state, FactionId f)
        {
            if (state is null)
                return CombatPortraitOnError(f);

            if (f == FactionId.EyrieDynasty)
            {
                string leaderUi = Bird.LeaderPortraitUrl(state.Eyrie.ActiveLeader);
                return $"if(!this.dataset.triedCombatGen){{this.dataset.triedCombatGen='1';this.src='models/combat/portrait_bird.png';}}" +
                       $"else if(!this.dataset.triedLeaderUi){{this.dataset.triedLeaderUi='1';this.src='{leaderUi}';}}" +
                       $"else if(!this.dataset.triedBirdUi){{this.dataset.triedBirdUi='1';this.src='{Bird.Portrait}';}}" +
                       $"else{{this.onerror=null;this.src='{FallbackPortraitUrl(f)}';this.classList.add('fallback');}}";
            }

            if (f == FactionId.LordOfTheHundreds)
            {
                string moodUi = Hundreds.MoodPortraitUrl(state.Hundreds.DisplayMood);
                return $"if(!this.dataset.triedCombatGen){{this.dataset.triedCombatGen='1';this.src='models/combat/portrait_hundreds.png';}}" +
                       $"else if(!this.dataset.triedMoodUi){{this.dataset.triedMoodUi='1';this.src='{moodUi}';}}" +
                       $"else if(!this.dataset.triedRatUi){{this.dataset.triedRatUi='1';this.src='{Hundreds.Portrait}';}}" +
                       $"else{{this.onerror=null;this.src='{FallbackPortraitUrl(f)}';this.classList.add('fallback');}}";
            }

            return CombatPortraitOnError(f);
        }

        /// <summary>Bảng màu trầm kiểu Root Digital cho nền banner &amp; ô điểm từng phe khi chưa chép ảnh theme_&lt;phe&gt;.png.</summary>
        public static string MutedBannerColor(FactionId f) => f switch
        {
            FactionId.MarquiseCat => "#9c5c34",
            FactionId.EyrieDynasty => "#4d687b",
            FactionId.UndergroundDuchy => "#8c6d53",
            FactionId.LordOfTheHundreds => "#8f383d",
            FactionId.CorvidConspiracy => "#886b7d",
            FactionId.LizardCult => "#5d7d52",
            FactionId.WoodlandAlliance => "#3f7d3a",
            FactionId.KeepersInIron => "#6c7582",
            _ => "#5c5346"
        };
    }
}
