# Tài nguyên giao diện 2D riêng của Phe Quạ (`wwwroot/models/corvid/ui/`)

Toàn bộ giao diện riêng của **Corvid Conspiracy (Tộc Quạ)** trỏ trực tiếp về thư mục `models/corvid/ui/` này.
*(Các icon dùng chung như chiếc ủng `act_move.png`, thanh kiếm `act_battle.png`, xấp bài `icon_cards.png`, vòng nguyệt quế `laurel_vp.png`, qua lượt `act_end_turn.png`, hủy `act_cancel.png` và 4 chất bài `suit_*.png` được lấy đồng bộ từ `models/common/ui/`).*

## 1. Khung góc trái dưới & 4 Icon Plot Tokens (Hình 1 & Hình 3)
| Tên file trong `models/corvid/ui/` | Ý nghĩa / Vị trí sử dụng |
|---|---|
| `left_panel_bg.png` | Khung nền màu tím hoa văn ở góc trái dưới |
| `corvid_portrait.png` | Hình nhân vật Quạ đeo gùi cầm dao (bấm vào mở Bảng phe đầy đủ; chưa có sẽ lấy tạm `models/corvid/Corvid_meeple.png`) |
| `icon_warrior.png` | Icon tròn đầu Quạ tím — hiển thị số quân dự bị bên trái vạch chia dọc & góc dưới phải Bảng phe |
| `plot_bomb.png` | Icon tròn tím Plot **Bomb** (quả bom) — dùng ở khung trái dưới, bảng chọn đặt Plot & Bảng phe |
| `plot_extortion.png` | Icon tròn tím Plot **Extortion** (tay cầm vàng) |
| `plot_raid.png` | Icon tròn tím Plot **Raid** (rìu & kiếm chéo) |
| `plot_snare.png` | Icon tròn tím Plot **Snare** (bẫy kẹp) |

## 2. Khung hành động góc phải dưới (Hình 2)
| Tên file trong `models/corvid/ui/` | Ý nghĩa / Chức năng |
|---|---|
| `action_tray_bg.png` | Khung nền màu tím của khay hành động góc phải dưới |
| `action_counter_bg.png` | Hình bánh răng phía sau vòng tròn tím đếm số lượt Action còn lại trong ngày |
| `act_plot.png` | Ô bên trái 1 (Quạ trong thùng) — **Đặt Plot**: có số tròn tím nhỏ báo số quân Quạ cần bỏ (`1, 2, 3...`) |
| `act_trick.png` | Ô bên trái 4 (Hai thùng đổi chỗ) — **Trick**: tráo vị trí 2 Plot trên bàn cờ |
| `act_corvid.png` | Ô trên bên phải vạch dọc (xếp ngay trên `act_exert.png`, hỗ trợ fallback tên `art_corvid.png`) — **Tuyển quân Quạ (Recruit)** |
| `act_exert.png` | Ô dưới bên phải vạch dọc (Đầu quạ thở dốc) — **Exert**: nhận ngay `+1 Action` trong ngày (bỏ qua rút bài Evening) |

## 3. Bảng chơi chung đầy đủ của Phe Quạ (Hình 3)
| Tên file trong `models/corvid/ui/` | Ý nghĩa / Vị trí sử dụng |
|---|---|
| `board_bg.png` | Hình nền lớn màu tím hoa văn lá của Bảng phe **Corvid Conspiracy** |
| `trait_exposure.png` | Icon tròn của kỹ năng **Exposure** |
| `trait_embedded_agents.png` | Icon tròn của kỹ năng **Embedded Agents** |
| `trait_nimble.png` | Icon tròn của kỹ năng **Nimble** |
| `score_tile_bg.png` | Nền vuông riêng màu tím cho ô điểm Plot trên bảng phe |

## 4. Đặt Plot, Hiển thị Plot 2D trên bản đồ & Phán đoán Exposure (Cập nhật mới)
| Tên file trong `models/corvid/ui/` | Ý nghĩa / Vị trí sử dụng |
|---|---|
| `plot_modal_bg.png` | Khung nền tím hoa văn cho bảng **Đặt Âm mưu** (tiếng Việt) & bảng **Phán đoán (Exposure)** *(nếu chưa có sẽ tự dùng `board_bg.png`)* |
| `plot_hidden_feather.png` | Icon tròn tím có hình **Lông vũ** hiển thị Plot úp mặt trên bản đồ 2D đối với **người chơi khác** *(tự động fallback sang `plot_back.png` / `plot-back.png` hiện có)* |
| `btn_expose_plot.png` | Ô nút vuông bên phải chân dung đối thủ Quạ để người chơi khác bấm bắt đầu **Phán đoán Plot (Exposure)** |
| `exposure_mascot.png` | Hình nhân vật Quạ giơ 2 cánh kèm hai bàn tay chỉ điểm ở góc trái trên dải băng của bảng **Exposure** |
