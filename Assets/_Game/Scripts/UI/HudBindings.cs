using System.Reflection;
using UnityEngine;

namespace Underlab.UI
{
    public static class HudBindings
    {
#if UNITY_EDITOR
        // Sandbox cũ lưu controller trên object hệ thống. Chỉ nối prefab trong bản chạy thử
        // hoặc khi tool dựng scene tích hợp từ Sandbox_A, không lưu lại scene nguồn.
        public static bool BindLegacy(MonoBehaviour source)
        {
            if (source.TryGetComponent<Canvas>(out _)) return false;
            if (Application.isPlaying && source.gameObject.scene.name is not ("Sandbox_A" or "Sandbox_B"))
                return false;

            string path = $"Assets/_Game/Prefabs/UI/{source.GetType().Name}Canvas.prefab";
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new System.InvalidOperationException($"Thiếu prefab {path}");

            // Gán dữ liệu scene trước khi Awake của bản sao chạy.
            var staging = new GameObject("HUD staging");
            staging.SetActive(false);
            try
            {
                var instance = Application.isPlaying
                    ? Object.Instantiate(prefab, staging.transform)
                    : (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, staging.transform);
                instance.name = prefab.name;
                var target = instance.GetComponent(source.GetType());
                var from = new UnityEditor.SerializedObject(source);
                var to = new UnityEditor.SerializedObject(target);
                string[] fields = source is MiningHud
                    ? new[] { "carrier", "dropper", "loadLow", "loadMid", "loadHigh" }
                    : new[] { "player", "cameraFollow", "vignetteColor", "vignetteMaxAlpha", "volume" };
                foreach (string field in fields) to.CopyFromSerializedProperty(from.FindProperty(field));
                to.ApplyModifiedPropertiesWithoutUndo();
                source.enabled = false;
                instance.transform.SetParent(source.transform, false);
                if (!Application.isPlaying) Object.DestroyImmediate(source);
                return true;
            }
            finally
            {
                if (Application.isPlaying) Object.Destroy(staging);
                else Object.DestroyImmediate(staging);
            }
        }
#endif

        // Chỉ kiểm tra khi khởi tạo. Không tự tìm object thay cho tham chiếu prefab bị mất.
        public static bool Validate(MonoBehaviour owner, string optional = null)
        {
            bool valid = true;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public |
                                       BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (var field in owner.GetType().GetFields(flags))
            {
                if (field.Name == optional || (!field.IsPublic && !field.IsDefined(typeof(SerializeField)))) continue;
                if (typeof(Object).IsAssignableFrom(field.FieldType))
                {
                    if (!(Object)field.GetValue(owner)) Missing(field.Name);
                }
                else if (typeof(Object[]).IsAssignableFrom(field.FieldType))
                {
                    var items = (Object[])field.GetValue(owner);
                    if (items == null || items.Length == 0) Missing(field.Name);
                    else for (int i = 0; i < items.Length; i++)
                        if (!items[i]) Missing($"{field.Name}[{i}]");
                }
            }
            return valid;

            void Missing(string field)
            {
                Debug.LogError($"[{owner.GetType().Name}] Thiếu tham chiếu {field}", owner);
                valid = false;
            }
        }
    }
}
