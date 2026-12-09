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

## 2. Khung hành động góc phải dưới & Khung chọn Citadel / Market (Hình 3 & Hình 6)
| Tên file trong `models/duchy/ui/` | Ý nghĩa / Chức năng |
|---|---|
| `action_tray_bg.png` | Khung nền kẻ caro đỏ-vàng góc phải dưới |
| `act_build.png` | Ô 1 (Búa đập gạch) — **Build**: mở khung chọn xây `Citadel` hoặc `Market` |
| `act_recruit.png` | Ô 2 (Mặt chuột chũi) — **Recruit**: tuyển quân vào Hang ngầm `Burrow` |
| `act_dig.png` | Ô 5 (Cuốc chim đào đá) — **Tunnel (Dig)**: bỏ bài đào đường hầm & đưa quân từ `Burrow` trồi lên |
| `build_picker_bg.png` | Khung nền kẻ caro chọn **Citadel** hoặc **Market** (Hình 6) |
| `bld_citadel.png` | Icon vuông lâu đài **Citadel** (dùng ở cả Hình 6 lẫn mục `Buildings` trên Bảng phe Hình 1) |
| `bld_market.png` | Icon vuông thùng hàng **Market** (dùng ở cả Hình 6 lẫn mục `Buildings` trên Bảng phe Hình 1) |

## 3. Chân dung 9 Bộ trưởng (Dùng chung ở Bảng phe Hình 1, Bảng 3 trang Hình 4 & Price of Failure Hình 5)
- **Trang 1 — Squires**: `min_Foremole.png`, `min_Captain.png`, `min_Marshal.png`
- **Trang 2 — Nobles**: `min_Brigadier.png`, `min_Banker.png`, `min_Mayor.png`
- **Trang 3 — Lords**: `min_DuchessOfMud.png`, `min_BaronOfDirt.png`, `min_EarlOfStone.png`
- Icon phụ: `crown_icon.png` (vương miện vàng nhỏ).

## 4. Bảng Board Chuột Chũi & Thông báo Thất bại (Hình 1 & Hình 5)
| Tên file trong `models/duchy/ui/` | Ý nghĩa / Vị trí sử dụng |
|---|---|
| `board_bg.png` | Hình nền lớn kẻ caro đỏ-vàng của Bảng phe **Underground Duchy** |
| `trait_burrow.png` | Icon tròn của kỹ năng **The Burrow** |
| `icon_burrow.png` | Icon tròn của ô đếm số quân đang ở trong **The Burrow** ngay dưới kỹ năng `The Burrow` |
| `trait_price_of_failure.png` | Icon tròn của kỹ năng **Price of Failure** |
| `price_of_failure_bg.png` | Hình nền hầm mỏ sập & lửa cháy khi kích hoạt **Price of Failure!** (Hình 5) |
