using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Underlab.Art
{
    /// <summary>
    /// Hiệu ứng dùng chung cho cả 2 dev (bổ sung cho ArtFx dạng frame):
    ///   Fx.EnemyHit(pos, ammo, dir)     — tia/giọt/tàn lửa/mảnh băng theo loại đạn
    ///   Fx.EnemyDeath(pos, size, boss)  — bung lõi cyan + mảnh vụn + rung
    ///   Fx.Flash(spriteRenderer)        — nháy trắng 1 nhịp
    ///   Fx.Shake(amp, dur) · Fx.HitStop(seconds)
    ///   Fx.DrillSpark / BlockBreak / LandDust / FootDust / Muzzle / GlassHit
    /// Mỗi loại hạt là 1 ParticleSystem duy nhất (world space), phát bằng Emit => không tạo GameObject mỗi lần.
    /// </summary>
    public static class Fx
    {
        public enum Kind { Spark, Chip, Dust, Glow, Ember, Drop, Flake, Sliver, RockDust }

        /// <summary>CameraFollow đăng ký để nhận yêu cầu rung.</summary>
        public static event Action<float, float> ShakeRequested;

        // Màu theo loại đạn: 0 thường, 1 axit, 2 lửa, 3 băng
        public static readonly Color[] AmmoColor =
        {
            new Color(1f, 0.86f, 0.45f), new Color(0.55f, 1f, 0.3f), new Color(1f, 0.5f, 0.15f), new Color(0.6f, 0.9f, 1f),
        };
        public static readonly Color EnemyCore = new Color(0.25f, 0.95f, 1f);      // vệt sáng cyan trên thân quái
        public static readonly Color EnemyShell = new Color(0.22f, 0.18f, 0.32f);  // vỏ tím đen

        private static readonly Dictionary<Kind, ParticleSystem> systems = new Dictionary<Kind, ParticleSystem>();
        private static GameObject root;
        private static Texture2D dotTex, chipTex;
        private static float hitStopUntil;

        // ------------------------------------------------------------ API cấp thấp
        public static void Shake(float amplitude, float duration) => ShakeRequested?.Invoke(amplitude, duration);

        /// <summary>Khựng hình ngắn (giữ timeScale cũ khi đang pause menu = 0).</summary>
        /// <summary>Tắt khựng hình (scene showcase phát effect liên tục).</summary>
        public static bool HitStopEnabled = true;

        public static void HitStop(float seconds)
        {
            if (!HitStopEnabled || seconds <= 0f || Time.timeScale <= 0f || Time.unscaledTime < hitStopUntil + 0.12f) return;
            hitStopUntil = Time.unscaledTime + seconds;
            Runner().StartCoroutine(HitStopRoutine(seconds));
        }

        private static IEnumerator HitStopRoutine(float seconds)
        {
            float prev = Time.timeScale;
            const float slow = 0.05f;
            Time.timeScale = slow;
            yield return new WaitForSecondsRealtime(seconds);
            if (Mathf.Approximately(Time.timeScale, slow)) Time.timeScale = prev;
        }

        public static void Flash(SpriteRenderer sr, float seconds = 0.07f)
        {
            if (sr == null) return;
            var f = sr.GetComponent<HitFlash>();
            if (f == null) f = sr.gameObject.AddComponent<HitFlash>();
            f.Flash(seconds);
        }

        /// <summary>Phát count hạt: hướng angleDeg ± spread/2, tốc độ speed (±40%).</summary>
        public static void Burst(Kind kind, Vector3 pos, int count, Color a, Color b, float speed,
                                 float angleDeg = 90f, float spread = 360f, float size = 1f, float life = 1f, float radius = 0.05f)
        {
            var ps = Get(kind);
            var ep = new ParticleSystem.EmitParams();
            var sizeRange = SizeRange(kind);
            var lifeRange = LifeRange(kind);
            for (int i = 0; i < count; i++)
            {
                float ang = (angleDeg + UnityEngine.Random.Range(-spread, spread) * 0.5f) * Mathf.Deg2Rad;
                float v = speed * UnityEngine.Random.Range(0.6f, 1.4f);
                ep.position = pos + (Vector3)(UnityEngine.Random.insideUnitCircle * radius);
                ep.velocity = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang)) * v;
                ep.startColor = Color.Lerp(a, b, UnityEngine.Random.value);
                ep.startSize = UnityEngine.Random.Range(sizeRange.x, sizeRange.y) * size;
                ep.startLifetime = UnityEngine.Random.Range(lifeRange.x, lifeRange.y) * life;
                if (kind is Kind.Chip or Kind.Flake or Kind.RockDust)
                {
                    ep.rotation = UnityEngine.Random.Range(0f, 360f);
                    ep.angularVelocity = UnityEngine.Random.Range(-720f, 720f);
                }
                ps.Emit(ep, 1);
            }
        }

        // ------------------------------------------------------------ công thức có sẵn
        public static void EnemyHit(Vector3 pos, int ammo, Vector3 dir)
        {
            float back = Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg;   // văng ngược hướng đạn
            Color c = AmmoColor[Mathf.Clamp(ammo, 0, AmmoColor.Length - 1)];
            Burst(Kind.Glow, pos, 1, c, Color.white, 0f, size: 0.8f);
            switch (ammo)
            {
                case 1: // axit: giọt xanh rơi + chút bọt
                    Burst(Kind.Drop, pos, 10, c, new Color(0.85f, 1f, 0.4f), 3.2f, back, 140f);
                    Burst(Kind.Dust, pos, 3, new Color(0.5f, 1f, 0.3f, 0.5f), new Color(0.3f, 0.7f, 0.2f, 0.4f), 0.4f, 90f, 360f, 0.7f);
                    break;
                case 2: // lửa: tia + tàn lửa bay lên
                    Burst(Kind.Spark, pos, 10, c, new Color(1f, 0.9f, 0.4f), 5f, back, 120f);
                    Burst(Kind.Ember, pos, 8, new Color(1f, 0.55f, 0.1f), new Color(1f, 0.25f, 0.05f), 1.2f, 90f, 160f);
                    break;
                case 3: // băng: mảnh tinh thể
                    Burst(Kind.Chip, pos, 9, c, Color.white, 3.5f, back, 150f, 0.8f);
                    Burst(Kind.Spark, pos, 5, Color.white, c, 4f, back, 120f, 0.8f);
                    break;
                default:
                    Burst(Kind.Spark, pos, 8, c, Color.white, 5.5f, back, 110f);
                    break;
            }
            Burst(Kind.Chip, pos, 3, EnemyShell, EnemyShell * 1.4f, 2.5f, back, 120f, 0.8f);
        }

        public static void EnemyDeath(Vector3 pos, float size = 1f, bool boss = false)
        {
            Burst(Kind.Glow, pos, 2, EnemyCore, Color.white, 0f, size: 1.6f * size);
            Burst(Kind.Spark, pos, (int)(16 * size), EnemyCore, Color.white, 6f * Mathf.Sqrt(size), 90f, 360f, 1.1f);
            Burst(Kind.Ember, pos, (int)(10 * size), EnemyCore, new Color(0.4f, 0.6f, 1f), 1.5f, 90f, 200f, 1.2f, 1.3f, 0.3f * size);
            Burst(Kind.Chip, pos, (int)(10 * size), EnemyShell, new Color(0.38f, 0.3f, 0.5f), 4f, 90f, 200f, 1.2f * Mathf.Sqrt(size));
            Burst(Kind.Dust, pos, (int)(5 * size), new Color(0.3f, 0.25f, 0.4f, 0.5f), new Color(0.15f, 0.12f, 0.2f, 0.45f), 0.8f, 90f, 360f, size);
            Shake(boss ? 0.35f : 0.05f, boss ? 0.6f : 0.1f);
            HitStop(boss ? 0.12f : 0.035f);
        }

        // Bật mảnh ngược hướng khoan. Vệt sáng tắt trước, mảnh lớn tiếp tục rơi.
        public static void CutRock(Vector3 contact, Vector3 dir, Color rock)
        {
            float back = Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg;
            var edge = Color.Lerp(rock, Color.white, .46f);
            Burst(Kind.Sliver, contact, 4, edge, Color.Lerp(edge, Color.white, .55f), 3.6f, back, 138f, radius: .02f);
            Burst(Kind.Flake, contact, 4, rock, Color.Lerp(rock, edge, .72f), 2.45f, back, 155f, .93f, .85f);
            RockDust(contact, back, .67f, rock);
        }

        public static void ShatterRock(Vector3 center, Color rock, Color? mineral)
        {
            Burst(Kind.Flake, center, 11, rock, Color.Lerp(rock, Color.white, .18f), 3.1f, 90f, 220f, 1.25f, 1f, .26f);
            Burst(Kind.Flake, center, 8, rock, mineral ?? rock, 3.8f, 90f, 280f, .62f, .85f, .25f);
            Burst(Kind.Sliver, center, 6, mineral ?? rock, Color.Lerp(mineral ?? rock, Color.white, .5f),
                4f, radius: .18f);
            RockDust(center, 0f, 1.1f, rock);
            RockDust(center, 180f, 1.1f, rock);
            Shake(.03f, .08f);
        }

        public static void RockDust(Vector3 origin, float angle, float scale, Color? tint = null)
        {
            Color rock = tint ?? new Color32(113, 72, 96, 255);
            Burst(Kind.RockDust, origin, 2, rock * new Color(.65f, .65f, .65f, .55f), rock * new Color(1, 1, 1, .38f),
                1.1f * scale, angle, 90f, scale, radius: .08f * scale);
        }

        public static void DrillSpark(Vector3 contact, Vector3 dir, Color dust)
        {
            float back = Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg;
            Burst(Kind.Spark, contact, 5, new Color(1f, 0.85f, 0.4f), Color.white, 4.5f, back, 100f, 0.8f, 0.8f);
            Burst(Kind.Chip, contact, 3, dust, dust * 0.75f, 2.2f, back, 90f, 0.7f);
            Burst(Kind.Dust, contact, 1, dust * new Color(1, 1, 1, 0.55f), dust * new Color(1, 1, 1, 0.4f), 0.5f, back, 60f, 0.6f);
        }

        public static void BlockBreak(Vector3 center, Color dirt, bool ore, Color oreColor)
        {
            Burst(Kind.Chip, center, 14, dirt, dirt * 0.7f, 3.5f, 90f, 200f, 1.2f, 1f, 0.3f);
            Burst(Kind.Dust, center, 6, dirt * new Color(1, 1, 1, 0.6f), dirt * new Color(0.8f, 0.8f, 0.8f, 0.45f), 0.9f, 90f, 360f, 1.2f, 1f, 0.3f);
            if (ore)
            {
                Burst(Kind.Glow, center, 1, oreColor, Color.white, 0f, size: 1.3f);
                Burst(Kind.Spark, center, 10, oreColor, Color.white, 3.5f, 90f, 360f, 0.9f, 1.2f, 0.2f);
            }
            Shake(0.03f, 0.08f);
        }

        public static void LandDust(Vector3 feet, float strength01)
        {
            int n = 4 + (int)(8 * strength01);
            Color d = new Color(0.62f, 0.5f, 0.42f, 0.55f);
            Burst(Kind.Dust, feet, n / 2, d, d * 0.8f, 1.8f + 2f * strength01, 0f, 25f, 0.8f + 0.5f * strength01);
            Burst(Kind.Dust, feet, n / 2, d, d * 0.8f, 1.8f + 2f * strength01, 180f, 25f, 0.8f + 0.5f * strength01);
            if (strength01 > 0.6f) Shake(0.06f * strength01, 0.12f);
        }

        public static void FootDust(Vector3 feet, int facing)
        {
            Color d = new Color(0.62f, 0.5f, 0.42f, 0.4f);
            Burst(Kind.Dust, feet, 2, d, d * 0.8f, 0.9f, facing > 0 ? 160f : 20f, 30f, 0.55f, 0.8f);
        }

        public static void JetBurst(Vector3 feet)
        {
            Color d = new Color(0.7f, 0.62f, 0.58f, 0.5f);
            Burst(Kind.Dust, feet, 5, d, d * 0.8f, 2.2f, 0f, 20f, 0.8f);
            Burst(Kind.Dust, feet, 5, d, d * 0.8f, 2.2f, 180f, 20f, 0.8f);
        }

        public static void Muzzle(Vector3 pos, float angleDeg, int ammo)
        {
            Color c = AmmoColor[Mathf.Clamp(ammo, 0, AmmoColor.Length - 1)];
            Burst(Kind.Glow, pos, 1, c, Color.white, 0f, size: 1f);
            Burst(Kind.Spark, pos, 6, c, Color.white, 7f, angleDeg, 35f, 0.9f, 0.7f);
            Burst(Kind.Dust, pos, 2, new Color(0.8f, 0.8f, 0.85f, 0.35f), new Color(0.6f, 0.6f, 0.65f, 0.3f), 1f, angleDeg, 40f, 0.6f);
            Shake(0.025f, 0.06f);
        }

        public static void GlassHit(Vector3 pos)
        {
            var glass = new Color(0.7f, 0.95f, 1f);
            Burst(Kind.Chip, pos, 8, glass, Color.white, 3f, 90f, 220f, 0.7f);
            Burst(Kind.Spark, pos, 5, glass, Color.white, 4f, 90f, 220f, 0.8f);
        }

        // ------------------------------------------------------------ quái tấn công
        public static readonly Color Acid = new Color(0.55f, 1f, 0.3f);
        public static readonly Color Crystal = new Color(0.78f, 0.5f, 1f);

        /// <summary>Sói cắn / quái bay vồ: quạt tia trắng-cyan + mảnh, rung nhẹ.</summary>
        public static void EnemyBite(Vector3 pos, Vector3 dir)
        {
            float a = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            Burst(Kind.Glow, pos, 1, EnemyCore, Color.white, 0f, size: 0.7f);
            Burst(Kind.Spark, pos, 9, Color.white, EnemyCore, 6.5f, a, 70f, 1f, 0.8f);
            Burst(Kind.Spark, pos, 5, EnemyCore, Color.white, 4f, a + 90f, 50f, 0.8f, 0.7f);
            Burst(Kind.Chip, pos, 4, EnemyShell, EnemyShell * 1.5f, 3f, a, 120f, 0.8f);
            Shake(0.05f, 0.1f);
        }

        /// <summary>Chớp năng lượng khi quái tầm xa nhả đạn.</summary>
        public static void EnemySpit(Vector3 mouth, Vector3 dir)
        {
            float a = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            Burst(Kind.Glow, mouth, 1, EnemyCore, Color.white, 0f, size: 0.65f);
            Burst(Kind.Spark, mouth, 7, Color.white, EnemyCore, 4f, a, 40f, 0.7f);
        }

        public static void EnemyShotImpact(Vector3 pos)
        {
            Burst(Kind.Glow, pos, 1, EnemyCore, Color.white, 0f, size: 0.9f);
            Burst(Kind.Spark, pos, 12, Color.white, EnemyCore, 5f, 90f, 260f, 0.85f);
        }

        /// <summary>Axit trúng base: tung toé giọt xanh + sương.</summary>
        public static void AcidSplash(Vector3 pos)
        {
            Burst(Kind.Glow, pos, 1, Acid, Color.white, 0f, size: 1f);
            Burst(Kind.Drop, pos, 14, Acid, new Color(0.85f, 1f, 0.4f), 3.5f, 90f, 260f, 1f);
            Burst(Kind.Dust, pos, 5, new Color(0.5f, 1f, 0.3f, 0.5f), new Color(0.3f, 0.7f, 0.2f, 0.4f), 0.6f, 90f, 360f, 0.9f);
            Burst(Kind.Ember, pos, 5, Acid, new Color(0.3f, 0.8f, 0.2f), 0.8f, 90f, 120f, 0.8f);
        }

        /// <summary>Boss bắn pha lê: chớp tím ở nòng.</summary>
        public static void BossShot(Vector3 pos, Vector3 dir)
        {
            float a = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            Burst(Kind.Glow, pos, 2, Crystal, Color.white, 0f, size: 1.4f);
            Burst(Kind.Spark, pos, 10, Crystal, Color.white, 6f, a, 50f, 1.1f);
            Shake(0.08f, 0.15f);
        }

        /// <summary>Pha lê của boss vỡ khi trúng base.</summary>
        public static void CrystalShatter(Vector3 pos)
        {
            Burst(Kind.Glow, pos, 2, Crystal, Color.white, 0f, size: 1.6f);
            Burst(Kind.Chip, pos, 16, Crystal, Color.white, 4.5f, 90f, 300f, 1.1f);
            Burst(Kind.Spark, pos, 10, Crystal, Color.white, 5f, 90f, 360f, 1f);
            Shake(0.15f, 0.25f);
        }

        /// <summary>Boss triệu hồi: vòng hạt tím bốc lên tại chỗ quái con xuất hiện.</summary>
        public static void Summon(Vector3 pos)
        {
            Burst(Kind.Glow, pos, 1, Crystal, EnemyCore, 0f, size: 1.2f);
            Burst(Kind.Ember, pos, 14, Crystal, EnemyCore, 1.6f, 90f, 120f, 1.2f, 1.2f, 0.5f);
            Burst(Kind.Dust, pos, 6, new Color(0.4f, 0.3f, 0.55f, 0.5f), new Color(0.25f, 0.2f, 0.35f, 0.4f), 1.2f, 90f, 160f, 1.1f, 1f, 0.4f);
        }

        /// <summary>Gắn vào xác (object ArtFx.Spawn trả về): hết anim chết thì tan rã thành hạt sáng.</summary>
        public static void Dissolve(GameObject corpse, bool boss = false)
        {
            if (corpse == null) return;
            corpse.AddComponent<CorpseDissolve>().Begin(boss);
        }

        private static void DemoCorpse(Vector3 p, string id, bool boss)
        {
            EnemyDeath(p + Vector3.up * 0.2f, boss ? 2.5f : 1f, boss);
            Dissolve(ArtFx.Spawn(id, p + Vector3.down * 0.7f, 11, boss ? 0.5f : 1f, false, 1f), boss);
        }

        /// <summary>Danh sách để scene showcase thử từng effect.</summary>
        public static readonly (string name, Action<Vector3> play)[] Demos =
        {
            ("Trúng đạn thường", p => EnemyHit(p, 0, Vector3.right)),
            ("Trúng đạn axit",   p => EnemyHit(p, 1, Vector3.right)),
            ("Trúng đạn lửa",    p => EnemyHit(p, 2, Vector3.right)),
            ("Trúng đạn băng",   p => EnemyHit(p, 3, Vector3.right)),
            ("Quái chết",        p => EnemyDeath(p)),
            ("Boss chết",        p => EnemyDeath(p, 2.5f, true)),
            ("Mũi khoan",        p => DrillSpark(p, Vector3.right, new Color(0.55f, 0.4f, 0.3f))),
            ("Phá block",        p => BlockBreak(p, new Color(0.55f, 0.4f, 0.3f), false, Color.white)),
            ("Phá block quặng",  p => BlockBreak(p, new Color(0.45f, 0.38f, 0.32f), true, new Color(1f, 0.85f, 0.2f))),
            ("Tiếp đất mạnh",    p => LandDust(p, 1f)),
            ("Chớp nòng pháo",   p => Muzzle(p, 0f, 0)),
            ("Kính base vỡ",     p => GlassHit(p)),
            ("Quái cắn / vồ",    p => EnemyBite(p, Vector3.right)),
            ("Quái bắn năng lượng", p => EnemySpit(p, Vector3.right)),
            ("Axit trúng base",  p => AcidSplash(p)),
            ("Boss bắn pha lê",  p => BossShot(p, Vector3.right)),
            ("Pha lê vỡ",        p => CrystalShatter(p)),
            ("Boss triệu hồi",   p => Summon(p)),
            ("Sói chết + tan rã", p => DemoCorpse(p, "enemy_melee_death", false)),
            ("Tầm xa chết + tan", p => DemoCorpse(p, "enemy_ranged_death", false)),
            ("Boss chết + tan rã", p => DemoCorpse(p, "boss_death", true)),
        };

        // ------------------------------------------------------------ dựng ParticleSystem
        private static Vector2 SizeRange(Kind k) => k switch
        {
            Kind.Flake => new Vector2(.09f, .19f),
            Kind.Sliver => new Vector2(.055f, .095f),
            Kind.RockDust => new Vector2(.18f, .38f),
            Kind.Spark => new Vector2(0.05f, 0.09f),
            Kind.Chip  => new Vector2(0.06f, 0.13f),
            Kind.Dust  => new Vector2(0.25f, 0.5f),
            Kind.Glow  => new Vector2(0.9f, 1.2f),
            Kind.Ember => new Vector2(0.05f, 0.1f),
            _          => new Vector2(0.06f, 0.11f),
        };

        private static Vector2 LifeRange(Kind k) => k switch
        {
            Kind.Flake => new Vector2(.28f, .48f),
            Kind.Sliver => new Vector2(.08f, .16f),
            Kind.RockDust => new Vector2(.18f, .34f),
            Kind.Spark => new Vector2(0.2f, 0.4f),
            Kind.Chip  => new Vector2(0.45f, 0.8f),
            Kind.Dust  => new Vector2(0.45f, 0.85f),
            Kind.Glow  => new Vector2(0.1f, 0.14f),
            Kind.Ember => new Vector2(0.6f, 1.1f),
            _          => new Vector2(0.35f, 0.6f),
        };

        private static ParticleSystem Get(Kind kind)
        {
            if (root == null) { root = new GameObject("[Fx]"); systems.Clear(); }
            if (systems.TryGetValue(kind, out var ps) && ps != null) return ps;

            var go = new GameObject("Fx_" + kind);
            go.transform.SetParent(root.transform, false);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            main.gravityModifier = kind switch
            {
                Kind.Flake => 1.75f, Kind.Sliver => .45f,
                Kind.Spark => 1.2f, Kind.Chip => 3f, Kind.Drop => 2.6f, Kind.Dust => -0.05f, Kind.Ember => -0.35f, _ => 0f,
            };
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;

            // mờ dần cuối đời
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      kind == Kind.Glow
                          ? new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) }
                          : new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, kind switch
            {
                Kind.RockDust => AnimationCurve.EaseInOut(0f, .6f, 1f, 1.45f),
                Kind.Dust => new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.8f)),
                Kind.Glow => new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(1f, 1.3f)),
                _         => new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.3f)),
            });

            if (kind == Kind.Dust || kind == Kind.Ember)
            {
                var lv = ps.limitVelocityOverLifetime; lv.enabled = true;
                lv.limit = 0.2f; lv.dampen = kind == Kind.Dust ? 0.12f : 0.05f;
            }
            if (kind == Kind.Ember)
            {
                var noise = ps.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 1.5f;
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            var texture = kind switch
            {
                Kind.Chip => ChipTex(),
                Kind.Flake or Kind.Sliver or Kind.RockDust => RockTexture(kind),
                _ => DotTex()
            };
            r.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture };
            r.sortingOrder = kind is Kind.Dust or Kind.RockDust ? 9 : 22;
            if (kind is Kind.Spark or Kind.Sliver)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.035f; r.lengthScale = 1.2f;
            }
            ps.Play();
            systems[kind] = ps;
            return ps;
        }

        // Mặt cắt ba sắc độ, cạnh gãy rõ kể cả khi chỉ còn vài pixel trên màn hình.
        private static readonly Dictionary<Kind, Texture2D> rockTextures = new();

        private static Texture2D RockTexture(Kind kind)
        {
            if (rockTextures.TryGetValue(kind, out var cached) && cached) return cached;
            const int n = 48;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                { name = kind.ToString(), filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + .5f) / n, v = (y + .5f) / n;
                float shade;
                if (kind == Kind.Sliver)
                {
                    // Hình thoi dài theo vận tốc, đầu nhọn và chân rộng.
                    shade = Mathf.Abs(v - .5f) < Mathf.Min(u * 1.5f, (1f - u) * .55f) ? 1f : 0f;
                }
                else if (kind == Kind.RockDust)
                {
                    bool puff = Circle(.31f, .44f, .27f) || Circle(.53f, .6f, .34f) ||
                                Circle(.76f, .42f, .21f) || Circle(.57f, .3f, .22f);
                    shade = puff ? 1f : 0f;
                }
                else
                {
                    // Sáu cạnh ngoài, một mặt hứng sáng, một mặt khuất.
                    bool inside = v < .73f + .27f * u && v < 2.1f * u + .24f &&
                                  v > .61f - 1.22f * u && v > .02f + .15f * u &&
                                  v > 1.6f * u - 1.06f && u < .99f - .21f * v;
                    shade = !inside ? 0f : v > .46f + .51f * u ? 1f :
                            u > .5f + .31f * v ? .44f : .73f;
                }
                tex.SetPixel(x, y, shade == 0 ? Color.clear : new Color(shade, shade, shade, 1f));

                bool Circle(float cx, float cy, float radius) =>
                    (u - cx) * (u - cx) + (v - cy) * (v - cy) < radius * radius;
            }
            tex.Apply(false, true);
            rockTextures[kind] = tex;
            return tex;
        }

        private static Texture2D DotTex()
        {
            if (dotTex != null) return dotTex;
            const int n = 32;
            dotTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Clamp01(Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c);
                dotTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(1f - d, 1.6f)));
            }
            dotTex.Apply();
            return dotTex;
        }

        private static Texture2D ChipTex()
        {
            if (chipTex != null) return chipTex;
            const int n = 8;
            chipTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                chipTex.SetPixel(x, y, (x == 0 || y == 0 || x == n - 1 || y == n - 1) && (x + y) % 3 == 0 ? Color.clear : Color.white);
            chipTex.Apply();
            return chipTex;
        }

        private static FxRunner Runner()
        {
            if (root == null) Get(Kind.Glow);
            var r = root.GetComponent<FxRunner>();
            return r != null ? r : root.AddComponent<FxRunner>();
        }
    }
}
