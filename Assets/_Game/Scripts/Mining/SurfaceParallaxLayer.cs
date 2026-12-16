using Underlab.Art;
using UnityEngine;

namespace Underlab.Mining
{
    [RequireComponent(typeof(SpriteRenderer))]
    [DefaultExecutionOrder(30)]
    public class SurfaceParallaxLayer : MonoBehaviour
    {
        [SerializeField] private string artId;
        [SerializeField] private Camera view;
        [Tooltip("0 bám theo camera, 1 đứng yên trong thế giới.")]
        [SerializeField] private Vector2 parallaxFactor;
        [Tooltip("0 giữ nguyên kích thước trên màn hình, 1 zoom như địa hình.")]
        [SerializeField, Min(0f)] private float zoomFactor;

        private Vector3 basePosition, baseScale;
        private Vector2 referenceOrigin;
        private float baseOrthoSize, baseWidth, centerOffsetX;

        private void Awake()
        {
            if (!view) view = Camera.main;
            if (!view || !view.orthographic)
            {
                enabled = false;
                return;
            }

            var layer = GetComponent<SpriteRenderer>();
            var sprite = ArtDatabase.GetSprite(artId);
            if (sprite) layer.sprite = sprite;
            basePosition = transform.position;
            baseScale = transform.localScale;
            referenceOrigin = view.transform.position;
            baseOrthoSize = view.orthographicSize;
            baseWidth = layer.bounds.size.x;
            centerOffsetX = layer.bounds.center.x - basePosition.x;
        }

        private void LateUpdate()
        {
            if (baseWidth <= 0f) return;
            Vector2 cameraPosition = view.transform.position;
            float halfWidth = view.orthographicSize * view.aspect;
            float zoomRatio = view.orthographicSize / baseOrthoSize;
            float scale = Mathf.LerpUnclamped(zoomRatio, 1f, zoomFactor);
            // Ảnh đơn phải phủ đủ chiều ngang cả khi cửa sổ game rất rộng.
            scale = Mathf.Max(scale, 2f * halfWidth / baseWidth);
            Vector2 offset = ((Vector2)basePosition - referenceOrigin) * scale
                - Vector2.Scale(cameraPosition - referenceOrigin, parallaxFactor);
            float margin = Mathf.Max(0f, baseWidth * scale * 0.5f - halfWidth);
            float centerOffset = centerOffsetX * scale;
            offset.x = Mathf.Clamp(offset.x + centerOffset, -margin, margin) - centerOffset;
            Vector2 position = cameraPosition + offset;
            transform.position = new Vector3(position.x, position.y, basePosition.z);
            transform.localScale = new Vector3(baseScale.x * scale, baseScale.y * scale, baseScale.z);
        }
    }
}
