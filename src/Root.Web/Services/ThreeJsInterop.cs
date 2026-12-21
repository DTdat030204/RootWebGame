using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Root.Web.Services;

/// <summary>
/// Cầu nối C# → Three.js. C# quyết định logic; JS chỉ nhận snapshot và vẽ cảnh 3D.
/// Chiều ngược lại (click vào bãi trống) đi qua DotNetObjectReference → [JSInvokable].
/// </summary>
public sealed class ThreeJsInterop(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    public bool IsInitialized { get; private set; }

    public async Task InitAsync<T>(ElementReference host, MapView map, DotNetObjectReference<T> callback) where T : class
    {
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./js/board3d.js?v=45");
        await _module.InvokeVoidAsync("initBoard", host, map, callback);
        IsInitialized = true;
    }

    public async Task RenderStateAsync(BoardSnapshot snapshot)
    {
        if (_module is null || !IsInitialized) return;
        await _module.InvokeVoidAsync("updateState", snapshot);
    }

    public async Task HighlightAsync(int? selected, IEnumerable<int> targets)
    {
        if (_module is null || !IsInitialized) return;
        await _module.InvokeVoidAsync("highlight", selected, targets.ToArray());
    }

    public async Task FocusClearingAsync(int clearingId)
    {
        if (_module is null || !IsInitialized) return;
        await _module.InvokeVoidAsync("focusClearing", clearingId);
    }

    public async Task ResetCameraOverviewAsync()
    {
        if (_module is null || !IsInitialized) return;
        await _module.InvokeVoidAsync("resetCameraOverview");
    }

    public async Task SpawnBoardPopupsAsync(IEnumerable<BoardPopupView> popups)
    {
        if (_module is null || !IsInitialized) return;
        var list = popups.ToArray();
        if (list.Length == 0) return;
        await _module.InvokeVoidAsync("spawnBoardPopups", (object)list);
    }

    public async Task AnimateMovesAsync(IEnumerable<BoardMoveAnimView> moves)
    {
        if (_module is null || !IsInitialized) return;
        var list = moves.ToArray();
        if (list.Length == 0) return;
        await _module.InvokeVoidAsync("animateMoves", (object)list);
    }

    public async Task SetCombatClearingAsync(int? clearingId)
    {
        if (_module is null || !IsInitialized) return;
        await _module.InvokeVoidAsync("setCombatClearing", clearingId);
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is null) return;
        try
        {
            await _module.InvokeVoidAsync("disposeBoard");
            await _module.DisposeAsync();
        }
        catch (JSDisconnectedException) { }
        _module = null;
        IsInitialized = false;
    }
}
