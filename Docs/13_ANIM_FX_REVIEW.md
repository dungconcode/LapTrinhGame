# 13 — Xem & chọn: animation + effect (nhánh `a/skeleton-runtime`)

Tài liệu cho cả nhóm: nhánh này làm được gì, cách xem nhanh, và **những chỗ cần mọi người chọn**.
Đánh dấu `[x]` vào lựa chọn của bạn rồi commit/nhắn lại là được.

---

## 1. Xem nhanh (không cần chơi chờ quái)

1. `git fetch` → `git checkout a/skeleton-runtime` → mở Unity.
2. Menu **Underlab → Art → Open Monster Showcase Scene** (scene `Assets/_Game/Scenes/Test_MonsterShowcase.unity`) → bấm **Play**.
3. Xem ở tab **Scene** (lăn chuột để zoom, giữ chuột giữa để kéo), vì scene rộng.

Bố cục từ trên xuống:

| Hàng | Nội dung |
|---|---|
| **EFFECT** (2 hàng) | 21 effect tự phát lặp, có tên dưới mỗi ô. Ô cuối: con sói bị bắn liên tục để xem nháy trắng |
| **NHÂN VẬT xương runtime** | 13 anim player, chạy bằng rig xương ngay trong game |
| **NHÂN VẬT frame bake** | Cùng 13 anim đó, nhưng là ảnh frame bake sẵn (để so sánh) |
| **Quái** | Sói, quái tầm xa, quái bay, boss: walk/fly, attack, hurt, death |

Phím: **P** dừng/chạy · **1/2/3** tốc độ · **F** lật hướng · **←/→** xem từng frame khi dừng ·
**chuột trái** thả effect tại con trỏ · **Tab** đổi effect · **Space** thả tất cả.

Muốn xem trong gameplay thật: mở scene Game, bấm Play. Effect đã nối vào bắn, chém, khoan, phá block, nhảy/tiếp đất.

---

## 2. Animation

### 2.1 Nhân vật: chọn 1 cách
So sánh 2 hàng NHÂN VẬT trong scene.

- [ ] **A. Rig xương runtime** (đang bật trong game). Mượt, có hoà trộn giữa các anim, tay/balo đung đưa theo vật lý,
      lửa jetpack bám đúng vị trí. Chạy (walk) dùng rig nhìn ngang 1/2, còn lại rig 3/4.
- [ ] **B. Frame bake**. Đơn giản, nhẹ, nhưng chuyển anim bị giật, không có đung đưa.

> Gợi ý: **A** (chỉ có 1 nhân vật nên không lo hiệu năng).

### 2.2 Quái: đã dùng frame bake từ rig Spine
3 bộ Spine trong Drive (sói, quái tầm xa, quái bay) đã được bake thành frame 256×256 và thay ảnh cũ.
Dùng frame cho quái vì có thể có hàng chục con cùng lúc. File gốc: `ArtSource/_drive_monsters/`,
script bake: `Tools/spine_bake_monsters.py`. Ảnh quái cũ được backup ở `ArtSource/_drive_monsters/_old_enemy_art/`.

| Quái | walk/fly | attack | hurt | death |
|---|---|---|---|---|
| Sói (`enemy_melee`) | run | attack2 | hit | death |
| Tầm xa (`enemy_ranged`) | walk | ⚠ **tạm dùng hit** | hit | defeat |
| Bay (`enemy_flying`) | fly | ⚠ **tạm dùng fly** | hit | die |

- [ ] Đồng ý dùng frame bake cho quái
- [ ] Muốn quay lại ảnh quái cũ (con nào: ______)

**Cần người làm Spine bổ sung** (rồi chạy lại `python Tools/spine_bake_monsters.py`):
- [ ] Quái tầm xa: anim **attack** (bắn/phun)
- [ ] Quái bay: anim **attack/dive** (lao xuống)
- [ ] Cả 3 con: anim **idle** (đứng chờ)

---

## 3. Effect: giữ / giảm / bỏ

Mỗi dòng đánh dấu một ô. Muốn chỉnh thì ghi rõ "to hơn", "ít hạt hơn", "nhanh hơn" vào cột ghi chú.

| Effect | Khi nào | Giữ | Giảm | Bỏ | Ghi chú |
|---|---|:-:|:-:|:-:|---|
| Nháy trắng | Quái trúng đạn | [ ] | [ ] | [ ] | |
| Hạt trúng đạn thường / axit / lửa / băng | Đạn trúng quái, mỗi loại đạn một kiểu | [ ] | [ ] | [ ] | |
| Vệt đạn màu | Đạn bay | [ ] | [ ] | [ ] | |
| Chớp nòng + tia lửa | Pháo bắn | [ ] | [ ] | [ ] | |
| Bung lõi cyan + mảnh vỏ | Quái chết | [ ] | [ ] | [ ] | |
| **Xác tan rã** (bừng cyan, tan từ đầu xuống, tàn bay lên, đốm linh hồn) | Sau anim chết | [ ] | [ ] | [ ] | |
| Boss chết + tan rã to | Boss chết | [ ] | [ ] | [ ] | |
| Vệt chém | Sói cắn / quái bay vồ | [ ] | [ ] | [ ] | |
| Phun axit ở miệng + axit toé | Quái tầm xa bắn / trúng base | [ ] | [ ] | [ ] | |
| Pha lê tím + vỡ | Boss bắn / trúng base | [ ] | [ ] | [ ] | |
| Vòng hạt tím | Boss triệu hồi | [ ] | [ ] | [ ] | |
| Bụi + rung khi lao | Boss lao húc | [ ] | [ ] | [ ] | |
| Mảnh kính văng | Quái đánh trúng kính base | [ ] | [ ] | [ ] | |
| Tia lửa + bụi màu đất | Khoan | [ ] | [ ] | [ ] | |
| Mảnh vụn rơi (quặng thêm lấp lánh) | Phá block | [ ] | [ ] | [ ] | |
| Bụi tiếp đất / cất cánh / bụi chân | Player | [ ] | [ ] | [ ] | |
| **Rung màn hình** | Nhiều chỗ | [ ] | [ ] | [ ] | |
| **Khựng hình** (hitstop) | Giết quái (0.035s), boss (0.12s) | [ ] | [ ] | [ ] | |

Kế hoạch đầy đủ (các effect P1/P2 chưa làm như sương khí độc, viền đỏ thiếu O2, tia báo trước của boss):
[12_EFFECTS_PLAN.md](12_EFFECTS_PLAN.md).

---

## 4. Ghi chú kỹ thuật

- Toàn bộ effect nằm ở `Scripts/Art/Fx.cs` (API `Fx.*`), `CorpseDissolve.cs` (xác tan rã), `HitFlash.cs`.
  Hạt dựng bằng code, mỗi loại 1 ParticleSystem dùng chung, không tạo object mỗi lần → nhẹ.
- **File phần Defense (Dev B) có sửa**, mỗi chỗ chỉ thêm vài dòng gọi `Fx.*`, không đổi logic:
  `Defense/Enemy.cs`, `Defense/Projectile.cs`, `Defense/Turret.cs`, `Defense/BaseHealth.cs`.
  Nếu đang sửa các file này ở nhánh khác thì merge cẩn thận.
- Màu, số hạt, độ rung chỉnh trong `Fx.cs` (các hàm `EnemyHit`, `EnemyDeath`, `Muzzle`…).
  Tốc độ tan xác: `hold` / `length` ở đầu `CorpseDissolve.cs`.
- Rig xương nhân vật: xem [11_SPINE_RUNTIME_BRIEF.md](11_SPINE_RUNTIME_BRIEF.md) và mục 5 của [10_HANDOFF.md](10_HANDOFF.md).
