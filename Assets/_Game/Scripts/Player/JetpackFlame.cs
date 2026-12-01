using UnityEngine;

namespace Underlab.Player
{
    /// <summary>
    /// Lửa jetpack bằng ParticleSystem (thay cho lửa vẽ sẵn trong sprite): mượt, để lại vệt khi bay.
    /// Tự tạo lúc chạy — PlayerController tự AddComponent nếu Player chưa có.
    /// Phun ra từ miệng balo khi IsThrusting; lật theo hướng nhìn.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class JetpackFlame : MonoBehaviour
    {
        [Tooltip("Miệng ống phun so với chân player khi nhìn sang PHẢI (ô)")]
        [SerializeField] private Vector2 nozzle = new Vector2(-0.24f, 0.55f);
        [SerializeField] private float rate = 90f;
        [SerializeField] private Color hot = new Color(1f, 1f, 1f, 1f);
        [SerializeField] private Color mid = new Color(0.22f, 0.88f, 0.95f, 0.9f);
        [SerializeField] private Color cool = new Color(0.1f, 0.3f, 0.95f, 0f);

        private PlayerController player;
        private ParticleSystem core, glow;
        private bool wasOn;

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            var mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = SoftDot(32) };
            int order = 0;
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null) order = sr.sortingOrder - 1;
            // glow: hạt to, mờ, sống lâu; core: hạt nhỏ, sáng, nhanh
            glow = Build("JetGlow", mat, order, 0.45f, 0.3f, 0.5f, 2.5f, 0.35f, rate * 0.5f, 0.45f);
            core = Build("JetCore", mat, order + 1, 0.22f, 0.12f, 0.22f, 5.5f, 0.12f, rate, 1f);
        }

        private ParticleSystem Build(string name, Material mat, int order, float life, float sizeMin, float sizeMax,
                                     float speed, float spread, float emit, float alpha)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.8f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.simulationSpace = ParticleSystemSimulationSpace.World;   // vệt lửa ở lại khi bay
            main.maxParticles = 300;
            main.playOnAwake = false;

            var em = ps.emission; em.rateOverTime = emit;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = spread * 40f;
            shape.radius = 0.04f;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // cone hướng xuống (-Y)

            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(hot, 0f), new GradientColorKey(mid, 0.25f), new GradientColorKey(cool, 1f) },
                new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha * 0.8f, 0.3f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.6f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0.25f)));

            var noise = ps.noise; noise.enabled = true;
            noise.strength = 0.6f; noise.frequency = 2.5f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.sortingOrder = order;
            return ps;
        }

        private void LateUpdate()
        {
            bool on = player.ThrustActive && player.isActiveAndEnabled;
            var pos = new Vector3(nozzle.x * player.Facing, nozzle.y, 0f);
            if (on && !wasOn)
            {
                // bùng lửa lúc mới phun
                core.transform.localPosition = glow.transform.localPosition = pos;
                core.Emit(28); glow.Emit(12);
            }
            wasOn = on;
            Set(core, on, pos);
            Set(glow, on, pos);
            // nhịp lấy đà: lửa dày gấp đôi
            var e = core.emission; e.rateOverTime = player.IsTakingOff ? rate * 2.2f : rate;
        }

        private static void Set(ParticleSystem ps, bool on, Vector3 local)
        {
            if (ps == null) return;
            ps.transform.localPosition = local;
            if (on && !ps.isEmitting) ps.Play();
            else if (!on && ps.isEmitting) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>Chấm tròn mềm (alpha giảm dần ra mép) cho hạt.</summary>
        private static Texture2D SoftDot(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Clamp01(Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c);
                float a = Mathf.Pow(1f - d, 1.8f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            t.Apply();
            return t;
        }
    }
}
