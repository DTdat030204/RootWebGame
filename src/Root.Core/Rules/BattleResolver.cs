using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Rules;

public sealed record BattleResult(
    int RollHigh, int RollLow,
    int HitsOnDefender, int HitsOnAttacker,
    int AttackerPointsScored, int DefenderPointsScored);

/// <summary>
/// Giải quyết trận đánh: kẻ tấn công lấy xúc xắc cao, phòng thủ lấy xúc xắc thấp,
/// số hit tối đa bằng số quân lính của mỗi bên. Phòng thủ không có quân → +1 hit (Defenseless).
/// Hit loại quân lính trước, sau đó công trình, rồi token. Mỗi công trình/token bị phá = +1 VP.
/// </summary>
public static class BattleResolver
{
    public static ActionResult Validate(GameState state, FactionId attacker, int clearingId, FactionId defender)
    {
        if (attacker == defender) return ActionResult.Fail("Không thể tự tấn công chính mình.");
        if (!state.Clearings.TryGetValue(clearingId, out var c)) return ActionResult.Fail("Bãi trống không tồn tại.");
        if (c.Warriors[attacker] == 0) return ActionResult.Fail("Cần có quân lính tại bãi trống để tấn công.");
        if (!c.HasAnyPiece(defender)) return ActionResult.Fail("Phe phòng thủ không có quân cờ ở đây.");
        return ActionResult.Ok();
    }

    public static BattleResult Resolve(GameState state, IDiceRoller dice, FactionId attacker, int clearingId, FactionId defender)
    {
        var c = state.Clearings[clearingId];
        var (a, b) = dice.Roll();
        int high = Math.Max(a, b), low = Math.Min(a, b);

        int defenderWarriors = c.Warriors[defender];
        int hitsOnDefender = Math.Min(high, c.Warriors[attacker]) + (defenderWarriors == 0 ? 1 : 0);
        int hitsOnAttacker = Math.Min(low, defenderWarriors);

        int attackerScored = ApplyHits(state, c, defender, hitsOnDefender);
        int defenderScored = ApplyHits(state, c, attacker, hitsOnAttacker);

        state.Factions[attacker].VictoryPoints += attackerScored;
        state.Factions[defender].VictoryPoints += defenderScored;

        return new BattleResult(high, low, hitsOnDefender, hitsOnAttacker, attackerScored, defenderScored);
    }

    /// <summary>Loại quân cờ của <paramref name="victim"/>; trả về số VP đối thủ ghi được.</summary>
    private static int ApplyHits(GameState state, Clearing c, FactionId victim, int hits)
    {
        int points = 0;
        var fs = state.Factions[victim];

        int warriorLoss = Math.Min(hits, c.Warriors[victim]);
        c.Warriors[victim] -= warriorLoss;
        fs.WarriorSupply += warriorLoss;
        hits -= warriorLoss;

        while (hits > 0 && c.Buildings.FirstOrDefault(x => x.Owner == victim) is { } building)
        {
            c.Buildings.Remove(building);
            ReturnBuilding(fs, building.Type);
            points++; hits--;
        }

        while (hits > 0 && c.Tokens.FirstOrDefault(t => t.Owner == victim) is { } token)
        {
            c.Tokens.Remove(token);
            if (token.Type == TokenType.Wood && fs is MarquiseState m) m.WoodSupply++;
            points++; hits--;
        }

        return points;
    }

    private static void ReturnBuilding(FactionState fs, BuildingType type)
    {
        switch (fs)
        {
            case MarquiseState m when m.BuildingsPlaced.ContainsKey(type):
                m.BuildingsPlaced[type]--;
                break;
            case EyrieState e when type == BuildingType.Roost:
                e.RoostsPlaced--;
                break;
        }
    }
}
