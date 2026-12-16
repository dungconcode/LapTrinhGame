# UNDERLAB – Unity UI Kit Export Pack (100 PNG + 88 SVG + Auto-Setup)

Toàn bộ thành phần UI của **11 màn hình** đã được gom gọn vào duy nhất thư mục **`UNDERLAB_Unity_UI_Export/`** sẵn sàng kéo thả thẳng vào Unity (`Assets/UI/`).

## Cách đưa vào Unity cực nhanh (1 click)
1. Kéo toàn bộ thư mục **`UNDERLAB_Unity_UI_Export`** vào `Assets/UI/` trong dự án Unity.
2. Trên thanh menu Unity, bấm: **`Tools → UNDERLAB → Apply All UI 9-Slice & Import Settings`** (script nằm sẵn trong `Editor/UnderlabUIAutoSetup.cs`).
   - Tự động đặt `Texture Type = Sprite (2D and UI)` cho toàn bộ 95 sprite UI.
   - Tự động đặt `Wrap Mode = Repeat` cho 5 texture seamless trong `02_Textures_Seamless/`.
   - Tự động cắt sẵn toàn bộ thông số **9-Slice Border** cho mọi khung popup, nút, thanh máu, keycap, tag nâng cấp, ô gán phím.

## Cấu trúc thư mục bên trong
| Thư mục | Số lượng | Nội dung |
|---|---:|---|
| `01_Panels_9Slice/` | 17 PNG | Cả 2 option khung Popup (**Kim loại HP**: `ui_panel_metal`, `ui_panel_alert_metal`, `ui_panel_inset_metal`... và **Gouache Đá**: `ui_panel`, `ui_panel_alert`...), viền khung trong suốt rời (`ui_panel_frame`), sổ công thức giấy (`ui_dossier_panel`, `ui_dossier_card`), ô Trạm trộn, thanh cảnh báo Oxy |
| `02_Textures_Seamless/` | 5 PNG | Texture `512×512` lát liền mạch (`Repeat`): `tex_metal_slate`, `tex_metal_crimson`, `tex_popup_slate`, `tex_popup_crimson`, `tex_parchment` |
| `03_Buttons_Controls/` | 14 PNG | Nút vẽ tay (`normal/hover/pressed`), thanh trượt (`slider`), công tắc (`toggle_on/off`, `toggle_row`), phím tắt (`ui_keycap`), ô gán phím (`keybind_cell`) |
| `04_Bars_Gauges_HUD/` | 15 PNG | Khung thanh + 6 fill (`hp`, `cyan`, `amber`, `acid`, `heat`, `weight`), ô điện lò (`power_cell`), đồng hồ Wave (`timer`, `timer_fill`), banner cảnh báo Wave, mũi tên độ sâu, tâm ngắm (`crosshair`), mũi tên trạm trộn |
| `05_Slots_Upgrades/` | 18 PNG | Ô đạn (`ammo_slot`, `_selected`), 4 medallion cây nâng cấp (`bought/avail/selected/locked`), khung gốc bát giác (`root_frame`), 4 nhãn giá (`upgrade_tag`), 3 ống nối (`pipe`), 3 pip tài nguyên (`coin/gold/ok`) |
| `06_Icons_Ammo/` | 4 PNG | 4 icon đạn tinh thể vẽ tay (`Thường`, `Axit`, `Lửa`, `Băng`) |
| `07_Icons_Upgrades_HUD/` | 22 PNG | 18 icon nâng cấp & HUD + `icon_coin` + 3 icon Âm thanh (`audio_master/music/sfx`) |
| `08_Icons_Ores/` | 5 PNG | 5 icon quặng gốc từ bộ Game Asset (`h2o_energy`, `gold`, `kcl`, `mg`, `s`) |
| `09_Vector_SVG/` | 88 SVG | File vector gốc để xuất lại ở bất kỳ độ phân giải nào |
| `Editor/` | 1 CS | `UnderlabUIAutoSetup.cs` — script tự động setup Sprite & 9-Slice trong Unity |

## Mẹo dùng khung Kim loại HP sắc nét trên Popup lớn trong Unity
- **Cách 1 (nhanh nhất):** Dùng `Image (Type: Sliced)` với `ui_panel_metal.png` hoặc `ui_panel_alert_metal.png` (`Border: 28,28,28,28`).
- **Cách 2 (lát texture không bao giờ bị giãn ở popup lớn 1280×720):** Tạo 1 `RawImage` bên dưới gắn `tex_metal_slate.png` (`UV Rect W/H = panelSize / 360`), đặt 1 `Image (Sliced)` gắn `ui_panel_frame.png` (viền trong suốt) đè lên trên — giống hệt bản xem trước HTML!
