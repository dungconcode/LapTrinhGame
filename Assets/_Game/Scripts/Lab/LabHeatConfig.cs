using Underlab.Core;
using UnityEngine;

namespace Underlab.Lab
{
    [CreateAssetMenu(menuName = "Underlab/Lab/Heat Config")]
    public sealed class LabHeatConfig : ScriptableObject
    {
        public Vector2 acidCenter = new(.40f, .80f), acidWidth = new(.12f, .28f);
        public Vector2 fireCenter = new(.55f, .82f), fireWidth = new(.12f, .26f);
        public Vector2 iceCenter = new(.15f, .50f), iceWidth = new(.12f, .26f);
        public Vector2 bounds = new(.08f, .92f), startRange = new(.10f, .90f);
        public float startGap = .15f, centerChange = .12f, widthChange = .06f;
        public Vector2 tutorialZone = new(.55f, .80f);
        [Range(0, 1)] public float tutorialStart = .30f;

        internal Vector2 Roll(AmmoType type, Vector2 previous)
        {
            var (centers, widths) = type switch
            {
                AmmoType.Acid => (acidCenter, acidWidth),
                AmmoType.Fire => (fireCenter, fireWidth),
                AmmoType.Ice => (iceCenter, iceWidth),
                _ => throw new System.ArgumentOutOfRangeException(nameof(type))
            };
            float lastCenter = (previous.x + previous.y) / 2f;
            float lastWidth = previous.y - previous.x;
            for (int i = 0; i < 24; i++)
            {
                float width = Random.Range(widths.x, widths.y);
                float half = width / 2f;
                float center = Random.Range(Mathf.Max(centers.x, bounds.x + half),
                    Mathf.Min(centers.y, bounds.y - half));
                if (Mathf.Abs(center - lastCenter) >= centerChange || Mathf.Abs(width - lastWidth) >= widthChange)
                    return new Vector2(center - half, center + half);
            }

            // Chọn đầu xa hơn của khoảng độ rộng nếu các lần thử đều quá giống.
            float radius = (lastWidth < (widths.x + widths.y) / 2f ? widths.y : widths.x) / 2f;
            float middle = (centers.x + centers.y) / 2f;
            return new Vector2(middle - radius, middle + radius);
        }

        internal float Initial(Vector2 zone)
        {
            float left = zone.x - startGap, right = zone.y + startGap;
            if (left >= startRange.x && (right > startRange.y || Random.value < .5f))
                return Random.Range(startRange.x, left);
            return Random.Range(right, startRange.y);
        }
    }
}
