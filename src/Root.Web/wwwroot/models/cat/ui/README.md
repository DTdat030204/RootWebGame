# Tài nguyên giao diện 2D của phe Mèo (`wwwroot/models/cat/ui/`)

Toàn bộ giao diện 2D riêng của **Marquise de Cat** đã được gắn sẵn đường dẫn trỏ trực tiếp vào thư mục `models/cat/ui/` này.
> **Lưu ý đồng bộ dùng chung**: Các icon dùng chung giữa nhiều phe gồm **4 icon tròn chất bài** (`suit_fox.png`, `suit_rabbit.png`, `suit_mouse.png`, `suit_bird.png`), **xấp thẻ bài** (`icon_cards.png`), **vòng nguyệt quế điểm** (`laurel_vp.png`), **chiếc ủng di chuyển** (`act_move.png`), **thanh kiếm giao tranh** (`act_battle.png`), **mặt trời** (`daylight_sun.png`) và **qua lượt / dấu X** (`act_end_turn.png`, `act_cancel.png`) được đặt tại **`wwwroot/models/common/ui/`** để chỉ cần thêm 1 lần cho toàn bộ các phe!
Bạn chỉ cần lưu ảnh thiết kế `.png` (khuyên dùng nền trong suốt) đúng tên file dưới đây là game tự động nhận ngay (khi chưa có file thì game hiển thị hình/biểu tượng dựng sẵn để bạn vẫn bấm test đầy đủ mọi chức năng).

## 1. Khung thông tin góc trái dưới (Chân dung + 3 chỉ số)
| Tên file trong `models/cat/ui/` | Ý nghĩa / Vị trí |
|---|---|
| `left_panel_bg.png` | Khung nền màu cam viền rách ở góc trái dưới |
| `cat_portrait.png` | Hình nhân vật Mèo mặc áo choàng (bấm vào mở Bảng trò chơi Mèo; nếu chưa có sẽ lấy tạm `models/cat/Cat_meeple.png`) |
| `laurel_vp.png` | Vòng nguyệt quế điểm chiến thắng (góc dưới trái chân dung & góc trên phải ô xây nhà) |
| `icon_warrior.png` | Icon tròn mặt Mèo — dòng 1: số quân Mèo dự bị (và góc dưới phải Bảng phe) |
| `icon_wood.png` | Icon tròn 3 khúc gỗ — dòng 2: số gỗ đang có (và trên thẻ giá gỗ xây nhà) |
| `icon_cards.png` | Icon tròn xấp thẻ bài — dòng 3: số lá bài trên tay (và góc dưới phải Bảng phe) |

## 2. Khung 7 ô hành động góc phải dưới (6 ô nhỏ + 1 ô lớn)
| Tên file trong `models/cat/ui/` | Ý nghĩa / Chức năng |
|---|---|
| `action_tray_bg.png` | Khung nền màu cam của khay 7 ô hành động |
| `daylight_sun.png` | Hình mặt trời vàng phía sau góc phải trên của ô lớn (đi kèm huy hiệu số lượt hành động còn lại) |
| `act_move.png` | Ô nhỏ 1 (Chiếc giày) — **Move / March**: hiện các bãi đi được & khung chọn số lượng quân |
| `act_build.png` | Ô nhỏ 2 (Chiếc búa) — **Build**: mở khung 3 cột chọn xây `Workshop` / `Sawmill` / `Recruiter` |
| `act_recruit.png` | Ô nhỏ 3 (Mặt mèo) — **Recruit**: tuyển quân tại tất cả `Recruiter` |
| `act_battle.png` | Ô nhỏ 4 (Thanh kiếm) — **Battle**: chọn bãi có địch để tấn công |
| `act_hawks.png` | Ô nhỏ 5 (Lá bài chim +) — **Hawks for Hire**: bỏ 1 lá bài Chim để nhận `+1 Action` |
| `act_overwork.png` | Ô nhỏ 6 (Chiếc cưa) — **Overwork**: bỏ 1 lá bài khớp chất bãi có `Sawmill` để đặt `+1 Gỗ` |
| `act_end_turn.png` | Ô vuông lớn bên phải (khi chưa chọn lệnh) — **Bỏ qua hành động / Kết thúc lượt** |
| `act_cancel.png` | Ô vuông lớn bên phải (dấu `X` khi đang chọn 1 lệnh) — **Hủy hành động đang chọn** |

## 3. Khung chọn công trình để Build & Bảng trò chơi Mèo đầy đủ
| Tên file trong `models/cat/ui/` | Ý nghĩa / Vị trí |
|---|---|
| `build_picker_bg.png` | Khung nền cam của bảng chọn 3 công trình khi bấm nút Build |
| `bld_workshop.png` | Hình 2D công trình **Workshop** (cái đe & búa) — dùng ở cả khung Build lẫn dòng 1 Bảng phe |
| `bld_sawmill.png` | Hình 2D công trình **Sawmill** (bàn cưa & gỗ) — dùng ở cả khung Build lẫn dòng 2 Bảng phe |
| `bld_recruiter.png` | Hình 2D công trình **Recruiter** (trại tuyển quân) — dùng ở cả khung Build lẫn dòng 3 Bảng phe |
| `board_bg.png` | Hình nền lớn của **Bảng trò chơi Marquise de Cat** khi bấm vào hình con Mèo |
| `trait_field_hospital.png` | Icon tròn của kỹ năng **Field Hospital** trên Bảng phe |
| `trait_keep.png` | Icon tròn của kỹ năng **The Keep** trên Bảng phe |
