using UnityEngine;

namespace Underlab.Mining
{
    /// <summary>Oxy, máu thợ mỏ, nhiệt độ, khí độc. Dung tích bình theo cấp nằm ở MiningUpgradeConfig.</summary>
    [CreateAssetMenu(menuName = "Underlab/Mining/Vitals Config", fileName = "VitalsConfig")]
    public class VitalsConfig : ScriptableObject
    {
        [Header("Oxy (đơn vị/giây)")]
        [Tooltip("Dung tích khi scene không có MiningUpgrades")] public float defaultOxygenCapacity = 100f;
        [Tooltip("Tốc độ hao ngay dưới mặt đất")] public float oxygenDrain = 1f;
        [Tooltip("Hao thêm cho mỗi ô độ sâu")] public float oxygenDrainPerDepth = 0.02f;
        [Tooltip("Nạp lại khi ở base / trên mặt đất")] public float oxygenRefill = 40f;
        [Range(0f, 1f)] public float lowOxygen = 0.3f;
        [Range(0f, 1f)] public float criticalOxygen = 0.15f;

        [Header("Máu thợ mỏ")]
        public float maxHp = 100f;
        [Tooltip("Máu mất mỗi giây khi hết oxy")] public float suffocateDamage = 8f;
        [Tooltip("Máu hồi mỗi giây khi ở base / trên mặt đất")] public float hpRegen = 15f;
        [Tooltip("Hết máu: ngất bao lâu rồi được kéo về base (mất quặng đang mang)")] public float faintSeconds = 2f;
        [Tooltip("Tỉ lệ máu khi tỉnh lại")] [Range(0.05f, 1f)] public float reviveHp = 0.5f;

        [Header("Nhiệt độ theo độ sâu")]
        public float surfaceTemperature = 20f;
        [Tooltip("°C tăng thêm mỗi ô độ sâu")] public float temperaturePerDepth = 0.6f;
        [Tooltip("Nóng hơn mức này thì hao nhanh hơn")] public float comfortTemperature = 35f;
        [Tooltip("Mỗi °C vượt mức: oxy (và pin) hao thêm bao nhiêu lần")] public float heatDrainPerDegree = 0.01f;

        [Header("Túi khí độc")]
        [Tooltip("Oxy mất ngay khi vỡ túi khí")] public float gasOxygenLoss = 30f;
        [Tooltip("Đứng trong bán kính này mới bị ảnh hưởng (bom nổ ở xa thì không)")] public float gasRadius = 2.5f;

        public float TemperatureAt(int depth) => surfaceTemperature + temperaturePerDepth * Mathf.Max(0, depth);

        /// <summary>Hệ số hao do nhiệt (≥ 1) — dùng cho oxy và cho pin.</summary>
        public float HeatMultiplierAt(int depth) =>
            1f + Mathf.Max(0f, TemperatureAt(depth) - comfortTemperature) * heatDrainPerDegree;

        /// <summary>Oxy hao mỗi giây ở độ sâu này (0 trên mặt đất).</summary>
        public float OxygenDrainAt(int depth) =>
            depth <= 0 ? 0f : (oxygenDrain + oxygenDrainPerDepth * depth) * HeatMultiplierAt(depth);
    }
}
