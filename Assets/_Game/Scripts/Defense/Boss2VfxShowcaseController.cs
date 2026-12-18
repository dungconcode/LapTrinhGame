using UnityEngine;

namespace Underlab.Defense
{
    /// <summary>
    /// Điều khiển scene xem trước Showcase_Boss2_VFX.unity:
    /// cho phép phát lại từng nhóm prefab VFX một lần và chuyển nền Tím / Cam đỏ để kiểm tra độ rõ.
    /// Chỉ Instantiate từ prefab có sẵn, không dựng VFX bằng code.
    /// </summary>
    public class Boss2VfxShowcaseController : MonoBehaviour
    {
        [System.Serializable]
        public struct Slot
        {
            public string label;
            public GameObject prefab;
            public Transform spawnPoint;
            public bool isLoop;
        }

        [Header("Nền xem trước (Tím / Cam đỏ)")]
        public SpriteRenderer purpleBg;
        public SpriteRenderer redOrangeBg;

        [Header("Danh sách prefab để phát thử")]
        public Slot[] slots;

        private bool showRedOrange;

        private void Start()
        {
            ApplyBg();
            ReplayOneShots();
        }

        public void ReplayOneShots()
        {
            if (slots == null) return;
            foreach (var s in slots)
            {
                if (s.isLoop || !s.prefab || !s.spawnPoint) continue;
                Instantiate(s.prefab, s.spawnPoint.position, s.spawnPoint.rotation);
            }
        }

        private void ApplyBg()
        {
            if (purpleBg) purpleBg.enabled = !showRedOrange;
            if (redOrangeBg) redOrangeBg.enabled = showRedOrange;
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(14, 14, 340, 120), GUI.skin.box);
            GUILayout.Label("BOSS 2 VFX SHOWCASE (Nhóm A — PPU 128)");
            if (GUILayout.Button("Phát lại toàn bộ VFX 1 lần (One-Shot)", GUILayout.Height(30)))
                ReplayOneShots();
            string bgLabel = showRedOrange ? "Đang hiện: Nền CAM ĐỎ (bấm đổi sang TÍM)" : "Đang hiện: Nền TÍM (bấm đổi sang CAM ĐỎ)";
            if (GUILayout.Button(bgLabel, GUILayout.Height(30)))
            {
                showRedOrange = !showRedOrange;
                ApplyBg();
            }
            GUILayout.EndArea();
        }
    }
}
