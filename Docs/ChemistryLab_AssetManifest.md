# ChemistryLab Asset Manifest — UNDERLAB

> **Tổng số PNG thực tế đã kiểm kê:** **118 file PNG** tại `Assets/Art/ChemistryLab/` (2D Pixel Art, Point filter, Uncompressed, No MipMaps, Clamp, PPU = 128, không bake chữ/số, không blur/anti-aliasing).
> **Cập nhật lần cuối:** 26/11/2026 — Đã kiểm tra trực quan toàn bộ 118 ảnh, xử lý sạch viền hồng chroma-key trên toàn bộ lọ/bình kính, xóa pixel thừa, vẽ lại 6 icon tài nguyên, nâng cấp 3 lớp bình phản ứng và các nút/khung công nghiệp viền vàng đồng.

---

## 1. Kiểm kê chi tiết 118 PNG

### A. Background (`Assets/Art/ChemistryLab/Background/` — 6 files)
| File | Kích thước | Trạng thái | Ghi chú |
|---|---:|---|---|
| `Lab_Background.png` | 960×540 | Tái sử dụng | Nền phòng thí nghiệm ngầm sci-fi, tường gạch, đèn vàng cam, kệ tinh thể |
| `Lab_Workbench.png` | 512×128 | Tái sử dụng | Bàn thí nghiệm gỗ & sắt tán đinh |
| `Lab_Shelf.png` | 128×128 | Tái sử dụng | Kệ tường + lọ tối + tinh thể cyan |
| `Lab_Lamp.png` | 128×64 | Tái sử dụng | Đèn treo công nghiệp ánh vàng cam |
| `Lab_Blueprint.png` | 128×96 | Đã làm sạch | Xóa vệt pixel đen thừa bên mép trái |
| `Lab_Vines.png` | 64×128 | Đã làm sạch | Xóa điểm pixel thừa bên trái |

### B. Chemical Resources (`Assets/Art/ChemistryLab/Resources/` — 12 files)
| Icon Inventory (32×32 — Đã vẽ lại) | Lọ bàn thí nghiệm (64×96 — Đã khử viền hồng alpha) |
|---|---|
| `Resource_Sulfur.png` | `Container_Sulfur.png` |
| `Resource_Oxygen.png` | `Container_Oxygen.png` |
| `Resource_Water.png` | `Container_Water.png` |
| `Resource_Magnesium.png` | `Container_Magnesium.png` |
| `Resource_KCl.png` | `Container_KCl.png` |
| `Resource_Catalyst.png` | `Container_Catalyst.png` |

### C. Laboratory Equipment (`Assets/Art/ChemistryLab/Equipment/` — 11 files)
| File | Kích thước | Trạng thái | Vai trò |
|---|---:|---|---|
| `Equipment_Beaker_Empty.png` | 128×128 | Đã khử viền hồng | Cốc thủy tinh rỗng |
| `Equipment_Heater.png` | 128×64 | Tái sử dụng | Đế gia nhiệt cuộn dây cam đỏ |
| `Equipment_Burner.png` | 96×96 | Tái sử dụng | Đèn đốt plasma/Bunsen |
| `Equipment_Cooler.png` | 128×64 | Tái sử dụng | Máy làm mát quạt & khe băng |
| `Equipment_Thermometer.png` | 32×128 | Tái sử dụng | Nhiệt kế thủy ngân gắn tường |
| `Equipment_CatalystSlot.png` | 64×64 | Tái sử dụng | Khe lắp xúc tác viền năng lượng tím |
| `Equipment_Reactor_Base.png` | 160×160 | Tái sử dụng | Layer `ReactorBase` |
| `Equipment_Reactor_GlassBack.png` | 160×160 | Đã nâng cấp | Layer `GlassBack` khớp kích thước bình kính |
| `Equipment_Reactor_Liquid.png` | 160×160 | Đã nâng cấp | Layer `Liquid` có mặt thoáng meniscus + bọt pixel (tô màu động theo loại đạn) |
| `Equipment_Reactor_Glass.png` | 160×160 | Đã khử viền hồng | Layer `GlassFront` + vạch chia |
| `Equipment_Reactor_Glow.png` | 160×160 | Đã nâng cấp | Layer `ReactionLight` quầng sáng dither pixel mịn |

### D. Chemical Products (`Assets/Art/ChemistryLab/Products/` — 6 files, 64×64, Tái sử dụng)
`Product_SO2.png`, `Product_SO3.png`, `Product_H2SO4.png`, `Product_MgO.png`, `Product_ColdSolution.png`, `Product_Heat.png`

### E. Ammunition (`Assets/Art/ChemistryLab/Ammunition/` — 11 files, Tái sử dụng)
- **Icon 64×64:** `Ammo_Normal.png`, `Ammo_Acid.png`, `Ammo_Fire.png`, `Ammo_Ice.png`
- **Projectile 16×32:** `Projectile_Normal.png`, `Projectile_Acid.png`, `Projectile_Fire.png`, `Projectile_Ice.png`
- **Status 16×16:** `Status_Corrosion.png`, `Status_Burning.png`, `Status_Frozen.png`

### F. Reaction Animations (`Assets/Art/ChemistryLab/Animations/` — 12 spritesheets, Tái sử dụng)
| File | Frame size | Frames | Tổng kích thước | Loop |
|---|---:|---:|---:|---|
| `Anim_Acid_Bubbling.png` | 128×128 | 8 | 1024×128 | Seamless Loop |
| `Anim_Acid_Vapor.png` | 128×128 | 8 | 1024×128 | Seamless Loop |
| `Anim_Fire_Reaction.png` | 128×128 | 12 | 1536×128 | Seamless Loop |
| `Anim_Fire_Sparks.png` | 128×128 | 8 | 1024×128 | Seamless Loop |
| `Anim_Ice_Reaction.png` | 128×128 | 8 | 1024×128 | Seamless Loop |
| `Anim_Ice_Frost.png` | 128×128 | 8 | 1024×128 | Seamless Loop |
| `Anim_Heater_Glow.png` | 128×64 | 6 | 768×64 | Seamless Loop |
| `Anim_Cooler_Fan.png` | 128×64 | 6 | 768×64 | Seamless Loop |
| `Anim_Reaction_Success.png` | 128×128 | 8 | 1024×128 | One-shot |
| `Anim_Reaction_Failed.png` | 128×128 | 8 | 1024×128 | One-shot |
| `Anim_Overheat_Smoke.png` | 128×128 | 8 | 1024×128 | Seamless Loop |
| `Anim_Catalyst_Glow.png` | 64×64 | 6 | 384×64 | Seamless Loop |

### G. Temperature System (`Assets/Art/ChemistryLab/Temperature/` — 9 files)
- **Đã nâng cấp:** `HeatBar_Frame.png` (192×32, 9-slice, viền đồng vàng + vạch chia), `HeatBar_TargetZone.png` (64×24, 9-slice, ngoặc sáng vùng tối ưu)
- **Tái sử dụng:** `HeatBar_Gradient.png` (184×20), `HeatBar_Indicator.png` (16×28), `Icon_HeatUp.png`, `Icon_CoolDown.png`, `Icon_Overheat.png`, `Icon_TemperatureLow.png`, `Icon_TemperatureValid.png` (32×32)

### H. UI Components (`Assets/Art/ChemistryLab/UI/` — 40 files)
- **Đã nâng cấp (viền kim loại vàng đồng + đinh tán công nghiệp):** `Button_Green`, `Button_Red`, `Button_Gold`, `Button_Disabled`, `Button_Pressed` (128×48), `Tab_Selected` (128×48), `Progress_Frame` (128×24)
- **Tái sử dụng:** `Panel_Main`, `Panel_Sidebar`, `Panel_Info`, `Panel_Result`, `Panel_Process`, `Panel_Header`, `Tab_Normal`, `Tab_Hover`, `Tab_Disabled`, `Button_Plus`, `Button_Minus`, `Slot_Resource`, `Slot_Product`, `Slot_Catalyst`, `Slot_Empty`, `Quantity_Background`, `Progress_Fill`, `Progress_Background`, 12 icon 32×32, `Divider_Horizontal`, `Divider_Vertical`, `Frame_Corner`.

### I. Combat VFX (`Assets/Art/ChemistryLab/VFX/` — 11 spritesheets, 6×64×64 = 384×64, Tái sử dụng)
`VFX_Acid_Trail`, `VFX_Acid_Impact`, `VFX_Acid_Corrosion`, `VFX_Fire_Trail`, `VFX_Fire_Impact`, `VFX_Fire_Burning`, `VFX_Fire_Spread`, `VFX_Ice_Trail`, `VFX_Ice_Impact`, `VFX_Ice_Slow`, `VFX_Normal_Impact`

---

## 2. Kết nối Backend & Prefab Builder
- Triển khai đầy đủ `IChemistryLabView.Bind(LabStation)` theo `Docs/ChemistryLab_API_Contract.md` (không còn logic tính công thức/nhiệt/trừ tài nguyên trong UI).
- Canvas Scaler chuẩn **1920×1080** (`ScaleWithScreenSize`, `matchWidthOrHeight = 0.5`), tương thích 1920×1080, 1600×900, 1280×720.
- Menu Editor **`Underlab ▸ Lab ▸ Setup ChemistryLab Assets & Prefabs`** tái tạo/cập nhật an toàn 7 Prefab (`Assets/_Game/Prefabs/Lab/` + `Assets/_Game/Resources/ChemistryLabUI.prefab`) mà không ghi đè `ChemistryLabRecipeConfig.asset` của Backend.
