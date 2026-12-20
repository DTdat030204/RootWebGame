using Root.Core.Enums;
using Root.Core.Map;
using Root.Core.Models;

namespace Root.Core.Setup;

/// <summary>
/// Quy tắc thứ tự Setup chuẩn của Root (A → B → F → H → I → J) và logic đặt quân/nhà/token/Warlord ban đầu
/// cho tất cả 6 phe hiện có (hỗ trợ cả tự động chọn vị trí chuẩn lẫn người chơi tự chọn ô hợp lệ).
/// </summary>
public static class FactionSetupRules
{
    public static int GetRuleSetupPriority(FactionId faction) => faction switch
    {
        FactionId.MarquiseCat => 1,        // Step A
        FactionId.EyrieDynasty => 2,       // Step B
        FactionId.WoodlandAlliance => 3,   // Step C
        FactionId.LizardCult => 4,         // Step F
        FactionId.KeepersInIron => 5,      // Step G
        FactionId.UndergroundDuchy => 6,   // Step H
        FactionId.CorvidConspiracy => 7,   // Step I
        FactionId.LordOfTheHundreds => 8,  // Step J
        _ => 99
    };

    public static IReadOnlyList<FactionId> OrderBySetupRules(IEnumerable<FactionId> factions) =>
        factions.Distinct().OrderBy(GetRuleSetupPriority).ToList();

    /// <summary>Cấu hình lại danh sách slot chọn phe theo số người chơi (1..6) và chế độ 1 hoặc 2 phe/người.</summary>
    public static ActionResult ConfigureSlots(SetupState setup, int playerCount, int factionsPerPlayer)
    {
        if (factionsPerPlayer is not (1 or 2))
            return ActionResult.Fail("Mỗi người chơi chỉ được cấu hình điều khiển 1 hoặc 2 phe.");

        int totalSlots = playerCount * factionsPerPlayer;
        int maxFactions = Enum.GetValues<FactionId>().Length;
        if (playerCount < 1 || totalSlots < 2 || totalSlots > maxFactions)
            return ActionResult.Fail($"Tổng số phe trong trận phải từ 2 đến {maxFactions} (hiện cấu hình {playerCount} người × {factionsPerPlayer} phe = {totalSlots}).");

        // Giữ lại các lựa chọn cũ nếu còn vừa chỗ
        var previousSelections = setup.Slots
            .ToDictionary(s => (s.PlayerNumber, s.FactionSlotOfPlayer), s => s.Faction);

        setup.PlayerCount = playerCount;
        setup.FactionsPerPlayer = factionsPerPlayer;
        setup.Slots.Clear();

        var allFactions = Enum.GetValues<FactionId>();
        var used = new HashSet<FactionId>();
        int idx = 0;

        // Sắp xen kẽ lượt: Lượt phe thứ 1 của P1..Pn, sau đó tới lượt phe thứ 2 của P1..Pn
        for (int roundSlot = 1; roundSlot <= factionsPerPlayer; roundSlot++)
        {
            for (int p = 1; p <= playerCount; p++)
            {
                FactionId? assigned = null;
                if (previousSelections.TryGetValue((p, roundSlot), out var prev) && prev.HasValue && used.Add(prev.Value))
                {
                    assigned = prev.Value;
                }
                else
                {
                    var fallback = allFactions.FirstOrDefault(f => !used.Contains(f));
                    used.Add(fallback);
                    assigned = fallback;
                }

                setup.Slots.Add(new PlayerFactionSlot
                {
                    SlotIndex = idx++,
                    PlayerNumber = p,
                    FactionSlotOfPlayer = roundSlot,
                    Faction = assigned
                });
            }
        }

        return ActionResult.Ok();
    }

    public static ActionResult AssignSlotFaction(SetupState setup, int slotIndex, FactionId? faction)
    {
        if (slotIndex < 0 || slotIndex >= setup.Slots.Count)
            return ActionResult.Fail("Vị trí slot không tồn tại.");

        if (faction.HasValue)
        {
            // Nếu một slot khác đang giữ phe này thì hoán đổi hoặc gỡ bên kia để tránh trùng phe
            var conflict = setup.Slots.FirstOrDefault(s => s.SlotIndex != slotIndex && s.Faction == faction.Value);
            if (conflict is not null)
                conflict.Faction = setup.Slots[slotIndex].Faction;
        }

        setup.Slots[slotIndex].Faction = faction;
        return ActionResult.Ok();
    }

    public static ActionResult ValidateLobbyReady(SetupState setup)
    {
        var chosen = setup.Slots.Where(s => s.Faction.HasValue).Select(s => s.Faction!.Value).ToList();
        if (chosen.Count < 2)
            return ActionResult.Fail("Cần ít nhất 2 phe để bắt đầu trận đấu.");

        foreach (var group in setup.Slots.GroupBy(s => s.PlayerNumber))
        {
            if (!group.Any(s => s.Faction.HasValue))
                return ActionResult.Fail($"Người chơi {group.Key} phải chọn ít nhất 1 phe.");
        }

        if (chosen.Distinct().Count() != chosen.Count)
            return ActionResult.Fail("Mỗi phe chỉ được xuất hiện tối đa 1 lần trong trận đấu.");

        return ActionResult.Ok();
    }

    /// <summary>Trả về danh sách các bãi trống hợp lệ mà phe hiện tại được phép chọn làm điểm đặt quân khởi đầu.</summary>
    public static IReadOnlyList<int> GetValidSetupClearings(GameState state, BoardMap board, FactionId faction)
    {
        var corners = ResolveMapCorners(state, board);
        var freeCorners = corners.Where(id => !state.Setup.ClaimedCorners.Contains(id)).ToList();

        switch (faction)
        {
            case FactionId.MarquiseCat:
                return freeCorners.Count > 0 ? freeCorners : board.Clearings.Select(c => c.Id).OrderBy(x => x).ToList();

            case FactionId.EyrieDynasty:
                // Luật Root: Nếu Mèo đã đặt Keep thì Chim bắt buộc đóng quân ở góc đối diện chéo với Keep!
                if (state.Setup.CatKeepClearingId is int keepId)
                {
                    int opp = FindOppositeCorner(state, board, keepId, corners);
                    if (!state.Setup.ClaimedCorners.Contains(opp))
                        return new[] { opp };
                }
                return freeCorners.Count > 0 ? freeCorners : FallbackHomelandCandidates(state, board);

            case FactionId.LizardCult:
            case FactionId.UndergroundDuchy:
            case FactionId.LordOfTheHundreds:
            case FactionId.KeepersInIron:
                return freeCorners.Count > 0 ? freeCorners : FallbackHomelandCandidates(state, board);

            case FactionId.WoodlandAlliance:
                return board.Clearings.Select(c => c.Id).OrderBy(x => x).ToList();

            case FactionId.CorvidConspiracy:
                // Quạ đặt 1 quân ở mỗi chất (Fox, Rabbit, Mouse); người chơi có thể chọn bất kỳ bãi trống không có Keep làm điểm khởi đầu.
                var nonKeep = board.Clearings
                    .Where(c => c.Id != state.Setup.CatKeepClearingId)
                    .Select(c => c.Id)
                    .OrderBy(id => id)
                    .ToList();
                return nonKeep.Count > 0 ? nonKeep : board.Clearings.Select(c => c.Id).OrderBy(x => x).ToList();

            default:
                return board.Clearings.Select(c => c.Id).OrderBy(x => x).ToList();
        }
    }

    public static string DescribeSetupPrompt(GameState state, BoardMap board, FactionId faction) => faction switch
    {
        FactionId.MarquiseCat => "Chọn góc đặt pháo đài Keep (Mèo sẽ rải quân khắp rừng trừ góc đối diện và xây 3 nhà khởi đầu).",
        FactionId.EyrieDynasty => state.Setup.CatKeepClearingId.HasValue
            ? "Đặt 1 Roost + 6 quân Chim tại góc đối diện trực tiếp với Keep của Mèo."
            : "Chọn góc xuất phát để đặt 1 Roost + 6 quân Chim.",
        FactionId.LizardCult => "Chọn góc xuất phát để dựng 1 Garden + 4 quân Thằn Lằn, 1 quân ở các bãi kề và nhận 2 Acolytes.",
        FactionId.UndergroundDuchy => "Chọn góc xuất phát để đào 1 Tunnel + 2 quân, đặt 2 quân ở 2 bãi kề và 2 quân trong Hang ngầm Burrow.",
        FactionId.CorvidConspiracy => "Chọn 1 bãi trống khởi đầu (Quạ sẽ cài 1 quân vào mỗi chất Fox, Rabbit, Mouse trên bản đồ).",
        FactionId.LordOfTheHundreds => "Chọn góc xuất phát để dựng 1 Stronghold + Tướng Warlord + 4 quân Chuột Lửa.",
        FactionId.WoodlandAlliance => "Bấm bất kỳ bãi đất nào để hoàn tất chuẩn bị cho Liên Minh (nhận 3 lá Supporters).",
        FactionId.KeepersInIron => "Chọn góc xuất phát để rải 12 Di tích (Relics) khắp rừng, đặt 8 quân Lửng Mật & 3 lá Faithful Retainer.",
        _ => "Chọn vị trí đặt quân khởi đầu."
    };

    /// <summary>Thực thi đặt quân/nhà/token/Warlord khởi đầu cho <paramref name="faction"/>.</summary>
    public static ActionResult ApplyFactionSetup(
        GameState state,
        BoardMap board,
        FactionId faction,
        int? chosenClearingId,
        Action<GameEvent>? emit = null)
    {
        var valid = GetValidSetupClearings(state, board, faction);
        if (valid.Count == 0)
            return ActionResult.Fail($"Không tìm được bãi trống hợp lệ để setup cho {faction}.");

        int targetId;
        if (chosenClearingId.HasValue)
        {
            if (!valid.Contains(chosenClearingId.Value))
                return ActionResult.Fail($"Bãi {chosenClearingId.Value} không hợp lệ cho bước đặt quân ban đầu của {faction}. Các ô hợp lệ: [{string.Join(", ", valid)}].");
            targetId = chosenClearingId.Value;
        }
        else
        {
            targetId = PickDefaultSetupClearing(state, board, faction, valid);
        }

        switch (faction)
        {
            case FactionId.MarquiseCat:
                PlaceMarquiseStartingPieces(state, board, targetId);
                break;
            case FactionId.EyrieDynasty:
                PlaceEyrieStartingPieces(state, targetId);
                break;
            case FactionId.LizardCult:
                PlaceLizardStartingPieces(state, targetId);
                break;
            case FactionId.UndergroundDuchy:
                PlaceDuchyStartingPieces(state, targetId);
                break;
            case FactionId.CorvidConspiracy:
                PlaceCorvidStartingPieces(state, board, targetId);
                break;
            case FactionId.LordOfTheHundreds:
                PlaceHundredsStartingPieces(state, targetId);
                break;
            case FactionId.WoodlandAlliance:
                PlaceAllianceStartingPieces(state);
                break;
            case FactionId.KeepersInIron:
                PlaceKeepersStartingPieces(state, board, targetId);
                break;
        }

        emit?.Invoke(new FactionSetupCompletedEvent(faction, targetId));
        return ActionResult.Ok();
    }

    // ---------------------------------------------------------------- Chi tiết đặt quân 6 phe

    private static void PlaceMarquiseStartingPieces(GameState state, BoardMap board, int keepId)
    {
        var corners = ResolveMapCorners(state, board);
        int oppositeCornerId = FindOppositeCorner(state, board, keepId, corners);

        state.Setup.CatKeepClearingId = keepId;
        ClaimCornerIfApplicable(state, corners, keepId);

        var cat = state.Marquise;
        var keep = state.Clearings[keepId];
        keep.Tokens.Add(new Token(FactionId.MarquiseCat, TokenType.Keep));

        // Luật chuẩn 6.3.1: đặt 1 quân Mèo ở mọi bãi trống ngoại trừ góc đối diện chéo với Keep
        foreach (var c in state.Clearings.Values.Where(c => c.Id != oppositeCornerId))
        {
            if (cat.WarriorSupply <= 0) break;
            c.Warriors[FactionId.MarquiseCat]++;
            cat.WarriorSupply--;
        }

        // Đặt Sawmill, Workshop, Recruiter tại Keep và các bãi kề Keep còn ô trống
        var buildSpots = new[] { keep }
            .Concat(keep.ConnectedClearings.Where(id => id != oppositeCornerId).Select(id => state.Clearings[id]))
            .ToList();

        foreach (var type in new[] { BuildingType.Sawmill, BuildingType.Workshop, BuildingType.Recruiter })
        {
            var spot = buildSpots.FirstOrDefault(c => c.FreeSlots > 0);
            if (spot is null) break;
            spot.Buildings.Add(new Building(FactionId.MarquiseCat, type));
            cat.BuildingsPlaced[type]++;
        }

        state.Log.Add($"Setup Mèo: đặt Keep tại bãi {keepId} (chừa trống góc đối diện {oppositeCornerId}) và xây 3 công trình khởi đầu.");
    }

    private static void PlaceEyrieStartingPieces(GameState state, int cornerId)
    {
        ClaimCornerIfApplicable(state, state.Setup.MapCornerClearings, cornerId);
        var eyrie = state.Eyrie;
        var corner = state.Clearings[cornerId];

        if (corner.FreeSlots > 0)
        {
            corner.Buildings.Add(new Building(FactionId.EyrieDynasty, BuildingType.Roost));
            eyrie.RoostsPlaced = 1;
        }

        int warriors = Math.Min(6, eyrie.WarriorSupply);
        corner.Warriors[FactionId.EyrieDynasty] += warriors;
        eyrie.WarriorSupply -= warriors;

        eyrie.UsedLeaders.Clear();
        if (state.ManualPhaseFlow)
        {
            foreach (var col in eyrie.Decree.Values)
                col.Clear();
            eyrie.NeedsLeaderSelection = true;
        }

        state.Log.Add($"Setup Chim: dựng 1 Roost + {warriors} quân tại góc {cornerId}.");
    }

    private static void PlaceLizardStartingPieces(GameState state, int cornerId)
    {
        ClaimCornerIfApplicable(state, state.Setup.MapCornerClearings, cornerId);
        var lizard = state.Lizard;
        var corner = state.Clearings[cornerId];

        if (corner.FreeSlots > 0 && lizard.GardensPlaced.ContainsKey(corner.Suit))
        {
            corner.Buildings.Add(new Building(FactionId.LizardCult, BuildingType.Garden));
            lizard.GardensPlaced[corner.Suit]++;
        }

        int mainWarriors = Math.Min(4, lizard.WarriorSupply);
        corner.Warriors[FactionId.LizardCult] += mainWarriors;
        lizard.WarriorSupply -= mainWarriors;

        foreach (int adjId in corner.ConnectedClearings.Where(id => id != state.Setup.CatKeepClearingId))
        {
            if (lizard.WarriorSupply <= 0) break;
            state.Clearings[adjId].Warriors[FactionId.LizardCult]++;
            lizard.WarriorSupply--;
        }

        int acolytes = Math.Min(2, lizard.WarriorSupply);
        lizard.WarriorSupply -= acolytes;
        lizard.Acolytes += acolytes;

        state.Log.Add($"Setup Thằn Lằn: dựng 1 Garden ({corner.Suit}) + {mainWarriors} quân tại bãi {cornerId}, rải quân bãi kề và nhận {acolytes} Acolytes.");
    }

    private static void PlaceDuchyStartingPieces(GameState state, int cornerId)
    {
        ClaimCornerIfApplicable(state, state.Setup.MapCornerClearings, cornerId);
        var duchy = state.Duchy;
        var corner = state.Clearings[cornerId];

        if (duchy.TunnelSupply > 0)
        {
            corner.Tokens.Add(new Token(FactionId.UndergroundDuchy, TokenType.Tunnel));
            duchy.TunnelSupply--;
        }

        int cornerWarriors = Math.Min(2, duchy.WarriorSupply);
        corner.Warriors[FactionId.UndergroundDuchy] += cornerWarriors;
        duchy.WarriorSupply -= cornerWarriors;

        foreach (int adjId in corner.ConnectedClearings
                     .Where(id => id != state.Setup.CatKeepClearingId && !state.Setup.ClaimedCorners.Contains(id))
                     .Take(2))
        {
            int adjWarriors = Math.Min(2, duchy.WarriorSupply);
            state.Clearings[adjId].Warriors[FactionId.UndergroundDuchy] += adjWarriors;
            duchy.WarriorSupply -= adjWarriors;
        }

        int burrowWarriors = Math.Min(2, duchy.WarriorSupply);
        state.Burrow.Warriors[FactionId.UndergroundDuchy] += burrowWarriors;
        duchy.WarriorSupply -= burrowWarriors;

        state.Log.Add($"Setup Chuột Chũi: đặt 1 Tunnel + {cornerWarriors} quân tại bãi {cornerId}, quân bãi kề và {burrowWarriors} quân trong Burrow.");
    }

    private static void PlaceCorvidStartingPieces(GameState state, BoardMap board, int chosenClearingId)
    {
        var corvid = state.Corvid;
        var chosen = state.Clearings[chosenClearingId];
        var placedClearings = new List<int>();

        foreach (var suit in new[] { Suit.Fox, Suit.Rabbit, Suit.Mouse })
        {
            if (corvid.WarriorSupply <= 0) break;
            Clearing? target = chosen.Suit == suit
                ? chosen
                : board.Clearings
                    .Where(c => c.Suit == suit && c.Id != state.Setup.CatKeepClearingId)
                    .OrderBy(c => c.Warriors.Values.Sum())
                    .ThenBy(c => c.Id)
                    .FirstOrDefault()
                  ?? board.Clearings.FirstOrDefault(c => c.Suit == suit);

            if (target is null) continue;
            target.Warriors[FactionId.CorvidConspiracy]++;
            corvid.WarriorSupply--;
            placedClearings.Add(target.Id);
        }

        state.Log.Add($"Setup Tộc Quạ: cài 1 quân vào mỗi chất tại các bãi [{string.Join(", ", placedClearings)}].");
    }

    private static void PlaceHundredsStartingPieces(GameState state, int cornerId)
    {
        ClaimCornerIfApplicable(state, state.Setup.MapCornerClearings, cornerId);
        var hundreds = state.Hundreds;
        var corner = state.Clearings[cornerId];

        if (corner.FreeSlots > 0)
        {
            corner.Buildings.Add(new Building(FactionId.LordOfTheHundreds, BuildingType.Stronghold));
            hundreds.StrongholdsPlaced = 1;
        }

        corner.HasWarlord = true;
        hundreds.WarlordClearingId = cornerId;

        int warriors = Math.Min(4, hundreds.WarriorSupply);
        corner.Warriors[FactionId.LordOfTheHundreds] += warriors;
        hundreds.WarriorSupply -= warriors;

        state.Log.Add($"Setup Chuột Lửa: dựng 1 Stronghold + Tướng Warlord + {warriors} quân tại bãi {cornerId}.");
    }

    // ---------------------------------------------------------------- Helpers tìm góc bản đồ & đối diện

    private static List<int> ResolveMapCorners(GameState state, BoardMap board)
    {
        var configured = state.Setup.MapCornerClearings
            .Where(board.Contains)
            .Distinct()
            .ToList();
        if (configured.Count >= 2) return configured;

        // Fallback cho các bản đồ test (vd Line map): lấy các node bậc thấp nhất (2 đầu mút)
        int minDegree = board.Clearings.Min(c => c.ConnectedClearings.Count);
        var endpoints = board.Clearings
            .Where(c => c.ConnectedClearings.Count == minDegree)
            .OrderBy(c => c.Id)
            .Select(c => c.Id)
            .ToList();
        return endpoints.Count >= 2 ? endpoints : board.Clearings.Select(c => c.Id).OrderBy(x => x).ToList();
    }

    private static int FindOppositeCorner(GameState state, BoardMap board, int cornerId, IReadOnlyList<int> corners)
    {
        // Trên bản đồ Autumn chuẩn [1, 2, 3, 4], các cặp đối diện chéo là (1 ↔ 2) và (3 ↔ 4)
        if (corners.Count >= 4 && corners[0] == 1 && corners[1] == 2 && corners[2] == 3 && corners[3] == 4)
        {
            return cornerId switch { 1 => 2, 2 => 1, 3 => 4, 4 => 3, _ => corners.First(id => id != cornerId) };
        }

        var origin = state.Clearings[cornerId];
        bool hasCoords = state.Clearings.Values.Any(c => c.X != 0 || c.Y != 0);
        if (hasCoords)
        {
            return corners
                .Where(id => id != cornerId)
                .OrderByDescending(id =>
                {
                    var other = state.Clearings[id];
                    double dx = other.X - origin.X, dy = other.Y - origin.Y;
                    return dx * dx + dy * dy;
                })
                .First();
        }

        return corners
            .Where(id => id != cornerId)
            .OrderByDescending(id => board.ShortestPath(cornerId, id)?.Count ?? 0)
            .First();
    }

    private static List<int> FallbackHomelandCandidates(GameState state, BoardMap board) =>
        board.Clearings
            .Where(c => c.Id != state.Setup.CatKeepClearingId && c.FreeSlots > 0)
            .OrderBy(c => c.Buildings.Count)
            .ThenBy(c => c.Warriors.Values.Sum())
            .ThenBy(c => c.Id)
            .Select(c => c.Id)
            .ToList();

    private static int PickDefaultSetupClearing(GameState state, BoardMap board, FactionId faction, IReadOnlyList<int> valid)
    {
        var corners = state.Setup.MapCornerClearings;
        if (corners.Count >= 4)
        {
            int preferred = faction switch
            {
                FactionId.MarquiseCat => corners[0],
                FactionId.EyrieDynasty => corners[1],
                FactionId.UndergroundDuchy => corners[2],
                FactionId.LordOfTheHundreds => corners[3],
                FactionId.LizardCult => corners.FirstOrDefault(valid.Contains),
                _ => valid[0]
            };
            if (valid.Contains(preferred)) return preferred;
        }
        return valid[0];
    }

    private static void PlaceAllianceStartingPieces(GameState state)
    {
        var alliance = state.Alliance;
        int added = 0;
        for (int i = 0; i < 3 && state.Deck.Count > 0; i++)
        {
            var card = state.Deck[^1];
            state.Deck.RemoveAt(state.Deck.Count - 1);
            alliance.Supporters.Add(card);
            added++;
        }
        state.Log.Add($"Setup Liên Minh: nhận {added} lá Supporters khởi đầu vào chồng ủng hộ.");
    }

    private static void PlaceKeepersStartingPieces(GameState state, BoardMap board, int cornerId)
    {
        ClaimCornerIfApplicable(state, state.Setup.MapCornerClearings, cornerId);
        var k = state.Keepers;
        var corner = state.Clearings[cornerId];

        // Đặt 4 quân tại góc xuất phát + 4 quân tại bãi kề (tổng 8 quân Lửng Mật trên bản đồ)
        int mainW = Math.Min(4, k.WarriorSupply);
        corner.Warriors[FactionId.KeepersInIron] += mainW;
        k.WarriorSupply -= mainW;

        int adjId = corner.ConnectedClearings.FirstOrDefault(id => id != state.Setup.CatKeepClearingId);
        if (adjId > 0 && state.Clearings.TryGetValue(adjId, out var adj))
        {
            int adjW = Math.Min(4, k.WarriorSupply);
            adj.Warriors[FactionId.KeepersInIron] += adjW;
            k.WarriorSupply -= adjW;
        }

        // Gắn 3 lá Faithful Retainer (1 Move, 1 Battle, 1 Delve)
        k.Retinue[RetinueColumn.Move].Add(new DecreeCard(new Card(9201, Suit.Bird, "Faithful Retainer"), IsVizier: true));
        k.Retinue[RetinueColumn.Battle].Add(new DecreeCard(new Card(9202, Suit.Bird, "Faithful Retainer"), IsVizier: true));
        k.Retinue[RetinueColumn.Delve].Add(new DecreeCard(new Card(9203, Suit.Bird, "Faithful Retainer"), IsVizier: true));

        // Rải 12 Di tích (4 Tablet, 4 Jewel, 4 Idol; giá trị 1, 2, 3, 3) lên 12 bãi trống
        if (board.Clearings.Sum(c => c.Relics.Count) == 0)
        {
            var relicTypes = new[] { RelicType.Tablet, RelicType.Jewel, RelicType.Idol };
            var values = new[] { 1, 2, 3, 3 };
            int rid = 1;
            var clearings = board.Clearings.OrderBy(c => c.Id).ToList();
            for (int i = 0; i < clearings.Count && i < 12; i++)
            {
                var rt = relicTypes[i % 3];
                int val = values[(i / 3) % values.Length];
                clearings[i].Relics.Add(new RelicPiece(rid++, rt, val, isRevealed: false));
            }
        }

        state.Log.Add($"Setup Lửng Mật: đặt {mainW} quân tại bãi {cornerId} + 4 quân bãi kề, 3 Faithful Retainers và rải 12 Di tích (Relics) khắp bản đồ.");
    }

    private static void ClaimCornerIfApplicable(GameState state, IReadOnlyCollection<int> corners, int clearingId)
    {
        if (corners.Contains(clearingId) && !state.Setup.ClaimedCorners.Contains(clearingId))
            state.Setup.ClaimedCorners.Add(clearingId);
    }
}
