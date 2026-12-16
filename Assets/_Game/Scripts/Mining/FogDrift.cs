using System.Collections.Generic;
using UnityEngine;

namespace Underlab.Mining
{
    [RequireComponent(typeof(SpriteRenderer))]
    [DefaultExecutionOrder(40)]
    public class FogDrift : MonoBehaviour
    {
        [Tooltip("Tốc độ theo đơn vị thế giới mỗi giây. Dương trôi sang phải, âm trôi sang trái.")]
        [SerializeField] private float horizontalSpeed = 0.3f;
        [SerializeField] private Camera viewCamera;

        private readonly List<SpriteRenderer> tiles = new List<SpriteRenderer>();
        private SpriteRenderer source;
        private double startedAt;

        private void Awake() => source = GetComponent<SpriteRenderer>();

        private void OnEnable() => startedAt = Time.timeAsDouble;

        private void OnDisable()
        {
            source.forceRenderingOff = false;
            foreach (var tile in tiles) tile.enabled = false;
        }

        private void LateUpdate()
        {
            if (!viewCamera) viewCamera = Camera.main;
            if (!viewCamera || !viewCamera.orthographic || !source.sprite) return;

            float spriteWidth = source.sprite.bounds.size.x;
            float worldWidth = source.bounds.size.x;
            if (worldWidth <= 0f) return;

            // Hai ô liên tiếp lật đối xứng để hai mép dùng cùng texel, rồi lặp lại sau đúng hai ô.
            float phase = (float)(((Time.timeAsDouble - startedAt) * horizontalSpeed) % (2d * worldWidth));
            float span = viewCamera.orthographicSize * viewCamera.aspect;
            float cameraOffset = viewCamera.transform.position.x - source.bounds.center.x;
            int nearest = Mathf.RoundToInt((cameraOffset - phase) / worldWidth);
            int radius = Mathf.CeilToInt(span / worldWidth + 0.5f);
            int count = 2 * radius + 1;
            while (tiles.Count < count) AddTile();

            for (int i = 0; i < count; i++)
            {
                int column = nearest + i - radius;
                var tile = tiles[i];
                tile.transform.localPosition = new Vector3((phase / worldWidth + column) * spriteWidth, 0f, 0f);
                tile.flipX = source.flipX ^ ((column & 1) != 0);
                tile.enabled = true;
            }

            for (int i = count; i < tiles.Count; i++) tiles[i].enabled = false;
            source.forceRenderingOff = true;
        }

        private void AddTile()
        {
            var child = new GameObject("Fog Tile") { layer = gameObject.layer };
            child.transform.SetParent(transform, false);
            var tile = child.AddComponent<SpriteRenderer>();
            tile.sprite = source.sprite;
            tile.sharedMaterial = source.sharedMaterial;
            tile.color = source.color;
            tile.sortingLayerID = source.sortingLayerID;
            tile.sortingOrder = source.sortingOrder;
            tile.flipY = source.flipY;
            tiles.Add(tile);
        }
    }
}
