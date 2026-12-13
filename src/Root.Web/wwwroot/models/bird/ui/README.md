# Tài nguyên giao diện 2D riêng của Tộc Chim (`wwwroot/models/bird/ui/`)

Toàn bộ giao diện của **Eyrie Dynasties (Tộc Chim)** hỗ trợ đầy đủ **4 vị Vua cầm quyền** (`builder`, `charismatic`, `commander`, `despot`), 4 con dấu tròn riêng cho 4 cột Sắc lệnh, 4 icon tròn chất bài riêng trong Sắc lệnh, và nền ô điểm xanh navy tách riêng khỏi phe Mèo.

---

## 1. Bốn vị Vua Tộc Chim & Đổi giao diện động theo Vua đang cầm quyền
Khi chọn 1 trong 4 vị Vua (`builder`, `charismatic`, `commander`, `despot`), toàn bộ chân dung và các khung nền đều tự động đổi theo tên Vua (nếu bạn chỉ tạo 1 khung nền chung `left_panel_bg.png` / `board_bg.png` + 4 ảnh chân dung Vua, game sẽ tự động lùi về khung nền chung của Chim rất mượt):

| Đường dẫn trong `wwwroot/` | Ý nghĩa / Vị trí sử dụng |
|---|---|
| `models/bird/ui/leader_builder.png` | Chân dung Vua **Builder** (cũng hiện ở góc trái dưới, góc trái trên, màn hình chọn Vua & Bảng lớn Hình 2) |
| `models/bird/ui/leader_charismatic.png` | Chân dung Vua **Charismatic** |
| `models/bird/ui/leader_commander.png` | Chân dung Vua **Commander** |
| `models/bird/ui/leader_despot.png` | Chân dung Vua **Despot** (con chim kền kền cam trong Hình 2) |
| `models/bird/ui/bird_portrait.png` | *(Dự phòng chung)* Chân dung mặc định nếu 1 trong 4 file `leader_*.png` chưa được chép vào |
| `models/bird/ui/left_panel_bg_<leader>.png` | *(Tuỳ chọn 4 bản)* Khung góc trái dưới theo từng Vua (`left_panel_bg_builder.png`, `left_panel_bg_charismatic.png`, `left_panel_bg_commander.png`, `left_panel_bg_despot.png`); nếu chưa có sẽ tự dùng `models/bird/ui/left_panel_bg.png` |
| `models/bird/ui/mini_decree_bg_<leader>.png` | *(Tuỳ chọn 4 bản)* Khung nền khay Decree thu nhỏ góc phải dưới theo từng Vua; tự lùi về `models/bird/ui/mini_decree_bg.png` |
| `models/bird/ui/full_decree_bg_<leader>.png` | *(Tuỳ chọn 4 bản)* Khung nền bảng Decree mở rộng pha Birdsong theo từng Vua; tự lùi về `models/bird/ui/full_decree_bg.png` |
| `models/bird/ui/board_bg_<leader>.png` | *(Tuỳ chọn 4 bản)* Nền bảng lớn **Eyrie Dynasties** theo từng Vua; tự lùi về `models/bird/ui/board_bg.png` |

---

## 2. Khay Sắc lệnh Decree thu nhỏ góc phải dưới (Hình 1) — Con dấu & 4 Chất bài riêng của Chim
| Đường dẫn trong `wwwroot/` | Ý nghĩa / Vị trí sử dụng |
|---|---|
| `models/bird/ui/mini_decree_bg.png` | Khung nền xanh chung của khay Decree thu nhỏ góc phải dưới |
| `models/bird/ui/seal_bg.png` | Nền con dấu sáp tròn màu xanh đậm phía sau 4 biểu tượng cột Decree |
| `models/bird/ui/act_recruit.png` | Icon tròn cột 1 (**Recruit** — đầu chim xanh; tự lùi về `models/bird/ui/icon_warrior.png` nếu chưa tạo riêng) |
| `models/bird/ui/act_move.png` | Icon tròn cột 2 (**Move** — chiếc ủng riêng của Tộc Chim, không dùng chung nữa) |
| `models/bird/ui/act_battle.png` | Icon tròn cột 3 (**Battle** — hai thanh kiếm bắt chéo riêng của Tộc Chim, không dùng chung nữa) |
| `models/bird/ui/act_build_roost.png` | Icon tròn cột 4 (**Build** — chiếc búa và cành lá xây tổ Roost) |
| `models/bird/ui/parchment_col_bg.png` | Nền dải giấy da rách đứng của từng cột dưới 4 con dấu tròn |
| `models/bird/ui/suit_fox.png` | Icon tròn thẻ bài chất **Fox (Cáo)** riêng khi nằm trong cột Decree của Chim |
| `models/bird/ui/suit_rabbit.png` | Icon tròn thẻ bài chất **Rabbit (Thỏ)** riêng khi nằm trong cột Decree của Chim |
| `models/bird/ui/suit_mouse.png` | Icon tròn thẻ bài chất **Mouse (Chuột)** riêng khi nằm trong cột Decree của Chim |
| `models/bird/ui/suit_bird.png` | Icon tròn thẻ bài chất **Bird (Chim)** riêng khi nằm trong cột Decree của Chim |
| `models/bird/ui/suit_slash.png` | *(Tuỳ chọn)* Nét gạch chéo trắng đè lên icon chất bài đã thực hiện xong (nếu chưa có ảnh, CSS tự vẽ vạch chéo trắng) |
| `models/bird/ui/full_decree_bg.png` | Khung nền xanh dương lớn của bảng **Decree mở rộng** giữa màn hình ở pha Birdsong |
| `models/bird/ui/decree_box_frame.png` | **Khung viền trắng nền trong suốt** của 4 ô lớn trong bảng Decree mở rộng (chỉ cần chép file viền trắng PNG vào, code sẽ tự cắt lề trong suốt thừa và khớp phần nền xanh đậm bên trong vừa khít lòng viền trắng) |

---

## 3. Đầy đủ các Asset trong Bảng lớn `Eyrie Dynasties` (Hình 2) & Dãy ô điểm `Roosts` (Hình 3)
*(Ngoại trừ thẻ bài nằm bên trong ô `Crafted Cards` theo yêu cầu)*

| Đường dẫn trong `wwwroot/` | Ý nghĩa / Vị trí trong Hình 2 & Hình 3 |
|---|---|
| `models/bird/ui/board_bg.png` | Nền bảng lớn màu xanh chàm hoa văn của **Eyrie Dynasties** (hoặc `board_bg_<leader>.png` riêng từng Vua) |
| `models/bird/ui/leader_despot.png` *(và 3 Vua kia)* | Hình nhân vật vị Vua đứng ở góc trái trên bảng |
| `models/bird/ui/leader_banner_bg.png` | Dải băng giấy da ngang dưới tiêu đề hiển thị kỹ năng của Vua đang cầm quyền |
| `models/bird/ui/trait_lords.png` | Icon tròn vương miện trên cỏ của kỹ năng **Lords of the Forest** |
| `models/bird/ui/trait_disdain.png` | Icon tròn tổ chim tiền vàng của kỹ năng **Disdain for Trade** |
| `models/bird/ui/decree_parchment_bg.png` | Tấm cuộn giấy da lớn 4 cột bên dưới chữ **Decree** (cột trái bảng) |
| `models/bird/ui/decree_quill.png` | Hình **lọ mực đen & bút lông vũ tím** đặt ở góc trái dưới cuộn giấy Decree |
| `models/bird/ui/roost.png` | Hình ngôi nhà tổ chim trên thân cây bên trái tiêu đề **Roosts** |
| `models/bird/ui/score_tile_bg.png` | **Nền ô vuông điểm màu xanh đen riêng của Tộc Chim** cho 7 ô Roosts (`0, 1, 2, 3, 4, 4, 5` — Hình 3, tách hẳn khỏi ô màu cam `models/cat/ui/score_tile_bg.png` của Mèo) |
| `models/common/ui/score_laurel.png` | *(Dùng chung)* Vòng nguyệt quế xanh lá bao quanh con số điểm trong mỗi ô vuông |
| `models/common/ui/score_current_frame.png` | *(Dùng chung)* Khung viền trắng vẽ tay bọc quanh các ô Roost đã mở trên bản đồ (`0, 1, 2, 3`...) |
| `models/common/ui/score_bonus_card.png` | *(Dùng chung)* Icon lá bài 4 màu nghiêng nhỏ ở góc phải dưới của ô điểm thứ 3 (`2`) và ô thứ 6 (`4`) thưởng rút thêm bài |
| `models/bird/ui/crafted_slot_bg.png` | Khung khay ngang màu xanh sẫm bên dưới **Crafted Items** và **Crafted Cards** |
| `models/common/ui/icon_cards.png` | *(Dùng chung)* Icon tròn các lá bài 4 màu (góc phải dưới bảng & góc trái dưới màn hình) |
| `models/bird/ui/icon_warrior.png` | Icon đầu chim xanh dương (huy hiệu quân dự bị góc phải dưới bảng & góc trái dưới màn hình) |
| `models/bird/ui/stat_plaque_bg.png` | Bảng số màu xanh đen nằm bên phải icon bài và icon quân dự bị |
