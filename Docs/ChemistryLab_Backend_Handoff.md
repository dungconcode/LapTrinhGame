# Bàn giao Chemistry Crafting

`LabStation` điều khiển phiên Lab, số nguyên liệu nguyên, xúc tác, nhiệt và tiến độ. Cùng một state machine xử lý Axit, Lửa và Băng. Đạn thường có sẵn. `GameEvents.PhaseChanged` và `PlayerAtBaseChanged` đóng Lab khi chuyển khỏi pha đào hoặc rời base.

Mẻ phản ứng kiểm tra số dư lúc bắt đầu và kiểm tra lại lúc hoàn thành. `ResourceBank` cập nhật quặng theo mẻ. Oxy và `Turret.Ammunition` cập nhật trước khi thông báo `BankChanged`. Sau khi thành công, lượng đã chọn về 0. Đóng Lab, hủy mẻ hoặc phản ứng thất bại đều giữ nguyên tài nguyên.

## Cấu hình

`Assets/_Game/Resources/ChemistryLabRecipes.asset` là nguồn công thức mặc định khi chạy `Game.unity`. Có thể chỉ định một `ChemistryLabRecipeConfig` trên LabStation nếu cần cấu hình riêng. UI đọc `CurrentRecipe` từ Station.

| Đạn | Nguyên liệu mỗi mẻ | Nhiệt ban đầu | Vùng tối ưu | Nhiệt mỗi giây | Thời gian |
|---|---|---:|---:|---:|---:|
| Axit | 1 S + 1 O₂ + 1 H₂O, bật xúc tác | 60 | 60–80 | +4 | 5 s |
| Lửa | 1 Mg + 1 O₂ | 70 | 70–90 | +6 | 3 s |
| Băng | 1 KCl + 1 H₂O | 30 | 10–30 | −4 | 3 s |

Một mẻ cho 5 viên (`outputPerBatch`), N mẻ cho N × 5 viên. Mỗi lần điều chỉnh đổi 5 đơn vị nhiệt. Mặc định, dưới 5 hoặc trên 95 liên tục 2 giây sẽ làm mẻ thất bại. Tiến độ chỉ tăng trong vùng tối ưu. Nước lấy từ nguồn cung Lab vô hạn theo quy ước đang dùng. Một đơn vị O₂ đổi từ 12 L theo `oxygenLitersPerUnit` trên asset công thức. Dung tích và tốc độ tự nạp lít tiếp tục lấy từ `LabConfig`.

## File và logic cũ

- Cập nhật `Assets/_Game/Scripts/Lab/LabStation.cs`, `ChemistryLabRecipeConfig.cs` và `Assets/_Game/Scripts/Defense/ResourceBank.cs`.
- Thêm `Assets/_Game/Resources/ChemistryLabRecipes.asset`, `Assets/_Game/Editor/Lab/ChemistryCraftingTests.cs` và hai tài liệu bàn giao. Unity đã tạo các file `.meta` tương ứng.
- LabStation đã bỏ đường dựng và chạy các thí nghiệm cũ. Mol, gram, van, cân, rót, khuấy, câu hỏi, hiệu suất, BulletCarry, MasteryRuns và tự động chế tạo theo mastery đã rời luồng gameplay. Các class thí nghiệm và `Evaluate` còn phục vụ mã và kiểm thử Legacy. Hai menu Scoring kiểm tra Legacy.

## Kết nối giao diện

Gemini triển khai `IChemistryLabView.Bind(LabStation station)` trên `ChemistryLabUI` theo [ChemistryLab API Contract](ChemistryLab_API_Contract.md). UI gọi API Station từ nút bấm và điều khiển visual bằng snapshot cùng các event. LabStation lấy prefab từ trường serialize hoặc `Resources/ChemistryLabUI`.

Kiểm tra trực tiếp trong Unity cho thấy `Game.unity` có LabStation trên `[Mining Systems]` và đã gán `LabConfig`. Hiện trường prefab trống và Unity chỉ tìm thấy script `ChemistryLabUI.cs`. Do đó phím T chờ prefab triển khai interface, và kiểm thử toàn luồng giao diện còn phụ thuộc vào phần Gemini.

Nhiệt Lab là trạng thái riêng của Station. Trong source hiện tại, tác động của đạn lên nhiệt lò chính xuất hiện dưới dạng mô tả UI. Chưa tìm thấy hệ thống nhiệt Base để kiểm thử tác động này. Hệ thống bắn và xử lý sát thương nằm ngoài thay đổi crafting.

## Kiểm thử trong Unity 6000.0.44f1

- `Underlab/Lab/Test Chemistry Crafting` **PASS 30/30** trong Edit Mode. Bao phủ tỉ lệ, sản lượng, tài nguyên, xúc tác, nhiệt, tiến độ, hủy, đổi pha, thay đổi số dư và chống cấp đạn trùng.
- `Test Fire Scoring` và `Test Ice + Acid Scoring` **PASS 17/17** cho các bài chấm điểm Legacy.
- **PASS Play Mode trong `Game.unity`** với phiên backend mở từ công cụ kiểm tra. Mẻ Lửa cộng một viên và trừ quặng, oxy. `GameManager.BeginWave()` hủy mẻ kế tiếp và giữ nguyên số dư.
