using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Factions;

/// <summary>Hiệu ứng cộng thêm/giảm trừ sát thương trong chiến đấu (vd: Mood Wrathful / Stubborn của Warlord).</summary>
public readonly record struct BattleModifiers(int BonusHitsDealt = 0, int HitsIgnored = 0);

/// <summary>Interface chuẩn cho mọi phe. Engine điều phối pha, phe quyết định luật riêng.</summary>
public interface IFactionLogic
{
    FactionId Id { get; }

    /// <summary>Tạo trạng thái ban đầu (kho quân, bảng công trình...).</summary>
    FactionState CreateState();

    /// <summary>Bắt đầu Birdsong. Trả về true nếu Birdsong tự động xong (engine chuyển ngay sang Daylight).</summary>
    bool OnBirdsong(GameEngine engine);

    /// <summary>Bắt đầu Daylight (reset số hành động, con trỏ Decree...).</summary>
    void OnDaylight(GameEngine engine);

    /// <summary>Kiểm tra + thực thi hành động. Không được thay đổi state nếu thất bại.</summary>
    ActionResult TryExecute(GameEngine engine, GameAction action);

    /// <summary>Người chơi yêu cầu kết thúc pha hiện tại. Có thể từ chối.</summary>
    ActionResult TryEndPhase(GameEngine engine);

    /// <summary>Evening: ghi điểm, rút bài.</summary>
    void OnEvening(GameEngine engine);

    /// <summary>Hook tuỳ chọn cho BattleResolver để lấy buff chiến đấu của phe mà không nhân bản logic xúc xắc.</summary>
    BattleModifiers GetBattleModifiers(GameState state, int clearingId, bool isAttacker) => default;
}
