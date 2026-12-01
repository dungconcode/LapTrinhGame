# Chemistry Lab API Contract

Gameplay API nằm trên `Underlab.Lab.LabStation`. UI mới triển khai `IChemistryLabView.Bind(LabStation station)` trên component `ChemistryLabUI`. Station gọi Bind một lần khi khởi tạo prefab. UI đăng ký/hủy đăng ký event theo vòng đời và đọc lại snapshot khi mở. Prefab chưa triển khai interface sẽ không được mở để tránh chạy logic crafting cũ.

| Method | Kết quả |
|---|---|
| `bool SelectAmmoType(AmmoType type)` | Chọn công thức và reset nguyên liệu, nhiệt, xúc tác |
| `bool IncreaseIngredient(int index)`, `bool DecreaseIngredient(int index)` | Điều chỉnh một đơn vị |
| `bool SetIngredientAmount(int index, int amount)` | Đặt số nguyên không âm. Index theo thứ tự trong CurrentRecipe.ingredients |
| `bool IncreaseTemperature()`, `bool DecreaseTemperature()` | Điều chỉnh theo cấu hình, kể cả khi phản ứng đang chạy |
| `bool SetCatalystEnabled(bool enabled)` | Điều chỉnh khi chưa chạy phản ứng |
| `bool StartReaction()`, `bool CancelReaction()` | Bắt đầu hoặc hủy mẻ hiện tại |
| `int GetPreviewOutput()` | Sản lượng theo tỉ lệ. 0 nếu tỉ lệ sai hoặc không chế tạo được |
| `bool CanStartReaction()` | Kiểm tra điều kiện hiện tại |
| `int GetIngredientAmount(int index)`, `int GetAvailableIngredientUnits(int index)` | Số lượng đã chọn và số lượng có thể sử dụng. Slot H₂O đọc số dư `ResourceType.Water` từ ResourceBank |
| `int GetOreBalance(ResourceType type)`, `int GetAmmoCount(AmmoType type)` | Số dư quặng và đạn. Đạn thường trả về int.MaxValue |
| `int GetOxygenUnits()` | Oxy theo đơn vị nguyên, dùng cả khi tab hiện tại không có oxy |
| `void SetOpen(bool open)` | Mở khi ở base trong pha đào, hoặc đóng và hủy mẻ |

`false` nghĩa là thao tác bị từ chối. Snapshot gồm `AmmoType SelectedAmmoType`, `ChemistryLabRecipeConfig.AmmoRecipeData CurrentRecipe`, `bool RecipeValid`, `bool CatalystEnabled`, `float ReactionTemperature` (0–100), `float ReactionProgress` (0–1), `int ReactionStage` (index trong processSteps, -1 trước khi chạy), `ReactionState State`. Kiểu `AmmoType` thuộc `Underlab.Core`. Các kiểu mới thuộc `Underlab.Lab`. Xem CurrentRecipe để đọc nhãn và vùng nhiệt tối ưu (optimalTempMin/Max là 0–1).

| Event | Kiểu và dữ liệu |
|---|---|
| OnAmmoTypeChanged | Action<AmmoType> |
| OnIngredientsChanged | Action, đọc lại số đã chọn và số dư |
| OnRecipeValidityChanged | Action<bool>, chỉ kiểm tra tỉ lệ |
| OnTemperatureChanged | Action<float>, 0–100 |
| OnCatalystChanged | Action<bool> |
| OnReactionStateChanged | Action<ReactionState> |
| OnReactionProgressChanged | Action<float>, 0–1 |
| OnReactionStageChanged | Action<int>, index hoặc -1 |
| OnReactionCompleted | Action<AmmoType, int>, loại và số viên đã cộng |
| OnReactionFailed | Action<ReactionFailure>, UnsafeTemperature hoặc ResourcesChanged |

Các enum state gồm Idle, InvalidRecipe, Ready, Reacting, TemperatureWarning, Completed, Failed, Cancelled. Ready bao gồm nguyên liệu, xúc tác và nhiệt tối ưu. Ngoài vùng tối ưu, tiến độ dừng. Ngoài giới hạn an toàn liên tục quá thời gian cho phép, mẻ thất bại. Nguyên liệu và đạn chỉ cập nhật khi mẻ hoàn thành. UI đọc trạng thái và gửi lệnh qua Station.

`CurrentRecipe` là dữ liệu chỉ đọc đối với UI. `ambientTemp` và `reactionHeatDrift` dùng thang 0–1 (drift có dấu, tính theo giây). `minTemperature`, `maxTemperature` và các bước chỉnh nhiệt dùng thang 0–100. Oxy hiển thị qua `GetAvailableIngredientUnits` ở slot có `usesBaseOxygen`. `IsOpen` là trạng thái mở dùng chung với pháo.

Sau thành công, các lượng đã chọn về 0 và kết quả nằm trong event `OnReactionCompleted`. Hủy hoặc thất bại giữ các lượng đã chọn để thử lại. Khi mở lại, UI đọc snapshot trong OnEnable. Các callback dùng để cập nhật giao diện, còn lệnh gameplay đến từ thao tác người chơi. UI rút bỏ listener crafting cũ và dùng `Bind` làm điểm nối thay cho `Initialize`.
