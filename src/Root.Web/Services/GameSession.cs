using Root.Core;
using Root.Core.Map;
using Root.Core.Models;

namespace Root.Web.Services;

/// <summary>
/// Giữ ván đấu hiện tại. Mặc định khởi tạo chế độ 2 người chơi (mỗi người điều khiển 2 phe — tổng 4 phe quân sự).
/// Lắng nghe Event/State Diff từ GameEngine để tầng UI tự động đồng bộ.
/// </summary>
public sealed class GameSession(HttpClient http)
{
    public MapDefinition? MapDefinition { get; private set; }
    public GameEngine? Engine { get; private set; }
    public string? LastError { get; private set; }
    public bool FourFactionMode { get; private set; } = true;

    public event Action<GameEvent>? DomainEventReceived;

    public bool IsReady => Engine is not null;

    public async Task LoadAsync()
    {
        if (MapDefinition is not null) return;
        var json = await http.GetStringAsync("data/autumn_map.json");
        MapDefinition = MapLoader.Parse(json);
        NewGame(fourFactions: true);
    }

    public void NewGame(bool? fourFactions = null)
    {
        if (MapDefinition is null) return;
        if (Engine is not null) Engine.DomainEventPublished -= OnDomainEvent;

        if (fourFactions.HasValue) FourFactionMode = fourFactions.Value;
        Engine = FourFactionMode
            ? GameSetup.CreateFourFaction(MapDefinition)
            : GameSetup.CreateStandard(MapDefinition);

        Engine.DomainEventPublished += OnDomainEvent;
        LastError = null;
    }

    public bool Apply(GameAction action)
    {
        if (Engine is null) return false;
        var result = Engine.TryApply(action);
        LastError = result.Success ? null : result.Error;
        return result.Success;
    }

    public void ClearError() => LastError = null;

    private void OnDomainEvent(GameEvent ev) => DomainEventReceived?.Invoke(ev);
}
