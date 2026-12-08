using System.Text;
using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Web.Services;

/// <summary>
/// Quản lý đường dẫn tài nguyên giao diện riêng của từng phe trong wwwroot/ui/.
/// Người dùng chỉ cần chép file thiết kế PNG vào đúng thư mục; nếu chưa có file thì hệ thống tự dùng giao diện mặc định.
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

    public static string PortraitUrl(FactionId f) => $"ui/factions/{Folder(f)}/portrait.png";
    public static string PanelUrl(FactionId f) => $"ui/factions/{Folder(f)}/panel.png";
    public static string TrayUrl(FactionId f) => $"ui/factions/{Folder(f)}/tray.png";
    public static string BoardUrl(FactionId f) => $"ui/factions/{Folder(f)}/board.png";

    /// <summary>Ảnh dự phòng khi chưa có portrait.png: dùng ảnh meeple sẵn có của phe đó.</summary>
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

    public static string ItemIconUrl(ItemType item) => $"ui/common/items/{item}.png";
    public static string CardBackUrl => "ui/common/card-back.png";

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

    public static string CardArtUrl(Card card) => $"ui/cards/{Slug(card.Name)}.png";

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
