# Levels Day 6 - Day 8 (Vexatule)

Prototype hoàn chỉnh về logic cho **Day 6, Day 7, Day 8** sử dụng giao diện placeholder (tự vẽ bằng Godot `Control` / `_Draw()`), sẵn sàng để team thay thế hình ảnh và âm thanh sau khi chốt ý tưởng. **Không chỉnh sửa bất kỳ tệp dùng chung nào** của dự án.

---

## 1. Lộ trình 6 tính năng theo từng Ngày

| Ngày | Ngày game | Tính năng mới | Luật kiểm tra bổ sung |
|---|---|---|---|
| **Day 6** | `2134-11-06` | **Booth Weight Scale** (thanh cân nặng luôn hiện) + **Interactive Suitcase X-Ray** (di chuột chiếu tia X tìm món đồ, click để nhận diện) | Cấm mang hàng lậu: `Mana Crystal`, `Unregistered Drone`, `Flintlock Pistol`, `Spore Jar`. Cân nặng bất thường là manh mối (có trường hợp nặng nhưng đồ hợp lệ như đá điêu khắc). |
| **Day 7** | `2134-11-07` | **Wanted / BOLO Corkboard** (bảng truy nã) + **Cultural Shibboleth / Spy Quiz** (hỏi kiến thức quốc gia, đối chiếu Nations Gazetteer) | - Vé tàu phải đúng ngày hôm nay.<br>- Từ chối NPC khớp BOLO dù giấy tờ hợp lệ.<br>- Từ chối gián điệp trả lời sai kiến thức quốc gia. |
| **Day 8** | `2134-11-08` | **Live Shortwave Radio** (đổi luật giữa ca + hiệu ứng nháy đèn báo động) + **Moral Dilemmas & Bribes** (hối lộ / xin tha thứ) | - NPC #4 (`Thalia`): Radio cấm tàu `EXPRESS-14`.<br>- NPC #9 (`Arthur`): Radio phong tỏa công dân `Kusestan` từ thời điểm này trở đi.<br>- 2 sự kiện đạo đức (`Elena` xin tha thứ, `Lyra` hối lộ `+15 CR`). |

---

## 2. Schema JSON mới (`Data/Characters/Day6..8/<NPC>/`)

- `scale.json`: `{ "document_type": "scale", "species_label": "Elf", "measured_kg": 88, "expected_min_kg": 50, "expected_max_kg": 70 }`
- `luggage.json`: `{ "document_type": "luggage", "items": [ { "name": "...", "shape": "box|long|round|small", "x": 0.3, "y": 0.5 } ] }`
- `quiz.json`: `{ "document_type": "quiz", "question": "...", "answer": "...", "is_spy": false }`
- `dilemma.json`: `{ "document_type": "dilemma", "type": "bribe|mercy", "prompt": "...", "bribe_amount": 15, "accept_reply": "...", "refuse_reply": "..." }`

---

## 3. Bảng kết quả dự kiến (Expected Verdicts)

### Day 6 (`2134-11-06` — 9 NPC)
1. Aleksei Volkov → **APPROVE** (cân bình thường, hành lý sạch)
2. Nadia Al-Mansoor → **DENY** (cân nặng +17 kg, X-Ray thấy `Mana Crystal`)
3. Thalia Silverleaf → **APPROVE** (cân nặng +18 kg nhưng chỉ mang `Sculpting Stone` — mồi nhử!)
4. Ragnar Bloodtusk → **DENY** (Đơn tị nạn hết hạn `2134-11-01`)
5. Elena Vasquez → **APPROVE**
6. Viktor Morozov → **DENY** (Hộ chiếu hết hạn `2134-10-30`)
7. Lila Moonwhisper → **DENY** (cân nặng +11 kg, X-Ray thấy `Unregistered Drone`)
8. Marcus Sterling → **DENY** (lệch tên Vé tàu `Marcus Sterlin`)
9. Seraphina Swiftpaw → **APPROVE**

### Day 7 (`2134-11-07` — 10 NPC)
1. Julian Thorne → **APPROVE**
2. Elowen Starweaver → **DENY** (`Mana Crystal`)
3. Arthur Pendelton → **DENY** (BOLO `SYL-74..` + sai ngày vé `2134-11-06`)
4. Nadia Al-Mansoor → **APPROVE**
5. Ragnar Bloodtusk → **DENY** (`Flintlock Pistol`)
6. Lyra Vance-Solis → **DENY** (cơ quan ngoại giao sai quốc gia)
7. Thalia Silverleaf → **DENY** (khớp BOLO Elf Sylvaria sinh năm `2085`)
8. Aleksei Volkov → **DENY** (trả lời sai Spy Quiz: nói thủ đô Kuseropia là `Ashport`)
9. Marcus Sterling → **DENY** (`Unregistered Drone`)
10. Lila Moonwhisper → **APPROVE** (`Spore Tea` hợp lệ)

### Day 8 (`2134-11-08` — 11 NPC)
1. Viktor Morozov → **APPROVE**
2. Elena Vasquez → **DENY** (Đơn tị nạn hết hạn 1 ngày `2134-11-07` — sự kiện **Mercy Dilemma**)
3. Marcus Sterling → **DENY** (khớp BOLO Human Kuseropia sinh năm `2092`)
4. Thalia Silverleaf → **DENY** (**Radio #1** cấm tàu `EXPRESS-14` + Power Flicker)
5. Julian Thorne → **APPROVE**
6. Ragnar Bloodtusk → **DENY** (trả lời sai Spy Quiz: nhầm Khanate với Othrys)
7. Seraphina Swiftpaw → **APPROVE** (Kusestan nhưng đến *trước* Radio #2)
8. Lyra Vance-Solis → **DENY** (`Spore Jar` — sự kiện **Bribe +15 CR**)
9. Arthur Pendelton → **APPROVE** (**Radio #2** phong tỏa `Kusestan` + Power Flicker; Arthur là Kuseropia nên hợp lệ)
10. Nadia Al-Mansoor → **DENY** (công dân `Kusestan` đến *sau* Radio #2)
11. Elowen Starweaver → **DENY** (sai ngày vé tàu `2134-11-09`)

---

## 4. Điểm gắn Asset (Sprite / SFX) sau khi chốt ý tưởng
- `WeightScalePanel.cs`: thay `StyleBoxFlat` bằng sprite mặt đồng hồ cân + tiếng kim nhảy.
- `XRaySuitcaseView.cs`: thay hình vẽ `_Draw()` bằng sprite vali, ống kính X-Ray và bóng món đồ + tiếng máy quét.
- `BoloBoardPanel.cs`: thay card bằng sprite bảng bần & tờ giấy truy nã.
- `RadioPanel.cs`: thêm tiếng nhiễu sóng radio & còi báo động khi kích hoạt broadcast.
- `DilemmaPanel.cs`: thêm sprite phong bì tiền hối lộ & âm thanh thì thầm / đồng xu.

## 5. Cách test nhanh
Mở `res://Levels/Day6to8Common/DebugDayLauncher.tscn` trong Godot 4.7.2 (.NET) → bấm **Build** → nhấn **F6** và chọn Day 6 / 7 / 8.
