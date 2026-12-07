using Root.Core.Enums;
using Root.Core.Factions;
using Root.Core.Models;

namespace Root.Core.Rules;

/// <summary>
/// Xử lý tập trung việc loại bỏ công trình và token trên bản đồ (dùng chung cho BattleResolver và Mob Raze)
/// để mọi trigger liên phe (như Price of Failure của Chuột Chũi) luôn được kích hoạt nhất quán.
/// </summary>
public static class PieceRemoval
{
    public static void DestroyBuilding(GameState state, Clearing clearing, Building building, Action<GameEvent>? emit = null)
    {
        if (!clearing.Buildings.Remove(building)) return;

        var fs = state.Factions[building.Owner];
        switch (fs)
        {
            case MarquiseState m when m.BuildingsPlaced.ContainsKey(building.Type):
                m.BuildingsPlaced[building.Type]--;
                break;
            case EyrieState e when building.Type == BuildingType.Roost:
                e.RoostsPlaced--;
                break;
            case DuchyState d when d.BuildingsPlaced.ContainsKey(building.Type):
                d.BuildingsPlaced[building.Type]--;
                break;
            case HundredsState h when building.Type == BuildingType.Stronghold:
                h.StrongholdsPlaced--;
                break;
        }

        emit?.Invoke(new BuildingDestroyedEvent(building.Owner, building.Type, clearing.Id));

        if (building.Owner == FactionId.UndergroundDuchy &&
            building.Type is BuildingType.Citadel or BuildingType.Market)
        {
            MinisterCatalog.ApplyPriceOfFailure(state, emit);
        }
    }

    public static void DestroyToken(GameState state, Clearing clearing, Token token)
    {
        if (!clearing.Tokens.Remove(token)) return;

        var fs = state.Factions[token.Owner];
        switch (fs)
        {
            case MarquiseState m when token.Type == TokenType.Wood:
                m.WoodSupply++;
                break;
            case DuchyState d when token.Type == TokenType.Tunnel:
                d.TunnelSupply = Math.Min(DuchyState.MaxTunnels, d.TunnelSupply + 1);
                break;
            case HundredsState h when token.Type == TokenType.Mob:
                h.MobSupply = Math.Min(HundredsState.MaxMobs, h.MobSupply + 1);
                break;
        }
    }
}
