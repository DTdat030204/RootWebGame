using Root.Core.Enums;
using Root.Core.Map;
using Root.Core.Models;

namespace Root.Core.Multiplayer;

/// <summary>
/// Quản lý phiên phòng chơi nhiều người theo mã phòng (vd: #TZK6) hoàn toàn trong bộ nhớ (in-memory, không DB):
/// - Host đóng vai trò nguồn chân lý (authoritative), xác thực PlayerId, quyền sở hữu phe &amp; lượt đi qua <see cref="GameEngine.TryApplyForPlayer"/>.
/// - Mọi hành động hợp lệ được đánh số thứ tự (Sequence) và phát đồng bộ cho toàn bộ thành viên trong phòng cùng cập nhật bàn cờ.
/// - Hỗ trợ người mới vào / F5 tải lại nhận Snapshot của phiên hiện tại, và Reset ván mới xoá sạch trạng thái cũ.
/// </summary>
public sealed class RoomPeerSession : IDisposable
{
    private readonly MapDefinition _map;
    private readonly IRoomTransport _transport;
    private readonly List<CommittedRoomAction> _committedActions = new();
    private readonly HashSet<string> _knownPlayers = new();

    private int _matchGeneration = 1;
    private int _roomSeed;
    private int _initialPlayers;
    private int _initialFactionsPerPlayer;
    private int _appliedSequence;
    private ActionResult? _lastRemoteResponse;
    private DateTime _lastHostMessageUtc = DateTime.UtcNow;
    private DateTime _lastSyncRequestUtc = DateTime.MinValue;

    /// <summary>Khoảng thời gian tối thiểu giữa 2 lần xin đồng bộ do heartbeat / watchdog (tránh spam Host).</summary>
    public static readonly TimeSpan SyncRequestCooldown = TimeSpan.FromMilliseconds(1500);

    public string RoomCode { get; }
    public string PlayerId { get; }
    public string DisplayName { get; private set; }
    public bool IsHost { get; }
    public bool IsSynced { get; private set; }

    public GameEngine Engine { get; private set; }
    public string? LastError { get; private set; }
    public IReadOnlyCollection<string> ConnectedPlayers => _knownPlayers;
    public int AppliedSequence => _appliedSequence;
    public int MatchGeneration => _matchGeneration;

    private readonly bool _manualPhaseFlow;

    public event Action? StateSynced;
    public event Action<string>? ActionRejected;

    public RoomPeerSession(
        MapDefinition map,
        string roomCode,
        string playerId,
        string displayName,
        bool isHost,
        IRoomTransport transport,
        int initialPlayers = 2,
        int initialFactionsPerPlayer = 2,
        int? seed = null,
        bool manualPhaseFlow = false)
    {
        _map = map;
        _manualPhaseFlow = manualPhaseFlow;
        RoomCode = RoomCodeGenerator.Normalize(roomCode) ?? throw new ArgumentException("Mã phòng không hợp lệ.");
        PlayerId = string.IsNullOrWhiteSpace(playerId) ? throw new ArgumentException("Thiếu PlayerId.") : playerId.Trim();
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? PlayerId : displayName.Trim();
        IsHost = isHost;
        IsSynced = isHost;
        _transport = transport;
        _initialPlayers = initialPlayers;
        _initialFactionsPerPlayer = initialFactionsPerPlayer;
        _roomSeed = seed ?? Random.Shared.Next(1, int.MaxValue);

        _knownPlayers.Add(PlayerId);
        Engine = CreateFreshLobbyEngine(_roomSeed, IsHost ? PlayerId : null);
        _transport.MessageReceived += OnTransportMessageReceived;

        if (IsHost)
        {
            // Chủ phòng tự động nhận ghế Người chơi 1
            SubmitAction(new ClaimSeatAction(PlayerId, DisplayName, 1));
        }
        else
        {
            RequestJoinAndSync();
        }
    }

    /// <summary>
    /// Xin Host gửi lại toàn bộ Snapshot. Khi chưa đồng bộ lần nào gửi "join" (Host tự cấp ghế trống),
    /// khi đã đồng bộ rồi chỉ gửi "sync" (không tự nhận lại ghế mà người chơi đã chủ động nhường).
    /// </summary>
    public void RequestJoinAndSync()
    {
        if (IsHost) return;
        _lastSyncRequestUtc = DateTime.UtcNow;
        _transport.SendToHost(new RoomWireMessage(
            Kind: IsSynced ? "sync" : "join",
            RoomCode: RoomCode,
            SenderPlayerId: PlayerId,
            SenderName: DisplayName,
            MatchGeneration: _matchGeneration,
            Sequence: _appliedSequence));
    }

    private void RequestSyncThrottled()
    {
        if (DateTime.UtcNow - _lastSyncRequestUtc < SyncRequestCooldown) return;
        RequestJoinAndSync();
    }

    /// <summary>
    /// Host gọi định kỳ (vd 2 giây/lần): phát nhịp tim chứa MatchGeneration + Sequence + mã băm trạng thái
    /// để mọi máy khách tự phát hiện bị lệch / mất gói tin và xin đồng bộ lại ngay cả khi không có hành động mới.
    /// </summary>
    public void BroadcastHeartbeat()
    {
        if (!IsHost) return;
        _transport.BroadcastFromHost(new RoomWireMessage(
            Kind: "heartbeat",
            RoomCode: RoomCode,
            SenderPlayerId: PlayerId,
            MatchGeneration: _matchGeneration,
            Sequence: _appliedSequence,
            StateHash: ComputeSyncHash(Engine)));
    }

    /// <summary>
    /// Máy khách gọi định kỳ: nếu quá lâu không nhận được gói nào từ Host (mất kết nối tạm thời, tab bị treo...)
    /// hoặc vẫn chưa nhận được Snapshot gốc thì chủ động xin đồng bộ lại.
    /// </summary>
    public void CheckHostLiveness(TimeSpan silenceThreshold)
    {
        if (IsHost) return;
        if (!IsSynced || DateTime.UtcNow - _lastHostMessageUtc > silenceThreshold)
            RequestSyncThrottled();
    }

    /// <summary>
    /// Mã băm đồng bộ bao gồm cả trạng thái Lobby (ghế, phá đã chọn, số người) lẫn bộ bài,
    /// để phát hiện lệch ngay cả ở màn hình chọn phe (nơi bộ bài chưa thay đổi).
    /// </summary>
    public static int ComputeSyncHash(GameEngine engine)
    {
        var s = engine.State;
        var h = new HashCode();
        h.Add(s.ComputeCardSyncHash());
        h.Add((int)s.MatchPhase);
        h.Add(s.Setup.PlayerCount);
        h.Add(s.Setup.FactionsPerPlayer);
        foreach (var slot in s.Setup.Slots.OrderBy(x => x.SlotIndex))
        {
            h.Add(slot.SlotIndex);
            h.Add(slot.PlayerNumber);
            h.Add(slot.Faction.HasValue ? (int)slot.Faction.Value : -1);
        }
        foreach (var kv in s.SeatOwners.OrderBy(x => x.Key))
        {
            h.Add(kv.Key);
            h.Add(kv.Value, StringComparer.Ordinal);
        }
        h.Add(s.Setup.CurrentSetupIndex);
        h.Add((int)s.CurrentTurn);
        h.Add((int)s.CurrentPhase);
        h.Add(s.RoundNumber);
        return h.ToHashCode();
    }

    /// <summary>
    /// Gửi một hành động dưới danh nghĩa <see cref="PlayerId"/> của phiên này.
    /// Nếu là Host: kiểm tra &amp; thực thi ngay rồi phát cho cả phòng.
    /// Nếu là Guest: kiểm tra sơ bộ quyền tại chỗ rồi gửi lên Host duyệt và đồng bộ.
    /// </summary>
    public ActionResult SubmitAction(GameAction action)
    {
        LastError = null;
        if (IsHost)
            return ProcessSubmitAtHost(PlayerId, action);

        // Kiểm tra nhanh phía client để báo lỗi tức thì nếu rõ ràng sai quyền hoặc trái lượt
        var precheck = Engine.AuthorizePlayerAction(PlayerId, action);
        if (!precheck.Success)
        {
            LastError = precheck.Error;
            ActionRejected?.Invoke(precheck.Error!);
            return precheck;
        }

        _lastRemoteResponse = null;
        var reqId = Guid.NewGuid().ToString("N")[..8];
        _transport.SendToHost(new RoomWireMessage(
            Kind: "submit",
            RoomCode: RoomCode,
            SenderPlayerId: PlayerId,
            SenderName: DisplayName,
            RequestId: reqId,
            MatchGeneration: _matchGeneration,
            Action: action));

        // Với transport đồng bộ (như InMemoryRoomHub), phản hồi đến ngay lập tức; với WebRTC bất đồng bộ thì chờ gói tin về.
        return _lastRemoteResponse ?? ActionResult.Ok();
    }

    /// <summary>
    /// Chủ phòng tạo ván mới trong phòng: xoá sạch trạng thái/lệnh ván cũ trong RAM (không lưu lịch sử),
    /// tạo seed mới và tự động giữ ghế cho các người chơi đang có mặt.
    /// </summary>
    public ActionResult ResetMatch(int? playerCount = null, int? factionsPerPlayer = null, int? newSeed = null)
    {
        if (!IsHost)
        {
            const string err = "Chỉ chủ phòng mới được Reset / tạo ván mới trong phòng.";
            LastError = err;
            ActionRejected?.Invoke(err);
            return ActionResult.Fail(err);
        }

        var previousSeats = Engine.State.SeatOwners.ToDictionary(kv => kv.Key, kv => kv.Value);
        var previousNames = Engine.State.PlayerNames.ToDictionary(kv => kv.Key, kv => kv.Value);

        _initialPlayers = playerCount ?? Engine.State.Setup.PlayerCount;
        _initialFactionsPerPlayer = factionsPerPlayer ?? Engine.State.Setup.FactionsPerPlayer;
        _matchGeneration++;
        _roomSeed = newSeed ?? Random.Shared.Next(1, int.MaxValue);
        _committedActions.Clear();
        _appliedSequence = 0;

        Engine = CreateFreshLobbyEngine(_roomSeed, PlayerId);

        foreach (var (seat, ownerId) in previousSeats.OrderBy(kv => kv.Key))
        {
            if (seat > _initialPlayers) continue;
            string name = previousNames.TryGetValue(ownerId, out var n) ? n : ownerId;
            CommitTrustedHostSetupAction(ownerId, new ClaimSeatAction(ownerId, name, seat), broadcast: false);
        }

        LastError = null;
        var snapshotMsg = BuildSnapshotMessage();
        _transport.BroadcastFromHost(snapshotMsg);
        StateSynced?.Invoke();
        return ActionResult.Ok();
    }

    public RoomWireMessage BuildSnapshotMessage() => new(
        Kind: "snapshot",
        RoomCode: RoomCode,
        SenderPlayerId: PlayerId,
        MatchGeneration: _matchGeneration,
        Sequence: _appliedSequence,
        StateHash: Engine.State.ComputeCardSyncHash(),
        Snapshot: new RoomSnapshotDto(
            RoomCode: RoomCode,
            MatchGeneration: _matchGeneration,
            RoomSeed: _roomSeed,
            HostPlayerId: Engine.State.HostPlayerId ?? PlayerId,
            InitialPlayerCount: _initialPlayers,
            InitialFactionsPerPlayer: _initialFactionsPerPlayer,
            Actions: _committedActions.ToList()));

    // ------------------------------------------------------------------ Xử lý gói tin đồng bộ

    private void OnTransportMessageReceived(RoomWireMessage msg)
    {
        if (!string.Equals(RoomCodeGenerator.Normalize(msg.RoomCode), RoomCode, StringComparison.OrdinalIgnoreCase))
            return;

        _knownPlayers.Add(msg.SenderPlayerId);
        if (!IsHost) _lastHostMessageUtc = DateTime.UtcNow;

        if (IsHost)
        {
            HandleMessageAtHost(msg);
        }
        else
        {
            HandleMessageAtGuest(msg);
        }
    }

    private void HandleMessageAtHost(RoomWireMessage msg)
    {
        switch (msg.Kind)
        {
            case "join":
                string guestId = msg.SenderPlayerId;
                string guestName = string.IsNullOrWhiteSpace(msg.SenderName) ? guestId : msg.SenderName.Trim();
                Engine.State.PlayerNames[guestId] = guestName;

                // Nếu đang ở Lobby và khách chưa có ghế, tự gán ghế trống đầu tiên cho khách
                if (Engine.MatchPhase == MatchPhase.Lobby && !Engine.State.SeatOwners.ContainsValue(guestId))
                {
                    int freeSeat = Enumerable.Range(1, Engine.State.Setup.PlayerCount)
                        .FirstOrDefault(s => !Engine.State.SeatOwners.ContainsKey(s));
                    if (freeSeat > 0)
                    {
                        ProcessSubmitAtHost(guestId, new ClaimSeatAction(guestId, guestName, freeSeat));
                    }
                }

                // Gửi toàn bộ snapshot hiện tại của phòng cho khách vừa vào / vừa F5
                _transport.SendToPlayer(guestId, BuildSnapshotMessage());
                StateSynced?.Invoke();
                break;

            case "sync":
                // Khách đã đồng bộ trước đó nhưng phát hiện lệch nhịp → chỉ gửi lại Snapshot, không tự cấp ghế
                _transport.SendToPlayer(msg.SenderPlayerId, BuildSnapshotMessage());
                break;

            case "submit":
                if (msg.Action is null) return;
                if (msg.MatchGeneration != _matchGeneration)
                {
                    _transport.SendToPlayer(msg.SenderPlayerId, BuildSnapshotMessage());
                    return;
                }

                var res = ProcessSubmitAtHost(msg.SenderPlayerId, msg.Action);
                if (!res.Success)
                {
                    _transport.SendToPlayer(msg.SenderPlayerId, new RoomWireMessage(
                        Kind: "rejected",
                        RoomCode: RoomCode,
                        SenderPlayerId: PlayerId,
                        RequestId: msg.RequestId,
                        MatchGeneration: _matchGeneration,
                        Error: res.Error));
                }
                break;
        }
    }

    private void HandleMessageAtGuest(RoomWireMessage msg)
    {
        switch (msg.Kind)
        {
            case "snapshot":
                if (msg.Snapshot is null) return;
                ApplySnapshot(msg.Snapshot);
                break;

            case "heartbeat":
                if (!IsSynced ||
                    msg.MatchGeneration != _matchGeneration ||
                    msg.Sequence != _appliedSequence ||
                    (msg.StateHash.HasValue && msg.StateHash.Value != ComputeSyncHash(Engine)))
                {
                    RequestSyncThrottled();
                }
                break;

            case "committed":
                if (msg.Action is null) return;
                if (!IsSynced)
                {
                    // Chưa nhận Snapshot gốc (chứa RoomSeed xáo bài của Host) → xin đồng bộ toàn phần ngay
                    RequestJoinAndSync();
                    return;
                }
                if (msg.MatchGeneration != _matchGeneration || msg.Sequence != _appliedSequence + 1)
                {
                    // Lệch nhịp gói tin → xin đồng bộ lại toàn phần từ Host
                    if (msg.Sequence <= _appliedSequence && msg.MatchGeneration == _matchGeneration)
                        return; // gói tin trùng lặp (vd qua cả BroadcastChannel & WebRTC) → bỏ qua an toàn
                    RequestJoinAndSync();
                    return;
                }

                var res = Engine.TryApplyForPlayer(msg.SenderPlayerId, msg.Action);
                if (!res.Success)
                {
                    RequestJoinAndSync();
                    return;
                }

                // Đối chiếu mã băm bộ bài & bài trên tay giữa Host và Guest để đảm bảo chia/rút bài đồng bộ 100%
                if (msg.StateHash.HasValue && Engine.State.ComputeCardSyncHash() != msg.StateHash.Value)
                {
                    RequestJoinAndSync();
                    return;
                }

                _appliedSequence = msg.Sequence;
                _committedActions.Add(new CommittedRoomAction(msg.Sequence, msg.SenderPlayerId, msg.Action));
                LastError = null;
                _lastRemoteResponse = ActionResult.Ok();
                StateSynced?.Invoke();
                break;

            case "rejected":
                LastError = msg.Error ?? "Hành động bị từ chối.";
                _lastRemoteResponse = ActionResult.Fail(LastError);
                ActionRejected?.Invoke(LastError);
                StateSynced?.Invoke();
                break;
        }
    }

    private ActionResult ProcessSubmitAtHost(string actingPlayerId, GameAction action)
    {
        // Chủ phòng gắn hạt giống xáo bài (DeckSeed) tất định ngay trên lệnh bắt đầu trận để mọi client chia bài khớp tuyệt đối
        if (action is StartMatchSetupAction start && !start.DeckSeed.HasValue)
        {
            int derivedSeed = unchecked((_roomSeed * 397) ^ (_matchGeneration * 7919) ^ (_appliedSequence + 1));
            if (derivedSeed == 0) derivedSeed = _roomSeed != 0 ? _roomSeed : 1;
            action = start with { DeckSeed = Math.Abs(derivedSeed == int.MinValue ? 1 : derivedSeed) };
        }

        var res = Engine.TryApplyForPlayer(actingPlayerId, action);
        if (!res.Success)
        {
            if (actingPlayerId == PlayerId)
            {
                LastError = res.Error;
                ActionRejected?.Invoke(res.Error!);
            }
            return res;
        }

        _appliedSequence++;
        _committedActions.Add(new CommittedRoomAction(_appliedSequence, actingPlayerId, action));

        _transport.BroadcastFromHost(new RoomWireMessage(
            Kind: "committed",
            RoomCode: RoomCode,
            SenderPlayerId: actingPlayerId,
            MatchGeneration: _matchGeneration,
            Sequence: _appliedSequence,
            Action: action,
            StateHash: Engine.State.ComputeCardSyncHash()));

        StateSynced?.Invoke();
        return ActionResult.Ok();
    }

    private void CommitTrustedHostSetupAction(string actingPlayerId, GameAction action, bool broadcast)
    {
        if (!Engine.TryApplyForPlayer(actingPlayerId, action).Success) return;
        _appliedSequence++;
        _committedActions.Add(new CommittedRoomAction(_appliedSequence, actingPlayerId, action));
        if (broadcast)
        {
            _transport.BroadcastFromHost(new RoomWireMessage(
                Kind: "committed",
                RoomCode: RoomCode,
                SenderPlayerId: actingPlayerId,
                MatchGeneration: _matchGeneration,
                Sequence: _appliedSequence,
                Action: action,
                StateHash: Engine.State.ComputeCardSyncHash()));
        }
    }

    private void ApplySnapshot(RoomSnapshotDto snap)
    {
        int snapLastSeq = snap.Actions.Count == 0 ? 0 : snap.Actions.Max(a => a.Sequence);
        // Bỏ qua Snapshot cũ đến trễ (vd: trả lời cho yêu cầu đồng bộ trước đó) để không làm trạng thái bị lùi lại
        if (IsSynced && snap.MatchGeneration == _matchGeneration && snapLastSeq < _appliedSequence)
            return;

        _matchGeneration = snap.MatchGeneration;
        _roomSeed = snap.RoomSeed;
        _initialPlayers = snap.InitialPlayerCount;
        _initialFactionsPerPlayer = snap.InitialFactionsPerPlayer;
        _committedActions.Clear();
        _appliedSequence = 0;

        var rebuilt = CreateFreshLobbyEngine(snap.RoomSeed, snap.HostPlayerId);
        foreach (var item in snap.Actions.OrderBy(a => a.Sequence))
        {
            rebuilt.TryApplyForPlayer(item.PlayerId, item.Action);
            _committedActions.Add(item);
            _appliedSequence = item.Sequence;
        }

        Engine = rebuilt;
        IsSynced = true;
        LastError = null;
        StateSynced?.Invoke();
    }

    private GameEngine CreateFreshLobbyEngine(int seed, string? hostPlayerId)
    {
        var eng = GameSetup.CreateLobby(_map, _initialPlayers, _initialFactionsPerPlayer, seed: seed, manualPhaseFlow: _manualPhaseFlow);
        eng.State.HostPlayerId = hostPlayerId;
        return eng;
    }

    public void Dispose()
    {
        _transport.MessageReceived -= OnTransportMessageReceived;
    }
}
