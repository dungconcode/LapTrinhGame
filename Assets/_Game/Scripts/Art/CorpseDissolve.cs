using UnityEngine;

namespace Underlab.Art
{
    /// <summary>
    /// Xác quái tan rã: anim chết chạy xong → giữ một chút → bừng sáng cyan →
    /// tan từ đầu xuống chân thành tàn sáng bay lên + tro rơi → đốm "linh hồn" bay lên rồi biến mất.
    /// Thay cho ArtFxFader (chỉ mờ dần). Gọi qua Fx.Dissolve(corpse, boss).
    /// </summary>
    public class CorpseDissolve : MonoBehaviour
    {
        private SpriteRenderer sr, glow;
        private ArtSprite art;
        private float hold, length, scale;
        private float start = -1f, emitAcc;
        private bool boss, finished;
        private Vector3 baseScale;
        private static Material glowMat;

        public void Begin(bool isBoss)
        {
            boss = isBoss;
            hold = boss ? 0.6f : 0.25f;
            length = boss ? 1.6f : 0.75f;
            scale = boss ? 2.2f : 1f;
            sr = GetComponent<SpriteRenderer>();
            art = GetComponent<ArtSprite>();
            baseScale = transform.localScale;
            var fader = GetComponent<ArtFxFader>();
            if (fader != null) Destroy(fader);
        }

        private void Update()
        {
            if (sr == null || finished) return;
            if (start < 0f)
            {
                if (art != null && art.IsPlaying) return;      // chờ anim chết chạy hết
                start = Time.time + hold;
            }
            if (Time.time < start) return;

            float t = Mathf.Clamp01((Time.time - start) / length);
            EnsureGlow();

            // Khung "thân" thực tế: frame bake có lề trống => lấy phần giữa của bounds
            Bounds b = sr.bounds;
            float w = b.size.x * 0.45f, h = b.size.y * 0.55f;
            float bottom = b.min.y + b.size.y * 0.04f;
            float cx = b.center.x;

            // 0–25%: bừng sáng cyan; 25–100%: tan từ trên xuống
            float flare = Mathf.Clamp01(t / 0.25f);
            float cut = Mathf.Clamp01((t - 0.2f) / 0.8f);          // 0 = còn nguyên, 1 = tan hết
            float alpha = 1f - cut;
            sr.color = new Color(1f, 1f, 1f, alpha);
            glow.color = new Color(Fx.EnemyCore.r, Fx.EnemyCore.g, Fx.EnemyCore.b, Mathf.Min(flare * 0.75f, alpha * 0.9f));
            transform.localScale = new Vector3(baseScale.x * (1f + 0.06f * flare - 0.15f * cut), baseScale.y * (1f - 0.25f * cut), baseScale.z);

            // Hạt bung ra ở "đường tan" quét từ đỉnh xuống chân
            float lineY = bottom + h * (1f - cut);
            emitAcc += Time.deltaTime * (boss ? 160f : 70f) * (cut > 0f ? 1f : 0.3f);
            while (emitAcc >= 1f)
            {
                emitAcc -= 1f;
                var p = new Vector3(cx + Random.Range(-w, w) * 0.5f, lineY + Random.Range(-0.08f, 0.08f) * scale, 0f);
                if (Random.value < 0.7f)
                    Fx.Burst(Fx.Kind.Ember, p, 1, Fx.EnemyCore, new Color(0.55f, 0.75f, 1f), 1.4f, 90f, 50f, 1.1f, 1.1f, 0.02f);
                else
                    Fx.Burst(Fx.Kind.Chip, p, 1, Fx.EnemyShell, Fx.EnemyShell * 1.6f, 1.2f, 90f, 140f, 0.7f, 0.9f, 0.02f);
            }

            if (t >= 1f) Finish(new Vector3(cx, bottom + h * 0.4f, 0f));
        }

        private void Finish(Vector3 core)
        {
            finished = true;
            // đốm linh hồn + vòng sáng nhỏ
            Fx.Burst(Fx.Kind.Glow, core, 1, Fx.EnemyCore, Color.white, 0f, size: 1.1f * scale);
            Fx.Burst(Fx.Kind.Ember, core, 1, Color.white, Fx.EnemyCore, 1.8f, 90f, 10f, 3.5f * scale, 1.6f, 0f);
            Fx.Burst(Fx.Kind.Spark, core, boss ? 24 : 10, Fx.EnemyCore, Color.white, 3f * Mathf.Sqrt(scale), 90f, 360f, 0.8f, 0.8f);
            Fx.Burst(Fx.Kind.Dust, core + Vector3.down * 0.3f * scale, boss ? 8 : 3,
                new Color(0.3f, 0.25f, 0.4f, 0.4f), new Color(0.15f, 0.12f, 0.2f, 0.35f), 0.6f, 90f, 160f, scale);
            if (boss) Fx.Shake(0.12f, 0.3f);
            Destroy(gameObject);
        }

        private void EnsureGlow()
        {
            if (glow != null) { glow.sprite = sr.sprite; glow.flipX = sr.flipX; return; }
            if (glowMat == null)
            {
                var sh = Shader.Find("GUI/Text Shader");
                glowMat = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
            }
            var go = new GameObject("DissolveGlow");
            go.transform.SetParent(transform, false);
            glow = go.AddComponent<SpriteRenderer>();
            glow.sharedMaterial = glowMat;
            glow.sprite = sr.sprite;
            glow.flipX = sr.flipX;
            glow.sortingLayerID = sr.sortingLayerID;
            glow.sortingOrder = sr.sortingOrder + 1;
        }
    }
}
