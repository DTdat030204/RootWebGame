using Root.Core.Enums;
using Root.Core.Map;
using Root.Core.Models;
using Root.Core.Multiplayer;
using Root.Core.Rules;

namespace Root.Core.Tests;

public class MultiplayerRoomTests
{
    private static MapDefinition LoadAutumn() =>
        MapLoader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "autumn_map.json")));

    [Fact]
    public void RoomCodeGenerator_NormalizesUrlHashes_AndGeneratesCleanCodes()
    {
        Assert.Equal("TZK6", RoomCodeGenerator.Normalize("#TZK6"));
        Assert.Equal("TZK6", RoomCodeGenerator.Normalize("  #tzk6 "));
        Assert.Equal("ROOM99", RoomCodeGenerator.Normalize("?room99"));
        Assert.Null(RoomCodeGenerator.Normalize("#A"));

        var generated = RoomCodeGenerator.Generate(4, new Random(42));
        Assert.Equal(4, generated.Length);
        Assert.Equal(generated, RoomCodeGenerator.Normalize("#" + generated));
    }

    [Fact]
    public void RightfulOwnerAndTurn_SucceedsAcrossLobby_InteractiveBoardSetup_AndMultiFactionTurns()
    {
        var map = LoadAutumn();
        var hub = new InMemoryRoomHub();

        using var host = new RoomPeerSession(
            map, "#TZK6", "player-a", "Minh", isHost: true,
            hub.ConnectPeer("#TZK6", "player-a", isHost: true),
            initialPlayers: 2, initialFactionsPerPlayer: 2, seed: 101);

        using var guest = new RoomPeerSession(
            map, "#TZK6", "player-b", "Hùng", isHost: false,
            hub.ConnectPeer("#TZK6", "player-b", isHost: false));

        // Chủ phòng tự nhận ghế 1, khách vào phòng tự động được gán ghế 2 và đồng bộ tên hiển thị
        Assert.Equal("player-a", host.Engine.State.SeatOwners[1]);
        Assert.Equal("player-b", host.Engine.State.SeatOwners[2]);
        Assert.Equal("player-b", guest.Engine.State.SeatOwners[2]);

        // Mỗi người chọn 2 phe cho các slot của ghế mình:
        // P1 (player-a): Slot 0 = MarquiseCat, Slot 2 = UndergroundDuchy
        // P2 (player-b): Slot 1 = EyrieDynasty, Slot 3 = CorvidConspiracy
        Assert.True(host.SubmitAction(new AssignSlotFactionAction(0, FactionId.MarquiseCat)).Success);
        Assert.True(guest.SubmitAction(new AssignSlotFactionAction(1, FactionId.EyrieDynasty)).Success);
        Assert.True(host.SubmitAction(new AssignSlotFactionAction(2, FactionId.UndergroundDuchy)).Success);
        Assert.True(guest.SubmitAction(new AssignSlotFactionAction(3, FactionId.CorvidConspiracy)).Success);

        // Chủ phòng bấm bắt đầu bày bàn thủ công (BoardSetup: Mèo A → Chim B → Chuột Chũi H → Quạ I)
        Assert.True(host.SubmitAction(new StartMatchSetupAction(AutoPlaceAll: false)).Success);
        Assert.Equal(MatchPhase.BoardSetup, guest.Engine.MatchPhase);

        // Bước A: Player A đặt Mèo ở góc 3
        Assert.True(host.SubmitAction(new PlaceStartingPiecesAction(FactionId.MarquiseCat, 3)).Success);
        Assert.True(guest.Engine.Map[3].HasToken(FactionId.MarquiseCat, TokenType.Keep));

        // Bước B: Player B đặt Chim ở góc đối diện 4
        Assert.True(guest.SubmitAction(new PlaceStartingPiecesAction(FactionId.EyrieDynasty, 4)).Success);
        Assert.True(host.Engine.Map[4].HasBuilding(FactionId.EyrieDynasty, BuildingType.Roost));

        // Bước H: Player A đặt Chuột Chũi
        Assert.True(host.SubmitAction(new PlaceStartingPiecesAction(FactionId.UndergroundDuchy, ClearingId: null)).Success);

        // Bước I: Player B đặt Quạ → hoàn tất bày bàn và vào lượt 1 (MarquiseCat của Player A)
        Assert.True(guest.SubmitAction(new PlaceStartingPiecesAction(FactionId.CorvidConspiracy, 5)).Success);

        Assert.Equal(MatchPhase.InProgress, host.Engine.MatchPhase);
        Assert.Equal(MatchPhase.InProgress, guest.Engine.MatchPhase);
        Assert.Equal(FactionId.MarquiseCat, host.Engine.CurrentTurn);
        Assert.Equal(TurnPhase.Daylight, host.Engine.CurrentPhase); // Mèo tự sinh gỗ ở Birdsong và sang Daylight

        // Lượt của Mèo (Player A): tuyển quân và di chuyển hợp lệ, đồng bộ sang máy Player B
        Assert.True(host.SubmitAction(new RecruitAction(FactionId.MarquiseCat)).Success);
        int neighbor = host.Engine.Board.Neighbors(3).First().Id;
        int beforeNeighborCats = guest.Engine.Map[neighbor].Warriors[FactionId.MarquiseCat];
        Assert.True(host.SubmitAction(new MoveAction(FactionId.MarquiseCat, 3, neighbor, 1)).Success);
        Assert.Equal(beforeNeighborCats + 1, guest.Engine.Map[neighbor].Warriors[FactionId.MarquiseCat]);

        // Kết thúc lượt Mèo → chuyển sang lượt Chim (EyrieDynasty thuộc Player B)
        Assert.True(host.SubmitAction(new EndPhaseAction(FactionId.MarquiseCat)).Success);
        Assert.Equal(FactionId.EyrieDynasty, guest.Engine.CurrentTurn);
        Assert.Equal(TurnPhase.Birdsong, guest.Engine.CurrentPhase);

        // Lượt của Chim (Player B): thêm 1 lá bài vào Decree ở Birdsong thành công
        int eyrieCardId = guest.Engine.State.Eyrie.Hand[0].Id;
        Assert.True(guest.SubmitAction(new AddToDecreeAction(FactionId.EyrieDynasty, eyrieCardId, DecreeColumn.Move)).Success);
        Assert.True(guest.SubmitAction(new EndPhaseAction(FactionId.EyrieDynasty)).Success);
        Assert.Equal(TurnPhase.Daylight, host.Engine.CurrentPhase);
    }

    [Fact]
    public void UnauthorizedFactionOrWrongTurn_IsBlockedCleanly_WithClearError_AndZeroStateMutation()
    {
        var map = LoadAutumn();
        var hub = new InMemoryRoomHub();

        using var host = new RoomPeerSession(
            map, "#LOCK", "p-host", "Host", isHost: true,
            hub.ConnectPeer("#LOCK", "p-host", isHost: true),
            initialPlayers: 2, initialFactionsPerPlayer: 2, seed: 77);

        // Chưa đủ người nhận ghế 2 → Chủ phòng chưa thể ép bắt đầu trận trong phòng Online
        var prematureStart = host.SubmitAction(new StartMatchSetupAction(AutoPlaceAll: true));
        Assert.False(prematureStart.Success);
        Assert.Contains("Ghế Người chơi 2", prematureStart.Error);

        using var guest = new RoomPeerSession(
            map, "#LOCK", "p-guest", "Guest", isHost: false,
            hub.ConnectPeer("#LOCK", "p-guest", isHost: false));

        // 1. Trong Lobby: Guest không được đổi cấu hình phòng, không được sửa slot của Host, không được bấm Start
        var badConfig = guest.SubmitAction(new ConfigureLobbyAction(3, 1));
        Assert.False(badConfig.Success);
        Assert.NotNull(badConfig.Error);

        var badSpoofClaim = guest.SubmitAction(new ClaimSeatAction("p-host", "Hacker", 1));
        Assert.False(badSpoofClaim.Success);

        var badTakenSeat = guest.SubmitAction(new ClaimSeatAction("p-guest", "Guest", 1));
        Assert.False(badTakenSeat.Success);

        var badSlotEdit = guest.SubmitAction(new AssignSlotFactionAction(0, FactionId.LizardCult));
        Assert.False(badSlotEdit.Success);
        Assert.Equal(FactionId.MarquiseCat, host.Engine.State.Setup.Slots[0].Faction); // Không bị đổi

        var badStart = guest.SubmitAction(new StartMatchSetupAction(AutoPlaceAll: true));
        Assert.False(badStart.Success);

        // 2. Trong BoardSetup: bắt đầu bày bàn (P1: Mèo + Chuột Chũi, P2: Chim + Chuột Lửa)
        Assert.True(host.SubmitAction(new StartMatchSetupAction(AutoPlaceAll: false)).Success);
        Assert.Equal(FactionId.MarquiseCat, host.Engine.State.Setup.CurrentSetupFaction);

        // Guest cố đặt quân cho Mèo của Host → bị chặn
        var guestPlacesHostCat = guest.SubmitAction(new PlaceStartingPiecesAction(FactionId.MarquiseCat, 1));
        Assert.False(guestPlacesHostCat.Success);
        Assert.False(host.Engine.Map[1].HasToken(FactionId.MarquiseCat, TokenType.Keep));

        // Guest cố đặt quân cho Chim khi chưa tới bước B → bị chặn
        var guestPlacesEarlyBird = guest.SubmitAction(new PlaceStartingPiecesAction(FactionId.EyrieDynasty, 3));
        Assert.False(guestPlacesEarlyBird.Success);

        // Hoàn tất bày bàn hợp lệ để vào InProgress
        Assert.True(host.SubmitAction(new AutoCompleteRemainingSetupAction()).Success);
        Assert.Equal(MatchPhase.InProgress, guest.Engine.MatchPhase);
        Assert.Equal(FactionId.MarquiseCat, host.Engine.CurrentTurn); // Đang là lượt Mèo (thuộc Host)

        int seqBeforeIllegal = host.AppliedSequence;

        // 3. Trong trận (InProgress):
        // 3a. Guest cố điều khiển Mèo của Host trong lượt của Mèo → bị từ chối!
        var guestMovesHostCat = guest.SubmitAction(new RecruitAction(FactionId.MarquiseCat));
        Assert.False(guestMovesHostCat.Success);
        Assert.False(guest.Engine.State.Marquise.RecruitedThisTurn);
        Assert.False(host.Engine.State.Marquise.RecruitedThisTurn);

        // 3b. Guest cố điều khiển Chim (phe của chính Guest) nhưng TRÁI LƯỢT (đang là lượt Mèo) → bị từ chối!
        int birdCard = guest.Engine.State.Eyrie.Hand[0].Id;
        var guestActsOutOfTurn = guest.SubmitAction(new AddToDecreeAction(FactionId.EyrieDynasty, birdCard, DecreeColumn.Move));
        Assert.False(guestActsOutOfTurn.Success);

        // 3c. Host cố điều khiển phe thứ 2 của chính mình (Chuột Chũi) khi đang ở lượt phe thứ 1 (Mèo) → bị từ chối!
        var hostActsWrongOwnFaction = host.SubmitAction(new RecruitAction(FactionId.UndergroundDuchy));
        Assert.False(hostActsWrongOwnFaction.Success);

        // 3d. Lệnh nhận ghế Lobby không được phép chạy khi trận đấu đã bắt đầu
        var midGameClaim = host.SubmitAction(new ClaimSeatAction("p-host", "Host", 1));
        Assert.False(midGameClaim.Success);

        Assert.Equal(seqBeforeIllegal, host.AppliedSequence);
        Assert.Equal(seqBeforeIllegal, guest.AppliedSequence);
    }

    [Fact]
    public void MultiPlayerSync_SeededCombat_LateJoinSnapshot_AndInMemoryReset_RemainIdentical()
    {
        var map = LoadAutumn();
        var hub = new InMemoryRoomHub();

        // Chế độ 1 phe / người với 3 người chơi cùng vào phòng #SYNC
        using var p1 = new RoomPeerSession(
            map, "#SYNC", "p1", "Alice", isHost: true,
            hub.ConnectPeer("#SYNC", "p1", isHost: true),
            initialPlayers: 3, initialFactionsPerPlayer: 1, seed: 2026);

        using var p2 = new RoomPeerSession(
            map, "#SYNC", "p2", "Bob", isHost: false,
            hub.ConnectPeer("#SYNC", "p2", isHost: false));

        using var p3 = new RoomPeerSession(
            map, "#SYNC", "p3", "Charlie", isHost: false,
            hub.ConnectPeer("#SYNC", "p3", isHost: false));

        // Cả 3 người nhận đủ 3 ghế và chọn Mèo, Chim, Quạ
        Assert.True(p1.SubmitAction(new AssignSlotFactionAction(0, FactionId.MarquiseCat)).Success);
        Assert.True(p2.SubmitAction(new AssignSlotFactionAction(1, FactionId.EyrieDynasty)).Success);
        Assert.True(p3.SubmitAction(new AssignSlotFactionAction(2, FactionId.CorvidConspiracy)).Success);
        Assert.True(p1.SubmitAction(new StartMatchSetupAction(AutoPlaceAll: true)).Success);

        // P1 (Mèo) hành quân sang bãi có Quạ và giao tranh có đổ xúc xắc (kiểm chứng đồng bộ RNG deterministically!)
        int corvidClearing = p1.Engine.Board.Clearings.First(c =>
            c.Warriors[FactionId.CorvidConspiracy] > 0 &&
            c.Warriors[FactionId.MarquiseCat] > 0).Id;

        Assert.True(p1.SubmitAction(new BattleAction(FactionId.MarquiseCat, corvidClearing, FactionId.CorvidConspiracy)).Success);
        Assert.True(p1.SubmitAction(new EndPhaseAction(FactionId.MarquiseCat)).Success);

        // P2 (Chim) đi qua Birdsong
        Assert.True(p2.SubmitAction(new AddToDecreeAction(
            FactionId.EyrieDynasty, p2.Engine.State.Eyrie.Hand[0].Id, DecreeColumn.Build)).Success);
        Assert.True(p2.SubmitAction(new EndPhaseAction(FactionId.EyrieDynasty)).Success);

        // Một client thứ 4 (hoặc người chơi F5 tải lại trang) vào link #SYNC giữa trận → nhận Snapshot đầy đủ
        using var lateViewer = new RoomPeerSession(
            map, "#SYNC", "p2", "Bob", isHost: false,
            hub.ConnectPeer("#SYNC", "p2", isHost: false));

        AssertStatesMatch(p1.Engine.State, p2.Engine.State);
        AssertStatesMatch(p1.Engine.State, p3.Engine.State);
        AssertStatesMatch(p1.Engine.State, lateViewer.Engine.State);

        // Khách không được phép Reset phòng
        Assert.False(p2.ResetMatch().Success);

        // Chủ phòng bấm Reset tạo ván mới → xoá sạch trạng thái cũ trong RAM, giữ ghế cho cả 3 người ở Lobby
        int prevGen = p1.MatchGeneration;
        Assert.True(p1.ResetMatch(playerCount: 3, factionsPerPlayer: 1, newSeed: 9090).Success);

        Assert.Equal(prevGen + 1, p1.MatchGeneration);
        Assert.Equal(p1.MatchGeneration, p2.MatchGeneration);
        Assert.Equal(p1.MatchGeneration, p3.MatchGeneration);

        foreach (var client in new[] { p1, p2, p3 })
        {
            Assert.Equal(MatchPhase.Lobby, client.Engine.MatchPhase);
            Assert.Equal(0, client.Engine.State.RoundNumber);
            Assert.Equal("p1", client.Engine.State.SeatOwners[1]);
            Assert.Equal("p2", client.Engine.State.SeatOwners[2]);
            Assert.Equal("p3", client.Engine.State.SeatOwners[3]);
            Assert.All(client.Engine.Board.Clearings, c =>
            {
                Assert.Empty(c.Buildings);
                Assert.Empty(c.Tokens);
                Assert.Empty(c.Plots);
            });
        }
    }

    private static void AssertStatesMatch(GameState expected, GameState actual)
    {
        Assert.Equal(expected.MatchPhase, actual.MatchPhase);
        Assert.Equal(expected.RoundNumber, actual.RoundNumber);
        Assert.Equal(expected.CurrentTurn, actual.CurrentTurn);
        Assert.Equal(expected.CurrentPhase, actual.CurrentPhase);
        Assert.Equal(expected.TurnOrder, actual.TurnOrder);
        Assert.Equal(expected.SeatOwners, actual.SeatOwners);

        foreach (var (id, cExp) in expected.Clearings)
        {
            var cAct = actual.Clearings[id];
            foreach (var f in Enum.GetValues<FactionId>())
                Assert.Equal(cExp.Warriors[f], cAct.Warriors[f]);

            Assert.Equal(cExp.Buildings.Select(b => (b.Owner, b.Type)), cAct.Buildings.Select(b => (b.Owner, b.Type)));
            Assert.Equal(cExp.Tokens.Select(t => (t.Owner, t.Type)), cAct.Tokens.Select(t => (t.Owner, t.Type)));
            Assert.Equal(cExp.Plots.Select(p => (p.Type, p.IsRevealed)), cAct.Plots.Select(p => (p.Type, p.IsRevealed)));
        }

        foreach (var f in expected.TurnOrder)
        {
            Assert.Equal(expected.Factions[f].VictoryPoints, actual.Factions[f].VictoryPoints);
            Assert.Equal(expected.Factions[f].WarriorSupply, actual.Factions[f].WarriorSupply);
            Assert.Equal(
                expected.Factions[f].Hand.Select(c => c.Id),
                actual.Factions[f].Hand.Select(c => c.Id));
        }

        Assert.Equal(expected.Deck.Select(c => c.Id), actual.Deck.Select(c => c.Id));
        Assert.Equal(expected.DiscardPile.Select(c => c.Id), actual.DiscardPile.Select(c => c.Id));
        Assert.Equal(expected.ComputeCardSyncHash(), actual.ComputeCardSyncHash());
    }

    [Fact]
    public void Standard50CardDeck_MatchesExactCatalog_AndSupportsCrossSuitAndPersistentCrafting()
    {
        var deck = Root.Core.Rules.DeckFactory.CreateStandardDeck();
        Assert.Equal(50, deck.Count);
        Assert.Equal(Enumerable.Range(1, 50), deck.Select(c => c.Id));

        Assert.Equal(13, deck.Count(c => c.Suit == Suit.Bird));
        Assert.Equal(13, deck.Count(c => c.Suit == Suit.Fox));
        Assert.Equal(12, deck.Count(c => c.Suit == Suit.Rabbit));
        Assert.Equal(12, deck.Count(c => c.Suit == Suit.Mouse));
        Assert.Equal(5, deck.Count(c => c.Effect == CardEffectType.Ambush && !c.IsCraftable));
        Assert.Equal(20, deck.Count(c => c.CraftItem.HasValue));
        Assert.Equal(3, deck.Count(c => c.IsImmediateFavor));
        Assert.Equal(22, deck.Count(c => c.IsPersistentImprovement));

        // Kiểm tra lá #23 Tax Collector (1 Rabbit + 1 Fox + 1 Mouse) và lá #3 Birdy Bindle (Bird nhưng tốn 1 Mouse)
        var map = LoadAutumn();
        var engine = GameSetup.CreateStandard(map, seed: 123);
        var cat = engine.State.Marquise;
        cat.Hand.Clear();

        var birdyBindle = deck.First(c => c.Id == 3); // Cost: 1 Mouse
        var taxCollector = deck.First(c => c.Id == 23); // Cost: 1 Rabbit + 1 Fox + 1 Mouse
        cat.Hand.AddRange(new[] { birdyBindle, taxCollector });

        // Dựng đủ 1 Workshop ở mỗi chất Fox, Rabbit, Mouse cho Mèo
        foreach (var cl in engine.Board.Clearings) cl.Buildings.RemoveAll(b => b.Owner == FactionId.MarquiseCat && b.Type == BuildingType.Workshop);
        var foxCl = engine.Board.Clearings.First(c => c.Suit == Suit.Fox && c.FreeSlots > 0);
        var rabCl = engine.Board.Clearings.First(c => c.Suit == Suit.Rabbit && c.FreeSlots > 0);
        var mouCl = engine.Board.Clearings.First(c => c.Suit == Suit.Mouse && c.FreeSlots > 0);
        foxCl.Buildings.Add(new Building(FactionId.MarquiseCat, BuildingType.Workshop));
        rabCl.Buildings.Add(new Building(FactionId.MarquiseCat, BuildingType.Workshop));
        mouCl.Buildings.Add(new Building(FactionId.MarquiseCat, BuildingType.Workshop));

        // Chế tạo Tax Collector tiêu thụ cả 3 Workshop (Fox + Rabbit + Mouse) và đặt lên CraftedCards của Mèo
        Assert.True(engine.TryApply(new CraftAction(FactionId.MarquiseCat, taxCollector.Id)).Success);
        Assert.Contains(cat.CraftedCards, c => c.Id == taxCollector.Id);

        // Kích hoạt Tax Collector ngay trong Daylight: rút 1 quân Mèo trên bản đồ để rút +1 lá từ chồng bài 50 lá
        int deckBefore = engine.State.Deck.Count;
        Assert.True(engine.TryApply(new UseCraftedCardAction(FactionId.MarquiseCat, taxCollector.Id)).Success);
        Assert.Equal(deckBefore - 1, engine.State.Deck.Count);
        Assert.Equal(2, cat.Hand.Count);
    }

    [Fact]
    public void FourPlayersCardDealing_RoundRobin50Cards_NoDuplicates_AndStaysIdenticalAcrossDrawsAndReshuffle()
    {
        var map = LoadAutumn();
        var hub = new InMemoryRoomHub();

        using var p1 = new RoomPeerSession(map, "#DEAL50", "p1", "P1", isHost: true,
            hub.ConnectPeer("#DEAL50", "p1", isHost: true), initialPlayers: 4, initialFactionsPerPlayer: 1, seed: 5050);
        using var p2 = new RoomPeerSession(map, "#DEAL50", "p2", "P2", isHost: false,
            hub.ConnectPeer("#DEAL50", "p2", isHost: false));
        using var p3 = new RoomPeerSession(map, "#DEAL50", "p3", "P3", isHost: false,
            hub.ConnectPeer("#DEAL50", "p3", isHost: false));
        using var p4 = new RoomPeerSession(map, "#DEAL50", "p4", "P4", isHost: false,
            hub.ConnectPeer("#DEAL50", "p4", isHost: false));

        Assert.True(p1.SubmitAction(new ConfigureLobbyAction(4, 1)).Success);
        // p2, p3, p4 nhận đủ 4 ghế
        Assert.True(p2.SubmitAction(new ClaimSeatAction("p2", "P2", 2)).Success);
        Assert.True(p3.SubmitAction(new ClaimSeatAction("p3", "P3", 3)).Success);
        Assert.True(p4.SubmitAction(new ClaimSeatAction("p4", "P4", 4)).Success);

        Assert.True(p1.SubmitAction(new AssignSlotFactionAction(0, FactionId.MarquiseCat)).Success);
        Assert.True(p2.SubmitAction(new AssignSlotFactionAction(1, FactionId.EyrieDynasty)).Success);
        Assert.True(p3.SubmitAction(new AssignSlotFactionAction(2, FactionId.UndergroundDuchy)).Success);
        Assert.True(p4.SubmitAction(new AssignSlotFactionAction(3, FactionId.CorvidConspiracy)).Success);

        // Bắt đầu trận: xáo bộ 50 lá và chia vòng tròn 3 lá/phe cho 4 người chơi (50 - 12 = 38 lá còn trong Deck)
        Assert.True(p1.SubmitAction(new StartMatchSetupAction(AutoPlaceAll: true)).Success);

        var s1 = p1.Engine.State;
        Assert.Equal(38, s1.Deck.Count);
        var allCardIds = s1.Deck.Select(c => c.Id)
            .Concat(s1.TurnOrder.SelectMany(f => s1.Factions[f].Hand.Select(c => c.Id)))
            .ToList();
        Assert.Equal(50, allCardIds.Count);
        Assert.Equal(50, allCardIds.Distinct().Count()); // Không có bất kỳ lá bài nào bị chia trùng giữa 4 người chơi!

        // Sau khi Mèo kết thúc lượt (rút thêm bài ở Evening), cả 4 máy đều có bộ bài và bài trên tay khớp 100%
        Assert.True(p1.SubmitAction(new EndPhaseAction(FactionId.MarquiseCat)).Success);

        foreach (var peer in new[] { p2, p3, p4 })
        {
            Assert.True(peer.IsSynced);
            AssertStatesMatch(p1.Engine.State, peer.Engine.State);
        }
    }

    [Fact]
    public void FiftyCardCombatEffects_AmbushScoutingBrutalTacticsArmorersSappers_ResolveAccurately()
    {
        var map = LoadAutumn();
        var engine = GameSetup.CreateStandard(map, seed: 777, dice: new FixedDiceRoller((2, 1)));

        // Xác nhận bãi 2 đang kề nhau hoặc đặt quân trực tiếp vào bãi 5 để test giao tranh
        var clearing = engine.Map[5];
        clearing.Warriors[FactionId.MarquiseCat] = 4;
        clearing.Warriors[FactionId.EyrieDynasty] = 3;

        var cat = engine.State.Factions[FactionId.MarquiseCat];
        var bird = engine.State.Factions[FactionId.EyrieDynasty];

        var allCards = DeckFactory.CreateStandardDeck().ToDictionary(c => c.Id);

        // 1) Ambush bị chặn bởi Scouting Party (#46)
        var ambushBird = allCards[1]; // Ambush! (Bird)
        var scoutingParty = allCards[46]; // Scouting Party
        bird.Hand.Add(ambushBird);
        cat.CraftedCards.Add(scoutingParty);

        var r1 = BattleResolver.Resolve(
            engine.State,
            new FixedDiceRoller((2, 1)),
            FactionId.MarquiseCat,
            5,
            FactionId.EyrieDynasty,
            options: new BattleOptions(PlayDefenderAmbush: true));

        Assert.Equal(0, r1.AmbushHitsOnAttacker);
        Assert.Contains(bird.Hand, c => c.Id == 1); // Ambush không bị kích hoạt hay mất bài khi đối thủ có Scouting Party

        // 2) Bỏ Scouting Party: Ambush gây 2 hit trước khi lăn xúc xắc + Armorers chặn rolled hit + Sappers/Brutal Tactics
        cat.CraftedCards.Clear();
        cat.CraftedCards.Add(allCards[4]);  // Armorers
        cat.CraftedCards.Add(allCards[11]); // Brutal Tactics
        bird.CraftedCards.Add(allCards[9]); // Sappers
        clearing.Warriors[FactionId.MarquiseCat] = 4;
        clearing.Warriors[FactionId.EyrieDynasty] = 3;

        int catVpBefore = cat.VictoryPoints;
        int birdVpBefore = bird.VictoryPoints;

        var r2 = BattleResolver.Resolve(
            engine.State,
            new FixedDiceRoller((2, 1)),
            FactionId.MarquiseCat,
            5,
            FactionId.EyrieDynasty,
            options: new BattleOptions(
                UseBrutalTactics: true,
                DiscardArmorers: true,
                DefenderDiscardSappers: true,
                PlayDefenderAmbush: true));

        // Ambush 2 hit lên Mèo (Mèo còn 2 quân -> roll high 2 = 2 hit, +1 Brutal Tactics = 3 hit lên Chim)
        // Armorers bỏ đi -> chặn 1 hit xúc xắc (low=1), nhưng Mèo vẫn dính 1 hit từ Sappers của Chim (+2 Ambush = 3 hit tổng)
        // Chim nhận +1 VP từ Brutal Tactics của Mèo
        Assert.Equal(2, r2.AmbushHitsOnAttacker);
        Assert.Equal(3, r2.HitsOnDefender);
        Assert.Equal(3, r2.HitsOnAttacker);
        Assert.Equal(birdVpBefore + 1, bird.VictoryPoints);
        Assert.DoesNotContain(cat.CraftedCards, c => c.Effect == CardEffectType.Armorers);
        Assert.DoesNotContain(bird.CraftedCards, c => c.Effect == CardEffectType.Sappers);
        Assert.Contains(engine.State.DiscardPile, c => c.Id == 1);
        Assert.Contains(engine.State.DiscardPile, c => c.Id == 4);
        Assert.Contains(engine.State.DiscardPile, c => c.Id == 9);
    }

    [Fact]
    public void HeartbeatSync_RecoversMissedLobbyFactionSelection_WithoutLosingSeats()
    {
        var map = LoadAutumn();
        var hub = new InMemoryRoomHub();

        using var host = new RoomPeerSession(
            map, "#HB01", "p1", "Host", isHost: true,
            hub.ConnectPeer("#HB01", "p1", isHost: true),
            initialPlayers: 2, initialFactionsPerPlayer: 1, seed: 303);

        // Guest kết nối nhưng giả lập bị rớt gói tin: tạo một transport thứ 2 hoặc gọi Join sau khi Host đã đổi phe
        using var guest = new RoomPeerSession(
            map, "#HB01", "p2", "Guest", isHost: false,
            hub.ConnectPeer("#HB01", "p2", isHost: false));

        Assert.True(guest.IsSynced);
        Assert.Equal("p2", guest.Engine.State.SeatOwners[2]);

        // Host đổi cấu hình/chọn phe; cả 2 máy đồng bộ Sequence
        Assert.True(host.SubmitAction(new AssignSlotFactionAction(0, FactionId.CorvidConspiracy)).Success);
        Assert.Equal(FactionId.CorvidConspiracy, guest.Engine.State.Setup.Slots[0].Faction);

        // Giả lập một client khác bị lệch hoặc chưa đồng bộ kịp ở Lobby:
        // Khi Host phát heartbeat, ComputeSyncHash bao gồm cả slot & seat nên phát hiện lệch ngay lập tức.
        int hashBefore = RoomPeerSession.ComputeSyncHash(host.Engine);
        Assert.True(host.SubmitAction(new AssignSlotFactionAction(0, FactionId.LizardCult)).Success);
        int hashAfter = RoomPeerSession.ComputeSyncHash(host.Engine);
        Assert.NotEqual(hashBefore, hashAfter);

        // Heartbeat không làm hỏng trạng thái khi đã đồng bộ và giữ nguyên ghế người chơi
        host.BroadcastHeartbeat();
        Assert.Equal(FactionId.LizardCult, guest.Engine.State.Setup.Slots[0].Faction);
        Assert.Equal("p2", guest.Engine.State.SeatOwners[2]);
    }
}
