using UnityEngine;

namespace Underlab.Player
{
    [DefaultExecutionOrder(20)]
    [RequireComponent(typeof(PlayerController))]
    public class JetpackFlame : MonoBehaviour
    {
        [SerializeField] private float rate = 16f;
        [SerializeField] private Color hot = new Color(1f, 1f, 1f, 1f);
        [SerializeField] private Color mid = new Color(0.22f, 0.88f, 0.95f, 0.9f);
        [SerializeField] private Color cool = new Color(0.1f, 0.3f, 0.95f, 0f);

        private PlayerController player;
        private SpriteRenderer visual;
        private ParticleSystem sparks, glow, smoke;
        private Material material;
        private bool wasOn;

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            visual = player.VisualRenderer;
            material = new Material(Shader.Find("Sprites/Default")) { mainTexture = SoftDot(32) };
            int order = visual ? visual.sortingOrder - 1 : 0;
            glow = Build("JetGlow", material, order, .16f, .15f, .23f, .12f, .2f, rate, .35f);
            sparks = Build("JetSparks", material, order, .48f, .025f, .065f, .9f, .55f, rate, .7f);
            smoke = Build("JetMist", material, order - 1, .5f, .11f, .2f, .35f, .6f, 3f, .14f);
            var mist = smoke.main;
            mist.startColor = Color.gray;
        }

        private void OnDestroy()
        {
            if (!material) return;
            Destroy(material.mainTexture);
            Destroy(material);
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
            if (visual) r.sortingLayerID = visual.sortingLayerID;
            r.sortingOrder = order;
            return ps;
        }

        private void LateUpdate()
        {
            bool on = player.ThrustActive && player.isActiveAndEnabled && visual && visual.sprite;
            Vector3 pos = on ? Nozzle() : Vector3.zero;
            Set(glow, on, pos);
            Set(smoke, on, pos);
            Set(sparks, on, pos);
            if (on && !wasOn) sparks.Emit(7);
            var emission = sparks.emission;
            emission.rateOverTime = rate * Mathf.Lerp(.18f, 1f, player.Body.linearVelocity.magnitude / 4f);
            wasOn = on;
        }

        private Vector3 Nozzle()
        {
            var sprite = visual.sprite;
            string frame = sprite.name;
            float x = frame.StartsWith("DrillFly") ? .18f : frame.StartsWith("flyup") ? .24f :
                frame.StartsWith("idle") ? .20f : frame.StartsWith("flydown") ? .27f : .30f;
            var bounds = sprite.bounds;
            var point = new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, x),
                Mathf.Lerp(bounds.min.y, bounds.max.y, frame.StartsWith("flyup") ? .51f : .55f));
            return transform.InverseTransformPoint(visual.transform.TransformPoint(point));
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
