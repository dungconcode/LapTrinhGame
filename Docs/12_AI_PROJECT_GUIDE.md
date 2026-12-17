# UNDERLAB — Hướng dẫn đọc và sửa dự án cho AI

## Bắt đầu mỗi phiên

1. Đọc [10_HANDOFF.md](10_HANDOFF.md) trước để lấy bối cảnh. Đọc [AGENTS.md](../AGENTS.md) để lấy luật bắt buộc. Claude Code vào cùng bộ luật qua [CLAUDE.md](../CLAUDE.md).
2. Chạy `git status --short` và `git log -5 --oneline`. Đọc `git diff -- <file>` cho file liên quan đang có thay đổi. Nếu task chỉ yêu cầu khảo sát, đọc workspace hiện tại để giữ đúng bối cảnh người dùng đang làm.
3. Chọn một hàng trong bảng dưới. Đọc entry point, state/config được dùng, nơi nhận kết quả và test gần nhất. Mở rộng tìm kiếm khi có dữ kiện dẫn sang hệ khác.
4. Khi tài liệu và runtime lệch nhau, dùng scene/prefab đang chạy để xác định component và asset được gắn. Dùng C# để xác định hành vi, dùng asset để xác định trị số. Roadmap và kế hoạch mô tả ý định. Kiểm tra ngoài Unity chỉ xác nhận được những gì có trong source và dữ liệu.
5. Bắt đầu từ `Assets/_Game`, `Docs`, `Tools`, `Packages` và `ProjectSettings` tùy task. Bỏ qua cache `Library/`, `Temp/`, output build và bộ ảnh tham khảo `Assets/Art/content/` khi tra luồng gameplay. Chỉ mở PNG, tài liệu prompt art và asset generated khi cần truy một lỗi hiển thị hoặc import cụ thể.

## Đọc theo task

Trong bảng, `Scripts/`, `Data/`, `Prefabs/`, `Scenes/`, `Resources/` và `Editor/` đều tính từ `Assets/_Game/`.

| Việc | Đọc theo thứ tự | Cấu hình và kiểm tra |
|---|---|---|
| Start, continue, pause, thắng/thua | `Scenes/Main_Menu.unity` → `Scripts/UI/MainMenu.cs` → `Scripts/Game/SaveManager.cs` → `Scenes/Main_Scene.unity` → `GameManager` / `DefenseHud` | `Prefabs/Defense/DefenseRoot.prefab`, `Data/Defense/WaveConfig.asset`, Defense Verify |
| Điều khiển, camera, môi trường | `Scripts/Player/PlayerController.cs` → `PlayerJuice`, `CameraFollow` → `Scripts/Mining/PlayerVitals.cs` → `Scripts/UI/Mining/MiningHud.cs` | `PlayerConfig`, `VitalsConfig`, `CarrierConfig` trong `Data/Mining/`, test Environment |
| Bản đồ, hang, khoan, bom | `TerrainGenerator.cs` → `TerrainGenerator.Cave.cs` khi có trong checkout → `TerrainConfig.cs` → `Drill.cs`, `BlastMining.cs`, `RockArt.cs` trong `Scripts/Mining/` | `TerrainConfig.asset`, `DrillConfig.asset`, Tilemap/collider và tile generated, test Environment |
| Quặng, túi, gửi kho, thang máy | `OrePickup` → `Carrier` / `OreDropper` → `DepositZone` / `LiftSystem` → `Core/GameEvents.cs` → `Defense/ResourceBank.cs` | `CarrierConfig.asset`, reference trên Player và vùng base trong scene, test Ore Pickup và Environment |
| Shop và nâng cấp | `DefenseHud` → `DefenseShop` → `ResourceBank` → `UpgradePurchased` → component dùng upgrade như `MiningUpgrades`, `LiftSystem`, `BlastMining` hoặc `Turret` | `Data/Defense/*.asset` kiểu `UpgradeDef`, `MiningUpgradeConfig.asset`, Defense Verify |
| Quái, wave, đạn, base | `GameManager.BeginWave` → `Scripts/Defense/WaveSpawner.cs` → `CombatPool` → `Enemy`. Khi truy sát thương, đọc `Turret` → `Projectile` → `Enemy` / `BaseHealth` | `WaveConfig.asset`, `DefenseConfig.asset`, `DefenseRoot.prefab`, Defense Verify |
| Lab và đạn đặc biệt | [API Contract](ChemistryLab_API_Contract.md) → `Scripts/Lab/LabStation.cs` → `ChemistryLabUI.cs` → `ChemistryLabRecipeConfig.cs` → `ResourceBank` và `Turret` tại điểm chốt mẻ | `Data/Lab/LabConfig.asset`, `Resources/ChemistryLabRecipes.asset`, prefab UI được Station chọn, test Chemistry Crafting |
| Art, HUD, hiệu ứng | [Asset Pipeline](02_ASSET_PIPELINE.md) → `Art/asset_manifest.csv` → `Editor/ArtTools/ArtManifest.cs`, `ArtImportPostprocessor.cs`, `ArtDatabaseBuilder.cs` → component dùng ID | `Resources/ArtDatabase.asset`, `Art/_GeneratedTiles`, menu Art và cảnh có asset |
| Input | `Assets/InputSystem_Actions.inputactions` → component nhận input như `PlayerController`, `Drill`, `Turret`, `LabStation` → Inspector và `ProjectSettings/EditorBuildSettings.asset` | Kiểm tra phím trong đúng pha và trạng thái điều khiển. Giữ F-key debug trong `UNITY_EDITOR` |
| Build và công cụ Editor | `ProjectSettings/ProjectVersion.txt` → `ProjectSettings/EditorBuildSettings.asset` → `Editor/Setup/BuildTools.cs`. Tìm menu khác theo `MenuItem` | Unity 6000.0.44f1, URP 2D, `Packages/manifest.json`, scene bật trong Build Settings |

## Cách lần từ scene đến giá trị runtime

- Build mở `Main_Menu.unity` trước. Mở scene này để kiểm tra luồng tạo hoặc tải lượt chơi. `Main_Scene.unity` chứa `Player`, `World` / `Terrain`, `[Mining Systems]`, `Main Camera` và instance prefab Defense. Chạy trực tiếp `Main_Scene` trong Editor để kiểm tra gameplay mà không ghi đè save. `Sandbox_A` và `Sandbox_B` là điểm kiểm tra từng phần.
- Trong Inspector, xem component có được bật và field đang dùng trỏ tới object/asset nào. Với prefab instance, kiểm tra cả Overrides. Khi chỉ có shell, lấy GUID từ `*.cs.meta` hoặc `*.asset.meta`, rồi tìm GUID đó trong scene, prefab và asset. `m_Script` xác định script. `m_SourcePrefab` và `propertyPath` giúp tìm prefab gốc và override. Lần thêm `Resources.Load` và code tạo component lúc chạy nếu field trống.
- Đọc caller trước khi sửa. Với C# event, tìm cả nơi phát `Raise...` và các vị trí đăng ký, hủy đăng ký. Với thông số cân bằng, kiểm tra asset đang gắn, fallback C# và đoạn code áp hệ số theo wave hoặc upgrade. Với prefab/script setup, xác định menu có ghi lại scene hoặc asset trước khi chạy.

```powershell
rg --files Assets/_Game -g '*.cs' -g '*.unity' -g '*.prefab'
rg -n 'RaiseResourcesDeposited|ResourcesDeposited [+-]=' Assets/_Game -g '*.cs'
rg -n 'MenuItem\("Underlab/' Assets/_Game -g '*.cs'
rg -n '^guid:' Assets/_Game/Scripts/Defense/DefenseConfig.cs.meta
# Dùng GUID vừa đọc để tìm cả file config .asset tham chiếu script.
rg -n '<guid>' Assets/_Game -g '*.unity' -g '*.prefab' -g '*.asset'
```

## Luồng chạy và nơi giữ trạng thái

### Vòng chơi

1. `DefenseHud` gọi `GameManager.StartRun()` từ nút **BẮT ĐẦU**. Trước đó game dừng theo `Time.timeScale`. `GameManager` giữ `Started`, `Paused`, `Phase`, `Wave`, `Remaining`.
2. `Mining` lấy thời gian từ `config.waves[Wave]`. Đồng hồ phát `WaveCountdown` mỗi frame và `WaveWarning` khi qua ngưỡng. Đồng hồ đứng yên khi mở cây nâng cấp (E), phòng lab (T) hoặc tạm dừng, xem `GameManager.WaveTimerFrozen`. HUD và cảnh báo đọc event. `Wave` nội bộ bắt đầu từ 0. Event bắt đầu/kết thúc wave dùng số hiển thị từ 1.
3. `BeginWave()` đổi pha sang `Defense`, phát `WaveStarted` và yêu cầu `WaveSpawner` sinh quái. `CombatPool` quản lý quái và projectile. `Enemy` xử lý hành vi, sát thương và hiệu ứng theo dữ liệu loại quái. `Turret` giữ đạn và phát projectile. `BaseHealth` giữ máu base.
4. Wave kết thúc khi đã sinh xong và `pool.Alive == 0`. Sau `WaveCleared`, game về Mining hoặc Victory. Máu base về 0 trong run dẫn tới GameOver. Kiểm tra điều kiện này khi thay đổi việc sinh con hoặc trả quái về pool. Tạo quái con trước khi tắt quái cha để số quái sống phản ánh đúng wave.

### Đào và kinh tế

1. `TerrainGenerator` sinh lưới theo seed và `TerrainConfig`. `Drill` chọn ô, kiểm tra khả năng phá và cấp khoan, rồi gọi `TerrainGenerator.Damage`. Khi vỡ, `Drill` dùng dữ liệu ô để phát hiệu ứng và sinh `OrePickup`. Đọc nhánh bom cùng đường cập nhật ô khi sửa việc phá địa hình.
2. `Carrier` giữ số lượng đang mang và tải trọng. `PlayerController` dùng tải để điều chỉnh tốc độ. `PlayerVitals` theo dõi oxy và máu của thợ mỏ. `MiningHud` nhận thông tin tải, độ sâu và wave qua event.
3. `DepositZone` hoặc `LiftSystem` gửi số lượng qua `GameEvents.RaiseResourcesDeposited`. `GameEvents.DepositedResource` đổi Ice thành Water theo tỉ lệ 1:1 tại ranh giới gửi. `ResourceBank` nhận event, cập nhật kho và phát `BankChanged`. Ice trong túi và Water trong kho có ID riêng.
4. Shop kiểm tra và chi từ kho rồi phát `UpgradePurchased(id)`. Hệ thống giữ cấp nâng cấp tự nhận ID. Khi sửa giá hoặc ID, lần cả `UpgradeDef`, nơi chi tiền và nơi áp dụng nâng cấp.

### Lab và art

- `LabStation` mở khi đang ở base trong pha Mining. Station bind `ChemistryLabUI` từ prefab gắn trực tiếp hoặc `Resources/ChemistryLabUI`. UI gửi thao tác về Station và đọc contract để hiển thị. Khi chốt mẻ, Station kiểm tra số dư lại, cập nhật qua `ResourceBank.TrySpendBatch` và cấp đạn vào pháo. Đổi pha hoặc rời base đóng phiên. Oxy chế tạo do Station quản lý, oxy thợ mỏ do `PlayerVitals` quản lý.
- Manifest khai báo ID, kiểu, số frame, kích thước và thông tin import. Editor import và rebuild dữ liệu; runtime lấy theo ID qua `ArtDatabase`, `ArtSprite` hoặc `ArtFx`. Tilemap dùng tile asset generated. Nếu ảnh thiếu hoặc animation sai, kiểm tra lần lượt ID, file nguồn, thông số import, số frame trong database và prefab/runtime dùng ID đó.

## Các điểm dễ đọc nhầm trong handoff

| Chủ đề | Dấu vết trong workspace cần kiểm tra |
|---|---|
| Lab đang chơi | `ChemistryLabUI` và công thức trong `ChemistryLabRecipes.asset` thuộc luồng hiện tại. `FireExperiment`, `IceExperiment`, `AcidExperiment` và menu Scoring thuộc bộ chấm điểm cũ. Xem [bàn giao backend](ChemistryLab_Backend_Handoff.md) và [API](ChemistryLab_API_Contract.md). |
| Băng và nước | Enum và chuyển đổi khi gửi kho đã có. Axit và Băng dùng Water trong kho. Xem [bàn giao Băng](IceOre_Gameplay_Handoff.md) để đối chiếu cả gameplay và art. Điện phân vẫn là mục kế hoạch. |
| Quái mới | Có enum, trường số lượng và các stats cho loại mới. `WaveSpawner.Spawn` hiện duyệt bốn trường `melee`, `flying`, `ranged`, `bosses`. Kiểm tra spawner, AI và prefab/asset wave trước khi báo tính năng bốn phía đã chạy. |
| Art hang | Workspace khảo sát có partial `TerrainGenerator.Cave.cs` cùng tile và thay đổi cấu hình. Kiểm tra file tồn tại trong checkout, GUID của tile và các field cave trên `TerrainConfig.asset` trước khi dựa vào luồng này. |
| Manifest | Header có 12 trường gốc và `border` tùy chọn. Parser đọc cột này ở index 12. Giữ cấu trúc dòng hiện hành, tra parser khi tài liệu art cũ ghi 12 cột. |

## Luồng sửa và xác minh

1. Xác định hành vi cần thay đổi, bước tái hiện và phạm vi sở hữu theo [workflow Git](05_GIT_WORKFLOW.md). Kiểm tra thêm hướng dẫn cấp thư mục nếu có. Với Lab hoặc công cụ chưa có chủ trong bảng, lấy phạm vi người dùng giao làm căn cứ. `Scripts/Core` cần yêu cầu rõ của người dùng.
2. Chọn chỗ sửa theo nguyên nhân. Bug hành vi thường ở component giữ state. Cân bằng nằm ở ScriptableObject được gắn. Sai wiring thì sửa ở prefab sở hữu component. `Main_Scene.unity` dùng quy trình token của nhóm khi cần đổi tích hợp. Giữ `.meta` đi cùng asset và giữ nguyên giá trị số của các enum Unity đã serialize khi mở rộng.
3. Giữ giao tiếp liên module qua `GameEvents`, với subscribe/unsubscribe đối xứng. Khi đụng tích hợp đã có như Lab gọi kho và pháo, lần đúng API hiện hữu. Quy tắc namespace, art ID, Input System và debug trong [AGENTS.md](../AGENTS.md) áp dụng xuyên suốt.
4. Chạy kiểm tra phù hợp dưới đây. Trong Play Mode, giữ focus cửa sổ Unity vì `runInBackground: 0`. Sau thay đổi tích hợp, mở `Main_Menu.unity`, vào game bằng nút **BẮT ĐẦU** và quan sát Console.
5. Chạy `git diff --check`, xem diff và status cuối. Kiểm tra field/reference bị Missing, file `.meta` đi kèm và file Unity phát sinh ngoài task. Khi báo kết quả ghi hành vi đã đổi, file, scene/menu, số pass/fail nếu đo được và phần chưa xác minh.

| Thay đổi | Kiểm tra trong Unity |
|---|---|
| Khoan, quặng, môi trường | `Underlab → Mining → Test Ore Pickup (Play Mode)` và/hoặc `Test Environment (Play Mode)`. Test Environment ghi `Logs/EnvironmentTest.txt`. Với Băng, kiểm tra kho đổi đúng lượng Water. |
| Wave, pháo, shop, máu base, vòng chơi | `Underlab → Defense → Verify Play Mode`, xem `Logs/DefenseVerification.txt`. Thử đường đi thường từ Mining đến Defense và quay lại Mining hoặc tới màn kết quả. |
| Lab | `Underlab → Lab → Test Chemistry Crafting`. Thử phím T tại base trong Mining trên prefab thực tế. Kiểm tra một mẻ thành công, thiếu nguyên liệu và đổi pha khi đang làm mẻ. Dùng hai menu Scoring khi sửa riêng `ILabExperiment`. |
| Art | `Underlab → Art → Rebuild Art Database + Report` khi đồng bộ database. Với ID mới, dùng quy trình placeholder ở `AGENTS.md`. Kiểm tra sprite, frame, pivot hoặc collider tile ở nơi sử dụng. |
| Build | `Underlab → Build → Windows`, xem `Logs/BuildReport.txt`. Mở `Builds/Windows/Underlab.exe` và thử luồng liên quan. |

Các menu `Build Sandbox_A Scene`, `Build Sandbox_B`, `Build Integrated Game`, `Setup ChemistryLab Assets & Prefabs` và `Tools/balance_model.py --apply` có tác dụng ghi dữ liệu dự án. Đọc tool tương ứng và kiểm tra phạm vi thay đổi trước khi dùng. Với cân bằng, chạy mô hình ở chế độ mặc định để xem kết quả trước khi áp số vào asset.
