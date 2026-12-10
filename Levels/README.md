# Cấu trúc thư mục `Levels/` (Tổ chức theo từng Ngày)

Mỗi ngày chơi được đóng gói độc lập trong `Levels/Day{N}/` để dễ dàng chỉnh sửa dữ liệu, thêm luật kiểm tra hoặc sự kiện riêng mà không ảnh hưởng các ngày khác hay phải sửa `GameManager.cs`.

## Cấu trúc chuẩn
```text
Levels/
├── Base/
│   ├── BaseDayLevel.cs      # Lớp nền chứa các hook lifecycle & luật kiểm tra theo ngày
│   ├── DayConfigData.cs     # Cấu trúc dữ liệu cho day_config.json
│   └── LevelRegistry.cs     # Tự động nạp res://Levels/Day{N}/Day{N}Level.tscn
├── Day1/
│   ├── day_config.json      # Dữ liệu Day 1 (ngày game, danh sách NPC, độ trễ)
│   ├── Day1Level.cs         # Script xử lý riêng cho Day 1
│   └── Day1Level.tscn       # Scene node riêng của Day 1 (gắn thêm node/UI/prop nếu cần)
└── Day2/
    ├── day_config.json      # Dữ liệu Day 2 (8 NPC)
    ├── Day2Level.cs         # Script xử lý riêng cho Day 2
    └── Day2Level.tscn       # Scene node riêng của Day 2
```

## Cách thêm một ngày mới (ví dụ `Day3`)
1. Copy thư mục `Levels/Day2/` thành `Levels/Day3/`.
2. Đổi tên `Day2Level.cs` → `Day3Level.cs` (đổi class thành `Day3Level : BaseDayLevel`) và `Day2Level.tscn` → `Day3Level.tscn` (trỏ script sang `Day3Level.cs`).
3. Sửa `Levels/Day3/day_config.json` (`day_number: 3`, `game_date`, `npc_folders`, ...).
4. Override các hook trong `Day3Level.cs` nếu cần tính năng/luật riêng:
   - `OnDayStart(GameManager)`
   - `OnBeforeNpcEnter(GameManager, int npcIndex, string folderPath)`
   - `OnValidateNpc(GameManager, List<string> discrepancies)`
   - `OnNpcProcessed(GameManager, int npcIndex, bool playerApproved, bool wasCorrect)`
   - `OnDayEnd(GameManager)`

`LevelRegistry` sẽ tự động nhận diện `Day3` khi `DayManager.CurrentDay == 3` mà không cần sửa `GameManager.cs`.
