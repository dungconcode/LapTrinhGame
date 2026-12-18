using Underlab.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Underlab.Defense
{
    /// <summary>
    /// Thanh máu nhỏ bám trên đầu quái (mini boss). Đọc Enemy.Health / Enemy.Maximum, ẩn khi chết.
    /// Khung và ruột là SpriteRenderer chế độ Sliced lấy theo art id; cả thanh xếp lớp ở sortingOrder 14.
    /// </summary>
    [RequireComponent(typeof(Enemy))]
    public class MiniBossHpBar : MonoBehaviour
    {
        [SerializeField] private string frameArtId = "ui_miniboss_hp_frame", fillArtId = "ui_miniboss_hp_fill";
        [Tooltip("Kích thước khung và ruột (đơn vị thế giới, không phụ thuộc scale của quái)")]
        [SerializeField] private Vector2 frameSize = new Vector2(1.6f, .24f), fillSize = new Vector2(1.48f, .14f);
        [Tooltip("Độ cao đỉnh đầu so với gốc quái, đơn vị local trước scale. 0 = tự đo từ hình lúc xuất hiện")]
        [SerializeField, Min(0f)] private float headHeight;
        [Tooltip("Khoảng hở phía trên đầu (đơn vị thế giới)")]
        [SerializeField] private float gap = .2f;
        [SerializeField] private int sortingOrder = 14;
        [SerializeField, Min(0f), Tooltip("Tốc độ trượt ruột về giá trị máu mới (0 = tức thì)")]
        private float fillSpeed = 6f;

        private Enemy enemy;
        private SpriteRenderer body;
        private Transform bar;
        private SpriteRenderer frame, fill;
        private float shown = 1f, measuredHeight;

        private void Awake()
        {
            enemy = GetComponent<Enemy>();
            body = GetComponent<SpriteRenderer>();
            // Dùng lại thanh có sẵn nếu prefab đã chứa (tránh nhân đôi), không thì tạo mới lúc chạy.
            bar = transform.Find(BarName);
            if (!bar)
            {
                bar = new GameObject(BarName).transform;
                bar.SetParent(transform, false);
            }
            var group = bar.GetComponent<SortingGroup>();
            if (!group) group = bar.gameObject.AddComponent<SortingGroup>();
            group.sortingOrder = sortingOrder;
            if (body) group.sortingLayerID = body.sortingLayerID;
            frame = MakePart("Frame", frameArtId, 0);
            fill = MakePart("Fill", fillArtId, 1);
        }

        private const string BarName = "HeadHpBar";

        private SpriteRenderer MakePart(string name, string artId, int order)
        {
            var part = bar.Find(name);
            var go = part ? part.gameObject : new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(bar, false);
            var sr = go.GetComponent<SpriteRenderer>();
            if (!sr) sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtDatabase.GetSprite(artId);
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.sortingOrder = order;
            return sr;
        }

        private void OnEnable()
        {
            shown = 1f;
            measuredHeight = 0f;
        }

        private void LateUpdate()
        {
            bool alive = enemy.Health > 0f && enemy.Maximum > 0f && frame.sprite && fill.sprite;
            bar.gameObject.SetActive(alive);
            if (!alive) return;

            // Đo đỉnh hình một lần sau khi Enemy.Initialize đặt tư thế đứng.
            if (headHeight <= 0f && measuredHeight <= 0f && body && body.sprite)
                measuredHeight = body.sprite.bounds.max.y;
            float height = headHeight > 0f ? headHeight : measuredHeight;

            // Giữ kích thước thế giới cố định dù quái scale theo visualScale.
            Vector3 lossy = transform.lossyScale;
            bar.localScale = new Vector3(SafeInverse(lossy.x), SafeInverse(lossy.y), 1f);
            bar.position = transform.position + Vector3.up * (height * Mathf.Abs(lossy.y) + gap + frameSize.y * .5f);

            float target = Mathf.Clamp01(enemy.Health / enemy.Maximum);
            shown = fillSpeed > 0f ? Mathf.MoveTowards(shown, target, fillSpeed * Time.deltaTime) : target;
            if (shown < target) shown = target;

            frame.size = frameSize;
            float width = fillSize.x * shown;
            fill.enabled = width > .001f;
            fill.size = new Vector2(width, fillSize.y);
            // Ruột neo bên trái khung (sprite pivot giữa).
            fill.transform.localPosition = new Vector3((width - fillSize.x) * .5f, 0f, 0f);
        }

        private static float SafeInverse(float v) => Mathf.Abs(v) > .0001f ? 1f / v : 1f;
    }
}
