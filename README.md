# 🌲 RootWebGame

[![.NET CI](https://github.com/DTdat030204/RootWebGame/actions/workflows/ci.yml/badge.svg)](https://github.com/DTdat030204/RootWebGame/actions/workflows/ci.yml)

Phiên bản web 3D của board game chiến thuật bất đối xứng **Root**, xây dựng **100% bằng C# / .NET 10 (Blazor WebAssembly Standalone)** kết hợp **Three.js** qua JS Interop, kiểm thử luật chơi bằng **xUnit**, và đóng gói tĩnh để deploy thẳng lên **Firebase Hosting**.

---

## Kiến trúc tổng quan

```mermaid
flowchart LR
    subgraph Browser["Trình duyệt (Static Hosting)"]
        UI["Root.Web<br/>Blazor WASM (.razor HUD)"]
        Core["Root.Core<br/>Luật chơi C# thuần"]
        JS["board3d.js<br/>Three.js 3D Renderer"]
        UI -->|"GameAction"| Core
        Core -->|"GameState Snapshot"| UI
        UI -->|"JS Interop (updateState / highlight)"| JS
        JS -->|"DotNetObjectReference (OnClearingClicked)"| UI
    end
    Tests["Root.Core.Tests<br/>xUnit (31+ tests)"] --> Core
```

- **`Root.Core`** *(Class Library)*: Lõi luật chơi C# thuần — đồ thị bản đồ, quyền kiểm soát (*Rule*), xúc xắc, đánh trận, luật riêng từng phe và state machine điều phối lượt. Không phụ thuộc trình duyệt hay UI.
- **`Root.Web`** *(Blazor WebAssembly)*: Chạy C# trực tiếp trên trình duyệt; HUD 2D viết bằng Razor/CSS, cảnh 3D bàn cờ rừng mùa thu dựng bằng Three.js (chỉ nhận snapshot để vẽ, không chứa logic game).
- **`Root.Core.Tests`** *(xUnit)*: Bộ kiểm thử đơn vị chạy trong ~100ms, dùng xúc xắc cố định và bản đồ giả lập để kiểm chứng luật chơi.

---

## Cấu trúc thư mục

```text
RootWebGame/
├── RootWebGame.sln
├── firebase.json                        # Cấu hình Firebase Hosting (public: dist/wwwroot)
├── .github/workflows/ci.yml             # CI tự động build, test & publish .NET 10
├── src/
│   ├── Root.Core/                       # Lõi luật chơi C# thuần
│   │   ├── Enums/                       # Suit, FactionId, TurnPhase, PieceTypes
│   │   ├── Models/                      # Clearing, Pieces, GameState, GameAction
│   │   ├── Map/                         # BoardMap (BFS, Rule, RuledComponent), MapLoader
│   │   ├── Rules/                       # Dice, BattleResolver, DeckFactory
│   │   ├── Factions/                    # IFactionLogic, MarquiseCatLogic, EyrieDynastyLogic
│   │   ├── GameEngine.cs                # State machine Birdsong → Daylight → Evening
│   │   └── GameSetup.cs                 # Bày bàn chuẩn Mèo vs Chim
│   └── Root.Web/                        # Blazor WebAssembly + Three.js
│       ├── Pages/GameRoom.razor         # Màn hình chơi chính (Canvas 3D + HUD 2D)
│       ├── Components/                  # TopBanner, ActionBar, FactionHud
│       ├── Services/                    # GameSession, ThreeJsInterop, ViewModels
│       └── wwwroot/
│           ├── data/autumn_map.json     # 12 bãi trống bản đồ Mùa Thu
│           ├── js/board3d.js            # Cảnh 3D Three.js + OrbitControls + Raycaster
│           └── models/                  # Thư mục đặt mô hình .glb tùy chọn (warrior.glb)
└── tests/
    └── Root.Core.Tests/                 # Kiểm thử xUnit
        ├── Fixtures/TestMapFactory.cs
        ├── Map/BoardRuleTests.cs
        ├── Factions/MarquiseCatTests.cs
        ├── Factions/EyrieDynastyTests.cs
        └── GameSetupTests.cs
```

---

## Tính năng hiện có (MVP)

- **Chế độ chơi**: Hot-seat 2 phe trên cùng trình duyệt (**Marquise de Cat** vs **Eyrie Dynasties**), thắng khi đạt **30 VP**.
- **Luật bản đồ & chiến đấu**:
  - Quyền kiểm soát (*Rule*) = tổng quân lính + công trình; riêng Chim thắng khi hòa (*Lords of the Forest*).
  - Luật di chuyển cơ bản (phải kiểm soát bãi xuất phát hoặc bãi đích).
  - Xúc xắc 0–3, *Defenseless* (+1 hit khi phòng thủ không có quân), loại quân → công trình → token, ghi +1 VP mỗi công trình/token bị phá.
- **Marquise de Cat (Mèo)**: Sawmill sinh gỗ đầu lượt, 3 hành động Daylight, *March* (2 bước/1 hành động), *Recruit* 1 lần/lượt, *Build* trừ gỗ theo cụm bãi kiểm soát nối liền + tính VP theo bảng công trình.
- **Eyrie Dynasties (Chim)**: Thêm 1–2 lá vào *Decree* (tối đa 1 lá Bird), giải quyết *Decree* theo thứ tự `Recruit → Move → Battle → Build` khớp chất bãi trống, *Turmoil* (vỡ trận, trừ VP theo số lá Bird, giữ *Loyal Vizier*), ghi điểm *Roost* cuối lượt, tự dựng lại *Roost* khi bị quét sạch.
- **Bàn cờ 3D**: Mặt bàn, rừng thông, đường mòn, 12 bãi trống viền màu theo chất (*Fox / Rabbit / Mouse*), ô xây, meeple 3D, xoay/zoom camera và raycast click gửi ngược về C#. Hỗ trợ thay meeple thủ tục bằng file `.glb` tại `src/Root.Web/wwwroot/models/warrior.glb`.

---

## Yêu cầu & Cách chạy

### Yêu cầu
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- *(Tùy chọn để deploy)* [Firebase CLI](https://firebase.google.com/docs/cli): `npm install -g firebase-tools`

### Chạy kiểm thử (xUnit)
```bash
dotnet test
```

### Chạy cục bộ (Dev Server)
```bash
dotnet run --project src/Root.Web --launch-profile http
```
Mở trình duyệt tại `http://localhost:5109`.

### Đóng gói tĩnh & Deploy lên Firebase Hosting
```bash
dotnet publish src/Root.Web/Root.Web.csproj -c Release -o dist
```
Cập nhật mã dự án Firebase trong `.firebaserc`, sau đó chạy:
```bash
firebase deploy
```

---

## Hướng phát triển tiếp theo

- [ ] Luật chế đồ (*Crafting*) & lá *Ambush* trong chiến đấu
- [ ] *Field Hospitals* của Mèo & chọn *Leader* cho Chim
- [ ] Thêm phe thứ 3 (*Woodland Alliance*) và thứ 4 (*Vagabond*)
- [ ] Thay mô hình thủ tục bằng asset `.glb` cho từng loại meeple & công trình
- [ ] Chơi online realtime (Firebase Firestore / SignalR)

---

## Giấy phép

Phát hành theo giấy phép [MIT](LICENSE).
