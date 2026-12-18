using UnityEngine;
using Underlab.Art;

namespace Underlab.Mining
{
    /// <summary>
    /// 1 lớp nền parallax. SpriteRenderer ở chế độ Tiled nên ảnh tự lặp, phủ vùng rộng.
    ///   follow = (1,1): dính chặt camera (xa vô cực) · (0,0): đứng yên như vật trong thế giới.
    /// Vị trí = anchor + camera * follow.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    [DefaultExecutionOrder(30)]
    public class ParallaxLayer : MonoBehaviour
    {
        [SerializeField] private string artId;
        [SerializeField] private Vector2 follow = new Vector2(0.5f, 0.5f);
        [SerializeField] private Vector2 anchor;
        [Tooltip("Kích thước vùng phủ (đơn vị thế giới)")]
        [SerializeField] private Vector2 size = new Vector2(200f, 60f);
        [SerializeField] private Color tint = Color.white;
        [Tooltip("Bật: hiện 1 ảnh duy nhất phóng to phủ kín vùng size (giữ tỉ lệ), không lặp")]
        [SerializeField] private bool singleImage;
        [SerializeField] private Transform cameraTransform;
        [Tooltip("0 rung như địa hình, 1 bám theo toàn bộ độ rung của camera.")]
        [SerializeField, Range(0, 1)] private float shakeFollow;
        private Underlab.Player.CameraFollow cameraFollow;

        private SpriteRenderer sr;

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            if (cameraTransform) cameraFollow = cameraTransform.GetComponent<Underlab.Player.CameraFollow>();
            Apply();
        }

        private void OnValidate()
        {
            if (sr == null) sr = GetComponent<SpriteRenderer>();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall += () => { if (this != null) Apply(); };
#endif
        }

        private void Apply()
        {
            var sprite = ArtDatabase.GetSprite(artId);
            if (sprite != null) sr.sprite = sprite;
            sr.color = tint;
            if (singleImage && sr.sprite != null)
            {
                // Phóng đều 2 trục cho ảnh phủ kín size (kiểu "cover"), phần thừa tràn ra ngoài.
                sr.drawMode = SpriteDrawMode.Simple;
                var s = sr.sprite.bounds.size;
                float k = Mathf.Max(size.x / s.x, size.y / s.y);
                transform.localScale = new Vector3(k, k, 1f);
            }
            else
            {
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.tileMode = SpriteTileMode.Continuous;
                sr.size = size;
                transform.localScale = Vector3.one;
            }
            UpdatePosition();
        }

        private void LateUpdate() => UpdatePosition();

        private void UpdatePosition()
        {
            Vector2 cam = cameraTransform != null ? (Vector2)cameraTransform.position : Vector2.zero;
            Vector2 shake = cameraFollow ? cameraFollow.ShakeOffset : Vector3.zero;
            var p = anchor + Vector2.Scale(cam - shake, follow) + shake * shakeFollow;
            transform.position = new Vector3(p.x, p.y, transform.position.z);
        }
    }
}
