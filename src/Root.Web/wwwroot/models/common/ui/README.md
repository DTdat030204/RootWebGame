# Tài nguyên giao diện 2D Dùng Chung Toàn Bàn Cờ (`wwwroot/models/common/ui/`)

Các icon trong thư mục này được dùng **đồng bộ xuyên suốt toàn bộ game** cho tất cả các phe (Mèo, Chim, Chuột Chũi, Chuột Lửa, Quạ, Thằn Lằn), trên lá bài, trong Decree và trong các Bảng phe.
Bạn chỉ cần chép file `.png` vào đây **1 lần duy nhất** là mọi giao diện đều tự cập nhật đồng bộ.

## 1. Bốn Icon tròn của 4 loại chất bài cơ bản (Dùng đồng bộ toàn game)
| Tên file trong `models/common/ui/` | Ý nghĩa / Nơi xuất hiện |
|---|---|
| `suit_fox.png` | Icon tròn/kim cương chất **Cáo (Fox)** — hiển thị trên bãi trống bản đồ 3D, thẻ bài, Decree Chim, bảng phe... |
| `suit_rabbit.png` | Icon tròn/kim cương chất **Thỏ (Rabbit)** — trên bãi trống bản đồ 3D & các thẻ bài |
| `suit_mouse.png` | Icon tròn/kim cương chất **Chuột (Mouse)** — trên bãi trống bản đồ 3D & các thẻ bài |
| `suit_bird.png` | Icon tròn chất **Chim (Bird / Wild)** |
| `ruin_icon.png` | Icon **Tàn tích (Ruin)** đặt tại 4 ô tàn tích trên bản đồ 3D (khi chưa bị khám phá/cướp) |

### Lá cờ kiểm soát vùng đất (Rule Banner) rủ xuống dưới biểu tượng chất bài trên bản đồ 3D
Khi một phe làm chủ (**Rule**) bãi đất, lá cờ của phe đó sẽ rủ xuống ngay phía dưới biểu tượng chất bài của vùng đất đó. Bạn có thể đặt ảnh `.png` theo **1 trong 2 nơi** sau (hệ thống tự nhận):
| Phe | Đường dẫn ưu tiên (trong thư mục từng phe) | Hoặc đặt chung trong `models/common/ui/` |
|---|---|---|
| **Phe Mèo (`MarquiseCat`)** | `models/cat/ui/rule_banner.png` | `models/common/ui/rule_flag_cat.png` |
| **Phe Chim (`EyrieDynasty`)** | `models/bird/ui/rule_banner.png` | `models/common/ui/rule_flag_bird.png` |
| **Chuột Chũi (`UndergroundDuchy`)** | `models/duchy/ui/rule_banner.png` | `models/common/ui/rule_flag_duchy.png` |
| **Chuột Lửa (`LordOfTheHundreds`)** | `models/hundreds/ui/rule_banner.png` | `models/common/ui/rule_flag_hundreds.png` |
| **Phe Quạ (`CorvidConspiracy`)** | `models/corvid/ui/rule_banner.png` | `models/common/ui/rule_flag_corvid.png` |
| **Thằn Lằn (`LizardCult`)** | `models/lizard/ui/rule_banner.png` | `models/common/ui/rule_flag_lizard.png` |
| **Liên Minh (`WoodlandAlliance`)** | `models/alliance/ui/rule_banner.png` | `models/common/ui/rule_flag_alliance.png` |
| **Lửng Mật (`KeepersInIron`)** | `models/keepers/ui/rule_banner.png` | `models/common/ui/rule_flag_keepers.png` |

## 2. Biểu tượng thông tin & hành động cơ bản dùng chung giữa các phe
| Tên file trong `models/common/ui/` | Ý nghĩa / Nơi dùng chung |
|---|---|
| `icon_cards.png` | Icon tròn **xấp thẻ bài 4 màu** — chỉ số bài đang cầm của mọi phe (góc trái dưới, góc trái trên, bảng phe) |
| `laurel_vp.png` | **Vòng nguyệt quế điểm chiến thắng (VP)** — góc dưới trái chân dung mọi phe & ô điểm công trình |
| `act_move.png` | Icon **chiếc ủng di chuyển (Move)** — dùng chung ở khay hành động Mèo, cột Move của Decree Chim... |
| `act_battle.png` | Icon **thanh kiếm giao tranh (Battle)** — dùng chung ở khay hành động Mèo, cột Battle của Decree Chim... |
| `act_to_daylight.png` | Icon nút lớn **Chuyển từ Birdsong → Daylight** (nếu muốn riêng cho từng phe thì đặt trong `models/<phe>/ui/act_to_daylight.png`) |
| `act_to_evening.png` | Icon nút lớn **Chuyển từ Daylight → Evening / Kết thúc lượt** (hoặc đặt riêng trong `models/<phe>/ui/act_to_evening.png`) |
| `act_cancel.png` | Icon **Dấu đỏ `X` Hủy hành động** ở ô vuông lớn góc phải dưới |
| `phase_birdsong.png` | Hình **Mặt trời / Biểu tượng pha Birdsong** (tự xoay tròn đằng sau khung phải dưới của mọi phe) |
| `phase_daylight.png` | Hình **Mặt trời / Biểu tượng pha Daylight** (tự xoay tròn đằng sau khung phải dưới của mọi phe) |
| `phase_evening.png` | Hình **Mặt trăng / Biểu tượng pha Evening** (tự xoay tròn đằng sau khung phải dưới của mọi phe) |
| `banner_scroll_bg.png` | **Cuộn da thông báo trên đỉnh màn hình** (Hình 1: chữ đen thông báo lượt đối thủ, nhắc chọn hành động & báo lỗi — tự cắt viền thừa + 9-slice co giãn cho mọi độ dài câu) |
| `tooltip_parchment_bg.png` | **Khung da giải thích khi rê chuột lâu vào icon** (Hình 2 & Hình 3: chữ đen — tự cắt viền thừa + 9-slice co giãn cho mọi độ dài câu từ 1 chữ đến nhiều dòng) |
| `card_back.png` | Hình mặt lưng lá bài úp |

## 3. Icon 7 trang bị chế tạo (`Crafted Items`)
`item_Sword.png`, `item_Boot.png`, `item_Bag.png`, `item_Tea.png`, `item_Coin.png`, `item_Crossbow.png`, `item_Hammer.png`.

## 4. Giao diện chọn số quân Di chuyển dùng chung (Hình 11) & Hiệu ứng Búa Rèn bài (Hình 12)
| Tên file trong `models/common/ui/` | Ý nghĩa / Vị trí sử dụng |
|---|---|
| `move_counter_bg.png` | Khung giấy da phía trên khi chọn số quân di chuyển (`[-] [Icon quân của tộc] [4/7] [+]`) |
| `move_btn_minus.png` | Nút vuông dấu trừ `[-]` giảm số quân di chuyển |
| `move_btn_plus.png` | Nút vuông dấu cộng `[+]` tăng số quân di chuyển |
| `move_confirm_bg.png` | Thanh nút xác nhận `Move` phía dưới *(hoặc kết hợp khung với ô chiếc ủng)* |
| `move_boot_icon.png` | Icon ô chiếc ủng ở đầu trái nút `Move` *(nếu chưa có sẽ tự lấy `act_move.png` của phe / chung)* |
| `craft_hammer.png` | Hình **Cây búa rèn** vung xuống đập vào lá bài khi người chơi chế tạo (**Craft** — Hình 12) |
| `modal_btn_bg.png` | Khung nền nút giấy `Hủy` / `Đóng` trong các hộp thoại Âm mưu & Chọn bài |
| `modal_peek_btn.png` | Nút vuông góc phải dưới (`↘`) tạm thu gọn hộp thoại để quan sát bản đồ |
