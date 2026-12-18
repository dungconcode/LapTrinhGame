using UnityEngine;

namespace Underlab.Defense
{
    /// <summary>
    /// Lưu tham chiếu các prefab VFX phụ (cảnh báo, trúng đạn, vỡ, nổ) trên prefab vật bay Boss 2 (Meteor / EnergyOrb).
    /// Chỉ chứa dữ liệu hình ảnh — collider và logic gameplay do Codex gắn sau.
    /// </summary>
    public class Boss2ProjectileVfxRefs : MonoBehaviour
    {
        [Tooltip("Hiệu ứng cảnh báo trước khi xuất hiện (vd: Meteor_Warn).")]
        public GameObject warnPrefab;
        [Tooltip("Hiệu ứng chớp khi trúng đạn nhưng chưa vỡ (vd: Meteor_Hit).")]
        public GameObject hitPrefab;
        [Tooltip("Hiệu ứng vỡ giữa trời khi bị bắn hạ (vd: Meteor_Shatter).")]
        public GameObject shatterPrefab;
        [Tooltip("Hiệu ứng nổ lớn khi va chạm vòm base (vd: Meteor_Impact / Orb_Impact).")]
        public GameObject impactPrefab;
    }
}
