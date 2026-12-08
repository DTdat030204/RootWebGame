using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Map;

/// <summary>
/// Đồ thị bản đồ: tìm đường nối, tính quyền kiểm soát (Rule), luật di chuyển cơ bản,
/// và kết nối động hai chiều giữa Hang ngầm (The Burrow, Id = 0) với mọi bãi trống có Tunnel của Chuột Chũi.
/// </summary>
public sealed class BoardMap
{
    public const int BurrowId = Clearing.BurrowId;

    private readonly IReadOnlyDictionary<int, Clearing> _clearings;
    private readonly Clearing _burrow;

    public BoardMap(IReadOnlyDictionary<int, Clearing> clearings, Clearing? burrow = null)
    {
        _clearings = clearings;
        _burrow = burrow ?? Clearing.CreateBurrow();
    }

    /// <summary>Các bãi trống trên mặt đất (không bao gồm Burrow).</summary>
    public IEnumerable<Clearing> Clearings => _clearings.Values;

    /// <summary>Node đặc biệt Hang ngầm (The Burrow) của Underground Duchy.</summary>
    public Clearing Burrow => _burrow;

    public Clearing this[int id] => id == BurrowId ? _burrow : _clearings[id];

    public bool Contains(int id) => _clearings.ContainsKey(id);

    public bool ContainsNode(int id) => id == BurrowId || _clearings.ContainsKey(id);

    public bool TryGet(int id, out Clearing clearing) => _clearings.TryGetValue(id, out clearing!);

    public bool TryGetNode(int id, out Clearing node)
    {
        if (id == BurrowId)
        {
            node = _burrow;
            return true;
        }
        return _clearings.TryGetValue(id, out node!);
    }

    public bool HasTunnel(int clearingId) =>
        _clearings.TryGetValue(clearingId, out var c) &&
        c.HasToken(FactionId.UndergroundDuchy, TokenType.Tunnel);

    /// <summary>
    /// Kiểm tra cạnh nối trực tiếp giữa 2 node.
    /// Mọi bãi trống có đặt Tunnel của Chuột Chũi tự động có cạnh hai chiều trực tiếp với Burrow (Id = 0).
    /// </summary>
    public bool AreConnected(int a, int b)
    {
        if (a == b) return false;
        if (a == BurrowId) return HasTunnel(b);
        if (b == BurrowId) return HasTunnel(a);
        return _clearings.TryGetValue(a, out var ca) && ca.ConnectedClearings.Contains(b);
    }

    /// <summary>Các bãi trống kề trên mặt đất (hoặc các cửa Tunnel nếu truyền BurrowId).</summary>
    public IEnumerable<Clearing> Neighbors(int id)
    {
        if (id == BurrowId)
            return _clearings.Values.Where(c => c.HasToken(FactionId.UndergroundDuchy, TokenType.Tunnel));

        return _clearings[id].ConnectedClearings.Where(_clearings.ContainsKey).Select(n => _clearings[n]);
    }

    /// <summary>Các node kề mà một phe cụ thể có thể đi tới (Chuột Chũi thấy thêm cạnh nối Tunnel ↔ Burrow).</summary>
    public IEnumerable<Clearing> NeighborsFor(int id, FactionId faction)
    {
        if (id == BurrowId)
            return faction == FactionId.UndergroundDuchy ? Neighbors(BurrowId) : Enumerable.Empty<Clearing>();

        var surface = Neighbors(id);
        if (faction == FactionId.UndergroundDuchy && HasTunnel(id))
            return surface.Append(_burrow);

        return surface;
    }

    public FactionId? GetRuler(int id) => this[id].GetRuler();

    public bool Rules(FactionId faction, int id) => GetRuler(id) == faction;

    /// <summary>Đường đi ngắn nhất (BFS) giữa 2 node, null nếu không có đường.</summary>
    public IReadOnlyList<int>? ShortestPath(int from, int to, FactionId? forFaction = null)
    {
        bool useBurrow = forFaction == FactionId.UndergroundDuchy || from == BurrowId || to == BurrowId;
        if (useBurrow)
        {
            if (!ContainsNode(from) || !ContainsNode(to)) return null;
        }
        else
        {
            if (!Contains(from) || !Contains(to)) return null;
        }

        var prev = new Dictionary<int, int> { [from] = from };
        var queue = new Queue<int>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            int cur = queue.Dequeue();
            if (cur == to) break;
            var neighbors = useBurrow ? NeighborsFor(cur, FactionId.UndergroundDuchy) : Neighbors(cur);
            foreach (var n in neighbors)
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

    /// <summary>Luật di chuyển cơ bản của Root (áp dụng cho mọi phe, hỗ trợ cả Burrow ↔ Tunnel và Warlord).</summary>
    public ActionResult CanMove(FactionId faction, int fromId, int toId, int count)
    {
        if (count <= 0) return ActionResult.Fail("Số quân phải lớn hơn 0.");
        if (!TryGetNode(fromId, out var from) || !TryGetNode(toId, out var to))
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if ((from.IsBurrow || to.IsBurrow) && faction != FactionId.UndergroundDuchy)
            return ActionResult.Fail("Chỉ Chuột Chũi (Underground Duchy) mới được đi qua Hang ngầm (Burrow).");
        if (!AreConnected(fromId, toId))
            return ActionResult.Fail("Hai bãi trống không nối đường với nhau.");
        if (from.EffectiveWarriors(faction) < count)
            return ActionResult.Fail("Không đủ quân tại bãi xuất phát.");
        if (from.IsLockedBySnareFor(faction))
            return ActionResult.Fail("Bãi xuất phát đang có bẫy Snare đã lật của Tộc Quạ — không thể di chuyển quân ra ngoài.");
        if (faction != FactionId.CorvidConspiracy && from.GetRuler() != faction && to.GetRuler() != faction)
            return ActionResult.Fail("Phải kiểm soát bãi xuất phát hoặc bãi đích.");
        return ActionResult.Ok();
    }
}
