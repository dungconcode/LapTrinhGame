using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlab.Player
{
    [RequireComponent(typeof(PlayerController))]
    [DisallowMultipleComponent]
    public sealed class PlayerSpawnIntro : MonoBehaviour
    {
        [SerializeField] private Material materialize;
        [SerializeField] private ParticleSystem lightningAura;
        [SerializeField, Min(.1f)] private float duration = 1.55f;

        private PlayerController player;
        private SpriteRenderer source;
        private MeshRenderer overlay;
        private Mesh mesh;
        private MaterialPropertyBlock properties;
        private ParticleSystem aura;
        private float elapsed;
        private bool prepared;
        private bool originalRenderingOff;
        public bool Playing { get; private set; }

        private static readonly int TextureId = Shader.PropertyToID("_MainTex");
        private static readonly int SpriteUvId = Shader.PropertyToID("_SpriteUV");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");

        public void Prepare()
        {
            if (prepared || !isActiveAndEnabled || !materialize || !lightningAura) return;
            player = GetComponent<PlayerController>();
            source = player.VisualRenderer;
            if (!source || !source.sprite) return;

            player.SetSpawnLock(true);
            originalRenderingOff = source.forceRenderingOff;
            source.forceRenderingOff = true;
            prepared = true;
        }

        public void Play()
        {
            if (Playing) return;
            Prepare();
            if (!prepared) return;
            CreateOverlay(source.sprite);

            aura = Instantiate(lightningAura, source.bounds.center, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(aura.gameObject, gameObject.scene);
            foreach (var particles in aura.GetComponentsInChildren<ParticleSystem>())
            {
                var settings = particles.main;
                settings.useUnscaledTime = true;
            }
            foreach (var renderer in aura.GetComponentsInChildren<ParticleSystemRenderer>())
            {
                renderer.sortingLayerID = source.sortingLayerID;
                renderer.sortingOrder = source.sortingOrder + 2;
            }
            aura.Play(true);
            elapsed = 0f;
            Playing = true;
        }

        private void CreateOverlay(Sprite sprite)
        {
            var rect = sprite.textureRect;
            var scale = sprite.pixelsPerUnit;
            var size = rect.size / scale;
            var min = (sprite.textureRectOffset - sprite.pivot) / scale;
            float pad = size.y * .07f;
            float left = min.x - pad, right = min.x + size.x + pad;
            float bottom = min.y - pad, top = min.y + size.y + pad;
            float u = pad / size.x, v = pad / size.y;

            var quad = new GameObject("Materialize silhouette");
            quad.layer = source.gameObject.layer;
            // Đặt VFX cạnh Player để hệ thống che trong vòm chỉ đổi material của nhân vật.
            SceneManager.MoveGameObjectToScene(quad, gameObject.scene);
            var anchor = source.transform;
            quad.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
            quad.transform.localScale = anchor.lossyScale;
            mesh = new Mesh { name = "Materialize silhouette" };
            mesh.vertices = new Vector3[] { new(left, bottom), new(left, top), new(right, top), new(right, bottom) };
            mesh.uv = new Vector2[] { new(-u, -v), new(-u, 1f + v), new(1f + u, 1f + v), new(1f + u, -v) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            quad.AddComponent<MeshFilter>().sharedMesh = mesh;
            overlay = quad.AddComponent<MeshRenderer>();
            overlay.sharedMaterial = materialize;
            overlay.sortingLayerID = source.sortingLayerID;
            overlay.sortingOrder = source.sortingOrder + 1;

            properties ??= new MaterialPropertyBlock();
            var atlas = sprite.texture;
            properties.SetTexture(TextureId, atlas);
            properties.SetVector(SpriteUvId, new Vector4(rect.x / atlas.width, rect.y / atlas.height,
                                                       rect.width / atlas.width, rect.height / atlas.height));
            properties.SetFloat(AspectId, size.x / size.y);
            properties.SetFloat(ProgressId, 0f);
            overlay.SetPropertyBlock(properties);
        }

        private void LateUpdate()
        {
            if (!Playing) return;
            // Giữ đủ các nhịp bung sáng khi frame đầu vừa tải scene bị chậm.
            elapsed += Mathf.Min(Time.unscaledDeltaTime, .05f);
            float progress = elapsed / duration;
            if (progress >= 1f)
            {
                Finish(true);
                return;
            }

            // Từ lúc silhouette trắng đã kín, phủ mờ dần trên sprite đang dùng material gốc.
            if (progress >= .54f) source.forceRenderingOff = originalRenderingOff;
            properties.SetFloat(ProgressId, progress);
            overlay.SetPropertyBlock(properties);
        }

        private void Finish(bool drainAura)
        {
            if (!prepared) return;
            prepared = Playing = false;
            if (overlay) Destroy(overlay.gameObject);
            if (mesh) Destroy(mesh);
            if (source) source.forceRenderingOff = originalRenderingOff;
            if (player) player.SetSpawnLock(false);
            if (!aura) return;
            if (drainAura)
            {
                aura.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(aura.gameObject, 2f);
            }
            else Destroy(aura.gameObject);
            aura = null;
        }

        internal void Cancel() => Finish(false);

        private void OnDisable() => Cancel();
    }
}
