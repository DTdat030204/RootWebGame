using Microsoft.JSInterop;

namespace Root.Web.Services;

/// <summary>
/// Cầu nối phát hiệu ứng âm thanh (SFX dựng sẵn qua Web Audio API hoặc file .mp3)
/// và nhạc nền (BGM) tùy chọn từ wwwroot/audio/.
/// </summary>
public sealed class AudioInterop(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    public bool IsMuted { get; private set; }

    private async ValueTask<IJSObjectReference?> EnsureModuleAsync()
    {
        if (_module is not null) return _module;
        try
        {
            _module = await js.InvokeAsync<IJSObjectReference>("import", "./js/audio.js?v=1");
            IsMuted = await _module.InvokeAsync<bool>("isMuted");
        }
        catch
        {
            // Bỏ qua nếu JS chưa sẵn sàng (prerender / unit test)
        }
        return _module;
    }

    public async Task InitAsync()
    {
        await EnsureModuleAsync();
    }

    public async Task PlaySfxAsync(string name)
    {
        if (IsMuted) return;
        var mod = await EnsureModuleAsync();
        if (mod is not null)
        {
            try { await mod.InvokeVoidAsync("playSfx", name); } catch { }
        }
    }

    public async Task PlayBgmAsync(string trackName)
    {
        var mod = await EnsureModuleAsync();
        if (mod is not null)
        {
            try { await mod.InvokeVoidAsync("playBgm", trackName); } catch { }
        }
    }

    public async Task<bool> ToggleMuteAsync()
    {
        var mod = await EnsureModuleAsync();
        if (mod is not null)
        {
            IsMuted = await mod.InvokeAsync<bool>("setMuted", !IsMuted);
        }
        return IsMuted;
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try { await _module.DisposeAsync(); } catch { }
            _module = null;
        }
    }
}
