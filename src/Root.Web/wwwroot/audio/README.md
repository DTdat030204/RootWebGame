# Hướng dẫn thêm Nhạc nền (BGM) & Hiệu ứng âm thanh (SFX)

Hệ thống âm thanh trong `wwwroot/js/audio.js` được chia làm **2 thư mục riêng biệt**:
- `wwwroot/audio/bgm/` — **Nhạc nền** (tự động lặp lại, có chuyển theo màn hình/buổi).
- `wwwroot/audio/sfx/` — **Hiệu ứng âm thanh trong game** (nếu chưa có file `.mp3`, hệ thống tự dùng âm thanh tổng hợp sẵn; khi bạn chép file `.mp3` đúng tên vào đây, game sẽ tự ưu tiên phát file của bạn).

---

## 1. Nhạc nền (`wwwroot/audio/bgm/`)

| Tên file cần đặt | Đường dẫn đầy đủ | Khi nào phát |
| :--- | :--- | :--- |
| `lobby.mp3` | `wwwroot/audio/bgm/lobby.mp3` | Khi đang ở màn hình **Lobby** chọn phe / chuẩn bị trận |
| `birdsong.mp3` | `wwwroot/audio/bgm/birdsong.mp3` | Trong trận, pha **Birdsong (Bình minh)** |
| `daylight.mp3` | `wwwroot/audio/bgm/daylight.mp3` | Trong trận, pha **Daylight (Ban ngày)** |
| `evening.mp3` | `wwwroot/audio/bgm/evening.mp3` | Trong trận, pha **Evening (Hoàng hôn / Đêm)** |

---

## 2. Hiệu ứng âm thanh (`wwwroot/audio/sfx/`)

| Tên file cần đặt | Đường dẫn đầy đủ | Ý nghĩa / Khi nào phát |
| :--- | :--- | :--- |
| `click.mp3` | `wwwroot/audio/sfx/click.mp3` | Bấm nút bật loa / thao tác nút UI |
| `card.mp3` | `wwwroot/audio/sfx/card.mp3` | Rút bài lên tay |
| `move.mp3` | `wwwroot/audio/sfx/move.mp3` | Di chuyển / hành quân trên bản đồ 3D |
| `build.mp3` | `wwwroot/audio/sfx/build.mp3` | Xây công trình (Sawmill, Workshop, Recruiter, Roost, Citadel, Market, Stronghold) |
| `craft.mp3` | `wwwroot/audio/sfx/craft.mp3` | Chế tạo (Craft) lá bài / búa đập đe |
| `combat_start.mp3` | `wwwroot/audio/sfx/combat_start.mp3` | Mở màn hình giao tranh (Combat VS) |
| `dice.mp3` | `wwwroot/audio/sfx/dice.mp3` | Lúc 2 viên xúc xắc giao tranh đang lăn |
| `hit.mp3` | `wwwroot/audio/sfx/hit.mp3` | Lúc xúc xắc vừa dừng và tính sát thương |
| `vp.mp3` | `wwwroot/audio/sfx/vp.mp3` | Khi bất kỳ phe nào được cộng điểm chiến thắng (+VP) |
| `phase_birdsong.mp3` | `wwwroot/audio/sfx/phase_birdsong.mp3` | Chuyển sang pha **Birdsong (Bình minh)** |
| `phase_daylight.mp3` | `wwwroot/audio/sfx/phase_daylight.mp3` | Chuyển sang pha **Daylight (Ban ngày)** |
| `phase_evening.mp3` | `wwwroot/audio/sfx/phase_evening.mp3` | Chuyển sang pha **Evening (Hoàng hôn)** |
| `mob.mp3` | `wwwroot/audio/sfx/mob.mp3` | Chuột Đỏ đặt **Mob** (Incite) hoặc **Mob Raze** |
| `bomb.mp3` | `wwwroot/audio/sfx/bomb.mp3` | Nổ **Bomb** (Tộc Quạ) |
| `error.mp3` | `wwwroot/audio/sfx/error.mp3` | Khi có thông báo lỗi thao tác |
