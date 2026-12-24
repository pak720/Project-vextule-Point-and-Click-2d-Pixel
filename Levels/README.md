# Cấu trúc thư mục `Levels/` (3 Chapter × 5 Màn = 15 Ngày)

Mỗi ngày chơi được đóng gói trong `Levels/Day{N}/` (`day_config.json`, `Day{N}Level.cs`, `Day{N}Level.tscn`) và gắn metadata `chapter_number`, `stage_in_chapter`, `chapter_title` với dòng thời gian thống nhất **`2130-01-01` → `2130-01-15`**.

## Lộ trình 3 Chapter × 5 Màn

### Chapter 1 — `FRAGILE ORDER` (Day 1 → Day 5 | `2130-01-01` → `2130-01-05`)
- **1-1 (Day 1):** Cơ bản — Hộ chiếu, Vé tàu, Đơn tị nạn, 6 mã RuleBook.
- **1-2 (Day 2):** Ngoại giao — Bổ sung Giấy ủy quyền ngoại giao (`Diplomatic Auth`).
- **1-3 (Day 3):** Kiểm toán nâng cao — Bắt buộc Vé tàu, 6 quốc gia, chuẩn & khớp Document ID.
- **1-4 (Day 4):** Cấm vận `Khanate` (trừ Ngoại giao), dân thường hạng ECO, hạn giấy phụ, tiền tố mã quốc gia, Timer `03:30`.
- **1-5 (Day 5 — Boss Ch.1):** Red Lockdown — Truy nã = GAME OVER, thu hồi `REBEL-041-BOOT`, cách ly vùng biên giới `Kusestan`, Seal Code & Vân tay chủng tộc.

### Chapter 2 — `UNDERGROUND NETWORK` (Day 6 → Day 10 | `2130-01-06` → `2130-01-10`)
- **2-1 (Day 6):** Kiểm tra Thực địa — **Booth Weight Scale + Suitcase X-Ray** (kế thừa Core Rules từ Chap 1).
- **2-2 (Day 7):** Kiểm toán Đường sắt — Đúng ngày khởi hành, ghế `A=First / B,C=ECO`, đình chỉ tuyến `TRANS-04`, ngày cấp & tuổi >= 18, `TrainNoticePoster`.
- **2-3 (Day 8):** Phản gián — **BOLO Corkboard + Cultural Spy Quiz** + X-Ray + đúng ngày vé.
- **2-4 (Day 9):** Khủng hoảng Ngoại giao — Phân cấp `FULL IMMUNITY`, lọc lý do tị nạn, soi Tráo mặt (Impostor), **Lệnh khẩn giữa ca (NPC #6) chặn `EXPRESS-25`**.
- **2-5 (Day 10 — Boss Ch.2):** Cao trào Sóng ngắn — **Live Shortwave Radio** (cấm `EXPRESS-14` & phong tỏa biên giới giữa ca) + **Moral Dilemmas / Bribes** + toàn bộ công cụ Chap 2.

### Chapter 3 — `MARTIAL LAW` (Day 11 → Day 15 | `2130-01-11` → `2130-01-15`)
- **3-1 (Day 11):** Thiết quân luật — Truy nã kép + Stolen ID `KRP-4012-Z` (= GAME OVER), Checksum ký tự cuối ID, cấm vận `Othrys`, thu hồi `CYBER-009-RAW`, KPI >= `+40 CR`.
- **3-2 (Day 12):** Đổi luật & Nhân bản — Tiếp nối lệnh chặn `EXPRESS-25` từ Day 9 rồi mở lại giữa ca (cấm toàn bộ FIRST), **Cloned ID** + Face Swap.
- **3-3 (Day 13):** Phá hoại & Tham nhũng — **Mất điện định kỳ (Blackout + Đèn pin)**, tuổi Ngoại giao >= 25, logic ngày cấp, Bẫy Hối lộ (2 lần = GAME OVER).
- **3-4 (Day 14 — Bridge):** Đêm trước Bạo loạn — Tái kích hoạt **Weight Scale + Suitcase X-Ray** trong điều kiện **Blackout** (quét `Detonator Core` & hàng cấm quân sự) + Cloned ID + Mật thư cảnh báo Kháng chiến.
- **3-5 (Day 15 — Finale):** Border Collapse — Cấm vận toàn phần `Eldoria`, thu hồi `SHIELD-553-SAFE`, **Alias Bomber** (`FP_ORC_99` + Ảnh truy nã + Blackout), lựa chọn **Aria Dawn** mở khóa **Ending A / Ending B**.
