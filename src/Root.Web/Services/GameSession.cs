using Root.Core;
using Root.Core.Enums;
using Root.Core.Map;
using Root.Core.Models;
using Root.Core.Multiplayer;

namespace Root.Web.Services;

/// <summary>
/// Quản lý phiên chơi hiện tại hoàn toàn trong bộ nhớ trình duyệt (in-memory, không DB, không lưu lịch sử).
/// Hỗ trợ cả 2 chế độ:
/// - Chơi trên cùng máy (Local Hot-Seat, không có #CODE trên URL).
/// - Phòng chơi nhiều người qua link / mã phòng (vd: #TZK6) đồng bộ thời gian thực qua WebRTC P2P + BroadcastChannel.
/// </summary>
public sealed class GameSession : IDisposable
{
    private readonly HttpClient _http;
    private readonly WebRoomTransport _transport;
    private GameEngine? _localEngine;
    private CancellationTokenSource? _heartbeatCts;

    public MapDefinition? MapDefinition { get; private set; }
    public RoomPeerSession? RoomSession { get; private set; }
    public GameEngine? Engine => RoomSession?.Engine ?? _localEngine;

    public bool IsOnlineRoom => RoomSession is not null;
    public bool IsRoomSynced => RoomSession?.IsSynced ?? true;
    public bool IsConnectingRoom { get; private set; }
    public string? RoomCode => RoomSession?.RoomCode;
    public bool IsRoomHost => RoomSession?.IsHost ?? true;
    public string LocalPlayerId { get; private set; } = "local";
    public string LocalPlayerName { get; private set; } = "Người chơi 1";
    public int ConnectedPeerCount { get; private set; } = 1;

    public string? LastError { get; private set; }
    public string? StatusMessage { get; private set; }

    public event Action? StateChanged;
    public event Action<GameEvent>? DomainEventReceived;

    public bool IsReady => Engine is not null;

    public GameSession(HttpClient http, WebRoomTransport transport)
    {
        _http = http;
        _transport = transport;
        _transport.UrlRoomCodeChanged += OnUrlRoomCodeChanged;
        _transport.PeerCountChanged += OnPeerCountChanged;
        _transport.TransportReconnected += OnTransportReconnected;
    }

    public async Task LoadAsync()
    {
        if (MapDefinition is not null) return;
        var json = await _http.GetStringAsync("data/autumn_map.json");
        MapDefinition = MapLoader.Parse(json);

        var identity = await _transport.GetOrCreateIdentityAsync();
        LocalPlayerId = identity.PlayerId;
        LocalPlayerName = identity.DisplayName;

        var urlCode = await _transport.GetUrlRoomCodeAsync();
        if (!string.IsNullOrEmpty(urlCode))
        {
            await JoinOnlineRoomAsync(urlCode, forceCreate: false);
        }
        else
        {
            ResetToLobby(playerCount: 2, factionsPerPlayer: 2);
        }
    }

    public async Task UpdateDisplayNameAsync(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) return;
        LocalPlayerName = newName.Trim();
        await _transport.SetDisplayNameAsync(LocalPlayerName);

        if (RoomSession is not null && Engine?.MatchPhase == MatchPhase.Lobby)
        {
            var mySeats = Engine.State.SeatOwners
                .Where(kv => kv.Value == LocalPlayerId)
                .Select(kv => kv.Key)
                .ToList();
            foreach (var seat in mySeats)
                RoomSession.SubmitAction(new ClaimSeatAction(LocalPlayerId, LocalPlayerName, seat));
        }
        NotifyChanged();
    }

    public Task<bool> CreateOnlineRoomAsync()
    {
        var code = RoomCodeGenerator.Generate(4);
        return JoinOnlineRoomAsync(code, forceCreate: true);
    }

    public async Task<bool> JoinOnlineRoomAsync(string? rawCode, bool forceCreate = false)
    {
        if (MapDefinition is null) return false;
        var code = RoomCodeGenerator.Normalize(rawCode);
        if (code is null)
        {
            LastError = "Mã phòng không hợp lệ (cần 3–12 ký tự chữ hoặc số, ví dụ #TZK6).";
            NotifyChanged();
            return false;
        }

        IsConnectingRoom = true;
        LastError = null;
        StatusMessage = null;
        NotifyChanged();

        try
        {
            DetachCurrentEngines();
            bool isHost = await _transport.ConnectRoomAsync(code, LocalPlayerId, forceCreate);
            ConnectedPeerCount = isHost ? 1 : 2;

            RoomSession = new RoomPeerSession(
                MapDefinition,
                code,
                LocalPlayerId,
                LocalPlayerName,
                isHost,
                _transport,
                initialPlayers: 2,
                initialFactionsPerPlayer: 2,
                manualPhaseFlow: true);

            RoomSession.StateSynced += OnRoomStateSynced;
            RoomSession.ActionRejected += OnRoomActionRejected;
            StartHeartbeatLoop();
            StatusMessage = isHost
                ? $"Đã mở phòng #{code}. Hãy gửi link cho bạn bè cùng vào!"
                : $"Đã tham gia phòng #{code}.";
            return true;
        }
        catch (Exception ex)
        {
            LastError = $"Không thể kết nối phòng #{code}: {ex.Message}";
            ResetLocalLobbyInternal(2, 2);
            return false;
        }
        finally
        {
            IsConnectingRoom = false;
            NotifyChanged();
        }
    }

    public async Task LeaveOnlineRoomAsync()
    {
        DetachCurrentEngines();
        await _transport.DisconnectRoomAsync();
        await _transport.SetUrlRoomCodeAsync(null);
        ConnectedPeerCount = 1;
        StatusMessage = null;
        ResetLocalLobbyInternal(2, 2);
        NotifyChanged();
    }

    public async Task CopyRoomLinkAsync()
    {
        if (string.IsNullOrEmpty(RoomCode)) return;
        var url = await _transport.CopyRoomLinkAsync(RoomCode);
        StatusMessage = $"📋 Đã sao chép link mời: {url}";
        NotifyChanged();
    }

    public void ResetToLobby(int playerCount = 2, int factionsPerPlayer = 2)
    {
        if (MapDefinition is null) return;
        StatusMessage = null;

        if (RoomSession is not null)
        {
            var res = RoomSession.ResetMatch(playerCount, factionsPerPlayer);
            LastError = res.Success ? null : res.Error;
            NotifyChanged();
            return;
        }

        ResetLocalLobbyInternal(playerCount, factionsPerPlayer);
        NotifyChanged();
    }

    public bool Apply(GameAction action)
    {
        if (Engine is null) return false;
        StatusMessage = null;

        if (RoomSession is not null)
        {
            var res = RoomSession.SubmitAction(action);
            LastError = res.Success ? null : (res.Error ?? RoomSession.LastError);
            NotifyChanged();
            return res.Success;
        }

        var localResult = Engine.TryApply(action);
        LastError = localResult.Success ? null : localResult.Error;
        NotifyChanged();
        return localResult.Success;
    }

    public bool CanLocalPlayerControl(FactionId faction) =>
        !IsOnlineRoom || (Engine?.State.CanPlayerControlFaction(LocalPlayerId, faction) ?? false);

    public bool OwnsSeat(int playerNumber) =>
        !IsOnlineRoom || (Engine?.State.SeatOwners.TryGetValue(playerNumber, out var owner) == true && owner == LocalPlayerId);

    public void ClearError()
    {
        LastError = null;
        StatusMessage = null;
        NotifyChanged();
    }

    public void ForceResync()
    {
        if (RoomSession is null) return;
        _transport.EnsureGuestConnected();
        RoomSession.RequestJoinAndSync();
    }

    private void StartHeartbeatLoop()
    {
        _heartbeatCts?.Cancel();
        _heartbeatCts?.Dispose();
        _heartbeatCts = new CancellationTokenSource();
        var token = _heartbeatCts.Token;
        _ = RunHeartbeatLoopAsync(token);
    }

    private async Task RunHeartbeatLoopAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        try
        {
            while (await timer.WaitForNextTickAsync(token))
            {
                var session = RoomSession;
                if (session is null) break;
                if (session.IsHost)
                {
                    session.BroadcastHeartbeat();
                }
                else
                {
                    _transport.EnsureGuestConnected();
                    session.CheckHostLiveness(TimeSpan.FromSeconds(4));
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    private void ResetLocalLobbyInternal(int playerCount, int factionsPerPlayer)
    {
        if (MapDefinition is null) return;
        DetachCurrentEngines();
        _localEngine = GameSetup.CreateLobby(MapDefinition, playerCount, factionsPerPlayer, manualPhaseFlow: true);
        _localEngine.DomainEventPublished += OnDomainEvent;
        LastError = null;
    }

    private void DetachCurrentEngines()
    {
        _heartbeatCts?.Cancel();
        _heartbeatCts?.Dispose();
        _heartbeatCts = null;

        if (_localEngine is not null)
        {
            _localEngine.DomainEventPublished -= OnDomainEvent;
            _localEngine = null;
        }
        if (RoomSession is not null)
        {
            RoomSession.StateSynced -= OnRoomStateSynced;
            RoomSession.ActionRejected -= OnRoomActionRejected;
            RoomSession.Dispose();
            RoomSession = null;
        }
    }

    private void OnRoomStateSynced()
    {
        LastError = RoomSession?.LastError;
        NotifyChanged();
    }

    private void OnRoomActionRejected(string error)
    {
        LastError = error;
        NotifyChanged();
    }

    private void OnUrlRoomCodeChanged(string? newCode)
    {
        if (string.IsNullOrEmpty(newCode))
        {
            if (IsOnlineRoom) _ = LeaveOnlineRoomAsync();
        }
        else if (!string.Equals(newCode, RoomCode, StringComparison.OrdinalIgnoreCase))
        {
            _ = JoinOnlineRoomAsync(newCode, forceCreate: false);
        }
    }

    private void OnPeerCountChanged(int count)
    {
        ConnectedPeerCount = Math.Max(count, RoomSession?.ConnectedPlayers.Count ?? 1);
        NotifyChanged();
    }

    private void OnTransportReconnected() => RoomSession?.RequestJoinAndSync();

    private void OnDomainEvent(GameEvent ev) => DomainEventReceived?.Invoke(ev);

    private void NotifyChanged() => StateChanged?.Invoke();

    public void Dispose()
    {
        _transport.UrlRoomCodeChanged -= OnUrlRoomCodeChanged;
        _transport.PeerCountChanged -= OnPeerCountChanged;
        _transport.TransportReconnected -= OnTransportReconnected;
        DetachCurrentEngines();
    }
}
