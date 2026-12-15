# Tài nguyên giao diện Loài Chuột (Lord of the Hundreds — `wwwroot/models/hundreds/ui/`)

Đặt các file ảnh PNG nền trong suốt theo đúng tên dưới đây (thiếu file nào game tự hiển thị khung/icon dự phòng mượt mà):

## 1. Khung góc trái dưới (Hình 1) & 8 chân dung theo tính cách (Mood)
- `left_panel_bg.png` — Khung nền đỏ góc trái dưới
- `hundreds_portrait.png` — Chân dung Chuột mặc định (dự phòng khi chưa có ảnh riêng từng Mood)
- **8 chân dung con Chuột tự đổi theo Mood hiện tại** (dùng đồng bộ cho cả góc trái dưới, góc trái trên, bảng chơi chung & Combat):
  - `mood_portrait_stubborn.png` (mặc định lúc mới vào game trước khi chọn Mood lần đầu)
  - `mood_portrait_grandiose.png`
  - `mood_portrait_bitter.png`
  - `mood_portrait_lavish.png`
  - `mood_portrait_relentless.png`
  - `mood_portrait_rowdy.png`
  - `mood_portrait_wrathful.png`
  - `mood_portrait_jubilant.png`
- **6 icon chỉ số trong khung góc trái dưới (3 cột × 2 hàng)**:
  - `icon_warrior.png` — Đầu chuột đỏ trong vòng tròn đen (số quân dự bị)
  - `icon_oppress.png` — Nắm đấm lửa kèm vòng nguyệt quế (số clearing độc chiếm hoàn toàn để tính điểm)
  - `icon_stronghold.png` — Pháo đài trắng Stronghold
  - `icon_mob.png` — Ngọn đuốc & đinh ba chéo nhau (token Mob)
  - `icon_command.png` — Bàn tay cầm cờ đỏ (chỉ số Command, bắt đầu từ 1 → 2..4)
  - `icon_prowess.png` — Chiếc nhẫn ngọc đỏ (chỉ số Prowess, bắt đầu từ 1 → 2..4)

## 2. Khung hành động góc phải dưới (Hình 2)
- `action_tray_bg.png` — Khung nền đỏ góc phải dưới
- `act_move.png` — Chiếc ủng di chuyển (tự dùng chung `models/common/ui/act_move.png` nếu chưa có bản riêng)
- `act_battle.png` — Thanh kiếm tấn công (tự dùng chung `models/common/ui/act_battle.png` nếu chưa có bản riêng)
- `act_build.png` — Chiếc búa xây thành Stronghold
- `act_incite.png` — Nút kích động đặt Mob ở pha Evening (tự dùng `icon_mob.png` nếu chưa có file riêng)

## 3. Khung chọn tính cách Choose Mood (Hình 3 — 2 trang × 4 thẻ bài)
- `mood_modal_bg.png` — Khung nền đỏ hoạ tiết zíc-zắc của hộp thoại Choose Mood
- `mood_page_arrow.png` — Nút mũi tên góc trên phải để chuyển qua lại Trang 1/2
- `mood_mascot_rage.png` — Hình con chuột nổi lửa trang trí bên phải chữ Choose Mood
- **8 lá bài Mood nguyên tấm** (nếu chưa có nguyên tấm thì game tự ghép từ `mood_portrait_<mood>.png` + icon trang bị + giấy da mô tả):
  - `mood_card_grandiose.png`
  - `mood_card_bitter.png`
  - `mood_card_lavish.png`
  - `mood_card_relentless.png`
  - `mood_card_stubborn.png`
  - `mood_card_rowdy.png`
  - `mood_card_wrathful.png`
  - `mood_card_jubilant.png`

## 4. Bảng chơi chung của Chuột Đỏ (Hình 4)
- `board_bg.png` — Khung nền bảng lớn Lord of the Hundreds
- `trait_warlord.png` — Icon tròn kỹ năng **The Warlord**
- `trait_contempt.png` — Icon tròn kỹ năng **Contempt for Trade**
- `trait_looters.png` — Icon tròn kỹ năng **Looters**
- `hoard_command_slot.png` — Nền ô vuông trống trên dòng Command của **The Hoard**
- `hoard_prowess_slot.png` — Nền ô vuông trống trên dòng Prowess của **The Hoard**
*(Các icon `icon_command.png`, `icon_prowess.png`, `icon_warrior.png`, `icon_stronghold.png`, `icon_mob.png`, `mood_portrait_*.png` và `models/common/ui/icon_cards.png` tự động dùng chung).*

## 5. Khung cướp trong giao tranh — Loot the Defender? (Hình 5)
- `loot_modal_bg.png` — Khung nền đỏ hộp thoại **Loot the Defender?**
- `loot_btn_check.png` — Ô dấu tích bên trái nút **No** / **Yes**

## 6. Khung quay xúc xắc Mob Die (Hình 6) & Hiệu ứng Incite ở Evening (Hình 7)
- `mob_torch.png` — Ngọn đuốc rực lửa hai bên (dùng chung cho cả Mob Die và Incite)
- `mob_mascot.png` — Linh vật Chuột Lửa phía trên băng chữ **Mob Die**
- `mob_die_bg.png` — Khung vuông nền đỏ zíc-zắc bên dưới chữ **Mob Die**
- `mob_die_fox.png` — Mặt xúc xắc đá Mob chất Cáo (`Fox`)
- `mob_die_rabbit.png` — Mặt xúc xắc đá Mob chất Thỏ (`Rabbit`)
- `mob_die_mouse.png` — Mặt xúc xắc đá Mob chất Chuột (`Mouse`)
- `incite_red_cross.png` — Dấu gạch chéo đỏ `X` lớn đập lên lá bài khi tiêu bài thực hiện **Incite** ở pha Evening
