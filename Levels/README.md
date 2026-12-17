# Cấu trúc thư mục `Levels/` (Tổ chức theo từng Ngày)

Mỗi ngày chơi được đóng gói độc lập trong `Levels/Day{N}/` để dễ dàng chỉnh sửa dữ liệu, thêm luật kiểm tra hoặc sự kiện riêng mà không ảnh hưởng các ngày khác hay phải sửa `GameManager.cs`.

## Cấu trúc hiện có (Day 1 → Day 5)
```text
Levels/
├── Base/
│   ├── BaseDayLevel.cs      # Lớp nền chứa hook lifecycle, Bảng Chỉ Thị tường & bộ hàm kiểm tra luật biên giới
│   ├── DayConfigData.cs     # Cấu trúc dữ liệu cho day_config.json (NPC, ngày, tốc độ, timer, phạt/thưởng, chỉ thị...)
│   └── LevelRegistry.cs     # Tự động nạp res://Levels/Day{N}/Day{N}Level.tscn
├── Day1/                    # Cơ bản (5 NPC, 3.0s) — Hộ chiếu, Vé tàu, Đơn tị nạn
├── Day2/                    # Bình thường (8 NPC, 3.0s) — Bổ sung Giấy ủy quyền ngoại giao
├── Day3/                    # Khó hơn nhẹ / Elevated (10 NPC, 2.5s) — Bắt buộc Vé tàu, 6 quốc gia, chuẩn & khớp Document ID
├── Day4/                    # Khó vừa / Medium Hard (12 NPC, 1.6s, đi nhanh 1.45s, Timer 03:30, 1 Warning, +6/-8 CR) — Cấm vận Khanate (trừ Ngoại giao), dân thường chỉ đi hạng ECO, hạn giấy tờ phụ, tiền tố mã quốc gia
├── Day5/                    # Siêu khó / Super Hard Lockdown (14 NPC, 1.2s, đi nhanh 1.25s, Timer 03:30, 0 Warning, +8/-10 CR) — Cho lọt tội phạm truy nã = GAME OVER ngay, đình chỉ REBEL-041-BOOT, cách ly Kusestan, kiểm tra Seal Code & Vân tay chủng tộc
├── Day9/                    # Hard / Schedule Audit (12 NPC, 1.5s, Timer 03:30, 1 Warning, +7/-8 CR) — Đúng ngày khởi hành, khớp ghế A=First/BC=ECO, đình chỉ tuyến TRANS-04, ngày cấp & tuổi >= 18, poster TrainNotice
├── Day10/                   # Very Hard / Diplomatic Crisis (14 NPC, 1.35s, Timer 03:30, 1 Warning, +8/-10 CR) — Phân cấp FULL IMMUNITY, lọc lý do tị nạn & nước hòa bình, 2 ca mạo danh mặt, Lệnh khẩn giữa ca (NPC #6) chặn EXPRESS-25
└── Day11/                   # Extreme / Final Lockdown (15 NPC, 1.15s, Timer 03:30, 0 Warning, +10/-12 CR, KPI >= +40 CR) — Truy nã kép (2 Wanted mới + Stolen ID KRP-4012-Z = GAME OVER ngay), checksum ký tự cuối Document ID, cấm vận Othrys, poster Wanted
```

## Cách thêm một ngày mới (ví dụ `Day6`)
1. Copy thư mục `Levels/Day5/` thành `Levels/Day6/`.
2. Đổi tên `Day5Level.cs` → `Day6Level.cs` (`Day6Level : BaseDayLevel`) và `Day5Level.tscn` → `Day6Level.tscn` (trỏ script sang `Day6Level.cs`).
3. Sửa `Levels/Day6/day_config.json` (`day_number: 6`, `game_date`, `shift_duration_seconds`, `enforce_time_limit`, `directive_lines`, `wanted_names`, `npc_folders`, ...).
4. Override các hook trong `Day6Level.cs` và kết hợp các hàm helper có sẵn trong `BaseDayLevel`:
   - `OnDayStart(GameManager)`
   - `OnBeforeNpcEnter(GameManager, int npcIndex, string folderPath)`
   - `OnValidateNpc(GameManager, List<string> discrepancies)`
   - `OnNpcProcessed(GameManager, int npcIndex, bool playerApproved, bool wasCorrect)` (có thể gọi `gameManager.TriggerImmediateGameOver(...)`)
   - `OnDayEnd(GameManager)`

`LevelRegistry` sẽ tự động nhận diện `Day6` khi `DayManager.CurrentDay == 6` mà không cần sửa `GameManager.cs`.
