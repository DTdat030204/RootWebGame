using Root.Core;
using Root.Core.Enums;
using Root.Core.Factions;
using Root.Core.Map;
using Root.Core.Models;
using Root.Core.Rules;
using Root.Core.Setup;
using Xunit;

namespace Root.Core.Tests;

public class AllianceAndKeepersTests
{
    private static List<Clearing> BuildTestClearings() => new()
    {
        new Clearing { Id = 1, Suit = Suit.Fox, BuildingSlots = 2, ConnectedClearings = new() { 2, 3 } },
        new Clearing { Id = 2, Suit = Suit.Rabbit, BuildingSlots = 2, ConnectedClearings = new() { 1, 3 } },
        new Clearing { Id = 3, Suit = Suit.Mouse, BuildingSlots = 2, ConnectedClearings = new() { 1, 2 } }
    };

    private sealed class FixedDice(int a, int b) : IDiceRoller
    {
        public (int A, int B) Roll() => (a, b);
    }

    [Fact]
    public void Alliance_SpreadSympathy_Revolt_And_GuerrillaWar_Work()
    {
        var engine = new GameEngine(
            BuildTestClearings(),
            firstPlayer: FactionId.WoodlandAlliance,
            dice: new FixedDice(3, 0),
            seed: 42,
            activeFactions: new[] { FactionId.WoodlandAlliance, FactionId.MarquiseCat });

        engine.State.ManualPhaseFlow = false;
        var al = engine.State.Alliance;
        al.Supporters.Add(new Card(901, Suit.Fox, "Supporter 1"));
        al.Supporters.Add(new Card(902, Suit.Fox, "Supporter 2"));
        al.Supporters.Add(new Card(903, Suit.Bird, "Supporter 3"));

        // Đặt Sympathy tại bãi 1 (Fox)
        Assert.True(engine.TryApply(new SpreadSympathyAction(FactionId.WoodlandAlliance, 1)).Success);
        Assert.True(engine.Board[1].HasToken(FactionId.WoodlandAlliance, TokenType.Sympathy));

        // Revolt tại bãi 1 bằng 2 Supporters còn lại (Fox + Bird)
        engine.Board[1].Warriors[FactionId.MarquiseCat] = 2;
        Assert.True(engine.TryApply(new RevoltAction(FactionId.WoodlandAlliance, 1)).Success);
        Assert.True(engine.Board[1].HasBuilding(FactionId.WoodlandAlliance, BuildingType.Base));
        Assert.Equal(0, engine.Board[1].Warriors[FactionId.MarquiseCat]);
        Assert.Equal(1, al.Officers);

        // Guerrilla War: khi Mèo tấn công Liên Minh tại bãi 1, Liên Minh lấy xúc xắc cao (3) còn Mèo lấy (0)
        engine.Board[1].Warriors[FactionId.MarquiseCat] = 3;
        engine.Board[1].Warriors[FactionId.WoodlandAlliance] = 3;
        var res = engine.ResolveBattle(FactionId.MarquiseCat, 1, FactionId.WoodlandAlliance);
        Assert.Equal(0, res.HitsOnDefender);
        Assert.Equal(3, res.HitsOnAttacker);
    }

    [Fact]
    public void Keepers_Encamp_MoveWithRelics_And_Recover_Work()
    {
        var clearings = BuildTestClearings();
        clearings[0].Relics.Add(new RelicPiece(1, RelicType.Tablet, 2));
        clearings[0].Relics.Add(new RelicPiece(2, RelicType.Jewel, 3));

        var engine = new GameEngine(
            clearings,
            firstPlayer: FactionId.KeepersInIron,
            dice: new FixedDice(2, 1),
            seed: 42,
            activeFactions: new[] { FactionId.KeepersInIron, FactionId.MarquiseCat });

        engine.State.ManualPhaseFlow = false;
        var kp = engine.State.Keepers;
        engine.Board[1].Warriors[FactionId.KeepersInIron] = 3;
        kp.WarriorSupply -= 3;
        kp.Retinue[RetinueColumn.Move].Add(new DecreeCard(new Card(910, Suit.Bird, "Faithful"), IsVizier: true));
        kp.Retinue[RetinueColumn.Delve].Add(new DecreeCard(new Card(911, Suit.Bird, "Faithful"), IsVizier: true));

        // Birdsong: Encamp tại bãi 1
        Assert.True(engine.TryApply(new EncampAction(FactionId.KeepersInIron, 1)).Success);
        Assert.True(engine.Board[1].HasBuilding(FactionId.KeepersInIron, BuildingType.Waystation));

        // Chuyển sang Daylight: Recover trực tiếp tại Waystation bãi 1
        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.KeepersInIron)).Success);
        Assert.Equal(TurnPhase.Daylight, engine.CurrentPhase);

        Assert.True(engine.TryApply(new RecoverRelicAction(FactionId.KeepersInIron, 1, 1)).Success);
        Assert.Single(kp.RecoveredRelics);
        Assert.Equal(2, kp.VictoryPoints);
    }
}
