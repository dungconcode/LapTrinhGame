using System.Collections.Generic;
using Underlab.Art;
using UnityEngine;

namespace Underlab.Defense
{
    /// <summary>Base hai tầng; kính và các vết nứt theo điểm va chạm có SpriteMask cắt gọn trong mái vòm.</summary>
    [DefaultExecutionOrder(-150)]
    [RequireComponent(typeof(SpriteRenderer))]
    public class DomeVisual : MonoBehaviour
    {
        public SpriteRenderer GlassDomeLayer { get; private set; }
        public SpriteRenderer CrackOverlay { get; private set; }
        // Khớp elip viền ngoài mái vòm của base.png (250x185, PPU 50, pivot 0.5;0.454, đặt tại Y = -0.39).
        public const float DomeOffsetY = -0.39f;
        public const float DomeRadiusX = 2.28f;
        public const float DomeRadiusY = 1.83f;
        public static readonly Vector2 ArcCenter = new Vector2(0f, .15f + DomeOffsetY);

        private const int MaxImpactCracks = 16;
        private const float MergeRadius = 0.55f;
        private const int GlassSortingOrder = 9;
        internal const int CrackSortingOrder = 10;

        private sealed class ImpactCrack
        {
            public SpriteRenderer renderer;
            public Vector2 localPos;
            public int stage;
            public float flashTimer;
        }

        private SpriteRenderer frame, interior, underground;
        private SpriteMask glassMask;
        private Transform impactCrackRoot;
        private Vector2[] glassOutline;
        private readonly List<ImpactCrack> impactCracks = new List<ImpactCrack>();
        private Color crackBaseTint = Color.white;
        private int lastKnownHp = -1;

        private void Awake() => Initialize();

        private void Update()
        {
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

        public void Initialize()
        {
            // Renderer cũ vẫn phục vụ prefab cũ; base mới dùng sprite tổng hợp "base" trên DomeFrame.
            GetComponent<SpriteRenderer>().enabled = false;
            var oldShaft = transform.Find("MainShaft");
            if (oldShaft && oldShaft.TryGetComponent<SpriteRenderer>(out var shaftSr)) shaftSr.enabled = false;
            underground = Layer("UndergroundChamber", "bld_dome_underground", Vector3.zero, 4);
            frame = Layer("DomeFrame", "base", new Vector3(0f, DomeOffsetY, 0f), 6);
            interior = Layer("DomeInterior", "bld_dome_interior", Vector3.zero, 7);
            GlassDomeLayer = Layer("GlassDomeLayer", "bld_dome_glass", Vector3.zero, GlassSortingOrder);
            CrackOverlay = Layer("GlassCrackOverlay", "bld_dome_cracks", new Vector3(0f, -.1f + DomeOffsetY, 0f), CrackSortingOrder);
            GlassDomeLayer.sortingOrder = GlassSortingOrder;
            CrackOverlay.sortingOrder = CrackSortingOrder;
            if (CrackOverlay.transform.localScale == Vector3.one)
                CrackOverlay.transform.localScale = new Vector3(1.18f, .92f, 1f);

            // Tắt các layer tách cũ vì art "base" mới đã gộp toàn bộ mái vòm + khoang ngầm.
            bool useUnifiedBase = ArtDatabase.Get("base") != null;
            if (useUnifiedBase)
            {
                if (underground) underground.enabled = false;
                if (interior) interior.enabled = false;
                if (GlassDomeLayer) GlassDomeLayer.enabled = false;
            }
            CrackOverlay.enabled = false;
            EnsureGlassMask();
            BuildGlassCollision();
        }

        private void EnsureGlassMask()
        {
            var maskSprite = ArtDatabase.GetSprite("dome_glass_mask");
            if (!maskSprite || !frame) return;
            glassMask = frame.GetComponent<SpriteMask>();
            if (!glassMask) glassMask = frame.gameObject.AddComponent<SpriteMask>();
            glassMask.sprite = maskSprite;
            glassMask.isCustomRangeActive = true;
            glassMask.frontSortingLayerID = frame.sortingLayerID;
            glassMask.backSortingLayerID = frame.sortingLayerID;
            glassMask.frontSortingOrder = CrackSortingOrder;
            glassMask.backSortingOrder = CrackSortingOrder - 1;
        }

        public Vector3 RandomGlassPoint()
        {
            float angle = Random.Range(20f, 160f) * Mathf.Deg2Rad;
            Vector2 local = ArcCenter + new Vector2(DomeRadiusX * Mathf.Cos(angle), DomeRadiusY * Mathf.Sin(angle));
            return transform.TransformPoint(local);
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
            Vector2 inward = (ArcCenter - local).normalized;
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

            if (!impactCrackRoot)
            {
                var found = transform.Find("ImpactCracks");
                if (found) impactCrackRoot = found;
                else
                {
                    var container = new GameObject("ImpactCracks");
                    container.transform.SetParent(transform, false);
                    impactCrackRoot = container.transform;
                }
            }

            ImpactCrack crack;
            if (impactCracks.Count >= MaxImpactCracks)
            {
                crack = impactCracks[0];
                impactCracks.RemoveAt(0);
            }
            else
            {
                var go = new GameObject("CrackDecal", typeof(SpriteRenderer));
                go.transform.SetParent(impactCrackRoot, false);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sortingLayerID = frame.sortingLayerID;
                sr.sortingOrder = CrackSortingOrder;
                sr.maskInteraction = glassMask ? SpriteMaskInteraction.VisibleInsideMask : SpriteMaskInteraction.None;
                crack = new ImpactCrack { renderer = sr };
            }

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
                if (impactCracks[i].renderer) Destroy(impactCracks[i].renderer.gameObject);
            impactCracks.Clear();
        }

        private void BuildGlassCollision()
        {
            var shell = GlassDomeLayer.GetComponent<EdgeCollider2D>();
            if (!shell) shell = GlassDomeLayer.gameObject.AddComponent<EdgeCollider2D>();
            const int segments = 24;
            glassOutline = new Vector2[segments + 3];
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.PI * i / segments;
                glassOutline[i + 1] = ArcCenter + new Vector2(DomeRadiusX * Mathf.Cos(angle), DomeRadiusY * Mathf.Sin(angle));
            }
            // Chôn hai đầu khung qua mặt sàn (đã hạ theo DomeOffsetY) để không lọt qua chân kính.
            glassOutline[0] = new Vector2(DomeRadiusX, -.2f + DomeOffsetY);
            glassOutline[glassOutline.Length - 1] = new Vector2(-DomeRadiusX, -.2f + DomeOffsetY);
            shell.points = glassOutline;
        }

        public Vector3 GlassContact(Vector3 source)
        {
            Vector2 local = (Vector2)transform.InverseTransformPoint(source) - ArcCenter;
            local.y = Mathf.Max(0f, local.y);
            float angle = local.sqrMagnitude < .0001f ? Mathf.PI * .5f : Mathf.Atan2(local.y / DomeRadiusY, local.x / DomeRadiusX);
            return transform.TransformPoint(ArcCenter + new Vector2(DomeRadiusX * Mathf.Cos(angle), DomeRadiusY * Mathf.Sin(angle)));
        }

        public bool TryTraceGlass(Vector3 from, Vector3 to, out Vector3 contact)
        {
            contact = default;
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
                    start.y + delta.y * shotTime >= 0f)
                    firstHit = Mathf.Min(firstHit, shotTime);
            }
            if (float.IsPositiveInfinity(firstHit)) return false;
            contact = transform.TransformPoint(start + delta * firstHit);
            return true;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private SpriteRenderer Layer(string name, string id, Vector3 defaultPosition, int order)
        {
            var child = transform.Find(name);
            bool created = false;
            if (!child)
            {
                child = new GameObject(name, typeof(SpriteRenderer)).transform;
                child.SetParent(transform, false);
                child.localPosition = defaultPosition;
                created = true;
            }
            var renderer = child.GetComponent<SpriteRenderer>();
            if (created)
            {
                renderer.sortingLayerID = GetComponent<SpriteRenderer>().sortingLayerID;
                renderer.sortingOrder = order;
            }
            // Giữ material sprite mặc định để đồng bộ ánh sáng 2D của màn chơi.
            var visual = child.GetComponent<DefenseVisual>();
            if (!visual) visual = child.gameObject.AddComponent<DefenseVisual>();
            visual.artId = id;
            if (Application.isPlaying)
            {
                var art = child.GetComponent<ArtSprite>();
                if (!art) art = child.gameObject.AddComponent<ArtSprite>();
                art.Play(id);
            }
            return renderer;
        }

        public void SetCondition(int current, int maximum, bool upgraded)
        {
            if (!GlassDomeLayer) Initialize();
            bool useUnifiedBase = ArtDatabase.Get("base") != null;
            bool useLocalizedCracks = ArtDatabase.Get("dome_crack_impact") != null;
            GlassDomeLayer.enabled = !useUnifiedBase && current > 0;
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
                        if (last.renderer) Destroy(last.renderer.gameObject);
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
            if (interior) interior.color = current == 0 ? new Color(.35f, .3f, .4f) : Color.white;
        }
    }
}
