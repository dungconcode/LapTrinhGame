# Kế hoạch hiệu ứng (VFX + game feel) — UNDERLAB

> Mục tiêu: đánh trúng thấy "đã tay", đào thấy "nặng", xuống sâu thấy "nguy hiểm". Làm theo thứ tự ưu tiên, mỗi mục nhỏ, test được ngay.

## 1. Nguyên tắc kỹ thuật
| Loại hiệu ứng | Làm bằng | Vì sao |
|---|---|---|
| Lửa, khói, bụi, tia lửa, mảnh vỡ, hạt lơ lửng | **ParticleSystem tạo bằng code** (giống `JetpackFlame`) | Mượt, ngẫu nhiên, không giật frame; không cần prefab |
| Nổ, trúng đạn kiểu hoạt hình | **Frame `fx_*` sẵn có** qua `ArtFx.Spawn` + thêm hạt phụ | Giữ phong cách vẽ tay |
| Nháy trắng khi trúng đòn, tan biến khi chết, phát sáng | **Shader/Material** (1 shader Sprite có `_Flash`, `_Dissolve`) | Rẻ, áp cho mọi quái/nhân vật |
| Rung màn hình, khựng hình (hitstop), zoom nhẹ | **Camera + Time** (`CameraFollow` đã có) | Game feel lớn nhất với ít công nhất |
| Ánh sáng lò, quặng, mắt quái, đạn | **URP 2D Light2D** | Hợp nền tối dưới lòng đất |

Kiến trúc đề xuất (namespace `Underlab.Fx`, thư mục `Scripts/Fx/`):
- `FxConfig` (ScriptableObject ở `Data/Fx/`): màu theo đạn/quặng, số hạt, cường độ rung, thời gian khựng.
- `Fx` (static API): `Fx.Burst(FxKind, pos, color)`, `Fx.Shake(strength)`, `Fx.HitStop(seconds)`, `Fx.Flash(renderer)`.
- `FxPool`: pool ParticleSystem theo loại, dựng 1 lần lúc vào scene (không cấp phát mỗi frame).
- GameEvents **chưa có** sự kiện quái trúng đòn / quái chết / phá block. Cách nối: gọi `Fx.*` ngay trong `Enemy.cs`, `Drill`, `BlockBreaker` (Enemy thuộc Dev B → báo Dev B hoặc nhờ người dùng đồng ý), **không sửa `Scripts/Core/`**.

## 2. Danh sách theo ưu tiên

### P0 — Cảm giác đánh trúng (làm trước, ~1 buổi)
1. **Nháy trắng khi quái trúng đòn** 0.06 s + đẩy lùi nhẹ.
2. **Khựng hình (hitstop)** 0.03–0.05 s khi giết quái / đạn đặc biệt trúng.
3. **Rung màn hình** nhỏ khi pháo bắn, vừa khi base bị đánh, lớn khi boss xuất hiện / nổ bom.
4. **Quái chết**: bung hạt màu cyan (trùng màu vệt sáng trên thân quái mới) + xác mờ dần / tan biến (dissolve).
5. **Vệt đạn** (`TrailRenderer`) theo màu đạn: thường vàng, axit xanh lá, lửa cam, băng xanh lơ.
6. **Trúng đạn theo loại**: giữ `fx_hit_*` + hạt phụ — axit bắn giọt, lửa bùng tàn lửa, băng văng mảnh tinh thể.

### P1 — Đào mỏ & di chuyển (~1 buổi)
7. **Mũi khoan**: tia lửa hạt (thay frame `fx_drill_spark`) + bụi đất cùng màu tile đang khoan.
8. **Phá block**: mảnh vụn rơi có trọng lực, màu lấy từ tile; quặng thì thêm lấp lánh.
9. **Nhặt quặng**: quặng bay hút về người + chớp sáng nhỏ; về base: dòng quặng bay vào kho (`fx_deposit`).
10. **Bụi chân**: khi chạy, khi tiếp đất (mạnh theo tốc độ rơi), khi cất cánh jetpack.
11. **Khói jetpack** mờ phía sau lửa (đã có lửa particle).

### P1 — Base & phòng thủ
12. Chớp lửa đầu nòng pháo + vỏ đạn văng; giật nòng.
13. Lò phản ứng: Light2D sáng theo nhiệt; quá nhiệt → hơi nước + nháy đỏ.
14. Khiên: bong bóng gợn sáng khi bị đánh trúng.
15. Cảnh báo wave: viền màn hình đỏ nhấp nháy + chữ rung.

### P2 — Không khí & môi trường
16. Hạt bụi lơ lửng dưới lòng đất; càng sâu càng nhiều tàn lửa (khớp bảng nhiệt độ).
17. Túi khí độc: sương xanh lá + bọt khí.
18. Oxy thấp: viền tối + nhịp tim (âm thanh) + màn hình hơi mờ.
19. Đổi tông màu theo tầng (nông/giữa/sâu).

### P2 — Boss
20. Báo trước đòn (vùng đỏ dưới đất), cổng triệu hồi quái, chết nổ lớn nhiều đợt.

## 3. Ghi chú quái mới (rig Spine)
- 3 quái mới đã bake ra frame bằng `Tools/spine_bake_monsters.py` (ảnh cũ lưu ở `ArtSource/_drive_monsters/_old_enemy_art`).
- Sói (cận chiến) có sẵn vệt chém `slash` + tia `hit (1-4)` trong anim `attack2` → đã nằm trong frame, chỉ cần thêm rung + hạt.
- **Thiếu anim**: quái tầm xa chưa có anim bắn/phun (đang tạm dùng `hit`), quái bay chưa có anim lao xuống (đang dùng `fly`), cả 3 chưa có `idle`. Nên nhờ bạn làm rig bổ sung: `attack` cho quái tầm xa, `dive`/`attack` cho quái bay.
- Hiệu ứng nên khớp màu cyan phát sáng trên thân quái: hạt chết cyan, Light2D nhỏ ở mắt/lõi.

## 4. Đã làm (14/12/2026)
- `Scripts/Art/Fx.cs` (+ `HitFlash.cs`, `FxRunner.cs`): 6 loại hạt (Spark, Chip, Dust, Glow, Ember, Drop), mỗi loại 1 ParticleSystem phát bằng `Emit`; `Fx.Shake`, `Fx.HitStop`, `Fx.Flash`.
- Đã nối: quái trúng đạn (nháy trắng + hạt theo loại đạn), quái/boss chết (bung cyan + mảnh vụn + rung + khựng hình), vệt đạn theo màu, chớp nòng pháo, kính base vỡ, tia khoan + bụi theo màu tầng đất, phá block (mảnh vụn; quặng thêm lấp lánh), bụi tiếp đất / cất cánh / bụi chân khi chạy.
- File đã sửa ngoài phần Dev A: `Defense/Enemy.cs`, `Defense/Projectile.cs`, `Defense/Turret.cs`, `Defense/BaseHealth.cs` (mỗi chỗ chỉ thêm 1–2 dòng gọi `Fx.*`).
- Xem thử: scene `Test_MonsterShowcase` (menu Underlab/Art/Open Monster Showcase Scene) → chuột trái thả effect, Tab đổi effect, Space thả tất cả.
- Quái tấn công: sói cắn / quái bay vồ (`Fx.EnemyBite`), quái tầm xa phun axit (`EnemySpit`) + axit trúng base (`AcidSplash`), boss bắn pha lê (`BossShot`/`CrystalShatter`), triệu hồi (`Summon`), lao húc có bụi + rung.
