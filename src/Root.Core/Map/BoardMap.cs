using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Map;

/// <summary>Đồ thị bản đồ: tìm đường nối, tính quyền kiểm soát (Rule), luật di chuyển cơ bản.</summary>
public sealed class BoardMap
{
    private readonly IReadOnlyDictionary<int, Clearing> _clearings;

    public BoardMap(IReadOnlyDictionary<int, Clearing> clearings) => _clearings = clearings;

    public IEnumerable<Clearing> Clearings => _clearings.Values;

    public Clearing this[int id] => _clearings[id];

    public bool Contains(int id) => _clearings.ContainsKey(id);

    public bool TryGet(int id, out Clearing clearing) => _clearings.TryGetValue(id, out clearing!);

    public bool AreConnected(int a, int b) =>
        _clearings.TryGetValue(a, out var ca) && ca.ConnectedClearings.Contains(b);

    public IEnumerable<Clearing> Neighbors(int id) =>
        _clearings[id].ConnectedClearings.Where(_clearings.ContainsKey).Select(n => _clearings[n]);

    public FactionId? GetRuler(int id) => _clearings[id].GetRuler();

    public bool Rules(FactionId faction, int id) => GetRuler(id) == faction;

    /// <summary>Đường đi ngắn nhất (BFS) giữa 2 bãi trống, null nếu không có đường.</summary>
    public IReadOnlyList<int>? ShortestPath(int from, int to)
    {
        if (!Contains(from) || !Contains(to)) return null;
        var prev = new Dictionary<int, int> { [from] = from };
        var queue = new Queue<int>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            int cur = queue.Dequeue();
            if (cur == to) break;
            foreach (var n in Neighbors(cur))
                if (prev.TryAdd(n.Id, cur)) queue.Enqueue(n.Id);
        }
        if (!prev.ContainsKey(to)) return null;

        var path = new List<int> { to };
        while (path[^1] != from) path.Add(prev[path[^1]]);
        path.Reverse();
        return path;
    }

    /// <summary>
    /// Các bãi trống do <paramref name="faction"/> kiểm soát, nối liền với <paramref name="start"/>
    /// qua chuỗi bãi trống cũng do phe đó kiểm soát (dùng cho luật vận chuyển gỗ của Mèo).
    /// Thứ tự trả về theo BFS: gần nhất trước.
    /// </summary>
    public IReadOnlyList<Clearing> RuledComponent(FactionId faction, int start)
    {
        var result = new List<Clearing>();
        if (!Contains(start) || !Rules(faction, start)) return result;
        var seen = new HashSet<int> { start };
        var queue = new Queue<int>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var c = _clearings[queue.Dequeue()];
            result.Add(c);
            foreach (var n in Neighbors(c.Id))
                if (Rules(faction, n.Id) && seen.Add(n.Id)) queue.Enqueue(n.Id);
        }
        return result;
    }

    /// <summary>Luật di chuyển cơ bản của Root (áp dụng cho mọi phe).</summary>
    public ActionResult CanMove(FactionId faction, int fromId, int toId, int count)
    {
        if (count <= 0) return ActionResult.Fail("Số quân phải lớn hơn 0.");
        if (!TryGet(fromId, out var from) || !TryGet(toId, out var to))
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (!from.ConnectedClearings.Contains(toId))
            return ActionResult.Fail("Hai bãi trống không nối đường với nhau.");
        if (from.Warriors[faction] < count)
            return ActionResult.Fail("Không đủ quân tại bãi xuất phát.");
        if (from.GetRuler() != faction && to.GetRuler() != faction)
            return ActionResult.Fail("Phải kiểm soát bãi xuất phát hoặc bãi đích.");
        return ActionResult.Ok();
    }
}
