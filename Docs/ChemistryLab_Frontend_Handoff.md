# ChemistryLab Frontend Handoff — UNDERLAB

> **Ngày bàn giao:** 26/11/2026
> **Phạm vi:** Asset Pixel Art, UI Layout (1920×1080), Reactor Multi-Layer Visual, VFX/Animation, Prefab Builder, và kết nối `IChemistryLabView` với Backend API (`LabStation.cs` / `Docs/ChemistryLab_API_Contract.md`).

---

## 1. Kiểm kê & Trạng thái Asset (118 PNG thực tế)

### A. Asset được tái sử dụng (90 PNG)
- **Background (4):** `Lab_Background`, `Lab_Workbench`, `Lab_Shelf`, `Lab_Lamp`.
- **Equipment (6):** `Equipment_Burner`, `Equipment_CatalystSlot`, `Equipment_Cooler`, `Equipment_Heater`, `Equipment_Reactor_Base`, `Equipment_Thermometer`.
- **Products (6):** `Product_ColdSolution`, `Product_H2SO4`, `Product_Heat`, `Product_MgO`, `Product_SO2`, `Product_SO3`.
- **Ammunition (11):** `Ammo_Acid`, `Ammo_Fire`, `Ammo_Ice`, `Ammo_Normal`, 4 `Projectile_*`, 3 `Status_*`.
- **Animations (12):** toàn bộ 12 spritesheet phản ứng / heater / cooler / smoke / catalyst / success / failed (grid slice sạch, nền trong suốt).
- **VFX (11):** toàn bộ 11 spritesheet chiến đấu (6 frames × 64×64).
- **Temperature (7):** `HeatBar_Gradient`, `HeatBar_Indicator`, 5 icon nhiệt 32×32.
- **UI (33):** 6 `Panel_*`, `Tab_Normal/Hover/Disabled`, `Button_Plus/Minus`, 4 `Slot_*`, `Quantity_Background`, `Progress_Fill/Background`, 12 `Icon_*`, 3 `Divider/Frame_Corner`.

### B. Asset đã thay thế / sửa lỗi / nâng cấp (28 PNG)
- **Khử sạch viền hồng chroma-key (`#FF00FF`) & chuẩn hóa alpha kính (8):**
  - `Container_Sulfur`, `Container_Oxygen`, `Container_Water`, `Container_Magnesium`, `Container_KCl`, `Container_Catalyst`
  - `Equipment_Beaker_Empty`, `Equipment_Reactor_Glass`
- **Xóa pixel rác ngoài viền (2):** `Lab_Blueprint`, `Lab_Vines`.
- **Nâng cấp 3 lớp bình phản ứng (3):** `Equipment_Reactor_GlassBack`, `Equipment_Reactor_Liquid` (meniscus + bọt pixel grayscale tô màu động), `Equipment_Reactor_Glow` (quầng sáng pixel dither mịn).
- **Vẽ lại 6 icon tài nguyên 32×32 sắc nét (6):** `Resource_Sulfur`, `Resource_Oxygen`, `Resource_Water`, `Resource_Magnesium`, `Resource_KCl`, `Resource_Catalyst`.
- **Nâng cấp UI & Thanh nhiệt phong cách công nghiệp viền vàng đồng + đinh tán (9):**
  - `Button_Green`, `Button_Red`, `Button_Gold`, `Button_Disabled`, `Button_Pressed`
  - `Tab_Selected` (viền vàng đồng nổi bật + thanh chỉ báo trái)
  - `Progress_Frame`, `HeatBar_Frame`, `HeatBar_TargetZone`

### C. Asset mới
- Không cần thêm file PNG ngoài 118 asset trong manifest (toàn bộ 118 PNG đã khớp đầy đủ nhóm Background, Resources, Equipment, Products, Ammunition, Animations, Temperature, UI, VFX).

### D. Asset còn là placeholder
- **Không còn asset placeholder tĩnh.** Lưu ý: nhóm `Animations` (12) và `VFX` (11) hiện dùng spritesheet pixel art dạng procedural sạch, khung hình chuẩn, sẵn sàng chạy runtime và có thể thay thế về sau mà không đổi code.

---

## 2. Script đã refactor (strictly trong phạm vi Frontend)
- `Assets/_Game/Scripts/Lab/ChemistryLabUI.cs` — Triển khai `IChemistryLabView.Bind(LabStation)`, gỡ toàn bộ logic tính công thức/nhiệt/trừ tài nguyên khỏi UI; đăng ký/hủy đăng ký đầy đủ 10 event của `LabStation` + `GameEvents.WaveCountdown` (hiển thị đồng hồ pha đào còn lại) + `GameEvents.BankChanged`.
- `Assets/_Game/Scripts/Lab/ChemistryLabVisualController.cs` — Điều khiển hình ảnh thuần túy theo `ReactionState`, `AmmoRecipeData`, và `ReactionTempState` (Acid/Fire/Ice, quá nhiệt bốc khói + phát sáng mạnh, nhiệt thấp giảm hiệu ứng, Success/Failed VFX, tự tắt khi đóng Lab).
- `Assets/_Game/Scripts/Lab/LabReactorVisual.cs` — Cấu trúc 10 layer độc lập (`ReactorBase`, `HeaterGlow`, `CoolerFan`, `GlassBack`, `Liquid`, `BubbleAnimation`, `GlassFront`, `VaporVFX`, `ReactionLight`, `SuccessVFX`), tự dừng toàn bộ VFX trong `OnDisable()`.
- `Assets/_Game/Scripts/Lab/LabIngredientSlot.cs` — Hiển thị sprite lọ, ký hiệu TMP, số lượng hiện có (`Có: X` / `∞`), số lượng đang chọn, nút `+`/`-` gọi thẳng `LabStation`.
- `Assets/_Game/Scripts/Lab/LabTemperatureBar.cs` — Nhận nhiệt 0..100 từ Backend, hiển thị số nhiệt (`65°`), warning icon, 3 nhãn (`Quá thấp / Tối ưu / Quá cao`), dịch chuyển `TargetZone` & `Indicator` động.
- `Assets/_Game/Scripts/Lab/LabReactionProcess.cs` — Highlight giai đoạn theo `LabStation.ReactionStage`, hỗ trợ bấm bật/tắt ô xúc tác `V2O5` (`SetCatalystEnabled`).
- `Assets/_Game/Scripts/Lab/LabResultPanel.cs` — Hiển thị sản lượng dự kiến từ `GetPreviewOutput()`, tiến độ 0..1 từ `ReactionProgress`, nút `PHẢN ỨNG` / `DỪNG` khóa khi `!CanStartReaction()`.
- `Assets/_Game/Scripts/Lab/LabSpriteAnimator.cs` — Thêm `OnDisable()` dừng animation khi đóng Lab và `SetTint()`.
- `Assets/_Game/Editor/Lab/ChemistryLabSetupTool.cs` — Nâng cấp Prefab Builder lên chuẩn **1920×1080** (`ScaleWithScreenSize`), Sidebar trái ~19% (364px), Top Resource Bar có đủ `S / O2 / H2O / Mg / KCl / V2O5` + đồng hồ đếm ngược pha đào, `HorizontalLayoutGroup` tự co gọn slot nguyên liệu, an toàn chạy lại nhiều lần và **không ghi đè `ChemistryLabRecipeConfig.asset`**.

> **Không chỉnh sửa** các file Backend/Core: `LabStation.cs`, `LabConfig.cs`, `ChemistryLabRecipeConfig.cs`, `FireExperiment.cs`, `IceExperiment.cs`, `AcidExperiment.cs`, `ResourceBank`, `Turret`, `GameManager`, hay unit tests của Codex.

---

## 3. API Contract đã kết nối (`Docs/ChemistryLab_API_Contract.md`)
- **Interface:** `IChemistryLabView.Bind(LabStation station)`
- **Commands:** `SelectAmmoType`, `IncreaseIngredient`, `DecreaseIngredient`, `IncreaseTemperature`, `DecreaseTemperature`, `SetCatalystEnabled`, `StartReaction`, `CancelReaction`, `SetOpen(false)`.
- **Queries / Snapshot:** `SelectedAmmoType`, `CurrentRecipe`, `RecipeValid`, `CatalystEnabled`, `ReactionTemperature`, `ReactionProgress`, `ReactionStage`, `State`, `GetPreviewOutput()`, `CanStartReaction()`, `GetIngredientAmount()`, `GetAvailableIngredientUnits()`, `GetOreBalance()`, `GetOxygenUnits()`, `GetAmmoCount()`.
- **Events (10/10):** `OnAmmoTypeChanged`, `OnIngredientsChanged`, `OnRecipeValidityChanged`, `OnTemperatureChanged`, `OnCatalystChanged`, `OnReactionStateChanged`, `OnReactionProgressChanged`, `OnReactionStageChanged`, `OnReactionCompleted`, `OnReactionFailed` + `GameEvents.WaveCountdown`.

---

## 4. Prefab & Việc cần chạy trong Unity Editor (Chưa hoàn thành do Unity MCP đang mở project khác)
- **Hiện trạng Unity MCP:** Tại thời điểm bàn giao, Unity Editor đang mở project `D:\Game\Monster Escape\ME` (Unity 6000.3.27f2), **không phải** `d:\Game\LapTrinhGame` (Unity 6000.0.44f1). Do đó chưa chạy trực tiếp `ChemistryLabSetupTool.SetupAll()` và chưa chụp được 7 screenshot Game View qua Unity MCP.
- **Các bước kiểm tra ngay khi mở `d:\Game\LapTrinhGame` trong Unity 6000.0.44f1:**
  1. Đợi Unity compile & tự chạy `ChemistryLabTexturePostprocessor` cho 118 PNG trong `Assets/Art/ChemistryLab/`.
  2. Chạy menu **`Underlab ▸ Lab ▸ Setup ChemistryLab Assets & Prefabs`** để tạo/cập nhật 7 prefab:
     - `Assets/_Game/Prefabs/Lab/LabAmmoTab.prefab`
     - `Assets/_Game/Prefabs/Lab/LabIngredientSlot.prefab`
     - `Assets/_Game/Prefabs/Lab/LabTemperatureBar.prefab`
     - `Assets/_Game/Prefabs/Lab/LabReactorVisual.prefab`
     - `Assets/_Game/Prefabs/Lab/LabReactionProcess.prefab`
     - `Assets/_Game/Prefabs/Lab/LabResultPanel.prefab`
     - `Assets/_Game/Prefabs/Lab/ChemistryLabUI.prefab` (và bản auto-load tại `Assets/_Game/Resources/ChemistryLabUI.prefab`)
  3. Vào Play Mode ở `Assets/_Game/Scenes/Game.unity` (kiểm tra ở 1920×1080, 1600×900, 1280×720), đứng tại Base pha đào, bấm **T** (hoặc `F1` để thêm quặng) và chụp screenshot kiểm chứng 7 trạng thái:
     - Normal Ammo / Acid Ammo / Fire Ammo / Ice Ammo
     - Trạng thái đang phản ứng (`Reacting`)
     - Trạng thái quá nhiệt (`TemperatureWarning` + Overheat Smoke)
     - Trạng thái thành công (`Completed` + Success VFX)
