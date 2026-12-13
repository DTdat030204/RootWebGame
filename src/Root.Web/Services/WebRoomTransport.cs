using Microsoft.JSInterop;
using Root.Core.Multiplayer;

namespace Root.Web.Services;

public sealed record BrowserSessionIdentity(string PlayerId, string DisplayName);

/// <summary>
/// Cầu nối C# <see cref="IRoomTransport"/> ↔ JS <c>roomP2p.js</c> (WebRTC DataChannel + BroadcastChannel).
/// Không cần server riêng, không ghi database hay lưu lịch sử ván đấu.
/// </summary>
public sealed class WebRoomTransport(IJSRuntime js) : IRoomTransport, IAsyncDisposable
{
    private IJSObjectReference? _module;
    private DotNetObjectReference<WebRoomTransport>? _selfRef;

    public event Action<RoomWireMessage>? MessageReceived;
    public event Action<string?>? UrlRoomCodeChanged;
    public event Action<int>? PeerCountChanged;
    public event Action? TransportReconnected;

    private async ValueTask<IJSObjectReference> EnsureModuleAsync()
    {
        if (_module is null)
        {
            _module = await js.InvokeAsync<IJSObjectReference>("import", "./js/roomP2p.js");
            _selfRef = DotNetObjectReference.Create(this);
            await _module.InvokeVoidAsync("registerHashWatcher", _selfRef);
        }
        return _module;
    }

    public async Task<BrowserSessionIdentity> GetOrCreateIdentityAsync()
    {
        var mod = await EnsureModuleAsync();
        return await mod.InvokeAsync<BrowserSessionIdentity>("getOrCreateSessionIdentity");
    }

    public async Task SetDisplayNameAsync(string displayName)
    {
        var mod = await EnsureModuleAsync();
        await mod.InvokeVoidAsync("setSessionDisplayName", displayName);
    }

    public async Task<string?> GetUrlRoomCodeAsync()
    {
        var mod = await EnsureModuleAsync();
        var raw = await mod.InvokeAsync<string?>("getUrlRoomCode");
        return RoomCodeGenerator.Normalize(raw);
    }

    public async Task SetUrlRoomCodeAsync(string? code)
    {
        var mod = await EnsureModuleAsync();
        await mod.InvokeVoidAsync("setUrlRoomCode", code);
    }

    public async Task<string> CopyRoomLinkAsync(string roomCode)
    {
        var mod = await EnsureModuleAsync();
        return await mod.InvokeAsync<string>("copyRoomLink", roomCode);
    }

    public async Task<bool> ConnectRoomAsync(string roomCode, string playerId, bool forceCreate)
    {
        var mod = await EnsureModuleAsync();
        _selfRef ??= DotNetObjectReference.Create(this);
        return await mod.InvokeAsync<bool>("connectRoom", roomCode, playerId, forceCreate, _selfRef);
    }

    public async Task DisconnectRoomAsync()
    {
        if (_module is null) return;
        await _module.InvokeVoidAsync("disconnectRoom");
    }

    public void EnsureGuestConnected() =>
        FireJs("ensureGuestConnected");

    // ------------------------------------------------------------------ IRoomTransport

    public void SendToHost(RoomWireMessage message) =>
        FireJs("sendToHost", RoomProtocolSerializer.Serialize(message));

    public void BroadcastFromHost(RoomWireMessage message) =>
        FireJs("broadcastFromHost", RoomProtocolSerializer.Serialize(message));

    public void SendToPlayer(string targetPlayerId, RoomWireMessage message) =>
        FireJs("sendToPlayer", targetPlayerId, RoomProtocolSerializer.Serialize(message));

    private void FireJs(string identifier, params object?[] args)
    {
        if (_module is null) return;
        _ = InvokeSafeAsync(_module, identifier, args);
    }

    private static async Task InvokeSafeAsync(IJSObjectReference mod, string identifier, object?[] args)
    {
        try
        {
            await mod.InvokeVoidAsync(identifier, args);
        }
        catch (JSDisconnectedException) { }
        catch (ObjectDisposedException) { }
    }

    // ------------------------------------------------------------------ Callbacks từ JS

    [JSInvokable]
    public void OnWireMessageJson(string json)
    {
        var msg = RoomProtocolSerializer.Deserialize(json);
        if (msg is not null)
            MessageReceived?.Invoke(msg);
    }

    [JSInvokable]
    public void OnUrlRoomCodeChanged(string rawCode) =>
        UrlRoomCodeChanged?.Invoke(RoomCodeGenerator.Normalize(rawCode));

    [JSInvokable]
    public void OnPeerCountChanged(int count) =>
        PeerCountChanged?.Invoke(Math.Max(1, count));

    [JSInvokable]
    public void OnTransportReconnected() =>
        TransportReconnected?.Invoke();

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try
            {
                await _module.InvokeVoidAsync("disconnectRoom");
                await _module.DisposeAsync();
            }
            catch (JSDisconnectedException) { }
            _module = null;
        }
        _selfRef?.Dispose();
        _selfRef = null;
    }
}
