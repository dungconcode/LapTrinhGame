using System.Collections.Generic;
using Underlab.Art;
using UnityEngine;
using Random = System.Random;

namespace Underlab.Mining
{
    public partial class TerrainGenerator
    {
        [SerializeField, Tooltip("Cho phép trang trí nền hang trong scene này.")]
        private bool useCaveDecals;
        private Transform decalRoot;
        private static readonly HashSet<string> MissingDecals = new HashSet<string>();

        private sealed class DecalPlacement
        {
            public Sprite sprite;
            public Vector2 center, halfSize;
            public float nearestSq = float.PositiveInfinity;
        }

        private void ClearDecals()
        {
            if (!decalRoot) return;
            decalRoot.gameObject.SetActive(false);
            Destroy(decalRoot.gameObject);
            decalRoot = null;
        }

        private void PaintDecals(int seed)
        {
            if (!Application.isPlaying || !useCaveDecals || !config.enableDecals ||
                config.decalOpacity <= 0f || config.caveDecals == null) return;

            var small = new List<(TerrainConfig.CaveDecal rule, Sprite sprite)>();
            var large = new List<(TerrainConfig.CaveDecal rule, Sprite sprite)>();
            foreach (var rule in config.caveDecals)
            {
                if (rule == null || rule.weight <= 0f || rule.scale <= 0f) continue;
                var sprite = ArtDatabase.GetSprite(rule.artId);
                if (!sprite)
                {
                    if (MissingDecals.Add(rule.artId))
                        Debug.LogWarning($"[Terrain] Thiếu decal nền hang '{rule.artId}', bỏ qua.", this);
                    continue;
                }
                (rule.small ? small : large).Add((rule, sprite));
            }

            int top = Mathf.Max(1, SurfaceBandRows);
            int area = Width * (Depth - top);
            int smallCount = small.Count == 0 ? 0 : Mathf.RoundToInt(area * Mathf.Clamp01(config.smallDecalDensity));
            int largeCount = large.Count == 0 ? 0 : Mathf.RoundToInt(area * Mathf.Clamp01(config.largeDecalDensity));
            if (smallCount + largeCount <= 0) return;

            var terrain = tilemap.transform;
            decalRoot = new GameObject("Terrain Decals").transform;
            decalRoot.SetParent(terrain.parent, false);
            decalRoot.SetLocalPositionAndRotation(terrain.localPosition, terrain.localRotation);
            decalRoot.localScale = terrain.localScale;
            decalRoot.gameObject.layer = tilemap.gameObject.layer;
            var source = caveVisuals.GetComponent<Renderer>();
            var random = new Random(seed ^ 0x4D32B971);
            var placed = new List<DecalPlacement>(smallCount + largeCount);
            float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());

            // Chọn mẫu trước, ưu tiên khung lớn khó đặt. Các khung nhỏ còn nhiều chỗ để chọn sau.
            var plan = new List<(Sprite sprite, TerrainConfig.CaveDecal rule, float angle, Vector2 half, float priority)>();
            void Plan(List<(TerrainConfig.CaveDecal rule, Sprite sprite)> choices, int count)
            {
                float total = 0f;
                foreach (var item in choices) total += item.rule.weight;
                for (int i = 0; i < count; i++)
                {
                    float pick = Range(0f, total);
                    foreach (var item in choices)
                    {
                        pick -= item.rule.weight;
                        if (pick > 0f) continue;
                        float angle = item.rule.small ? Range(-8f, 8f) : 0f;
                        var size = (Vector2)item.sprite.bounds.extents * item.rule.scale;
                        float rad = Mathf.Abs(angle) * Mathf.Deg2Rad;
                        var half = size * Mathf.Cos(rad) + new Vector2(size.y, size.x) * Mathf.Sin(rad);
                        // Trộn thứ tự để không đặt liên tiếp cả nhóm cùng một mẫu.
                        plan.Add((item.sprite, item.rule, angle, half, half.x * half.y + Range(0f, 1.2f)));
                        break;
                    }
                }
            }
            Plan(small, smallCount);
            Plan(large, largeCount);
            plan.Sort((a, b) => b.priority.CompareTo(a.priority));
            foreach (var chosen in plan)
            {
                var half = chosen.half;
                if (half.x * 2 > Width || half.y * 2 > Depth - top) continue;

                // Giới hạn số lần thử khi chỉnh mật độ quá cao hoặc bản đồ quá hẹp.
                for (int attempt = 0; attempt < 100; attempt++)
                {
                    var center = chosen.rule.small
                        ? new Vector2(random.Next(MinX, MaxX + 1) + .5f + Range(-.1f, .1f),
                            -random.Next(top, Depth) - .5f + Range(-.1f, .1f))
                        : new Vector2(Range(MinX + half.x, MaxX + 1 - half.x), Range(-Depth + half.y, -top - half.y));
                    if (center.x - half.x < MinX || center.x + half.x > MaxX + 1 ||
                        center.y - half.y < -Depth || center.y + half.y > -top) continue;
                    if (!ReserveDecal(placed, chosen.sprite, center, half, config.decalSpacing)) continue;

                    var go = new GameObject(chosen.rule.artId, typeof(SpriteRenderer));
                    go.layer = decalRoot.gameObject.layer;
                    go.transform.SetParent(decalRoot, false);
                    go.transform.SetLocalPositionAndRotation(center, Quaternion.Euler(0f, 0f, chosen.angle));
                    go.transform.localScale = new Vector3(chosen.rule.scale, chosen.rule.scale, 1f);
                    var renderer = go.GetComponent<SpriteRenderer>();
                    renderer.sprite = chosen.sprite;
                    renderer.flipX = random.Next(2) == 0;
                    renderer.sortingLayerID = source.sortingLayerID;
                    renderer.sortingOrder = -10;
                    renderer.color = new Color(1f, 1f, 1f, config.decalOpacity);
                    break;
                }
            }
        }

        private static bool ReserveDecal(List<DecalPlacement> placed, Sprite sprite, Vector2 center,
            Vector2 half, float spacing)
        {
            float nearest = float.PositiveInfinity, same = float.PositiveInfinity;
            foreach (var other in placed)
            {
                var delta = center - other.center;
                float dx = Mathf.Abs(delta.x) - half.x - other.halfSize.x;
                float dy = Mathf.Abs(delta.y) - half.y - other.halfSize.y;
                if (dx < spacing && dy < spacing &&
                    (dx <= 0 || dy <= 0 || dx * dx + dy * dy < spacing * spacing)) return false;
                float distance = delta.sqrMagnitude;
                nearest = Mathf.Min(nearest, distance);
                if (other.sprite != sprite) continue;
                // Kiểm tra cả hai chiều vì hình mới có thể trở thành hàng xóm gần nhất của hình cũ.
                if (distance <= other.nearestSq) return false;
                same = Mathf.Min(same, distance);
            }
            if (same < float.PositiveInfinity && same <= nearest) return false;
            foreach (var other in placed)
                other.nearestSq = Mathf.Min(other.nearestSq, (center - other.center).sqrMagnitude);
            placed.Add(new DecalPlacement { sprite = sprite, center = center, halfSize = half, nearestSq = nearest });
            return true;
        }
    }
}
