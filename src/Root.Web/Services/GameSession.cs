using Root.Core;
using Root.Core.Map;
using Root.Core.Models;

namespace Root.Web.Services;

/// <summary>
/// Giữ trạng thái ván đấu hiện tại trong bộ nhớ (in-memory).
/// Khi mở trang hoặc bấm Thiết lập ván mới, luôn khởi tạo ở màn hình chờ chọn phe (MatchPhase.Lobby).
/// </summary>
public sealed class GameSession(HttpClient http)
{
    public MapDefinition? MapDefinition { get; private set; }
    public GameEngine? Engine { get; private set; }
    public string? LastError { get; private set; }

    public event Action<GameEvent>? DomainEventReceived;

    public bool IsReady => Engine is not null;

    public async Task LoadAsync()
    {
        if (MapDefinition is not null) return;
        var json = await http.GetStringAsync("data/autumn_map.json");
        MapDefinition = MapLoader.Parse(json);
        ResetToLobby(playerCount: 2, factionsPerPlayer: 2);
    }

    public void ResetToLobby(int playerCount = 2, int factionsPerPlayer = 2)
    {
        if (MapDefinition is null) return;
        if (Engine is not null) Engine.DomainEventPublished -= OnDomainEvent;

        Engine = GameSetup.CreateLobby(MapDefinition, playerCount, factionsPerPlayer);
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
