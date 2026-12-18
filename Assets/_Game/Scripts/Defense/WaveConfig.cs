using System;
using UnityEngine;

namespace Underlab.Defense
{
    // Thêm loại mới ở CUỐI (giá trị số đã lưu trong asset không đổi)
    public enum EnemyKind { Melee, Flying, Ranged, Boss, Armored, Lava, Swarm, Diver, Pod, Burrower, Hatchling, Boss2 }

    [CreateAssetMenu(menuName = "Underlab/Defense/Waves")]
    public class WaveConfig : ScriptableObject
    {
        [Serializable] public class Wave
        {
            public float miningSeconds = 90, spawnDelay = 1.5f;
            public int melee = 5, flying, ranged, bosses;
            [Tooltip("Bọ giáp (kháng đạn thường, yếu axit) — đi bộ từ 2 bên")] public int armored;
            [Tooltip("Sinh vật dung nham (hồi máu khi trúng lửa, yếu băng) — đi bộ từ 2 bên")] public int lava;
            [Tooltip("Đàn bay nhỏ — bay theo nhóm 4 con, từ 2 bên hoặc trên trời")] public int swarm;
            [Tooltip("Quái bổ nhào — xuất hiện trên trời, lượn rồi lao thẳng xuống base")] public int divers;
            [Tooltip("Kén rơi — rơi từ trời, chạm đất nở 3 con nhỏ nếu không bắn kịp")] public int pods;
            [Tooltip("Quái đào hầm — chui lên từ dưới đất gần base (có cảnh báo)")] public int burrowers;
            public int Total => melee + flying + ranged + bosses + armored + lava + swarm + divers + pods + burrowers;
            public float healthScale = 1, speedScale = 1;
        }
        public float warningSeconds = 10, spawnDistance = 16, flyingHeight = 5;
        [Header("Tăng theo % mỗi wave (lũy tiến từ Wave 2)")]
        [Tooltip("% máu tăng mỗi wave (vd 10 = +10%/wave). Nhân thêm với healthScale riêng của từng wave.")]
        [Min(0f)] public float healthPercentPerWave = 10f;
        [Tooltip("% tốc độ tăng mỗi wave (vd 4.5 = +4.5%/wave). Nhân thêm với speedScale riêng của từng wave.")]
        [Min(0f)] public float speedPercentPerWave = 4.5f;
        public Wave[] waves = new Wave[10];

        public float GetHealthScale(int index) =>
            Mathf.Pow(1f + healthPercentPerWave * 0.01f, Mathf.Max(0, index)) * waves[index].healthScale;

        public float GetSpeedScale(int index) =>
            Mathf.Pow(1f + speedPercentPerWave * 0.01f, Mathf.Max(0, index)) * waves[index].speedScale;
    }
}
