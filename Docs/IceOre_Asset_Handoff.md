# Ice Ore (Quặng Băng) Asset Handoff — UNDERLAB

> **Ngày bàn giao:** 26/11/2026
> **Phạm vi:** Toàn bộ sprite, tile, pickup, HUD icon, VFX đào/phá và animation tan băng cho tài nguyên **Quặng Băng (Ice Ore → H2O)**, đã đăng ký sẵn vào `Assets/_Game/Art/asset_manifest.csv` và tự động cấu hình import qua `ArtImportPostprocessor.cs` (không thay đổi bất kỳ asset hay PPU cũ nào).

---

## 1. Kiến trúc & Thông số khớp chuẩn UNDERLAB

Qua kiểm tra các quặng hiện có (`tile_ore_iron`, `tile_ore_sulfur`, `tile_ore_mg`, `tile_ore_kcl`, `item_ore_*`, `icon_ore_*`, `fx_block_break`, `tile_crack_crystal`):
- **Kiến trúc Tile quặng:** Các tile quặng của Underlab là **tile 128×128 hoàn chỉnh** ghép liền mạch trên nền đất `tile_dirt_1.png` (không dùng overlay tách riêng). Do đó 4 biến thể `Tile_IceOre_01..04.png` được vẽ và ghép trực tiếp trên nền `tile_dirt_1.png` để nối seamless 4 phía trong Tilemap.
- **Quy ước Import tự động (`ArtImportPostprocessor` + `asset_manifest.csv`):**
  - `Texture Type`: `Sprite (2D and UI)`
  - `Filter Mode`: `Point` (riêng bộ Ice Ore mới, giữ nguyên asset cũ)
  - `Compression`: `None` (`Uncompressed`)
  - `Mip Maps`: `False`
  - `Wrap Mode`: `Clamp`
  - `Alpha Is Transparency`: `True`
  - `Pixels Per Unit`: `128` cho toàn bộ Tile / Pickup / VFX (khớp 100% quặng hiện có); `100` cho UI Icon (`Icon_Ice`, `Icon_Water`, khớp `icon_ore_*`).
  - `Pivot`: `Center (0.5, 0.5)` cho toàn bộ bộ asset.

---

## 2. Danh sách Asset mới đã tạo (12 PNG)

| Art ID (dùng với `ArtDatabase` / `ArtSprite` / `ArtFx`) | Đường dẫn file | Loại | Kích thước (px) | Frames | FPS | PPU | Pivot | Ghi chú |
|---|---|---|---:|---:|---:|---:|---|---|
| `Tile_IceOre_01` | `Assets/_Game/Art/tile/Tile_IceOre_01.png` | Tile | 128×128 | 1 | 0 | 128 | Center (0.5, 0.5) | Biến thể 1: cụm 3 tinh thể băng đứng trên nền đất |
| `Tile_IceOre_02` | `Assets/_Game/Art/tile/Tile_IceOre_02.png` | Tile | 128×128 | 1 | 0 | 128 | Center (0.5, 0.5) | Biến thể 2: mạch tinh thể băng xiên 45° |
| `Tile_IceOre_03` | `Assets/_Game/Art/tile/Tile_IceOre_03.png` | Tile | 128×128 | 1 | 0 | 128 | Center (0.5, 0.5) | Biến thể 3: cụm 4 tinh thể băng xòe ngang |
| `Tile_IceOre_04` | `Assets/_Game/Art/tile/Tile_IceOre_04.png` | Tile | 128×128 | 1 | 0 | 128 | Center (0.5, 0.5) | Biến thể 4: cụm tinh thể đôi kèm mảnh băng nhỏ |
| `Resource_Ice_Pickup` | `Assets/_Game/Art/item/Resource_Ice_Pickup.png` | Pickup | 64×64 | 1 | 0 | 128 | Center (0.5, 0.5) | Cụm băng rơi ra khi phá tile, cùng kích thước `item_ore_*` |
| `Icon_Ice` | `Assets/_Game/Art/icon/Icon_Ice.png` | Icon (HUD) | 128×128 | 1 | 0 | 100 | Center (0.5, 0.5) | Icon quặng Băng trong túi thợ mỏ (chưa đưa về Base) |
| `Icon_Water` | `Assets/_Game/Art/icon/Icon_Water.png` | Icon (HUD) | 128×128 | 1 | 0 | 100 | Center (0.5, 0.5) | Icon tài nguyên nước H2O trong kho Base (khớp size `icon_ore_*`) |
| `VFX_Ice_Break` | `Assets/_Game/Art/fx/VFX_Ice_Break.png` | VFX (Strip) | 1152×192 (6× 192×192) | 6 | 20 | 128 | Center (0.5, 0.5) | Vỡ khối băng: mảnh băng + sương lạnh (khớp `fx_block_break`) |
| `VFX_Ice_MiningParticles` | `Assets/_Game/Art/fx/VFX_Ice_MiningParticles.png` | VFX (Strip) | 576×96 (6× 96×96) | 6 | 20 | 128 | Center (0.5, 0.5) | Tia & vụn băng bắn ra ở mũi khoan (khớp `fx_drill_spark`) |
| `VFX_Ice_Shards` | `Assets/_Game/Art/fx/VFX_Ice_Shards.png` | VFX (Strip) | 768×128 (6× 128×128) | 6 | 18 | 128 | Center (0.5, 0.5) | Các mảnh tinh thể băng văng xoay tròn |
| `VFX_Ice_Sparkle` | `Assets/_Game/Art/fx/VFX_Ice_Sparkle.png` | VFX (Strip) | 384×64 (6× 64×64) | 6 | 12 | 128 | Center (0.5, 0.5) | Ánh sáng lấp lánh tinh thể băng (idle / deposit) |
| `Anim_Ice_Melting` | `Assets/_Game/Art/fx/Anim_Ice_Melting.png` | VFX (Strip) | 1024×128 (8× 128×128) | 8 | 12 | 128 | Center (0.5, 0.5) | Khối băng tan thành giọt nước H2O tự động khi gửi về Base |

---

## 3. Asset tái sử dụng (không tạo trùng lặp)
- **Crack Overlay:** Tái sử dụng `Assets/_Game/Art/tile/tile_crack_crystal.png` (`tile_crack_crystal` — 4 frame × 128×128, vết nứt tinh thể phát sáng xanh cyan nền trong suốt, đã có sẵn trong `asset_manifest.csv`).
- **ChemistryLab UI Water Icon:** Giữ nguyên `Assets/Art/ChemistryLab/Resources/Resource_Water.png` (32×32) và `Assets/Art/ChemistryLab/Resources/Container_Water.png` (64×96) trong UI Phòng Thí Nghiệm; `Icon_Water.png` (128×128) mới tạo dành cho HUD chính & kho Base theo chuẩn `Assets/_Game/Art/icon/`.
- **Asset còn là placeholder:** **Không có** — toàn bộ 12 PNG đều là asset hoàn chỉnh, nền trong suốt sạch (trừ 4 tile nền đất), đã đối chiếu trực quan cạnh Sắt, Lưu huỳnh, Magie và KCl.

---

## 4. Bước kích hoạt trong Unity cho Codex / User
1. Trong Unity Editor (`d:\Game\LapTrinhGame`), chạy menu **`Underlab ▸ Art ▸ Rebuild Art Database + Report`** để sinh tự động 4 Tile asset (`Assets/_Game/Art/_GeneratedTiles/Tile_IceOre_01..04.asset`) và cập nhật `ArtDatabase.asset`.
2. Codex có thể tham chiếu trực tiếp qua art id (`Tile_IceOre_01..04`, `Resource_Ice_Pickup`, `Icon_Ice`, `Icon_Water`, `VFX_Ice_Break`, `VFX_Ice_MiningParticles`, `VFX_Ice_Shards`, `VFX_Ice_Sparkle`, `Anim_Ice_Melting`, `tile_crack_crystal`).
