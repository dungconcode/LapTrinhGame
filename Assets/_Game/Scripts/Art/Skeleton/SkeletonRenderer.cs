using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Underlab.Art
{
    /// <summary>
    /// Vẽ một SkeletonPose trong Unity:
    ///  - Mỗi slot dạng region -> 1 SpriteRenderer (transform cập nhật trực tiếp theo ma trận xương).
    ///  - Mỗi slot dạng mesh   -> 1 MeshFilter + MeshRenderer + Mesh động (cập nhật đỉnh weighted không GC).
    ///  - Đặt SortingGroup trên _RigVisual để toàn bộ các mảnh ghép sắp xếp thành 1 khối ở sortingOrder,
    ///    không ảnh hưởng tới các particle con khác (như lửa jetpack) trên cùng GameObject gốc.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class SkeletonRenderer : MonoBehaviour
    {
        public const float DefaultUnitsPerSpine = 0.40f * 1.1f / 256f; // 0.00171875 ô Unity / đơn vị Spine

        [Header("Dữ liệu Rig")]
        [SerializeField] private TextAsset skeletonJson;
        [SerializeField] private Sprite[] partSprites;

        [Header("Hiển thị")]
        [SerializeField] private Material overrideMaterial;
        [SerializeField, Min(0.0001f)] private float unitsPerSpine = DefaultUnitsPerSpine;
        [SerializeField] private bool ignoreFlameSlots = true;
        [SerializeField] private int sortingLayerId;
        [SerializeField] private int sortingOrder = 10;
        [SerializeField] private Color tint = Color.white;

        public SpineSkeletonData SkeletonData => skeletonData;
        public SkeletonPose Pose => pose;
        public float UnitsPerSpine => unitsPerSpine;
        public Transform VisualRoot => visualRoot;
        public bool FlipX => flipX;
        public int SortingOrder
        {
            get => sortingOrder;
            set
            {
                sortingOrder = value;
                if (sortingGroup != null) sortingGroup.sortingOrder = value;
            }
        }
        public int SortingLayerID => sortingLayerId;
        public Color Tint { get => tint; set => tint = value; }

        public void SetVisible(bool visible)
        {
            if (visualRoot != null && visualRoot.gameObject.activeSelf != visible)
                visualRoot.gameObject.SetActive(visible);
        }

        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly Dictionary<TextAsset, SpineSkeletonData> ParsedCache = new Dictionary<TextAsset, SpineSkeletonData>();

        private SpineSkeletonData skeletonData;
        private SkeletonPose pose;
        private Dictionary<string, Sprite> spriteLookup;
        private Material activeSpriteMaterial;
        private Material activeMeshMaterial;
        private Material fallbackMaterial;
        private SortingGroup sortingGroup;
        private Transform visualRoot;
        private SlotVisual[] slotVisuals;
        private MaterialPropertyBlock sharedMpb;
        private bool flipX;
        private Vector2 rootScale = Vector2.one;
        private Vector3 rootOffset = Vector3.zero;
        private bool initialized;

        private sealed class SlotVisual
        {
            public bool ignored;
            public bool isMeshSlot;
            public GameObject go;
            public Transform tr;
            public SpriteRenderer spriteRenderer;
            public MeshFilter meshFilter;
            public MeshRenderer meshRenderer;
            public Mesh mesh;
            public SpineAttachmentData boundMeshAttachment;
            public Sprite boundMeshSprite;
            public Color32 boundTint;
            public List<Vector3> meshVertices;
            public List<Vector2> meshUvs;
            public List<Color32> meshColors;
        }

        private void OnEnable()
        {
            if (Application.isPlaying && initialized && visualRoot != null)
            {
                visualRoot.gameObject.SetActive(true);
                RenderPose(pose);
                return;
            }
            Rebuild();
        }

        private void OnDisable()
        {
            if (Application.isPlaying)
            {
                // Giữ nguyên cây _RigVisual khi tắt/bật tạm thời (vd chui vào pháo) để không tốn GC.
                if (visualRoot != null) visualRoot.gameObject.SetActive(false);
                return;
            }
            CleanupVisuals();
        }

        private void OnDestroy()
        {
            CleanupVisuals();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this == null || !isActiveAndEnabled) return;
                if (!Application.isPlaying) ParsedCache.Clear();
                Rebuild();
            };
        }
#endif

        /// <summary>Khởi tạo lại dữ liệu skeleton và hệ thống slot renderer.</summary>
        public void Rebuild()
        {
            CleanupVisuals();
            initialized = false;

            if (skeletonJson == null) return;

            try
            {
                if (!ParsedCache.TryGetValue(skeletonJson, out skeletonData) || skeletonData == null)
                {
                    skeletonData = SpineSkeletonData.Parse(skeletonJson.text);
                    ParsedCache[skeletonJson] = skeletonData;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SkeletonRenderer] Lỗi đọc JSON '{skeletonJson.name}': {ex.Message}", this);
                return;
            }

            BuildSpriteLookup();
            EnsureMaterial();
            pose = new SkeletonPose(skeletonData);
            BuildSlotVisuals();
            initialized = true;

            RenderPose(pose);
        }

        /// <summary>Gán dữ liệu từ code hoặc editor tool rồi dựng lại rig.</summary>
        public void Configure(TextAsset json, Sprite[] sprites, Material mat = null, int order = 10, int layerId = 0)
        {
            skeletonJson = json;
            partSprites = sprites;
            if (mat != null) overrideMaterial = mat;
            sortingOrder = order;
            sortingLayerId = layerId;
            Rebuild();
        }

        /// <summary>Cập nhật vị trí/hình học toàn bộ slot theo tư thế hiện tại (không cấp phát GC).</summary>
        public void RenderPose(SkeletonPose currentPose)
        {
            if (!initialized || currentPose == null || slotVisuals == null) return;

            if (sortingGroup != null)
            {
                if (sortingGroup.sortingLayerID != sortingLayerId) sortingGroup.sortingLayerID = sortingLayerId;
                if (sortingGroup.sortingOrder != sortingOrder) sortingGroup.sortingOrder = sortingOrder;
            }

            var drawOrder = currentPose.DrawOrder;
            var slots = skeletonData.slots;
            var bones = currentPose.Bones;
            var attachments = currentPose.SlotAttachments;

            for (int orderIdx = 0; orderIdx < drawOrder.Length; orderIdx++)
            {
                int slotIdx = drawOrder[orderIdx];
                var vis = slotVisuals[slotIdx];
                if (vis == null || vis.ignored) continue;

                string attName = attachments[slotIdx];
                var att = skeletonData.GetAttachment(slotIdx, attName);
                if (att == null || !TryGetSprite(att.path, out var sprite))
                {
                    SetSlotVisible(vis, false);
                    continue;
                }

                var bone = bones[slots[slotIdx].boneIndex];
                if (att.type == SpineAttachmentType.Region)
                    UpdateRegionSlot(vis, bone, att, sprite, orderIdx);
                else
                    UpdateMeshSlot(vis, bones, bone, att, sprite, orderIdx);
            }
        }

        public void SetFlipX(bool flip)
        {
            if (flipX == flip) return;
            flipX = flip;
            ApplyVisualRootTransform();
        }

        public void SetRootScaleAndOffset(Vector2 scale, Vector3 localOffset)
        {
            rootScale = scale;
            rootOffset = localOffset;
            ApplyVisualRootTransform();
        }

        private void ApplyVisualRootTransform()
        {
            if (visualRoot == null) return;
            float sx = flipX ? -rootScale.x : rootScale.x;
            visualRoot.localScale = new Vector3(sx, rootScale.y, 1f);
            visualRoot.localPosition = rootOffset;
        }

        public Vector3 GetBoneLocalPosition(string boneName)
        {
            var b = pose?.FindBone(boneName);
            return b != null ? new Vector3(b.wx * unitsPerSpine, b.wy * unitsPerSpine, 0f) : Vector3.zero;
        }

        public Vector3 GetBoneWorldPosition(string boneName)
        {
            var local = GetBoneLocalPosition(boneName);
            return visualRoot != null ? visualRoot.TransformPoint(local) : transform.TransformPoint(local);
        }

        public SpriteRenderer GetSpriteSlot(string slotName)
        {
            int index = skeletonData?.FindSlotIndex(slotName) ?? -1;
            return index >= 0 && slotVisuals != null ? slotVisuals[index]?.spriteRenderer : null;
        }

        private void UpdateRegionSlot(
            SlotVisual vis, SkeletonBoneState bone, SpineAttachmentData att, Sprite sprite, int orderIdx)
        {
            var sr = vis.spriteRenderer;
            if (sr == null) return;

            if (sr.sprite != sprite) sr.sprite = sprite;
            sr.sortingLayerID = sortingLayerId;
            sr.sortingOrder = orderIdx;
            sr.color = tint;
            if (!sr.enabled) sr.enabled = true;

            float rad = att.rotation * Mathf.Deg2Rad;
            float cosR = Mathf.Cos(rad), sinR = Mathf.Sin(rad);
            float ax = cosR * att.scaleX, bx = -sinR * att.scaleY;
            float cx = sinR * att.scaleX, dx =  cosR * att.scaleY;

            float wa = bone.a * ax + bone.b * cx;
            float wb = bone.a * bx + bone.b * dx;
            float wc = bone.c * ax + bone.d * cx;
            float wd = bone.c * bx + bone.d * dx;

            float wx = bone.a * att.x + bone.b * att.y + bone.wx;
            float wy = bone.c * att.x + bone.d * att.y + bone.wy;

            float rotDeg = Mathf.Atan2(wc, wa) * Mathf.Rad2Deg;
            float det = wa * wd - wb * wc;
            float sx = Mathf.Sqrt(wa * wa + wc * wc);
            float sy = Mathf.Sqrt(wb * wb + wd * wd) * (det < 0f ? -1f : 1f);

            float spriteWorldW = sprite.rect.width / sprite.pixelsPerUnit;
            float spriteWorldH = sprite.rect.height / sprite.pixelsPerUnit;
            if (spriteWorldW > 1e-6f) sx *= (att.width * unitsPerSpine) / spriteWorldW;
            if (spriteWorldH > 1e-6f) sy *= (att.height * unitsPerSpine) / spriteWorldH;

            vis.tr.localPosition = new Vector3(wx * unitsPerSpine, wy * unitsPerSpine, 0f);
            vis.tr.localRotation = Quaternion.Euler(0f, 0f, rotDeg);
            vis.tr.localScale = new Vector3(sx, sy, 1f);
        }

        private void UpdateMeshSlot(
            SlotVisual vis, SkeletonBoneState[] bones, SkeletonBoneState slotBone,
            SpineAttachmentData att, Sprite sprite, int orderIdx)
        {
            var mr = vis.meshRenderer;
            var mesh = vis.mesh;
            if (mr == null || mesh == null) return;

            int vCount = att.vertexCount;
            var verts = vis.meshVertices;
            if (verts.Count != vCount)
            {
                verts.Clear();
                for (int i = 0; i < vCount; i++) verts.Add(Vector3.zero);
            }

            if (!att.isWeighted)
            {
                var xy = att.unweightedXY;
                for (int i = 0; i < vCount; i++)
                {
                    float x = xy[2 * i], y = xy[2 * i + 1];
                    float wx = slotBone.a * x + slotBone.b * y + slotBone.wx;
                    float wy = slotBone.c * x + slotBone.d * y + slotBone.wy;
                    verts[i] = new Vector3(wx * unitsPerSpine, wy * unitsPerSpine, 0f);
                }
            }
            else
            {
                var starts = att.weightStarts;
                var counts = att.weightCounts;
                var weights = att.weights;
                for (int i = 0; i < vCount; i++)
                {
                    int start = starts[i];
                    int end = start + counts[i];
                    float wx = 0f, wy = 0f;
                    for (int k = start; k < end; k++)
                    {
                        var bw = weights[k];
                        var b = bones[bw.boneIndex];
                        wx += (b.a * bw.x + b.b * bw.y + b.wx) * bw.weight;
                        wy += (b.c * bw.x + b.d * bw.y + b.wy) * bw.weight;
                    }
                    verts[i] = new Vector3(wx * unitsPerSpine, wy * unitsPerSpine, 0f);
                }
            }

            mesh.SetVertices(verts);

            Color32 c32 = tint;
            bool attChanged = vis.boundMeshAttachment != att || vis.boundMeshSprite != sprite;
            bool tintChanged = vis.boundTint.r != c32.r || vis.boundTint.g != c32.g ||
                               vis.boundTint.b != c32.b || vis.boundTint.a != c32.a;

            if (attChanged)
            {
                vis.boundMeshAttachment = att;
                vis.boundMeshSprite = sprite;

                var uvs = vis.meshUvs;
                uvs.Clear();
                var tex = sprite.texture;
                var rect = sprite.textureRect;
                float u0 = rect.x / tex.width;
                float v0 = rect.y / tex.height;
                float uScale = rect.width / tex.width;
                float vScale = rect.height / tex.height;

                for (int i = 0; i < vCount; i++)
                {
                    float u = u0 + att.uvs[2 * i] * uScale;
                    float v = v0 + (1f - att.uvs[2 * i + 1]) * vScale;
                    uvs.Add(new Vector2(u, v));
                }
                mesh.SetUVs(0, uvs);

                mesh.SetTriangles(att.triangles, 0, false);

                sharedMpb.Clear();
                sharedMpb.SetTexture(MainTexId, tex);
                mr.SetPropertyBlock(sharedMpb);
            }

            if (attChanged || tintChanged)
            {
                vis.boundTint = c32;
                var colors = vis.meshColors;
                colors.Clear();
                for (int i = 0; i < vCount; i++) colors.Add(c32);
                mesh.SetColors(colors);
            }

            mesh.RecalculateBounds();
            mr.sortingLayerID = sortingLayerId;
            mr.sortingOrder = orderIdx;
            if (!mr.enabled) mr.enabled = true;
        }

        private static void SetSlotVisible(SlotVisual vis, bool visible)
        {
            if (vis.spriteRenderer != null && vis.spriteRenderer.enabled != visible)
                vis.spriteRenderer.enabled = visible;
            if (vis.meshRenderer != null && vis.meshRenderer.enabled != visible)
                vis.meshRenderer.enabled = visible;
        }

        private void BuildSpriteLookup()
        {
            spriteLookup = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            if (partSprites == null) return;
            for (int i = 0; i < partSprites.Length; i++)
            {
                var sp = partSprites[i];
                if (sp == null) continue;
                spriteLookup[sp.name] = sp;
                if (sp.texture != null && !spriteLookup.ContainsKey(sp.texture.name))
                    spriteLookup[sp.texture.name] = sp;
            }
        }

        private bool TryGetSprite(string key, out Sprite sprite)
        {
            if (spriteLookup != null && !string.IsNullOrEmpty(key) && spriteLookup.TryGetValue(key, out sprite) && sprite != null)
                return true;
            sprite = null;
            return false;
        }

        private void EnsureMaterial()
        {
            if (sharedMpb == null) sharedMpb = new MaterialPropertyBlock();

            if (fallbackMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                fallbackMaterial = new Material(shader)
                {
                    name = "SkeletonSpritesDefault",
                    hideFlags = HideFlags.DontSave
                };
            }

            if (overrideMaterial != null)
            {
                activeSpriteMaterial = overrideMaterial;
                // Shader URP Sprite-Lit-Default / Sprite-Unlit-Default nhân đỉnh với unity_SpriteProps.xy (= 0 trên MeshRenderer)
                // làm mất hoàn toàn mesh chest/hip => MeshRenderer luôn dùng Sprites/Default nếu gặp shader Sprite URP.
                string shName = overrideMaterial.shader != null ? overrideMaterial.shader.name : string.Empty;
                bool incompatibleWithMesh = shName.IndexOf("Universal Render Pipeline/2D/Sprite-", StringComparison.OrdinalIgnoreCase) >= 0;
                activeMeshMaterial = incompatibleWithMesh ? fallbackMaterial : overrideMaterial;
            }
            else
            {
                activeSpriteMaterial = fallbackMaterial;
                activeMeshMaterial = fallbackMaterial;
            }
        }

        private void BuildSlotVisuals()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var ch = transform.GetChild(i);
                if (ch.name == "_RigVisual") DestroySafe(ch.gameObject);
            }

            var rootGo = new GameObject("_RigVisual") { hideFlags = HideFlags.DontSave };
            rootGo.transform.SetParent(transform, false);
            visualRoot = rootGo.transform;

            sortingGroup = rootGo.AddComponent<SortingGroup>();
            sortingGroup.sortingLayerID = sortingLayerId;
            sortingGroup.sortingOrder = sortingOrder;

            ApplyVisualRootTransform();

            int slotCount = skeletonData.slots.Length;
            slotVisuals = new SlotVisual[slotCount];

            for (int i = 0; i < slotCount; i++)
            {
                var sl = skeletonData.slots[i];
                if (ignoreFlameSlots && sl.name.StartsWith("lua ", StringComparison.OrdinalIgnoreCase))
                {
                    slotVisuals[i] = new SlotVisual { ignored = true };
                    continue;
                }

                bool hasMesh = SlotHasMeshAttachment(i);
                var go = new GameObject($"slot_{i:00}_{sl.name}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(visualRoot, false);

                var vis = new SlotVisual
                {
                    isMeshSlot = hasMesh,
                    go = go,
                    tr = go.transform
                };

                if (hasMesh)
                {
                    vis.meshFilter = go.AddComponent<MeshFilter>();
                    vis.meshRenderer = go.AddComponent<MeshRenderer>();
                    vis.meshRenderer.sharedMaterial = activeMeshMaterial;
                    vis.meshRenderer.sortingLayerID = sortingLayerId;
                    vis.meshRenderer.sortingOrder = i;
                    vis.mesh = new Mesh
                    {
                        name = $"Mesh_{sl.name}",
                        hideFlags = HideFlags.DontSave
                    };
                    vis.mesh.MarkDynamic();
                    vis.meshFilter.sharedMesh = vis.mesh;
                    vis.meshVertices = new List<Vector3>(96);
                    vis.meshUvs = new List<Vector2>(96);
                    vis.meshColors = new List<Color32>(96);
                }
                else
                {
                    vis.spriteRenderer = go.AddComponent<SpriteRenderer>();
                    vis.spriteRenderer.sharedMaterial = activeSpriteMaterial;
                    vis.spriteRenderer.sortingLayerID = sortingLayerId;
                    vis.spriteRenderer.sortingOrder = i;
                }

                slotVisuals[i] = vis;
            }
        }

        private bool SlotHasMeshAttachment(int slotIndex)
        {
            var map = skeletonData.slotSkins[slotIndex];
            if (map == null) return false;
            foreach (var kv in map)
            {
                if (kv.Value.type == SpineAttachmentType.Mesh) return true;
            }
            return false;
        }

        private void CleanupVisuals()
        {
            if (slotVisuals != null)
            {
                for (int i = 0; i < slotVisuals.Length; i++)
                {
                    if (slotVisuals[i]?.mesh != null) DestroySafe(slotVisuals[i].mesh);
                }
                slotVisuals = null;
            }

            if (visualRoot != null)
            {
                DestroySafe(visualRoot.gameObject);
                visualRoot = null;
                sortingGroup = null;
            }

            if (fallbackMaterial != null)
            {
                DestroySafe(fallbackMaterial);
                fallbackMaterial = null;
            }
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
