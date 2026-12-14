# Tài nguyên giao diện 2D riêng của Phe Chuột Chũi (`wwwroot/models/duchy/ui/`)

Toàn bộ giao diện riêng của **Underground Duchy (Phe Chuột Chũi)** trỏ trực tiếp về thư mục `models/duchy/ui/` này.
*(Các icon dùng chung như chiếc ủng `act_move.png`, thanh kiếm `act_battle.png`, xấp bài `icon_cards.png`, vòng nguyệt quế `laurel_vp.png`, qua lượt `act_end_turn.png`, hủy `act_cancel.png` và 4 chất bài `suit_*.png` được lấy đồng bộ từ `models/common/ui/`).*

## 1. Khung góc trái dưới (Hình 2): 4 Icon tròn | Vạch chia dọc | 2 Nút vuông
| Tên file trong `models/duchy/ui/` | Ý nghĩa / Vị trí sử dụng |
|---|---|
| `left_panel_bg.png` | Khung nền kẻ caro đỏ-vàng ở góc trái dưới |
| `duchy_portrait.png` | Hình nhân vật Chuột Chũi vác cuốc (bấm mở Bảng phe đầy đủ; chưa có sẽ lấy tạm `models/duchy/Duchy_meeple.png`) |
| `icon_crown_pillow.png` | Vương miện vàng trên gối ở góc trên trái chân dung (mở nhanh Bổ nhiệm / Kích hoạt Bộ trưởng) |
| `icon_market.png` | Icon tròn 1 — Số lượng **Siêu thị (`Market`)** |
| `icon_tunnel.png` | Icon tròn 2 — Số lượng **Đường hầm (`Tunnel`)** (dùng cả ở góc dưới phải Bảng phe Hình 1) |
| `icon_warrior.png` | Icon tròn 3 — Số lượng **Quân chưa được ra (`WarriorSupply`)** (dùng cả ở góc dưới phải Bảng phe Hình 1) |
| `icon_citadel.png` | Icon tròn 4 — Số lượng **Thành luỹ (`Citadel`)** |
| `btn_revealed_cards.png` | Ô vuông trên (bên phải vạch dọc) — Xem các **lá bài đã Reveal** trong lượt (cuối lượt tự trả về tay) |
| `btn_unswayed_ministers.png` | Ô vuông dưới (bên phải vạch dọc, mặt chuột đen) — Mở bảng **3 trang Bộ trưởng chưa bổ nhiệm / Bổ nhiệm (Sway)** |

## 2. Khung hành động góc phải dưới & Khung chọn Citadel / Market (Hình 3 & Hình 7)
| Tên file trong `models/duchy/ui/` | Ý nghĩa / Chức năng |
|---|---|
| `action_tray_bg.png` | Khung nền kẻ caro đỏ-vàng góc phải dưới |
| `act_build.png` | Ô 1 (Búa đập gạch) — **Build**: mở khung chọn xây `Citadel` hoặc `Market` |
| `act_recruit.png` | Ô 2 (Mặt chuột chũi) — **Recruit**: tuyển quân vào Hang ngầm `Burrow` |
| `act_dig.png` | Ô 5 (Cuốc chim đào đá) — **Tunnel (Dig)**: bỏ bài đào đường hầm & đưa quân từ `Burrow` trồi lên |
| `build_picker_bg.png` | Khung nền kẻ caro chọn **Citadel** hoặc **Market** (Hình 7) |
| `build_picker_arrow.png` | Mũi tên tam giác vàng chỉ xuống nằm trên đỉnh khung chọn **Citadel / Market** |
| `pick_citadel_1.png` | Icon chọn **Citadel số 1** (đã gắn sẵn số `1` trên đầu) |
| `pick_citadel_2.png` | Icon chọn **Citadel số 2** (đã gắn sẵn số `2` trên đầu) |
| `pick_citadel_3.png` | Icon chọn **Citadel số 3** (đã gắn sẵn số `3` trên đầu) |
| `pick_market_1.png` | Icon chọn **Market số 1** (đã gắn sẵn số `1` trên đầu) |
| `pick_market_2.png` | Icon chọn **Market số 2** (đã gắn sẵn số `2` trên đầu) |
| `pick_market_3.png` | Icon chọn **Market số 3** (đã gắn sẵn số `3` trên đầu) |
| `bld_citadel.png` / `bld_market.png` | Icon dự phòng khi chưa chép đủ 6 file `pick_*` |

## 3. Khung Bộ trưởng đang có (Hình 9) & 9 Lá bài Bộ trưởng hiện công khai (Hình 10)
- **Khung phía trên góc trái dưới (Hình 9)**:
  - `swayed_ministers_bg.png` — Khung đất nung chứa các Bộ trưởng đã được bổ nhiệm
  - `icon_crown_pillow.png` — Vương miện đặt trên đỉnh khung Bộ trưởng
  - `minister_ready_frame.png` — Khung viền trắng sáng bọc quanh Bộ trưởng khi đang dùng được
- **Chân dung vuông 9 Bộ trưởng**:
  - **Squires**: `min_Foremole.png`, `min_Captain.png`, `min_Marshal.png`
  - **Nobles**: `min_Brigadier.png`, `min_Banker.png`, `min_Mayor.png`
  - **Lords**: `min_DuchessOfMud.png`, `min_BaronOfDirt.png`, `min_EarlOfStone.png`
  - Icon phụ: `crown_icon.png` (vương miện vàng nhỏ).
- **9 Lá bài Bộ trưởng đầy đủ (Hình 10 — hiện ~2 giây cho mọi người cùng thấy khi bổ nhiệm / kích hoạt)**:
  - `minister_card_frame.png` — Khung nền lá bài Bộ trưởng dùng chung (nếu tách nền riêng)
  - `minister_card_Foremole.png`, `minister_card_Captain.png`, `minister_card_Marshal.png`
  - `minister_card_Brigadier.png`, `minister_card_Banker.png`, `minister_card_Mayor.png`
  - `minister_card_DuchessOfMud.png`, `minister_card_BaronOfDirt.png`, `minister_card_EarlOfStone.png`

## 4. Bảng Board Chuột Chũi, 3 Icon mục Buildings & Thông báo Thất bại (Hình 1, Hình 5 & Hình 6)
| Tên file trong `models/duchy/ui/` | Ý nghĩa / Vị trí sử dụng |
|---|---|
| `board_bg.png` | Hình nền lớn kẻ caro đỏ-vàng của Bảng phe **Underground Duchy** |
| `board_building_slot_bg.png` | Khung ô vuông của từng ô công trình trong mục `Buildings` trên Bảng phe |
| `board_citadel_1.png` | Icon mục `Buildings` trên Bảng phe: **Citadel ô 1** (lâu đài + **1 chuột chũi**) |
| `board_citadel_2.png` | Icon mục `Buildings` trên Bảng phe: **Citadel ô 2 & ô 3** (lâu đài + **2 chuột chũi**) |
| `board_market.png` | Icon mục `Buildings` trên Bảng phe: **Market ô 1–3** (thùng hàng + **thẻ bài 4 màu**) |
| `trait_burrow.png` | Icon tròn của kỹ năng **The Burrow** |
| `icon_burrow.png` | Icon tròn của ô đếm số quân đang ở trong **The Burrow** ngay dưới kỹ năng `The Burrow` |
| `trait_price_of_failure.png` | Icon tròn của kỹ năng **Price of Failure** |
| `price_of_failure_bg.png` | Hình nền hầm mỏ sập & lửa cháy khi kích hoạt **Price of Failure!** (Hình 5) |
