using Root.Core;
using Root.Core.Map;
using Root.Core.Models;

namespace Root.Web.Services;

/// <summary>Giữ ván đấu hiện tại (hot-seat: 2 phe chơi chung 1 trình duyệt).</summary>
public sealed class GameSession(HttpClient http)
{
    public MapDefinition? MapDefinition { get; private set; }
    public GameEngine? Engine { get; private set; }
    public string? LastError { get; private set; }

    public bool IsReady => Engine is not null;

    public async Task LoadAsync()
    {
        if (MapDefinition is not null) return;
        var json = await http.GetStringAsync("data/autumn_map.json");
        MapDefinition = MapLoader.Parse(json);
        NewGame();
    }

    public void NewGame()
    {
        if (MapDefinition is null) return;
        Engine = GameSetup.CreateStandard(MapDefinition);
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
}
