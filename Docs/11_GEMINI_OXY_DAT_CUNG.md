# Prompt Gemini — Oxy, đất cứng, khí độc

> Dành cho người gen ảnh. Không cần Unity, không cần git.
> Game **đã chạy được với hình tạm** cho tất cả id dưới đây. Ảnh mới chỉ cần đúng tên là tự thay, không phải sửa code.

## Cách làm

1. Mỗi lần gen **1 asset**. Copy khối STYLE rồi dán khối prompt của asset ngay bên dưới.
2. Đính kèm ảnh ở cột **Đính kèm** (lấy trong `Assets/_Game/Art/...`) để giữ đúng nét và màu.
3. Gen 2–3 bản, chọn 1, lưu thành `04_AI_Candidates/<id>/chon.png` (PNG gốc, không cắt, không đổi kích thước).
4. Giao lại cho người code chạy:
   `python Tools/import_ai_batch.py <đường dẫn 04_AI_Candidates> --ids <id> ... --preview <thư mục>` để xem trước, bỏ `--preview` để đưa vào game.

**Ba lỗi hay gặp:**
- Sai số ô: gõ lại *"redo, exactly N equal cells in a CxR grid, nothing crosses cell borders"*.
- Nền không phẳng: *"background must be flat pure #FF00FF, no gradient, no shadow"*.
- Tile bị lộ đường nối: *"make all four edges wrap seamlessly"*.

## Bảng việc

| ✔ | Ưu tiên | id | Lưới (cột x hàng) | Đính kèm |
|---|---|---|---|---|
| [ ] | 1 | `tile_hard_1` | 1 ảnh vuông | `tile/tile_dirt_1.png` |
| [ ] | 1 | `tile_hard_2` | 1 ảnh vuông | `tile/tile_dirt_2.png` |
| [ ] | 1 | `tile_hard_3` | 1 ảnh vuông | `tile/tile_dirt_3.png` |
| [ ] | 1 | `tile_crack_stone` | 2x2 | `tile/tile_crack.png` |
| [ ] | 1 | `tile_crack_crystal` | 2x2 | `tile/tile_crack.png` |
| [ ] | 1 | `tile_crack_hard` | 2x2 | `tile/tile_crack.png` |
| [ ] | 1 | `fx_break_stone` | 3x2 | `fx/fx_block_break.png`, `tile/tile_dirt_2.png` |
| [ ] | 1 | `fx_break_crystal` | 3x2 | `fx/fx_block_break.png`, `tile/tile_dirt_3.png` |
| [ ] | 1 | `fx_break_hard` | 3x2 | `fx/fx_block_break.png`, `tile_hard_2` đã chọn |
| [ ] | 1 | `icon_oxygen` | 1 ảnh | `icon/icon_up_jetpack.png` |
| [ ] | 1 | `icon_hp` | 1 ảnh | `icon/icon_up_jetpack.png` |
| [ ] | 2 | `char_player_choke` | 2x2 | `char/char_player_idle.png` |
| [ ] | 2 | `tile_gas_2` | 1 ảnh vuông | `tile/tile_dirt_2.png` |
| [ ] | 2 | `tile_gas_3` | 1 ảnh vuông | `tile/tile_dirt_3.png` |
| [ ] | 2 | `fx_gas_burst` | 4x2 | `fx/fx_explosion.png` |
| [ ] | 2 | `fx_drill_denied` | 2x2 | `fx/fx_drill_spark.png` |
| [ ] | 2 | `icon_up_oxygen` | 1 ảnh | `icon/icon_up_jetpack.png`, `icon_oxygen` đã chọn |

`ui_low_oxygen` (viền ngạt thở toàn màn hình) **không cần gen**: đã vẽ bằng code vì cần độ trong suốt mềm mà Gemini không xuất được.

## STYLE (dán đầu mọi prompt)

```
STYLE: 2D hand-painted game asset for an original sci-fi underground mining game on an alien planet.
Clean bold dark outlines, soft cel shading, painterly texture, readable when shown very small.
Palette: deep indigo and violet shadows, teal/cyan tech glow, rust-orange metal, earthy soil.
Light from top-left. Flat orthographic side view. No text, no watermark, no frame, no ground shadow.
Match the line weight, texture and palette of the attached reference image.
```

Với mọi ảnh **không phải tile đất**, dán thêm:

```
Background: flat solid pure magenta #FF00FF, no gradient. Do not use magenta or hot pink inside the artwork.
```

---

## A. Các loại đất cứng

Người chơi phải nhận ra "đá này đào lâu" trước khi khoan. Ba tile phải **khác hẳn đất cùng tầng** về cả màu lẫn hình khối.

### `tile_hard_1` — granit tầng 1 (nằm giữa đất cam mềm)
```
Seamless tileable square texture, 1:1: compact blue-grey granite. Large tightly packed angular slabs
with thin dark seams and pale chipped edges. Looks heavy and solid, clearly much harder than the attached
loose orange soil. Fills the square edge to edge, all four edges wrap seamlessly, uniform lighting.
```

### `tile_hard_2` — bazan tầng 2
```
Seamless tileable square texture, 1:1: near-black basalt made of dense vertical hexagonal columns seen from
the side, cold steel-blue highlights on the column edges. Clearly darker and denser than the attached purple-brown rock.
Fills the square edge to edge, all four edges wrap seamlessly, uniform lighting.
```

### `tile_hard_3` — obsidian tầng 3
```
Seamless tileable square texture, 1:1: glossy black obsidian with big razor-sharp glassy facets, thin cyan and
violet reflections on the facet edges. Clearly harder and shinier than the attached purple stone.
Fills the square edge to edge, all four edges wrap seamlessly, uniform lighting.
```

---

## B. Vết nứt khi đang đào

Lưới **2x2**, đọc trái sang phải rồi xuống dưới, nứt tăng dần. Chỉ vẽ vết nứt, **không vẽ đất**.

### `tile_crack_stone`
```
Sprite sheet, exactly 4 equal square cells in a 2x2 grid: overlay of cracks only, no rock.
Straight angular dark charcoal fracture lines that split into flat plates with right-angle corners.
Cell 1: one hairline. Cell 2: two crossing lines. Cell 3: network of plates. Cell 4: fully shattered, reaching every edge.
Same centre in every cell, nothing crosses cell borders.
```

### `tile_crack_crystal`
```
Sprite sheet, exactly 4 equal square cells in a 2x2 grid: overlay of cracks only, no rock.
Broken-glass pattern: thin bright cyan-white lines radiating from one impact point, with faint concentric arcs.
Cell 1: small star. Cell 2: longer rays. Cell 3: rays plus arcs. Cell 4: whole cell shattered like glass.
Same impact point in every cell, nothing crosses cell borders.
```

### `tile_crack_hard`
```
Sprite sheet, exactly 4 equal square cells in a 2x2 grid: overlay of cracks only, no rock.
Very few but deep wide cracks, glowing hot orange inside with dark scorched edges, as if heated by a drill.
Cell 1: a small scorched dent. Cell 2: one short glowing crack. Cell 3: two deep cracks. Cell 4: three wide glowing cracks meeting in the centre.
Same centre in every cell, nothing crosses cell borders.
```

---

## C. Cách vỡ của từng loại đất

Lưới **3x2**, 6 frame. Đất mềm (`fx_block_break`, đã có) là bụi tròn. Ba loại dưới phải **khác hình khối**, không chỉ khác màu.

| id | Hình khối | Bụi | Điểm nhấn |
|---|---|---|---|
| `fx_block_break` (đã có) | cục đất tròn | nhiều, nâu | — |
| `fx_break_stone` | phiến dẹt góc cạnh | ít, xám tím | — |
| `fx_break_crystal` | mảnh nhọn dài | không | lấp lánh cyan |
| `fx_break_hard` | khối to, nặng, rơi thẳng | khói xám dày | tia lửa cam |

### `fx_break_stone`
```
VFX sprite sheet, exactly 6 equal cells in a 3x2 grid, effect centred in each cell, nothing crosses cell borders.
A block of purple-grey rock breaks into flat angular slabs that split apart and tumble, with only a thin puff of dust.
Frame 1 first split, frames 2-3 biggest burst, frames 4-5 slabs falling, frame 6 last few chips.
```

### `fx_break_crystal`
```
VFX sprite sheet, exactly 6 equal cells in a 3x2 grid, effect centred in each cell, nothing crosses cell borders.
A crystal block explodes into long sharp violet-blue shards flying outward in a star shape, with small cyan-white sparkles. No dust, no smoke.
Frame 1 bright flash, frames 2-3 biggest star of shards, frames 4-5 shards thin out, frame 6 a few sparkles.
```

### `fx_break_hard`
```
VFX sprite sheet, exactly 6 equal cells in a 3x2 grid, effect centred in each cell, nothing crosses cell borders.
A very hard dark boulder finally cracks: three or four big heavy chunks with glowing orange broken faces drop straight down,
orange sparks shoot out, thick dark grey smoke rises.
Frame 1 glowing crack, frames 2-3 chunks separate with sparks, frames 4-5 chunks drop and smoke grows, frame 6 fading smoke.
```

### `fx_drill_denied` — mũi khoan chưa đủ cấp
```
VFX sprite sheet, exactly 4 equal square cells in a 2x2 grid, effect centred, nothing crosses cell borders.
Drill tip bouncing off unbreakable rock: sharp white-yellow metal sparks spraying backwards to the LEFT and a small impact ring.
No rock debris. Frame 1 flash, frame 2 biggest spray, frame 3 spray fading, frame 4 two last sparks.
```

---

## D. Thiếu oxy

### `icon_oxygen`
```
Flat game UI icon, 1:1, centred: a small teal oxygen tank with a rust-orange valve on top and one light highlight stripe.
Thick dark indigo #1E1B3A outline, colours only #3FE0D0 #E07A3F #BFFFF6. Must be readable at 32 pixels. No letters.
```

### `icon_hp`
```
Flat game UI icon, 1:1, centred: a miner's health symbol, a red heart with a white medical cross, small metal rivets on the rim.
Thick dark indigo #1E1B3A outline. Must be readable at 32 pixels. No letters.
```

### `icon_up_oxygen`
```
Flat game UI icon, 1:1: the SAME oxygen tank as the attached icon, shifted slightly left, with a round yellow #F2D35B badge
containing a dark up arrow in the lower right corner, exactly like the badge on the attached jetpack icon. Thick dark indigo outline.
```

### `char_player_choke` — nhân vật ngạt thở (hiện khi đứng yên lúc hết oxy)
```
Sprite sheet, exactly 4 equal square cells in a 2x2 grid: the SAME character as the attached image
(same suit, proportions, colours, drill), side view FACING RIGHT, feet on the same baseline in every cell.
Suffocating loop: one hand grabs the neck of the helmet, body hunches forward, the drill hangs down,
the cyan visor turns dim and flickers red. Frame 1 grab, frame 2 hunch, frame 3 deepest hunch, frame 4 halfway back.
```

---

## E. Túi khí độc (từ tầng 2 trở xuống)

Phải **hơi khó thấy**: người chơi tinh mắt sẽ né được, người vội thì trúng.

### `tile_gas_2` và `tile_gas_3`
```
Edit the attached tile: keep the same rock, colours and edges so it still tiles with the original.
Add a few thin cracks in the middle with a faint sickly green glow and two or three tiny bubbles seeping out.
Subtle: the green covers less than 15 percent of the tile. 1:1, all four edges unchanged.
```

### `fx_gas_burst`
```
VFX sprite sheet, exactly 8 equal square cells in a 4x2 grid, effect centred in each cell, nothing crosses cell borders.
A pressurised pocket of toxic gas bursts: a bright yellow-green jet, then a rolling green cloud that expands and thins out.
Frame 1 small jet, frames 2-4 cloud grows to full size, frames 5-7 cloud breaks up, frame 8 faint wisps. Solid painted shapes, no soft transparency.
```

---

## F. Để sau — băng H₂O và vàng (25/11 đã chốt: TẠM CHƯA LÀM, đừng gen)

| id | Prompt (dán sau STYLE) |
|---|---|
| `tile_ore_ice` | Edit the attached `tile_dirt_2`: same rock and edges, embed a cluster of pale blue translucent ice crystals in the centre. 1:1. |
| `tile_ore_gold` | Edit the attached `tile_dirt_3`: same rock and edges, embed thick shiny gold nuggets and veins in the centre, clearly warmer and more metallic than yellow sulfur. 1:1. |
| `item_ore_ice` | One chunky pale blue ice chunk, small game pickup, centred. (nền magenta) |
| `item_ore_gold` | One heavy shiny gold nugget, small game pickup, centred. (nền magenta) |
| `icon_ore_ice` / `icon_ore_gold` | Flat UI icon of the same chunk, thick dark indigo outline, readable at 32 pixels. (nền magenta) |
