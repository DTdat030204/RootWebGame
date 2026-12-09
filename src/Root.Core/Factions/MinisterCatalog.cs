using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Factions;

/// <summary>Danh mục 9 Bộ trưởng của Underground Duchy và quy tắc Price of Failure.</summary>
public static class MinisterCatalog
{
    public static readonly IReadOnlyDictionary<MinisterId, MinisterCard> All =
        new MinisterCard[]
        {
            // Squires (2 cards, 1 VP)
            new(MinisterId.Foremole, "Foremole", MinisterRank.Squire, "Nhận 1 lượt Build miễn phí trong lượt."),
            new(MinisterId.Captain, "Captain", MinisterRank.Squire, "Nhận 1 lượt Battle miễn phí trong lượt."),
            new(MinisterId.Marshal, "Marshal", MinisterRank.Squire, "Nhận 1 lượt Move miễn phí trong lượt."),

            // Nobles (3 cards, 2 VP)
            new(MinisterId.Brigadier, "Brigadier", MinisterRank.Noble, "Nhận thêm +2 hành động (Move/Battle/Build/Dig)."),
            new(MinisterId.Banker, "Banker", MinisterRank.Noble, "Bỏ 1 lá bài bất kỳ trên tay để ghi +1 VP."),
            new(MinisterId.Mayor, "Mayor", MinisterRank.Noble, "Sao chép kỹ năng của 1 Squire hoặc Noble đã Sway."),

            // Lords (4 cards, 3 VP)
            new(MinisterId.DuchessOfMud, "Duchess of Mud", MinisterRank.Lord, "Ghi +2 VP nếu cả 3 Tunnel đang có trên bản đồ."),
            new(MinisterId.BaronOfDirt, "Baron of Dirt", MinisterRank.Lord, "Ghi +1 VP cho mỗi Market trên bản đồ."),
            new(MinisterId.EarlOfStone, "Earl of Stone", MinisterRank.Lord, "Ghi +1 VP cho mỗi Citadel trên bản đồ.")
        }.ToDictionary(m => m.Id);

    public static MinisterCard Get(MinisterId id) => All[id];

    /// <summary>
    /// Price of Failure: Khi một công trình (Citadel hoặc Market) của Chuột Chũi trên bản đồ bị phá huỷ,
    /// buộc phải loại bỏ 1 Minister cấp cao nhất đã Sway và mất số VP tương ứng với cấp bậc (1 / 2 / 3 VP).
    /// </summary>
    public static PriceOfFailureEvent? ApplyPriceOfFailure(GameState state, Action<GameEvent>? emit = null)
    {
        if (!state.Factions.TryGetValue(FactionId.UndergroundDuchy, out var fs) || fs is not DuchyState duchy)
            return null;

        if (duchy.SwayedMinisters.Count == 0)
        {
            state.Log.Add("Chuột Chũi: Price of Failure kích hoạt nhưng chưa có Bộ trưởng nào đã Sway.");
            return null;
        }

        // Chọn Minister cấp cao nhất (Lord > Noble > Squire); nếu đồng cấp thì lấy người mới Sway gần nhất.
        var victimId = duchy.SwayedMinisters
            .Select((id, idx) => (Card: All[id], Index: idx))
            .OrderByDescending(x => (int)x.Card.Rank)
            .ThenByDescending(x => x.Index)
            .First()
            .Card;

        duchy.SwayedMinisters.Remove(victimId.Id);
        duchy.ExhaustedMinisters.Remove(victimId.Id);

        int vpLost = Math.Min(duchy.VictoryPoints, victimId.CrownVictoryPoints);
        duchy.VictoryPoints -= vpLost;
        duchy.PriceOfFailureCount++;
        duchy.LastDismissedMinister = victimId.Id;
        duchy.LastPriceOfFailureVpLost = vpLost;

        var ev = new PriceOfFailureEvent(victimId.Id, victimId.Rank, vpLost);
        state.Log.Add($"Chuột Chũi — PRICE OF FAILURE! Mất công trình ⇒ bãi nhiệm {victimId.Name} ({victimId.Rank}), −{vpLost} VP.");
        emit?.Invoke(ev);
        return ev;
    }
}
