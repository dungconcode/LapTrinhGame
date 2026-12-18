using UnityEngine;

namespace Underlab.Defense
{
    /// <summary>
    /// Số liệu luồng wave cuối: phần thưởng khi hạ mini boss, độ trễ trước Boss 2 và màu nền trời cháy.
    /// WaveSpawner và SkyPhaseBlend cùng đọc asset này.
    /// </summary>
    [CreateAssetMenu(menuName = "Underlab/Defense/Final Wave")]
    public class FinalWaveConfig : ScriptableObject
    {
        [Header("Phần thưởng khi hạ mini boss")]
        [Range(0f, 1f), Tooltip("Hồi máu base theo tỉ lệ máu tối đa")]
        public float baseHealFraction = .3f;
        [Min(0), Tooltip("Số viên cộng cho mỗi loại đạn Axit, Lửa, Băng")]
        public int ammoReward = 40;
        public float shakeAmplitude = .2f, shakeDuration = .4f;
        [Tooltip("Hiệu ứng hồi máu tại vòm (tự hủy)")] public GameObject baseHealVfx;
        [Tooltip("Vị trí hiệu ứng hồi máu so với gốc base")] public Vector2 baseHealVfxOffset = new Vector2(0f, 1.5f);
        [Tooltip("Hiệu ứng nạp đạn tại pháo (tự hủy)")] public GameObject ammoRefillVfx;

        [Header("Boss 2")]
        [Min(0f), Tooltip("Giây từ lúc mini boss chết tới lúc Boss 2 xuất hiện")]
        public float boss2Delay = 3f;
        [Min(0f), Tooltip("Cảnh báo BOSS hiện trước lúc sinh bao nhiêu giây (nằm trong boss2Delay)")]
        public float bossAlertLead = 1.5f;
        [Min(0f), Tooltip("Thời gian giữ cảnh báo BOSS trên HUD")]
        public float bossAlertSeconds = 3f;

        [Header("Nền trời cháy (Boss2Events.SkyBurning)")]
        [Min(.01f)] public float skyBlendSeconds = 2f;
        [Tooltip("Art id nền trời thay thế. Chưa có trong ArtDatabase => nhuộm lớp trời bằng skyFallbackTint")]
        public string skyArtId = "sky_0v2";
        public Color skyFallbackTint = new Color(1f, .5f, .32f, 1f);
        public Color backTint = new Color(.95f, .55f, .42f, 1f);
        public Color fogTint = new Color(1f, .6f, .38f, 1f);
    }
}
