using System.Text.Json;
using System.Text.Json.Serialization;
using Root.Core.Models;

namespace Root.Core.Multiplayer;

/// <summary>Sinh và chuẩn hoá mã phòng ngắn (ví dụ: TZK6 từ URL hash #TZK6).</summary>
public static class RoomCodeGenerator
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Generate(int length = 4, Random? rng = null)
    {
        var r = rng ?? Random.Shared;
        var chars = new char[length];
        for (int i = 0; i < length; i++)
            chars[i] = Alphabet[r.Next(Alphabet.Length)];
        return new string(chars);
    }

    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var cleaned = new string(raw.Trim().TrimStart('#', '?', '/').Where(char.IsLetterOrDigit).ToArray())
            .ToUpperInvariant();
        return cleaned.Length is >= 3 and <= 12 ? cleaned : null;
    }
}

public sealed record CommittedRoomAction(int Sequence, string PlayerId, GameAction Action);

public sealed record RoomSnapshotDto(
    string RoomCode,
    int MatchGeneration,
    int RoomSeed,
    string HostPlayerId,
    int InitialPlayerCount,
    int InitialFactionsPerPlayer,
    List<CommittedRoomAction> Actions);

/// <summary>Gói tin đồng bộ giữa Host và các thành viên trong cùng mã phòng (In-memory, không DB).</summary>
public sealed record RoomWireMessage(
    string Kind,
    string RoomCode,
    string SenderPlayerId,
    string? SenderName = null,
    string? RequestId = null,
    int MatchGeneration = 0,
    int Sequence = 0,
    GameAction? Action = null,
    RoomSnapshotDto? Snapshot = null,
    string? Error = null,
    int? StateHash = null);

public static class RoomProtocolSerializer
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize(RoomWireMessage message) =>
        JsonSerializer.Serialize(message, Options);

    public static RoomWireMessage? Deserialize(string json) =>
        JsonSerializer.Deserialize<RoomWireMessage>(json, Options);
}

/// <summary>Kênh vận chuyển thông điệp trừu tượng (có thể là In-Memory trong Unit Test hoặc WebRTC P2P trên trình duyệt).</summary>
public interface IRoomTransport
{
    event Action<RoomWireMessage>? MessageReceived;
    void SendToHost(RoomWireMessage message);
    void BroadcastFromHost(RoomWireMessage message);
    void SendToPlayer(string targetPlayerId, RoomWireMessage message);
}

/// <summary>
/// Mạng phòng ảo hoàn toàn trong RAM phục vụ Unit Test đa người chơi (nhiều client nối vào cùng mã phòng #CODE).
/// Không dùng mạng ngoài, không lưu file hay database.
/// </summary>
public sealed class InMemoryRoomHub
{
    private readonly Dictionary<string, List<InMemoryPeerEndpoint>> _rooms = new(StringComparer.OrdinalIgnoreCase);

    public IRoomTransport ConnectPeer(string roomCode, string playerId, bool isHost)
    {
        string code = RoomCodeGenerator.Normalize(roomCode) ?? throw new ArgumentException("Mã phòng không hợp lệ.");
        if (!_rooms.TryGetValue(code, out var peers))
        {
            peers = new List<InMemoryPeerEndpoint>();
            _rooms[code] = peers;
        }

        var endpoint = new InMemoryPeerEndpoint(this, code, playerId, isHost);
        peers.Add(endpoint);
        return endpoint;
    }

    internal void RouteToHost(string roomCode, RoomWireMessage msg)
    {
        if (!_rooms.TryGetValue(roomCode, out var peers)) return;
        var host = peers.FirstOrDefault(p => p.IsHost);
        host?.Deliver(CloneViaJson(msg));
    }

    internal void RouteBroadcast(string roomCode, string hostPlayerId, RoomWireMessage msg)
    {
        if (!_rooms.TryGetValue(roomCode, out var peers)) return;
        foreach (var peer in peers.Where(p => p.PlayerId != hostPlayerId).ToList())
            peer.Deliver(CloneViaJson(msg));
    }

    internal void RouteToPlayer(string roomCode, string targetPlayerId, RoomWireMessage msg)
    {
        if (!_rooms.TryGetValue(roomCode, out var peers)) return;
        foreach (var peer in peers.Where(p => p.PlayerId == targetPlayerId).ToList())
            peer.Deliver(CloneViaJson(msg));
    }

    // Đi qua bộ tuần tự hoá JSON thật để kiểm chứng toàn bộ GameAction đa hình không mất dữ liệu trên đường truyền
    private static RoomWireMessage CloneViaJson(RoomWireMessage msg) =>
        RoomProtocolSerializer.Deserialize(RoomProtocolSerializer.Serialize(msg))!;

    private sealed class InMemoryPeerEndpoint(
        InMemoryRoomHub hub,
        string roomCode,
        string playerId,
        bool isHost) : IRoomTransport
    {
        public string PlayerId => playerId;
        public bool IsHost => isHost;

        public event Action<RoomWireMessage>? MessageReceived;

        public void Deliver(RoomWireMessage msg) => MessageReceived?.Invoke(msg);

        public void SendToHost(RoomWireMessage message) => hub.RouteToHost(roomCode, message);

        public void BroadcastFromHost(RoomWireMessage message) => hub.RouteBroadcast(roomCode, playerId, message);

        public void SendToPlayer(string targetPlayerId, RoomWireMessage message) =>
            hub.RouteToPlayer(roomCode, targetPlayerId, message);
    }
}
