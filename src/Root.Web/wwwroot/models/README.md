# models/

Thư mục quản lý toàn bộ tài nguyên quân cờ, công trình và token 3D (`board3d.js` + `meeple3d.js`), được chia gọn theo **từng phe** để dễ dàng mở rộng.

## Cấu trúc thư mục theo từng phe

```text
models/
├── cat/          # Marquise de Cat (Mèo): lính, Sawmill, Workshop, Recruiter, Wood, Keep
├── bird/         # Eyrie Dynasties (Chim): lính, Roost
├── duchy/        # Underground Duchy (Chuột Chũi): lính, Citadel, Market, Tunnel
├── hundreds/     # Lord of the Hundreds (Chuột Lửa): lính, Warlord, Stronghold, Mob
├── corvid/       # Corvid Conspiracy (Tộc Quạ): lính, các Plot (Bomb, Snare, Extortion, Raid)
├── lizard/       # Lizard Cult (Tộc Thằn Lằn): lính, Garden
└── common/       # Tài nguyên dùng chung (warrior.glb, phế tích Ruin, xúc xắc...)
```

---

## 1. Quy chuẩn tên file Meeple (tự động trộn tối đa 7 mẫu mỗi phe)

| Thư mục | Phe / Quân cờ | File gốc | Các biến thể đa dạng (tuỳ chọn) |
|---|---|---|---|
| `cat/` | **Mèo** (*Marquise de Cat*) | `Cat_meeple.png` | `Cat_meeple_1.png` ... `Cat_meeple_6.png` |
| `bird/` | **Chim** (*Eyrie Dynasties*) | `Eyrie_meeple.png` | `Eyrie_meeple_1.png` ... `Eyrie_meeple_6.png` |
| `duchy/` | **Chuột Chũi** (*Underground Duchy*) | `Duchy_meeple.png` | `Duchy_meeple_1.png` ... `Duchy_meeple_6.png` |
| `hundreds/` | **Chuột Lửa** (*Lord of the Hundreds*) | `Hundreds_meeple.png` | `Hundreds_meeple_1.png` ... `Hundreds_meeple_6.png` |
| `hundreds/` | **Tướng Warlord** | `Warlord_meeple.png` | `Warlord_meeple_1.png` ... `Warlord_meeple_3.png` |
| `corvid/` | **Tộc Quạ** (*Corvid Conspiracy*) | `Corvid_meeple.png` | `Corvid_meeple_1.png` ... `Corvid_meeple_6.png` |
| `lizard/` | **Tộc Thằn Lằn** (*Lizard Cult*) | `Lizard_meeple.png` | `Lizard_meeple_1.png` ... `Lizard_meeple_6.png` |

---

## 2. Quy chuẩn tên file Công trình & Token (nối sẵn tự động)

Khi bạn muốn thay công trình / token mặc định bằng hình thật, chỉ cần thả file `.png` vào đúng thư mục của phe đó:

| Thư mục | Công trình (`BUILDING_IMAGE_CONFIG`) | Token (`TOKEN_IMAGE_CONFIG`) |
|---|---|---|
| `cat/` | `Sawmill.png`, `Workshop.png`, `Recruiter.png` | `Wood.png`, `Keep.png` |
| `bird/` | `Roost.png` | — |
| `duchy/` | `Citadel.png`, `Market.png` | `Tunnel.png` |
| `hundreds/` | `Stronghold.png` | `Mob.png` |
| `lizard/` | `Garden.png` | — |
| `common/` | — | `warrior.glb` *(fallback 3D dùng chung)* |

> Mọi công trình / token chưa có file `.png` sẽ tự động hiển thị bằng khối 3D thủ tục mặc định nên không bao giờ gây lỗi thiếu file.
