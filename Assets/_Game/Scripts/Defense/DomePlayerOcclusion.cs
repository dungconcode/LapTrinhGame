using System.Collections.Generic;
using UnityEngine;

namespace Underlab.Defense
{
    [DefaultExecutionOrder(50)]
    public class DomePlayerOcclusion : MonoBehaviour
    {
        private static readonly int MainTexture = Shader.PropertyToID("_MainTex");
        private readonly List<Renderer> renderers = new List<Renderer>();
        private readonly Dictionary<Renderer, Material> originalMaterials = new Dictionary<Renderer, Material>();
        private MaterialPropertyBlock properties;
        private GameObject player;
        private CapsuleCollider2D headCollider;
        private SpriteMask mask;
        private Material clippedMaterial;
        private Bounds maskBounds;

        public void Initialize(SpriteMask domeMask)
        {
            mask = domeMask;
            maskBounds = mask.sprite.bounds;
            if (!clippedMaterial)
            {
                var shader = Resources.Load<Shader>("DomePlayerClip");
                if (!shader) return;
                properties = new MaterialPropertyBlock();
                clippedMaterial = new Material(shader);
            }
            clippedMaterial.SetTexture("_DomeMask", mask.sprite.texture);
            clippedMaterial.SetVector("_DomeRect", new Vector4(maskBounds.min.x, maskBounds.min.y,
                1f / maskBounds.size.x, 1f / maskBounds.size.y));

            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root.name == "Player")
                {
                    player = root;
                    var head = player.transform.Find("DomeHeadCollider");
                    if (head) headCollider = head.GetComponent<CapsuleCollider2D>();
                    break;
                }
        }

        private void Start()
        {
            if (headCollider && player.TryGetComponent<CapsuleCollider2D>(out var body))
                headCollider.sharedMaterial = body.sharedMaterial;
        }

        internal bool IsInside()
        {
            if (!player || !mask) return false;
            Vector3 local = mask.transform.InverseTransformPoint(player.transform.position);
            // Tính theo hệ toạ độ của DomeMask để khớp khi Base đổi tỉ lệ hoặc cao độ.
            return player.activeInHierarchy && Mathf.Abs(local.x) <= DomeVisual.DomeRadiusX &&
                local.y >= 0.05f && local.y <= maskBounds.max.y;
        }

        private void FixedUpdate()
        {
            if (headCollider && player && mask)
            {
                // Capsule thân vẫn dùng cho đào và cửa hầm. Collider đầu chỉ hoạt động trong vòm.
                headCollider.enabled = IsInside();
            }
        }

        private void LateUpdate()
        {
            if (!player || !clippedMaterial) return;

            if (!IsInside())
            {
                RestoreMaterials();
                return;
            }

            clippedMaterial.SetMatrix("_WorldToDome", mask.transform.worldToLocalMatrix);
            player.GetComponentsInChildren(true, renderers);
            foreach (var renderer in renderers)
            {
                if (!(renderer is SpriteRenderer || renderer is MeshRenderer || renderer is ParticleSystemRenderer))
                    continue;
                if (renderer.sharedMaterial == clippedMaterial) continue;
                var original = renderer.sharedMaterial;
                originalMaterials[renderer] = original;
                if (renderer is ParticleSystemRenderer && original)
                {
                    renderer.GetPropertyBlock(properties);
                    properties.SetTexture(MainTexture, original.mainTexture ? original.mainTexture : Texture2D.whiteTexture);
                    renderer.SetPropertyBlock(properties);
                }
                renderer.sharedMaterial = clippedMaterial;
            }
        }

        private void OnDisable()
        {
            if (headCollider) headCollider.enabled = false;
            RestoreMaterials();
        }

        private void OnDestroy()
        {
            if (clippedMaterial) Destroy(clippedMaterial);
        }

        private void RestoreMaterials()
        {
            foreach (var entry in originalMaterials)
                if (entry.Key && entry.Key.sharedMaterial == clippedMaterial)
                    entry.Key.sharedMaterial = entry.Value;
            originalMaterials.Clear();
        }
    }
}
