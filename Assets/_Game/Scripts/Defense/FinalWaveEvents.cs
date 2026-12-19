using System;
using UnityEngine;

namespace Underlab.Defense
{
    /// <summary>Sự kiện wave cuối cho HUD (WaveSpawner phát, DefenseHud nghe).</summary>
    public static class FinalWaveEvents
    {
        // (máu base đã hồi, số đạn cộng cho mỗi loại Axit/Lửa/Băng)
        public static event Action<int, int> MiniBossRewarded;
        // số giây giữ cảnh báo BOSS trên HUD
        public static event Action<float> BossIncoming;
        // Boss cuối vừa sinh thật: Boss2 (có FinalWaveConfig) hoặc Boss1 wave cuối khi finalWave trống (Main_Scene_v1).
        public static event Action<EnemyKind> FinalBossSpawned;

        public static void RaiseMiniBossRewarded(int heal, int ammo) => MiniBossRewarded?.Invoke(heal, ammo);
        public static void RaiseBossIncoming(float seconds) => BossIncoming?.Invoke(seconds);
        public static void RaiseFinalBossSpawned(EnemyKind kind) => FinalBossSpawned?.Invoke(kind);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAll() { MiniBossRewarded = null; BossIncoming = null; FinalBossSpawned = null; }
    }
}
