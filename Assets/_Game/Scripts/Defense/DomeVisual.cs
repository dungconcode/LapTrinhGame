using System.Collections.Generic;
using Underlab.Art;
using UnityEngine;

namespace Underlab.Defense
{
    /// <summary>Base hai tầng; kính và các vết nứt theo điểm va chạm có SpriteMask cắt gọn trong mái vòm.</summary>
    [DefaultExecutionOrder(-150)]
    public class DomeVisual : MonoBehaviour
    {
        public SpriteRenderer GlassDomeLayer { get; private set; }
        public SpriteRenderer CrackOverlay { get; private set; }
        // Khớp elip viền ngoài mái vòm của base.png (250x185, PPU 50, pivot 0.5;0.454, đặt tại Y = -0.39).
        public const float DomeOffsetY = -0.39f;
        public const float DomeRadiusX = 2.28f;
        public const float DomeRadiusY = 1.83f;
        public static readonly Vector2 ArcCenter = new Vector2(0f, .15f + DomeOffsetY);

        public const int MaxImpactCracks = 16;
        private const float MergeRadius = 0.55f;
        public const int CrackSortingOrder = 14;

        private sealed class ImpactCrack
        {
            public SpriteRenderer renderer;
            public Vector2 localPos;
            public int stage;
            public float flashTimer;
        }

        private SpriteRenderer frame, glassRim;
        private SpriteMask glassMask;
        private DomePlayerOcclusion playerOcclusion;
        private SpriteRenderer[] crackSlots;
        private Vector2[] glassOutline;
        private Vector2 glassCenter;
        internal float HalfWidth { get; private set; }
        private readonly List<ImpactCrack> impactCracks = new List<ImpactCrack>();
        private Color crackBaseTint = Color.white;
        private int lastKnownHp = -1;

        // Khiên = viền kính DomeGlassRim: alpha theo số phát còn lại, chuyển mượt và nháy khi hết khiên vẫn bị đánh.
        private Color rimBaseColor = Color.white;
        private float rimAlpha = 1f, rimFrom = 1f, rimTo = 1f, rimFadeTime, rimFadeSeconds;
        private float flashTime, flashSeconds, flashMinAlpha;
        /// <summary>Alpha đích của viền kính (chưa tính nháy).</summary>
        public float ShieldAlphaTarget => rimTo;
        /// <summary>Alpha viền kính đang hiển thị.</summary>
        public float ShieldAlpha => glassRim ? glassRim.color.a / Mathf.Max(rimBaseColor.a, .0001f) : rimAlpha;

        private void Awake() => Initialize();

        private void Update()
        {
            UpdateShieldRim();
            // Nháy sáng nhẹ ngay tại vết nứt mới khi quái vừa đánh trúng kính.
            for (int i = 0; i < impactCracks.Count; i++)
            {
                var c = impactCracks[i];
                if (c.flashTimer <= 0f || !c.renderer) continue;
                c.flashTimer = Mathf.Max(0f, c.flashTimer - Time.deltaTime);
                float t = c.flashTimer / 0.16f;
                c.renderer.color = Color.Lerp(crackBaseTint, new Color(1.4f, 1.4f, 1.4f, 1f), t);
            }
        }

        private void Initialize()
        {
            frame = transform.Find("DomeFrame").GetComponent<SpriteRenderer>();
            GlassDomeLayer = transform.Find("DomeFrontGlass").GetComponent<SpriteRenderer>();
            glassRim = transform.Find("DomeGlassRim").GetComponent<SpriteRenderer>();
            rimBaseColor = glassRim.color;
            CrackOverlay = transform.Find("GlassCrackOverlay").GetComponent<SpriteRenderer>();
            glassMask = transform.Find("DomeMask").GetComponent<SpriteMask>();
            crackSlots = transform.Find("ImpactCracks").GetComponentsInChildren<SpriteRenderer>(true);
            playerOcclusion = GetComponent<DomePlayerOcclusion>();
            playerOcclusion.Initialize(glassMask);
            var shell = GlassDomeLayer.GetComponent<EdgeCollider2D>();
            glassOutline = System.Array.ConvertAll(shell.points, point => (Vector2)transform.InverseTransformPoint(
                shell.transform.TransformPoint(point + shell.offset)));
            float right = glassOutline[0].x;
            float left = glassOutline[glassOutline.Length - 1].x;
            HalfWidth = (right - left) * .5f;
            glassCenter = new Vector2((right + left) * .5f, 0f);
        }

        public Vector3 RandomGlassPoint()
        {
            float index = Random.Range(glassOutline.Length * .13f, glassOutline.Length * .83f);
            int segment = Mathf.FloorToInt(index);
            return transform.TransformPoint(Vector2.Lerp(glassOutline[segment], glassOutline[segment + 1], index - segment));
        }

        /// <summary>Tạo hoặc mở rộng vết nứt kính ngay tại điểm quái tấn công (cắt gọn trong mái vòm qua SpriteMask).</summary>
        public void AddImpactCrack(Vector3 worldContact, int damage)
        {
            if (!frame) Initialize();
            var entry = ArtDatabase.Get("dome_crack_impact");
            if (entry == null || entry.frames == null || entry.frames.Length == 0) return;
            var frames = entry.frames;

            Vector2 local = transform.InverseTransformPoint(worldContact);
            // Đẩy tâm vết nứt vào sát mép trong của kính một chút để thấy rõ cả mảng vỡ.
            Vector2 inward = (glassCenter - local).normalized;
            local += inward * 0.08f;

            // Nếu đã có vết nứt gần điểm đánh thì nâng cấp vết nứt đó to/nặng hơn thay vì chồng dày vô hạn.
            ImpactCrack nearest = null;
            float bestDist = MergeRadius;
            for (int i = 0; i < impactCracks.Count; i++)
            {
                float d = Vector2.Distance(impactCracks[i].localPos, local);
                if (d < bestDist && impactCracks[i].stage < frames.Length - 1)
                {
                    bestDist = d;
                    nearest = impactCracks[i];
                }
            }

            if (nearest != null)
            {
                nearest.stage = Mathf.Min(frames.Length - 1, nearest.stage + (damage >= 20 ? 2 : 1));
                nearest.renderer.sprite = frames[nearest.stage];
                nearest.renderer.transform.localScale = Vector3.one * (0.9f + nearest.stage * 0.1f);
                nearest.flashTimer = 0.16f;
                return;
            }

            ImpactCrack crack;
            if (impactCracks.Count >= crackSlots.Length)
            {
                crack = impactCracks[0];
                impactCracks.RemoveAt(0);
            }
            else
            {
                var slot = System.Array.Find(crackSlots, candidate => !candidate.enabled);
                crack = new ImpactCrack { renderer = slot };
            }
            crack.renderer.enabled = true;

            int startStage = damage >= 25 ? Mathf.Min(2, frames.Length - 1) : damage >= 14 ? Mathf.Min(1, frames.Length - 1) : 0;
            crack.localPos = local;
            crack.stage = startStage;
            crack.flashTimer = 0.16f;
            crack.renderer.sprite = frames[startStage];
            crack.renderer.color = crackBaseTint;
            crack.renderer.transform.localPosition = new Vector3(local.x, local.y, 0f);
            crack.renderer.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            crack.renderer.transform.localScale = Vector3.one * Random.Range(0.85f, 1.05f);
            impactCracks.Add(crack);
        }

        public void ClearImpactCracks()
        {
            for (int i = 0; i < impactCracks.Count; i++)
                if (impactCracks[i].renderer) impactCracks[i].renderer.enabled = false;
            impactCracks.Clear();
        }

        public static Vector2[] CreateGlassOutline()
        {
            const int segments = 24;
            var outline = new Vector2[segments + 3];
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.PI * i / segments;
                outline[i + 1] = ArcCenter + new Vector2(DomeRadiusX * Mathf.Cos(angle), DomeRadiusY * Mathf.Sin(angle));
            }
            // Chôn hai đầu khung qua mặt sàn (đã hạ theo DomeOffsetY) để không lọt qua chân kính.
            outline[0] = new Vector2(DomeRadiusX, -.2f + DomeOffsetY);
            outline[outline.Length - 1] = new Vector2(-DomeRadiusX, -.2f + DomeOffsetY);
            return outline;
        }

        public Vector3 GlassContact(Vector3 source)
        {
            Vector2 local = transform.InverseTransformPoint(source);
            local.y = Mathf.Max(.05f, local.y);
            if (TryTraceGlass(transform.TransformPoint(local), transform.TransformPoint(glassCenter), out var hit))
                return hit;

            float nearest = float.PositiveInfinity;
            Vector2 contact = glassOutline[glassOutline.Length / 2];
            for (int i = 1; i < glassOutline.Length; i++)
            {
                Vector2 start = glassOutline[i - 1];
                Vector2 edge = glassOutline[i] - start;
                float t = Mathf.Clamp01(Vector2.Dot(local - start, edge) / Mathf.Max(edge.sqrMagnitude, .00001f));
                Vector2 point = start + edge * t;
                float distance = (point - local).sqrMagnitude;
                if (point.y < 0f || distance >= nearest) continue;
                nearest = distance;
                contact = point;
            }
            return transform.TransformPoint(contact);
        }

        public bool TryTraceGlass(Vector3 from, Vector3 to, out Vector3 contact)
            => TryTraceGlass(from, to, out contact, out _);

        internal bool TryTraceGlass(Vector3 from, Vector3 to, out Vector3 contact, out Vector2 normal)
        {
            contact = default;
            normal = default;
            Vector2 start = transform.InverseTransformPoint(from);
            Vector2 delta = (Vector2)transform.InverseTransformPoint(to) - start;
            float firstHit = float.PositiveInfinity;
            for (int i = 1; i < glassOutline.Length; i++)
            {
                Vector2 edge = glassOutline[i] - glassOutline[i - 1];
                float denominator = Cross(delta, edge);
                if (Mathf.Abs(denominator) < .000001f) continue;
                Vector2 relative = glassOutline[i - 1] - start;
                float shotTime = Cross(relative, edge) / denominator;
                float edgeTime = Cross(relative, delta) / denominator;
                if (shotTime >= 0f && shotTime <= 1f && edgeTime >= 0f && edgeTime <= 1f &&
                    start.y + delta.y * shotTime >= 0f && shotTime < firstHit)
                {
                    firstHit = shotTime;
                    Vector2 tangent = transform.TransformVector(edge);
                    normal = new Vector2(tangent.y, -tangent.x).normalized;
                }
            }
            if (float.IsPositiveInfinity(firstHit)) return false;
            contact = transform.TransformPoint(start + delta * firstHit);
            return true;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        /// <summary>alpha = min + (1 - min) × charges / max. instant = đặt ngay (load save), không thì chuyển mượt.</summary>
        public void SetShield(int charges, int maximum, DefenseConfig config, bool instant)
        {
            if (!glassRim) Initialize();
            float min = config ? config.shieldMinAlpha : .5f;
            float target = maximum > 0 ? Mathf.Lerp(min, 1f, Mathf.Clamp01((float)charges / maximum)) : min;
            rimFadeSeconds = config ? config.shieldFadeSeconds : .15f;
            if (instant || rimFadeSeconds <= 0f)
            {
                rimAlpha = rimFrom = rimTo = target;
                rimFadeTime = rimFadeSeconds;
                flashTime = 0f;
            }
            else
            {
                rimFrom = rimAlpha;
                rimTo = target;
                rimFadeTime = 0f;
            }
            ApplyRimAlpha(rimAlpha);
        }

        /// <summary>Khiên đã hết mà base vẫn bị đánh: nháy alpha xuống flashMinAlpha rồi về lại.</summary>
        public void FlashShield(DefenseConfig config)
        {
            flashSeconds = config ? config.shieldFlashSeconds : .3f;
            flashMinAlpha = config ? config.shieldFlashMinAlpha : .3f;
            flashTime = flashSeconds;
        }

        private void UpdateShieldRim()
        {
            if (!glassRim) return;
            if (rimFadeTime < rimFadeSeconds)
            {
                rimFadeTime += Time.deltaTime;
                rimAlpha = Mathf.Lerp(rimFrom, rimTo, Mathf.Clamp01(rimFadeTime / rimFadeSeconds));
            }
            else rimAlpha = rimTo;

            float alpha = rimAlpha;
            if (flashTime > 0f && flashSeconds > 0f)
            {
                flashTime = Mathf.Max(0f, flashTime - Time.deltaTime);
                // Tam giác 0 → 1 → 0 trong flashSeconds: 50% → 30% → 50%.
                float k = 1f - Mathf.Abs(2f * (1f - flashTime / flashSeconds) - 1f);
                alpha = Mathf.Lerp(rimAlpha, Mathf.Min(rimAlpha, flashMinAlpha), k);
            }
            ApplyRimAlpha(alpha);
        }

        private void ApplyRimAlpha(float alpha)
        {
            var color = rimBaseColor;
            color.a = rimBaseColor.a * alpha;
            glassRim.color = color;
        }

        public void SetCondition(int current, int maximum, bool upgraded)
        {
            if (!GlassDomeLayer) Initialize();
            bool useLocalizedCracks = ArtDatabase.Get("dome_crack_impact") != null;
            GlassDomeLayer.enabled = current > 0;
            if (glassRim) glassRim.enabled = current > 0;
            float ratio = maximum > 0 ? (float)current / maximum : 0f;

            if (useLocalizedCracks)
            {
                CrackOverlay.enabled = false;
                if (current >= maximum)
                {
                    ClearImpactCracks();
                }
                else if (lastKnownHp >= 0 && current > lastKnownHp && impactCracks.Count > 0)
                {
                    // Sửa base => xóa bớt vết nứt theo tỉ lệ máu đã hồi.
                    int targetCount = Mathf.Clamp(Mathf.CeilToInt(impactCracks.Count * (1f - ratio)), 0, impactCracks.Count);
                    while (impactCracks.Count > targetCount)
                    {
                        var last = impactCracks[impactCracks.Count - 1];
                        impactCracks.RemoveAt(impactCracks.Count - 1);
                        if (last.renderer) last.renderer.enabled = false;
                    }
                }
                else if (current < maximum && impactCracks.Count == 0)
                {
                    // Trường hợp load save khi base đang bị hư sẵn => tạo vài vết nứt tương ứng mức hư hại.
                    int seedCracks = ratio < .35f ? 4 : ratio < .7f ? 2 : 1;
                    for (int i = 0; i < seedCracks; i++) AddImpactCrack(RandomGlassPoint(), 15);
                }

                crackBaseTint = Color.Lerp(Color.white, new Color(1f, .6f, .45f), Mathf.InverseLerp(.3f, 0f, ratio));
                for (int i = 0; i < impactCracks.Count; i++)
                    if (impactCracks[i].flashTimer <= 0f && impactCracks[i].renderer)
                        impactCracks[i].renderer.color = crackBaseTint;
            }
            else
            {
                CrackOverlay.enabled = current > 0 && ratio < .75f;
                if (CrackOverlay.enabled)
                {
                    int stage = ratio < .25f ? 2 : ratio < .5f ? 1 : 0;
                    CrackOverlay.GetComponent<ArtSprite>().SetFrame(stage);
                    CrackOverlay.color = Color.Lerp(Color.white, new Color(1f, .55f, .4f),
                        Mathf.InverseLerp(.25f, 0f, ratio));
                }
            }

            lastKnownHp = current;
            frame.color = current == 0 ? new Color(.5f, .42f, .56f) :
                upgraded ? new Color(1f, .9f, .8f) : Color.white;
        }
    }
}
