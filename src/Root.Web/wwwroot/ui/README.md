# Thư mục tài nguyên Giao diện Tuỳ biến (`wwwroot/ui/`)

Bạn chỉ cần thả các file ảnh thiết kế `.png` của từng phe / trang bị / lá bài vào đúng thư mục bên dưới.
**Nếu chưa chép file nào, game vẫn tự động hiển thị giao diện màu đặc trưng của phe, icon mặc định và tấm bài đen xòe quạt mà không bị lỗi.**

## 1. Giao diện riêng theo từng phe (`ui/factions/<tên-phe>/`)
Các thư mục phe hiện có:
- `ui/factions/cat/` — Marquise de Cat (Mèo)
- `ui/factions/bird/` — Eyrie Dynasties (Chim)
- `ui/factions/duchy/` — Underground Duchy (Chuột Chũi)
- `ui/factions/hundreds/` — Lord of the Hundreds (Chuột Lửa)
- `ui/factions/corvid/` — Corvid Conspiracy (Quạ)
- `ui/factions/lizard/` — Lizard Cult (Thằn Lằn)

Trong mỗi thư mục phe, bạn có thể đặt:
| Tên file | Vị trí hiển thị trên màn hình | Kích thước gợi ý |
|---|---|---|
| `portrait.png` | Ảnh đại diện vuông (cột đối thủ góc trái trên, phe mình góc trái dưới, màn hình chọn phe & bảng phe) | `256 × 256` |
| `panel.png` | Hình nền khung thông tin cơ bản của phe mình ở **góc trái dưới** | `640 × 240` |
| `tray.png` | Hình nền khay ô trang bị ở **góc phải dưới** | `420 × 280` |
| `board.png` | Hình nền **Bảng phe đầy đủ** hiện ra khi bấm vào ảnh đại diện | `1600 × 900` |

## 2. Trang bị & mặt lưng bài dùng chung (`ui/common/`)
- `ui/common/card-back.png` — Mặt sau lá bài úp (`300 × 420`).
- `ui/common/items/` — Icon trang bị trong ô góc phải dưới (`128 × 128`, PNG trong suốt):
  `Sword.png`, `Boot.png`, `Bag.png`, `Tea.png`, `Coin.png`, `Crossbow.png`, `Hammer.png`.

## 3. Hình mặt trước lá bài (`ui/cards/`)
- Tên file theo tên lá bài viết thường nối bằng dấu `-` (ví dụ `root-tea.png`, `foxfolk-steel.png`, `smuggler-s-trail.png`), kích thước gợi ý `300 × 420`.
- Khi chưa có ảnh trong `ui/cards/`, các lá bài trên tay sẽ hiển thị dưới dạng **tấm bài đen xòe hình quạt** kèm huy hiệu chất bài ở góc.
