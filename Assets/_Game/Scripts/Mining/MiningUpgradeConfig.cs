using UnityEngine;

namespace Underlab.Mining
{
    /// <summary>
    /// Giá trị từng cấp nâng cấp phần đào. Phần tử [0] = cấp 0 (chưa nâng).
    /// GIÁ tiền do shop (Dev B) quyết, file này chỉ quyết HIỆU QUẢ.
    /// </summary>
    [CreateAssetMenu(menuName = "Underlab/Mining/Mining Upgrade Config", fileName = "MiningUpgradeConfig")]
    public class MiningUpgradeConfig : ScriptableObject
    {
        [Tooltip("Hệ số sát thương khoan")]
        public float[] drillDamage = { 1f, 1.5f, 2.2f, 3f, 4f };
        [Tooltip("Hệ số tốc độ đi")]
        public float[] moveSpeed = { 1f, 1.15f, 1.3f, 1.45f, 1.6f };
        [Tooltip("Sức mang cộng thêm")]
        public float[] carryBonus = { 0f, 12f, 24f, 39f, 60f };
        [Tooltip("Hệ số lực jetpack")]
        public float[] jetpackThrust = { 1f, 1.2f, 1.4f, 1.6f, 1.8f };
        [Tooltip("Dung tích bình oxy")]
        public float[] oxygenCapacity = { 100f, 140f, 190f, 250f, 320f };

        [Header("Teleporter (phím R)")]
        [Tooltip("Thời gian hồi giữa 2 lần dịch chuyển (giây)")]
        public float teleportCooldown = 60f;
        [Tooltip("Chỉ dịch chuyển khi túi nặng không quá tỉ lệ này (0,5 = nửa túi)"), Range(0f, 1f)]
        public float teleportMaxLoad = 0.5f;
    }
}
