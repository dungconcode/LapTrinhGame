# Bàn giao gameplay quặng Băng

`ResourceType.Ice = 4` là quặng mang trên người. `ResourceType.Water = 5` là H₂O trong kho Base. Sắt, lưu huỳnh, magie và KCl giữ ID 0–3. Source hiện tại có bốn loại quặng cũ này. Vàng chưa có trong enum hoặc cấu hình map.

## Cấu hình và luồng chơi

Tên hiển thị Băng và ký hiệu H₂O nằm cùng mục Ice trong `CarrierConfig`.

- `Assets/_Game/Data/Mining/TerrainConfig.asset`, mục `ores` → Ice. Trọng số bắt đầu cụm (`veinChance`) là 0,012 mỗi ô đủ điều kiện, độ sâu 4–58 ô (`minDepth`, `maxDepth`), cỡ cụm 2–4 (`veinSizeMin`, `veinSizeMax`). Mỗi ô rơi 1 quặng (`dropAmount`), HP đất cùng tầng +1 (`extraHp`), cấp khoan theo tầng. Băng sinh sau khi hoàn tất địa hình bằng RNG riêng từ seed map. Chỉ thay ô đất thường, tránh cửa base, nền gia cố, hang, túi khí, đá cứng và các quặng cũ.
- `Assets/_Game/Data/Mining/CarrierConfig.asset` đặt trọng lượng Băng là 1. `Drill` dùng cùng hướng khoan, cấp khoan, HP, overlay nứt và luồng phá ô. `OrePickup` tạo Rigidbody2D, collider và ArtSprite lúc chạy. Carrier hút, nhặt, tính tải và giảm tốc theo công thức hiện có. Nếu một pickup chứa nhiều đơn vị và túi chỉ còn chỗ cho một phần, phần dư ở lại trên bản đồ.
- Gửi trực tiếp hoặc qua thang máy đều dùng `GameEvents.RaiseResourcesDeposited`. Sự kiện công bố Water cho lượng Băng đã gửi, theo tỉ lệ 1:1. ResourceBank cộng vào kho và phát `BankChanged`. HUD mang quặng hiển thị Băng, HUD kho và Lab hiển thị Water.
- `ChemistryLabRecipes.asset` lấy H₂O của Axit và Băng từ `ResourceBank`. Lab kiểm tra cùng các nguyên liệu khác trước khi bắt đầu và khi chốt mẻ. Mẻ thành công trừ H₂O trong cùng giao dịch với quặng khác, oxy và đạn. Cấu hình Lab cũ đánh dấu H₂O là nguồn nội bộ cũng quy về Water.

## Oxy và asset

Project chưa có máy điện phân hoặc backend năng lượng của lò chính. Điểm nối cho máy tương lai là `ResourceBank.Balance(ResourceType.Water)`, `Spend(ResourceType.Water, count)` và `GameEvents.BankChanged`. Bình oxy chế tạo tiếp tục dùng `LabStation.O2Liters` và cơ chế tự nạp hiện có. Oxy thợ mỏ tiếp tục do `PlayerVitals` quản lý.

Bộ art từ [Ice Ore Asset Handoff](IceOre_Asset_Handoff.md) đã xuất hiện trong workspace. TerrainConfig dùng bốn tile `Tile_IceOre_01..04`; biến thể chọn theo tọa độ ô. Pickup đọc `Resource_Ice_Pickup` qua factory hiện có, HUD dùng `Icon_Ice` và `Icon_Water`, overlay dùng `tile_crack_crystal`.

`VFX_Ice_MiningParticles`, `VFX_Ice_Break` và `Anim_Ice_Melting` được gọi khi số frame trong ArtDatabase khớp manifest. Khoan và vỡ dùng VFX chung lúc dữ liệu art chưa khớp. Khi đó gửi tài nguyên vẫn chạy `fx_deposit`. Gemini sở hữu Texture Import và có thể đối chiếu số frame trong Console sau khi rebuild ArtDatabase.

Lúc xác minh reference, Unity báo khoan 27/6 frame, vỡ 23/6 và tan 16/8. Bốn tile đã được xác minh có sprite, collider Grid và đều xuất hiện trên Tilemap trong Play Mode.

## File thay đổi

- Core và kho: `GameTypes.cs`, `GameEvents.cs`, `ResourceBank.cs`, `GameManager.cs` (F1 cấp Water một lần).
- Mining: `TerrainGenerator.cs`, `TerrainConfig.asset`, `Drill.cs`, `RockArt.cs`, `OrePickup.cs`, `OreDropper.cs`, `Carrier.cs`, `CarrierConfig.cs`, `CarrierConfig.asset`, `CarrierFeedback.cs`, `DepositZone.cs`, `LiftSystem.cs`, `MiningDebugHud.cs` và `MiningSandboxSetup.cs`.
- HUD và Lab: `MiningHud.cs`, `DefenseHud.cs`, `ChemistryLabUI.cs`, `ChemistryLabRecipeConfig.cs`, `ChemistryLabRecipes.asset`, `LabStation.cs` và `ChemistryLab_API_Contract.md`.
- Kiểm thử và art: `EnvironmentPlayTests.cs`, `ChemistryCraftingTests.cs`, `ArtDatabase.asset`. Manifest giữ các ID Gemini đã bàn giao. File bàn giao này là tài liệu mới.

## Kiểm thử Unity 6000.0.44f1

- Seed 62571 sinh 67 ô Băng. Hai lần sinh cho kết quả giống nhau. Khi tắt riêng Băng, đối chiếu toàn bộ map cho thấy các ô cũ, gồm quặng và lối vào, giữ nguyên.
- `Underlab → Mining → Test Environment (Play Mode)` trong `Game.unity` kiểm tra khoan thật, overlay nứt, tile bị xóa, một pickup mỗi ô, thu vào túi, giảm tốc và gửi 5 Băng để nhận đúng 5 Water.
- `Underlab → Lab → Test Chemistry Crafting` đạt **33/33**. Bao phủ tiêu hao Water của Axit và Băng, thiếu Water trước khi bắt đầu, và Water bị lấy giữa mẻ.
- Kiểm tra prefab Lab thật trong Play Mode. Khi Water tăng từ 0 lên 1, số dư hiển thị cập nhật và nút Phản ứng được bật. Gọi nút từ prefab tạo một viên đạn Băng, rồi số dư Water trở về 0.
