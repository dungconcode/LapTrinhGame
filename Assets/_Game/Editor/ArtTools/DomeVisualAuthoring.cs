using Underlab.Art;
using Underlab.Defense;
using Underlab.Mining;
using UnityEditor;
using UnityEngine;

namespace Underlab.EditorTools.Art
{
    public static class DomeVisualAuthoring
    {
        public static void InstallHatch(Transform dome)
        {
            var hatch = Part<DomeHatch>(dome, "DomeHatch");
            Part<BoxCollider2D>(hatch.transform, "HatchFloorCollider");
            Part<BoxCollider2D>(hatch.transform, "HatchAscentSensor");
            ConfigureLayer(hatch.transform, "DomeHatch_Left", "base_hatch_left", new Vector3(0f, .203125f), 9);
            ConfigureLayer(hatch.transform, "DomeHatch_Right", "base_hatch_right", new Vector3(0f, .203125f), 9);
        }

        public static void Configure(Transform dome)
        {
            if (!dome.GetComponent<DomeVisual>()) dome.gameObject.AddComponent<DomeVisual>();
            if (!dome.GetComponent<DomePlayerOcclusion>()) dome.gameObject.AddComponent<DomePlayerOcclusion>();
            if (dome.TryGetComponent<DefenseVisual>(out var legacyVisual)) Object.DestroyImmediate(legacyVisual);
            if (dome.TryGetComponent<SpriteRenderer>(out var legacyRenderer)) Object.DestroyImmediate(legacyRenderer);
            foreach (string name in new[] { "UndergroundChamber", "DomeInterior", "MainShaft" })
                if (dome.Find(name) is Transform legacy && legacy) Object.DestroyImmediate(legacy.gameObject);

            // Vị trí ba ảnh lấy từ background 2.json, 50 px/unit.
            Vector3 center = new Vector3(0f, DomeVisual.DomeOffsetY + (.5f - .454f) * 3.7f);
            var frame = ConfigureLayer(dome, "DomeFrame", "base_interior", center, 6);
            if (frame.TryGetComponent<SpriteMask>(out var previousMask)) Object.DestroyImmediate(previousMask);
            var fg = ConfigureLayer(frame.transform, "DomeForeground", "base_foreground", Vector3.zero, 11);
            fg.transform.localScale = Vector3.one;
            fg.sortingLayerID = frame.sortingLayerID;
            var oldGlass = dome.Find("GlassDomeLayer");
            if (oldGlass) oldGlass.name = "DomeFrontGlass";
            var glass = ConfigureLayer(dome, "DomeFrontGlass", "base_glass_overlay copy 2", center + Vector3.up * (52f / 50f), 12);
            var shell = glass.GetComponent<EdgeCollider2D>();
            if (!shell) shell = glass.gameObject.AddComponent<EdgeCollider2D>();
            shell.offset = Vector2.zero;
            shell.points = System.Array.ConvertAll(DomeVisual.CreateGlassOutline(),
                point => (Vector2)glass.transform.InverseTransformPoint(dome.TransformPoint(point)));
            ConfigureLayer(dome, "DomeGlassRim", "vien kinh", center + new Vector3(.5f, 47f) / 50f, 13);

            var mask = Part<SpriteMask>(dome, "DomeMask");
            mask.transform.localPosition = Vector3.up * DomeVisual.DomeOffsetY;
            mask.sprite = ArtDatabase.GetSprite("dome_glass_mask");
            mask.isCustomRangeActive = true;
            mask.frontSortingLayerID = mask.backSortingLayerID = frame.sortingLayerID;
            mask.frontSortingOrder = DomeVisual.CrackSortingOrder;
            mask.backSortingOrder = DomeVisual.CrackSortingOrder - 1;

            var overlay = ConfigureLayer(dome, "GlassCrackOverlay", "bld_dome_cracks",
                Vector3.up * (DomeVisual.DomeOffsetY - .1f), DomeVisual.CrackSortingOrder);
            overlay.transform.localScale = new Vector3(1.18f, .92f, 1f);
            overlay.enabled = false;
            var impacts = Part<Transform>(dome, "ImpactCracks");
            for (int i = 0; i < DomeVisual.MaxImpactCracks; i++)
            {
                var slot = Part<SpriteRenderer>(impacts, $"CrackDecal {i + 1}");
                slot.sortingLayerID = frame.sortingLayerID;
                slot.sortingOrder = DomeVisual.CrackSortingOrder;
                slot.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                slot.enabled = false;
            }

            InstallHatch(dome);
        }

        [MenuItem("Underlab/Art/Update Layered Dome Prefab")]
        public static void UpdatePrefab()
        {
            if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode trước khi cập nhật prefab.");
            const string path = "Assets/_Game/Prefabs/Defense/DefenseRoot.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Configure(root.GetComponentInChildren<BaseHealth>(true).transform);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static SpriteRenderer ConfigureLayer(Transform parent, string name, string id, Vector3 position, int order)
        {
            var renderer = Part<SpriteRenderer>(parent, name);
            renderer.transform.localPosition = position;
            renderer.sortingOrder = order;
            renderer.enabled = true;
            if (renderer.TryGetComponent<DefenseVisual>(out var visual)) Object.DestroyImmediate(visual);
            var art = renderer.GetComponent<ArtSprite>();
            if (!art) art = renderer.gameObject.AddComponent<ArtSprite>();
            art.Play(id);
            art.Stop();
            return renderer;
        }

        private static T Part<T>(Transform parent, string name) where T : Component
        {
            var child = parent.Find(name);
            if (!child)
            {
                child = new GameObject(name).transform;
                child.SetParent(parent, false);
                child.gameObject.layer = parent.gameObject.layer;
            }
            return child.TryGetComponent<T>(out var component) ? component : child.gameObject.AddComponent<T>();
        }
    }
}
