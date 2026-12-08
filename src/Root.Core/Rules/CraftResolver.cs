using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Rules;

/// <summary>
/// Hệ thống chế tạo trang bị (Craft) dùng chung cho cả 6 phe:
/// Mèo (Workshop), Chim (Roost), Chuột Chũi (Market / Citadel), Chuột Lửa (Stronghold / Mob),
/// Tộc Quạ (Plot token bất kỳ), Tộc Thằn Lằn (Garden tại bãi khớp OutcastSuit).
/// </summary>
public static class CraftResolver
{
    public static int CountCraftingPieces(GameState state, Clearing clearing, FactionId faction) => faction switch
    {
        FactionId.MarquiseCat => clearing.Buildings.Count(b => b.Owner == faction && b.Type == BuildingType.Workshop),
        FactionId.EyrieDynasty => clearing.Buildings.Count(b => b.Owner == faction && b.Type == BuildingType.Roost),
        FactionId.UndergroundDuchy => clearing.Buildings.Count(b =>
            b.Owner == faction && b.Type is BuildingType.Market or BuildingType.Citadel),
        FactionId.LordOfTheHundreds =>
            clearing.Buildings.Count(b => b.Owner == faction && b.Type == BuildingType.Stronghold) +
            clearing.CountTokens(faction, TokenType.Mob),
        FactionId.CorvidConspiracy => clearing.Plots.Count,
        FactionId.LizardCult => clearing.Suit == state.Lizard.OutcastSuit
            ? clearing.Buildings.Count(b => b.Owner == faction && b.Type == BuildingType.Garden)
            : 0,
        _ => 0
    };

    public static ActionResult TryCraft(GameEngine engine, FactionId faction, int cardId)
    {
        var state = engine.State;
        var fs = state.Factions[faction];
        var card = fs.Hand.FirstOrDefault(c => c.Id == cardId);
        if (card is null) return ActionResult.Fail("Lá bài không có trên tay.");
        if (card.CraftItem is not ItemType item || card.CraftCostCount <= 0)
            return ActionResult.Fail($"Lá {card.Name} không có trang bị để chế tạo.");
        if (!state.ItemSupply.TryGetValue(item, out int remaining) || remaining <= 0)
            return ActionResult.Fail($"Kho chung đã hết trang bị {item}.");

        var requiredSuit = card.CraftCostSuit ?? card.Suit;
        var candidateSlots = new List<int>();
        foreach (var c in engine.Board.Clearings)
        {
            if (requiredSuit != Suit.Bird && c.Suit != requiredSuit) continue;
            int totalPieces = CountCraftingPieces(state, c, faction);
            int used = state.CraftedClearingsThisTurn.Contains(c.Id) ? totalPieces : 0;
            int available = totalPieces - used;
            for (int i = 0; i < available; i++) candidateSlots.Add(c.Id);
        }

        if (candidateSlots.Count < card.CraftCostCount)
            return ActionResult.Fail($"Cần {card.CraftCostCount} xưởng chế tạo khớp chất {requiredSuit} chưa dùng trong lượt.");

        foreach (int cid in candidateSlots.Take(card.CraftCostCount))
            state.CraftedClearingsThisTurn.Add(cid);

        fs.Hand.Remove(card);
        state.DiscardCard(card);
        state.ItemSupply[item]--;

        int pointsScored = 0;
        if (fs is HundredsState hundreds)
        {
            // Contempt for Trade: Chuột Lửa không ghi VP khi Craft mà đưa thẳng trang bị vào Hoard!
            hundreds.AddItemToHoard(item);
            engine.AddLog($"Chuột Lửa: chế tạo {item} đưa vào Hoard (Command={hundreds.Command}, Prowess={hundreds.Prowess}).");
        }
        else
        {
            fs.Items.Add(item);
            pointsScored = faction == FactionId.EyrieDynasty ? Math.Min(1, card.CraftPoints) : card.CraftPoints;
            fs.VictoryPoints += pointsScored;
            engine.AddLog($"{faction}: chế tạo {item} (+{pointsScored} VP).");
        }

        engine.PublishEvent(new ItemCraftedEvent(faction, item, pointsScored));
        return ActionResult.Ok();
    }
}
