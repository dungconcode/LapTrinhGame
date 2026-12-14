using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Underlab.Art
{
    /// <summary>
    /// Scene xem nhanh anim + effect (không cần chơi chờ wave):
    ///  - Nhân vật: 1 hàng chạy XƯƠNG runtime (SkeletonAnimator), 1 hàng FRAME bake (ArtSprite) để so sánh.
    ///  - Quái/boss: mỗi hàng 1 loại, mỗi cột 1 anim.
    /// Phím: F lật hướng · 1/2/3 tốc độ 0.5x/1x/2x · P dừng/chạy · ←/→ từng frame khi dừng
    ///       Chuột trái: thả effect tại con trỏ · Tab: đổi effect · Space: thả tất cả effect 1 lượt
    /// </summary>
    public class ArtShowcase : MonoBehaviour
    {
        private class Row
        {
            public string label; public string[] ids; public float cell; public bool skeleton;
        }

        private static readonly string[] PlayerIds =
        {
            "char_player_idle", "char_player_walk", "char_player_carry", "char_player_stop", "char_player_takeoff",
            "char_player_jetpack", "char_player_fall", "char_player_land", "char_player_drill", "char_player_drill_down",
            "char_player_drill_up", "char_player_hurt", "char_player_death",
        };

        private readonly Row[] rows =
        {
            new Row { label = "NHÂN VẬT\nxương runtime", ids = PlayerIds, cell = 1.75f, skeleton = true },
            new Row { label = "NHÂN VẬT\nframe bake",    ids = PlayerIds, cell = 1.75f },
            new Row { label = "CẬN CHIẾN (sói)", ids = new[] { "enemy_melee_walk", "enemy_melee_attack", "enemy_melee_hurt", "enemy_melee_death" }, cell = 2.6f },
            new Row { label = "TẦM XA",          ids = new[] { "enemy_ranged_walk", "enemy_ranged_attack", "enemy_ranged_hurt", "enemy_ranged_death" }, cell = 2.6f },
            new Row { label = "BAY",             ids = new[] { "enemy_flying_fly", "enemy_flying_attack", "enemy_flying_hurt", "enemy_flying_death" }, cell = 2.6f },
            new Row { label = "BOSS",            ids = new[] { "boss_move", "boss_skill", "boss_idle", "boss_death" }, cell = 2.6f },
        };

        [SerializeField] private SkeletonConfig playerSkeleton;

        private readonly List<ArtSprite> sprites = new List<ArtSprite>();
        private readonly List<SkeletonAnimator> skeletons = new List<SkeletonAnimator>();
        private bool flip, paused;
        private float speed = 1f;
        private int fxIndex;
        private TextMesh fxLabel;
        private static Font font;
        private const float FxRowY = 3.2f;
        private const int FxPerRow = 10;
        private static float FxTop => FxRowY + ((Fx.Demos.Length) / FxPerRow) * 2.6f + 2.2f;
        private readonly List<Vector3> fxSlots = new List<Vector3>();
        private SpriteRenderer flashTarget;
        private float fxClock;

        private void Start()
        {
#if UNITY_EDITOR
            if (playerSkeleton == null)
                playerSkeleton = UnityEditor.AssetDatabase.LoadAssetAtPath<SkeletonConfig>("Assets/_Game/Data/Player/SkeletonConfig.asset");
#endif
            float y = 0f, width = 0f;
            foreach (var row in rows)
            {
                float h = row.cell;
                Label(row.label, new Vector3(-1.4f, y + h * 0.35f), 0.08f, TextAnchor.MiddleRight);
                for (int x = 0; x < row.ids.Length; x++)
                {
                    string id = row.ids[x];
                    var pos = new Vector3(x * row.cell, y, 0);
                    string info = row.skeleton ? SpawnSkeleton(id, pos) : SpawnFrames(id, pos, row.cell);
                    Label(id.Replace("enemy_", "").Replace("char_player_", "") + "\n" + info, pos + Vector3.down * 0.3f, 0.055f, TextAnchor.UpperCenter);
                }
                width = Mathf.Max(width, row.ids.Length * row.cell);
                y -= h + 0.5f;
            }

            // Hàng EFFECT (trên cùng): mỗi ô tự phát lại effect của nó
            Fx.HitStopEnabled = false;
            float fxCell = 2.2f;
            Label("EFFECT\n(tự lặp)", new Vector3(-1.4f, FxRowY + 0.3f), 0.08f, TextAnchor.MiddleRight);
            for (int i = 0; i < Fx.Demos.Length; i++)
            {
                // 10 ô mỗi hàng, hàng sau nằm phía trên
                var p = new Vector3((i % FxPerRow) * fxCell, FxRowY + (i / FxPerRow) * 2.6f, 0);
                fxSlots.Add(p);
                Label(Fx.Demos[i].name, p + Vector3.down * 0.9f, 0.055f, TextAnchor.UpperCenter);
            }
            // ô "quái trúng đòn": sprite quái thật để thấy nháy trắng
            int last = Fx.Demos.Length;
            var fp = new Vector3((last % FxPerRow) * fxCell, FxRowY + (last / FxPerRow) * 2.6f, 0);
            flashTarget = SpawnFramesSprite("enemy_melee_walk", fp + Vector3.down * 0.7f);
            Label("Quái trúng đòn\n(nháy trắng)", fp + Vector3.down * 0.9f, 0.055f, TextAnchor.UpperCenter);
            width = Mathf.Max(width, FxPerRow * fxCell);

            fxLabel = Label("", new Vector3(width * 0.5f, FxTop - 0.4f), 0.08f, TextAnchor.MiddleCenter);
            UpdateFxLabel();

            var cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.backgroundColor = new Color(0.16f, 0.15f, 0.2f);
                float left = -3.2f, right = width, top = FxTop, bottom = y;
                cam.transform.position = new Vector3((left + right) * 0.5f, (top + bottom) * 0.5f, -10);
                cam.orthographicSize = Mathf.Max((top - bottom) * 0.5f, (right - left) * 0.5f / Mathf.Max(0.1f, cam.aspect)) * 1.02f;
            }
        }

        private SpriteRenderer SpawnFramesSprite(string id, Vector3 pos)
        {
            var go = new GameObject(id + " (flash)");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            var art = go.AddComponent<ArtSprite>();
            art.Play(id, loop: true, restart: true);
            sprites.Add(art);
            return sr;
        }

        private void OnDestroy() => Fx.HitStopEnabled = true;

        /// <summary>Phát lần lượt từng ô effect, mỗi ô lặp lại ~1.6s/lần.</summary>
        private void TickFxRow()
        {
            if (paused) return;
            float prev = fxClock;
            fxClock += Time.deltaTime;
            const float period = 1.6f;
            int n = fxSlots.Count + 1;
            for (int i = 0; i < n; i++)
            {
                // effect xác tan rã dài hơn => lặp chậm hơn cho khỏi chồng xác
                float per = i < fxSlots.Count && Fx.Demos[i].name.Contains("tan") ? period * (Fx.Demos[i].name.StartsWith("Boss") ? 3f : 2f) : period;
                float at = i * period / n;   // lệch pha để không nổ cùng lúc
                if (Mathf.Repeat(prev - at, per) > Mathf.Repeat(fxClock - at, per))
                {
                    if (i < fxSlots.Count) Fx.Demos[i].play(fxSlots[i]);
                    else if (flashTarget != null)
                    {
                        Fx.Flash(flashTarget);
                        Fx.EnemyHit(flashTarget.transform.position + Vector3.up * 0.6f, 0, Vector3.left);
                    }
                }
            }
        }

        private string SpawnFrames(string id, Vector3 pos, float cell)
        {
            var go = new GameObject(id);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.AddComponent<SpriteRenderer>();
            var art = go.AddComponent<ArtSprite>();
            art.Play(id, loop: true, restart: true);
            var e = ArtDatabase.Get(id);
            float w = e != null && e.frames != null && e.frames.Length > 0 && e.frames[0] != null ? e.frames[0].bounds.size.x : 0f;
            if (w > cell) go.transform.localScale = Vector3.one * (cell * 0.95f / w);
            sprites.Add(art);
            return e != null ? $"{e.frames?.Length ?? 0}f @ {e.fps}fps" : "THIẾU ID";
        }

        private string SpawnSkeleton(string id, Vector3 pos)
        {
            if (playerSkeleton == null || playerSkeleton.skeletonJson == null) return "THIẾU SkeletonConfig";
            var go = new GameObject(id + " (xương)");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SkeletonRenderer>();
            sr.Configure(playerSkeleton.skeletonJson, playerSkeleton.partSprites, null, 10, 0);
            var anim = go.AddComponent<SkeletonAnimator>();
            anim.Configure(playerSkeleton, id);
            anim.Play(id, loop: true, restart: true);
            skeletons.Add(anim);
            return "xương";
        }

        private void Update()
        {
            TickFxRow();
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.fKey.wasPressedThisFrame)
                {
                    flip = !flip;
                    foreach (var s in sprites) s.SetFlipX(flip);
                    foreach (var s in skeletons) s.SetFlipX(flip);
                }
                if (k.digit1Key.wasPressedThisFrame) SetSpeed(0.5f);
                if (k.digit2Key.wasPressedThisFrame) SetSpeed(1f);
                if (k.digit3Key.wasPressedThisFrame) SetSpeed(2f);
                if (k.pKey.wasPressedThisFrame) { paused = !paused; Apply(); }
                if (paused && (k.rightArrowKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame))
                {
                    int d = k.rightArrowKey.wasPressedThisFrame ? 1 : -1;
                    foreach (var s in sprites) if (s.FrameCount > 0) s.SetFrame((s.Frame + d + s.FrameCount) % s.FrameCount);
                    foreach (var s in skeletons)
                        if (s.Duration > 0f) s.SetNormalizedTime(Mathf.Repeat(s.CurrentTime / s.Duration + d / 12f, 1f));
                }
                if (k.tabKey.wasPressedThisFrame) { fxIndex = (fxIndex + 1) % Fx.Demos.Length; UpdateFxLabel(); }
                if (k.spaceKey.wasPressedThisFrame)
                    for (int i = 0; i < Fx.Demos.Length; i++)
                        Fx.Demos[i].play(fxLabel.transform.position + new Vector3((i - Fx.Demos.Length * 0.5f) * 1.6f, -1.6f, 0));
            }
            var m = Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame && Camera.main != null)
            {
                Vector3 p = Camera.main.ScreenToWorldPoint(m.position.ReadValue()); p.z = 0;
                Fx.Demos[fxIndex].play(p);
            }
        }

        private void UpdateFxLabel()
        {
            if (fxLabel != null)
                fxLabel.text = $"EFFECT: {Fx.Demos[fxIndex].name}   (chuột trái = thả · Tab = đổi · Space = thả tất cả)";
        }

        private void SetSpeed(float v) { speed = v; Apply(); }

        private void Apply()
        {
            float v = paused ? 0f : speed;
            foreach (var s in sprites) s.Speed = v;
            foreach (var s in skeletons) s.Speed = v;
        }

        private TextMesh Label(string text, Vector3 pos, float size, TextAnchor anchor)
        {
            var go = new GameObject("label");
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var t = go.AddComponent<TextMesh>();
            t.text = text; t.characterSize = size; t.fontSize = 48; t.anchor = anchor;
            t.alignment = TextAlignment.Center; t.color = new Color(1f, 0.85f, 0.6f);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.font = font;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingOrder = 50;
            return t;
        }
    }
}
