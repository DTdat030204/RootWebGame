# Tài nguyên giao diện Chiến Đấu (`wwwroot/models/combat/`)

Thư mục này chứa riêng toàn bộ hình ảnh 2D cho màn hình giao tranh **Combat VS** theo phong cách *Root Digital*.
Khi chưa có ảnh `.png`, giao diện đã vẽ sẵn đầy đủ khung viền rách màu phe, xúc xắc 12 mặt (`0–3`), thanh gươm chia điểm, mũi tên xanh/đỏ và khiên vỡ `Defenseless!`. Ngay khi bạn chép ảnh `.png` vào đúng tên bên dưới, khung vẽ tạm sẽ tự động ẩn đi để hiển thị ảnh thiết kế của bạn.

---

## 1. Theme nền & Chân dung cho từng phe (Tự động mở rộng khi thêm phe mới)
Hệ thống tự động tra cứu theo mã thư mục phe (`cat`, `bird`, `duchy`, `hundreds`, `corvid`, `lizard` — và sau này thêm phe mới như `vagabond`, `alliance`, `otter` vẫn tự nhận đúng cấu trúc `theme_<phe>.png`):

| Tên file trong `models/combat/` | Ý nghĩa / Vị trí hiển thị |
|---|---|
| `theme_cat.png` | Nền khung banner & màu phe **Mèo (Marquise de Cat)** trong màn hình VS |
| `theme_bird.png` | Nền khung banner & màu phe **Chim (Eyrie Dynasties)** |
| `theme_duchy.png` | Nền khung banner & màu phe **Chuột Chũi (Underground Duchy)** |
| `theme_hundreds.png` | Nền khung banner & màu phe **Chuột Lửa (Lord of the Hundreds)** |
| `theme_corvid.png` | Nền khung banner & màu phe **Tộc Quạ (Corvid Conspiracy)** |
| `theme_lizard.png` | Nền khung banner & màu phe **Tộc Thằn Lằn (Lizard Cult)** |
| `portrait_<phe>.png` | *(Tuỳ chọn)* Hình nhân vật cắt ngang ngực cho khung VS (vd: `portrait_bird.png`, `portrait_corvid.png`). Nếu chưa thêm, game tự lấy chân dung phe hiện có. |
| `score_bg_<phe>.png` | *(Tuỳ chọn)* Nền nửa ô tổng sát thương bên dưới theo màu từng phe (vd: `score_bg_bird.png`). |

---

## 2. Xúc xắc 12 mặt (4 ảnh cho 4 giá trị `0`, `1`, `2`, `3`)
| Tên file trong `models/combat/` | Ý nghĩa |
|---|---|
| `dice_0.png` | Mặt xúc xắc số **0** |
| `dice_1.png` | Mặt xúc xắc số **1** |
| `dice_2.png` | Mặt xúc xắc số **2** |
| `dice_3.png` | Mặt xúc xắc số **3** |

---

## 3. Thanh gươm, Mũi tên Công/Thủ, Khung lính & Khung tính tổng điểm
| Tên file trong `models/combat/` | Ý nghĩa / Vị trí hiển thị |
|---|---|
| `vs_badge.png` | Biểu tượng chữ **VS** nằm chính giữa hai khung nhân vật |
| `sword_divider.png` | **Hình thanh gươm** dựng đứng ở giữa, chia đôi ô tổng sát thương của phe Công (trái) và phe Thủ (phải) |
| `score_total_frame.png` | *(Tuỳ chọn)* Khung viền chung bọc ngoài bảng tính tổng sát thương 2 bên thanh gươm |
| `arrow_attacker.png` | **Mũi tên xanh hướng lên (`↑`)** đặt bên trái ô tổng điểm của phe Tấn công |
| `arrow_defender.png` | **Mũi tên đỏ hướng xuống (`↓`)** đặt bên phải ô tổng điểm của phe Phòng thủ |
| `warrior_count_frame.png` | **Khung số lính có trên sân** (giới hạn sát thương xúc xắc tối đa theo số quân tham chiến) |
| `bonus_hit_frame.png` | **Khung điểm cộng/trừ phụ** (`+1`, `+2`, `-1` từ Defenseless, Brutal Tactics, Embedded Agents, Sappers...) |

---

## 4. Hiệu ứng `Defenseless!` (Khi phe Thủ không có quân lính nào tại bãi trống)
| Tên file trong `models/combat/` | Ý nghĩa / Vị trí hiển thị |
|---|---|
| `defenseless_shield.png` | **Hình chiếc khiên gỗ vỡ đôi** — xuất hiện trên bảng thông báo `Defenseless!` góc phải trên và cạnh số `+1` sát thương cộng thêm của phe Công |
| `defenseless_banner_bg.png` | *(Tuỳ chọn)* Khung giấy da riêng cho bảng `Defenseless!` (nếu chưa có sẽ tự dùng khung da dùng chung `models/common/ui/tooltip_parchment_bg.png`) |
