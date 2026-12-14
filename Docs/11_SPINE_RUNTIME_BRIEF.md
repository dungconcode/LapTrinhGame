# Brief: Runtime xương (Spine-like) cho nhân vật Player — chuyển anim mượt + chuyển động sống động

> Giao cho AI agent (Antigravity / Gemini). Đọc `AGENTS.md` + `Docs/10_HANDOFF.md` trước. Trả lời/comment tiếng Việt.

## 1. Vấn đề
Player hiện dùng **dải frame PNG bake sẵn** (`Assets/_Game/Art/char/char_player_*.png`, 4–12 frame, 8–32 fps) phát qua `ArtSprite`.
Đổi anim = nhảy hình → giật, cứng. Cross-fade alpha (`PlayerJuice` "Ghost") chỉ che bớt.

## 2. Mục tiêu
Chạy **xương trực tiếp trong Unity mỗi frame**, có:
1. **Trộn tư thế (pose blending)** khi đổi anim: mỗi xương nội suy local transform (rotation dùng `Mathf.LerpAngle`, x/y, scale) từ tư thế hiện tại sang anim mới trong 0.12–0.2 s (thời gian cấu hình được theo cặp anim).
2. **Chuyển động procedural** cộng thêm lên tư thế anim:
   - Tay trước/sau + balo: lò xo bậc 2 (spring-damper) theo **gia tốc/vận tốc** của Rigidbody2D: bay vọt lên → tay văng xuống/ra sau; giảm tốc/rơi → tay vung ra trước; bay ngang → thân nghiêng theo hướng.
   - Đầu trễ pha nhẹ so với thân; chân đung đưa theo quán tính khi bay.
   - Biên độ cấu hình trong ScriptableObject (không hard-code).
3. Giữ nguyên hành vi gameplay hiện tại (anim id, nhịp nhún cất cánh, khoan, lửa particle).

## 3. Nguồn dữ liệu (đã có)
| | Rig 3/4 (dùng cho mọi anim trừ chạy) | Rig 1/2 nhìn ngang (chỉ anim chạy) |
|---|---|---|
| Skeleton gốc | `ArtSource/spine_player/idle_34_animated.json` | `ArtSource/spine_side/move 12.json` |
| Anim bổ sung | `ArtSource/spine_player/player_anims.json` | `ArtSource/spine_side/side_anims.json` |
| Ảnh bộ phận | `ArtSource/spine_player/parts/*.png` | `ArtSource/spine_side/parts/*.png` |
| File đã gộp sẵn | `idle_34_animated_full.json` | `move 12_full.json` |

- Định dạng **Spine 3.8 JSON**. Anim bổ sung được sinh bởi `Tools/spine_author_anims.py` và `Tools/spine_author_side.py` (sửa ở đó rồi chạy lại, không sửa JSON tay).
- Nên dùng chung rig 3/4 cho cả chạy nếu được; rig 1/2 là tuỳ chọn (đổi rig = đổi bộ sprite, cần fade riêng).
- **Bản tham chiếu đúng toán**: `Tools/spine_bake.py` (Python, đã kiểm chứng bằng mắt). Port 1:1 sang C#:
  - `Bone.update` (inherit `normal` + `noRotationOrReflection`), `Skeleton.pose` (timeline rotate/translate/scale/shear, slot attachment, drawOrder, bezier curve `curve/c2/c3/c4`, `stepped`),
  - `apply_ik` (IK 2 xương, `bendPositive`), `apply_tc` (transform constraint, rotateMix),
  - region attachment (x, y, rotation, scale, width/height) + **weighted mesh** (`chest`, `hip`: vertices dạng `count, (boneIndex, x, y, weight)*`).
- Hệ toạ độ: 1 đơn vị Spine = `0.40 px` frame 256 px ứng với `world_w 1.1` ⇒ **1 đơn vị Spine ≈ 0.001719 ô Unity**. Gốc (0,0) của rig = chân nhân vật (pivot bottom-center hiện tại).

## 4. Kiến trúc đề xuất (namespace `Underlab.Player` hoặc `Underlab.Art`)
```
Scripts/Art/Skeleton/
  SpineData.cs        // parse JSON (JsonUtility không đủ → viết parser nhỏ hoặc dùng MiniJSON tự viết; KHÔNG thêm package)
  SkeletonPose.cs     // bones, IK, transform constraint, đánh giá timeline tại t
  SkeletonRenderer.cs // 1 SpriteRenderer / region slot, 1 MeshRenderer+Mesh động / mesh slot; sortingOrder theo draw order
  SkeletonAnimator.cs // Play(id, loop), CrossFade(id, dur), blend tư thế, speed, OnFinished
  ProceduralRig.cs    // lò xo tay/balo/đầu theo Rigidbody2D, cộng sau khi blend, trước IK
Data/Player/SkeletonConfig.asset  // map anim id game -> tên anim spine, thời gian fade, biên độ lò xo
```
- Ảnh bộ phận: copy vào `Assets/_Game/Art/char/rig_player/` (import Sprite, pivot center, PPU sao cho kích thước khớp hệ số ở mục 3). Material: `Sprites-Default` (URP 2D dùng `Sprite-Lit-Default` nếu cần ánh sáng).
- Map anim id game → anim spine (giữ id cũ để code không đổi):
  `char_player_idle→idle`, `walk→walk (hoặc run_strong rig 1/2)`, `carry→carry`, `jetpack→jetpack`, `fall→fall`, `takeoff→takeoff`, `land→land`, `stop→stop`, `drill→drill`, `drill_down→drill_down`, `drill_up→drill_up`, `hurt→hurt`, `death→death`.
- Bỏ các slot lửa `lua *` (lửa đã là particle `JetpackFlame`). Slot `drill` (máy khoan, ảnh `drill_a/drill_b`) giữ.

## 5. Tích hợp
- `PlayerController.UpdateAnimation` hiện gọi `art.Play("char_player_*")` + `art.Speed` + `art.SetFlipX`. Thay bằng `SkeletonAnimator` cùng API (`Play`, `Speed`, `SetFlipX` → scale.x = -1 ở root).
- `Drill.SetDrilling` gọi `playerArt.Play(animationId)` → đổi sang animator mới.
- `PlayerJuice` đang tạo object "Visual" chép sprite + squash/stretch + "Ghost" fade: **bỏ Ghost**, squash/stretch áp lên root của skeleton.
- `JetpackFlame.nozzle`: lấy vị trí thật của bone `bone3` (rig 3/4) thay cho offset cố định.
- `Enemy`/HUD không đụng. `ArtSprite` vẫn dùng cho mọi thứ khác.

## 6. Ràng buộc (bắt buộc)
- Unity **6000.0.44f1**, URP 2D, Input System. **Không thêm package** (không spine-unity).
- Tuân `AGENTS.md`: namespace `Underlab.*`, số liệu cân bằng trong ScriptableObject, comment tiếng Việt cho logic khó, không sửa `Scripts/Core/`.
- Git: làm trên nhánh mới `a/skeleton-runtime`. **Không commit** `Packages/manifest.json`, `Packages/packages-lock.json`, `ProjectSettings/McpUnitySettings.json` (máy này để skip-worktree), `Assets/Art/content/**`, file TMP Fallback font.
- Hiệu năng: 1 nhân vật, ~25 slot — không cấp phát GC mỗi frame (cache mảng, Mesh.SetVertices với List tái dùng).

## 7. Tiêu chí xong
1. Không lỗi compile; play mode không lỗi console.
2. Ảnh tĩnh từng anim khớp bản bake (`python Tools/spine_bake.py --rig 34 --preview <dir>`) — so cạnh nhau.
3. Chuyển idle→chạy→bay→rơi→nhún không thấy nhảy hình; cất cánh (nhịp nhún 0.1 s trong `PlayerController`) nối liền vào bay.
4. Khi bay: tay thay đổi trước/sau theo vận tốc lên/xuống; bay ngang thân nghiêng.
5. Flip trái/phải đúng; khoan 3 hướng hiện máy khoan đúng tay.
6. Viết ngắn vào `Docs/10_HANDOFF.md` cách dùng + chỗ chỉnh tham số.

## 8. Thứ tự làm gợi ý
1. Parser + SkeletonPose + render **tư thế setup** của rig 3/4 trong 1 scene test → so với ảnh bake.
2. Timeline + IK + transform constraint → phát `idle`, `walk`.
3. Blend + API giống ArtSprite → nối vào PlayerController/Drill/PlayerJuice.
4. ProceduralRig (lò xo) + config.
5. Dọn: bỏ Ghost, `JetpackFlame` theo bone, cập nhật docs.
