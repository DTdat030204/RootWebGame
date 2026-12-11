# 🌲 RootWebGame

[![.NET CI](https://github.com/DTdat030204/RootWebGame/actions/workflows/ci.yml/badge.svg)](https://github.com/DTdat030204/RootWebGame/actions/workflows/ci.yml)

Phiên bản web 3D lấy cảm hứng từ board game chiến thuật bất đối xứng **Root**, xây dựng **100% bằng C# / .NET 10 (Blazor WebAssembly Standalone)** kết hợp **Three.js** qua JS Interop, kiểm thử luật chơi bằng **xUnit**, và đóng gói tĩnh để deploy thẳng lên **Firebase Hosting**.

Hỗ trợ đầy đủ **4 phe quân sự** trên bản đồ **Autumn gốc** cho chế độ **2 người chơi (mỗi người điều khiển 2 phe)** cũng như chế độ **2 phe cổ điển**:
- **Người chơi 1**: 🐱 **Marquise de Cat (Mèo)** & 🐾 **Underground Duchy (Chuột Chũi)**
- **Người chơi 2**: 🦅 **Eyrie Dynasties (Chim)** & 🔥 **Lord of the Hundreds (Chuột Lửa / Warlord)**

---

## Kiến trúc tổng quan

```mermaid
flowchart LR
    subgraph Browser["Trình duyệt (Static Hosting)"]
        UI["Root.Web<br/>Blazor WASM (.razor HUD)"]
        Core["Root.Core<br/>Luật chơi 6 Phe C# thuần"]
        JS["board3d.js<br/>Three.js 3D Renderer"]
        UI -->|"GameAction"| Core
        Core -->|"GameEvent Diff + Snapshot"| UI
        UI -->|"JS Interop (updateState / highlight)"| JS
        JS -->|"DotNetObjectReference (OnClearingClicked)"| UI
    end
    Tests["Root.Core.Tests<br/>xUnit (55 tests)"] --> Core
```

- **`Root.Core`** *(Class Library)*: Lõi luật chơi C# thuần — đồ thị bản đồ (kèm Hang ngầm `The Burrow` và cạnh nối động `Tunnel`), quyền kiểm soát (*Rule* + *Gardens Rule*), xúc xắc, `BattleResolver`, `CraftResolver`, `PieceRemoval`, luật riêng của **6 phe**, và state machine điều phối lượt phát `GameEvent`. Không phụ thuộc trình duyệt hay UI.
- **`Root.Web`** *(Blazor WebAssembly)*: Chạy C# trực tiếp trên trình duyệt; HUD 2D viết bằng Razor/CSS, cảnh 3D dựng bằng Three.js (chỉ nhận snapshot DTO để vẽ — không chứa logic game).
- **`Root.Core.Tests`** *(xUnit)*: 55 unit tests chạy trong < 300ms, dùng xúc xắc cố định và bản đồ giả lập để kiểm chứng luật của cả 6 phe và các tương tác chéo.

---

## Cấu trúc thư mục

```text
RootWebGame/
├── RootWebGame.sln
├── firebase.json                        # Cấu hình Firebase Hosting (public: dist/wwwroot)
├── .github/workflows/ci.yml             # CI tự động build, test & publish .NET 10
├── src/
│   ├── Root.Core/                       # Lõi luật chơi C# thuần
│   │   ├── Enums/                       # Suit, FactionId (4 phe), TurnPhase, PieceTypes, Ministers, Moods
│   │   ├── Models/                      # Clearing (+Burrow, +Warlord), Pieces, GameState, GameAction, GameEvents
│   │   ├── Map/                         # BoardMap (BFS, Rule, Burrow ↔ Tunnel), MapLoader
│   │   ├── Rules/                       # Dice, BattleResolver, CraftResolver, PieceRemoval, DeckFactory
│   │   ├── Factions/                    # MarquiseCat, EyrieDynasty, UndergroundDuchy, LordOfTheHundreds,
│   │   │                                # MinisterCatalog, MoodStateMachine
│   │   ├── GameEngine.cs                # State machine Birdsong → Daylight → Evening + Event stream
│   │   └── GameSetup.cs                 # Bày bàn 4 phe (2P Dual-Control) & 2 phe cổ điển
│   └── Root.Web/                        # Blazor WebAssembly + Three.js
│       ├── Pages/GameRoom.razor         # Màn hình chơi chính (Canvas 3D + HUD 2D)
│       ├── Components/                  # TopBanner, ActionBar, FactionHud
│       ├── Services/                    # GameSession, ThreeJsInterop, ViewModels
│       └── wwwroot/
│           ├── data/autumn_map.json     # 12 bãi trống bản đồ Autumn (4 góc xuất phát)
│           ├── js/board3d.js            # Cảnh 3D Three.js (bàn cờ, Burrow, Tunnel, Warlord, Mob)
│           └── models/                  # Tài nguyên 3D chia theo phe (cat/, bird/, duchy/, hundreds/, corvid/, lizard/, common/)
└── tests/
    └── Root.Core.Tests/                 # Kiểm thử xUnit (45 tests)
        ├── Fixtures/TestMapFactory.cs
        ├── Map/BoardRuleTests.cs
        ├── Factions/
        │   ├── MarquiseCatTests.cs
        │   ├── EyrieDynastyTests.cs
        │   ├── UndergroundDuchyTests.cs
        │   └── LordOfTheHundredsTests.cs
        └── GameSetupTests.cs
```

---

## Tính năng các phe hiện có

- **🐱 Marquise de Cat (Mèo)**: Sawmill sinh gỗ đầu lượt, 3 hành động Daylight, *March* (2 bước/1 hành động), *Recruit* 1 lần/lượt, *Build* trừ gỗ theo cụm bãi kiểm soát nối liền + cộng VP, *Craft* bằng Workshop.
- **🦅 Eyrie Dynasties (Chim)**: *Lords of the Forest* thắng quyền kiểm soát khi hòa, thêm 1–2 lá vào *Decree* (tối đa 1 lá Bird), giải quyết *Decree* theo thứ tự `Recruit → Move → Battle → Build`, *Turmoil* (vỡ trận), ghi điểm *Roost* cuối lượt, *Craft* bằng Roost.
- **🐾 Underground Duchy (Chuột Chũi)**:
  - **The Burrow & Tunnel**: Hang ngầm ngoài bản đồ chính luôn thuộc quyền kiểm soát của Chuột Chũi; mọi bãi có `Tunnel` tự động nối hai chiều với `Burrow`.
  - **Gather Forces & Dig**: Đầu lượt tập hợp quân vào `Burrow` theo số `Citadel`; hành động `Dig` bỏ bài đặt `Tunnel` và đưa tối đa 4 quân trồi lên mặt đất.
  - **Sway Ministers & Price of Failure**: Lộ bài theo chất bãi trống có hiện diện để Sway 9 Bộ trưởng 3 cấp (`Squire`, `Noble`, `Lord`), mở khóa kỹ năng mới; mất `Citadel` hoặc `Market` kích hoạt *Price of Failure* (mất Bộ trưởng cấp cao nhất + trừ VP tương ứng).
- **🔥 Lord of the Hundreds (Chuột Lửa)**:
  - **The Warlord & Anoint**: Thực thể tướng lĩnh tính là 1 quân lính trong kiểm soát vùng & chiến đấu (quân thường đỡ đòn trước); nếu tử trận sẽ được phong mới qua `Anoint`.
  - **Hoard (`Command` & `Prowess`)**: Trang bị chế tạo hoặc cướp được đưa vào bảng Hoard, tăng trực tiếp số hành động `Command` và sức tuyển quân `Prowess`.
  - **Moods State Machine**: Đầu mỗi Birdsong chọn 1 trong 6 thẻ Mood (`Wrathful`, `Stubborn`, `Relentless`, `Bitter`, `Rowdy`, `Lavish`) không lặp lại thẻ lượt trước (trừ khi các thẻ khác đều đã bị khóa bởi Hoard).
  - **Mob & Raze + Oppress**: Token `Mob` tự động kích hoạt `Raze` đầu lượt sau (phá sạch nhà & token địch, cướp trang bị vào Hoard, kích hoạt luôn *Price of Failure* nếu phá nhà Chuột Chũi); cuối lượt ghi điểm `Oppress` theo số bãi trống độc chiếm hoàn toàn.
- **🐦‍⬛ Corvid Conspiracy (Tộc Quạ)** *(đã hoàn thiện trong `Root.Core`, chờ gắn vào màn hình Lobby chọn phe)*:
  - **Plot Tokens & Flip**: Đặt 4 loại Plot (`Bomb`, `Snare`, `Extortion`, `Raid`) ở trạng thái úp mặt với chi phí quân Quạ tăng dần trong lượt; lật ngửa ở Daylight ghi VP theo tổng số Plot đang ngửa và kích hoạt hiệu ứng riêng.
  - **Expose, Nimble & Embedded Agents**: Phe đối thủ có thể đoán loại Plot úp mặt bằng lá bài khớp chất (đúng gỡ Plot +1 VP, sai nộp lá bài đó cho Quạ); Quạ di chuyển bỏ qua Rule (*Nimble*) và gây +1 Hit khi phòng thủ tại ô có Plot úp mặt.
- **🦎 Lizard Cult (Tộc Thằn Lằn)** *(đã hoàn thiện trong `Root.Core`, chờ gắn vào màn hình Lobby chọn phe)*:
  - **The Outcast & Hated Outcast**: Chồng bài `LostSouls` tự động xoay vòng `OutcastSuit` và trạng thái `HatedOutcast` (giảm 1 Acolyte cho mọi nghi thức âm mưu) vào mỗi Birdsong.
  - **Gardens Rule & Rituals**: Bãi có `Garden` tự động thuộc quyền kiểm soát của Thằn Lằn; hỗ trợ đầy đủ `Crusade`, `Convert`, `Sanctify` bằng `Acolytes` tại bãi Outcast cùng `Build`, `Recruit`, `Sacrifice` (bài Bird) và `ScoreGardens`.
  - **Revenge & Fear of the Faithful**: Lính Thằn Lằn tử trận khi phòng thủ biến thành `Acolytes`; mất `Garden` bị mất bài trên tay vào `LostSouls` (cộng thêm Acolyte tử đạo nếu ở bãi `HatedOutcast`).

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
firebase deploy
```

---

## Đẩy code & ảnh mới lên GitHub

Mỗi khi bạn thêm ảnh (icon, model, lá bài) hoặc sửa code xong, mở terminal tại thư mục dự án (`d:\BoardGameProject\Root\Code`) và chạy lần lượt 3 lệnh sau:

```bash
git add -A
git commit -m "Mô tả ngắn thay đổi của bạn"
git push origin main
```

- `git add -A`: gom toàn bộ file mới thêm hoặc vừa sửa.
- `git commit -m "..."`: lưu lại một mốc thay đổi kèm ghi chú.
- `git push origin main`: đẩy lên nhánh `main` trên GitHub (nền tảng host web sẽ tự build lại bản mới sau 1–2 phút).

*(Nếu muốn kiểm tra xem có file nào chưa đẩy không, chạy `git status` trước khi `git add -A`.)*

---

## Giấy phép

Phát hành theo giấy phép [MIT](LICENSE).
