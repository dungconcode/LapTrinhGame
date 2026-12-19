using System.Collections;
using Underlab.Art;
using UnityEngine;

namespace Underlab.Defense
{
    public class WaveSpawner : MonoBehaviour
    {
        public WaveConfig config;
        public CombatPool pool;
        [Tooltip("Luồng wave cuối: hạ mini boss → thưởng → Boss 2. Trống => wave cuối chạy như wave thường")]
        public FinalWaveConfig finalWave;
        [Tooltip("Pháo nhận đạn thưởng. Trống => tự tìm trong DefenseRoot")]
        public Turret turret;
        public bool Spawning { get; private set; }
        private Enemy miniBoss;
        private bool rewarded, boss2Spawned;

        public bool IsFinalWave(int index) => config && config.waves != null && index == config.waves.Length - 1;
        public bool ManualDefense { get; private set; }

        public void Begin(int index, bool campaign = true)
        {
            StopAllCoroutines();
            ResetFinalWave();
            ManualDefense = campaign && IsFinalWave(index) && (finalWave || config.waves[index].bosses > 0);
            StartCoroutine(Spawn(index));
        }
        public void Stop() { StopAllCoroutines(); ResetFinalWave(); Spawning = false; pool.Clear(); }

        private void ResetFinalWave()
        {
            ManualDefense = false;
            miniBoss = null;
            rewarded = boss2Spawned = false;
        }

#if UNITY_EDITOR
        public Enemy SpawnForAnimationPreview(EnemyKind kind, int waveIndex, Camera camera)
        {
            Vector3 basePosition = pool.target.transform.position;
            float distance = config.spawnDistance;
            float side = 1f;
            float ground = pool.target.GroundEnemyY;
            float height = kind == EnemyKind.Flying ? config.flyingHeight : ground;
            // Giữ quái gần base và ưu tiên phía camera đang nhìn để thấy ngay lúc spawn.
            if (camera && camera.orthographic)
            {
                distance = Mathf.Min(distance, camera.orthographicSize * camera.aspect * 0.65f);
                if (camera.transform.position.x < basePosition.x) side = -1f;
                if (kind == EnemyKind.Flying)
                {
                    float margin = camera.orthographicSize * 0.7f;
                    float bottom = Mathf.Max(ground, camera.transform.position.y - margin);
                    float top = Mathf.Max(bottom, camera.transform.position.y + margin);
                    height = Mathf.Clamp(height, bottom, top);
                }
            }

            var position = new Vector3(basePosition.x + side * distance, height, 0f);
            return pool.Spawn(kind, position, config.GetHealthScale(waveIndex), config.GetSpeedScale(waveIndex));
        }

        /// <summary>F5: ở wave cuối bỏ qua mini boss, vẫn trao thưởng rồi sinh Boss 2 ngay.</summary>
        public bool DebugSkipToBoss2(int waveIndex)
        {
            if (!finalWave || !IsFinalWave(waveIndex) || !Spawning || boss2Spawned) return false;
            StopAllCoroutines();
            if (miniBoss && miniBoss.gameObject.activeSelf) miniBoss.gameObject.SetActive(false);
            GrantMiniBossReward();
            FinalWaveEvents.RaiseBossIncoming(finalWave.bossAlertSeconds);
            SpawnBoss2();
            Spawning = false;
            return true;
        }
#endif

        private IEnumerator Spawn(int index)
        {
            Spawning = true;
            bool final = ManualDefense && finalWave;
            var wave = config.waves[index];
            float hpScale = config.GetHealthScale(index);
            float speedScale = config.GetSpeedScale(index);
            int[] counts = { wave.melee, wave.flying, wave.ranged, wave.bosses };
            int side = 1;
            for (int kind = 0; kind < counts.Length; kind++)
                for (int i = 0; i < counts[kind]; i++)
                {
                    var enemyKind = (EnemyKind)kind;
                    float ground = pool.target.GroundEnemyY;
                    float height = ground + (enemyKind == EnemyKind.Flying ? config.flyingHeight : 0f);
                    var position = new Vector3(pool.target.transform.position.x + side * config.spawnDistance, height, 0f);
                    // Có finalWave: dòng Boss là mini boss, giữ đúng máu trong DefenseConfig.
                    // Không có (Main_Scene_v1): dòng Boss là Boss1, máu nhân theo wave như cũ.
                    bool boss = enemyKind == EnemyKind.Boss;
                    var enemy = pool.Spawn(enemyKind, position, boss && final ? 1f : hpScale, speedScale);
                    if (boss) miniBoss = enemy;
                    // Main_Scene_v1: Boss1 của wave cuối là boss chốt => hồi đầy khiên base.
                    if (boss && enemy && !finalWave && IsFinalWave(index))
                        FinalWaveEvents.RaiseFinalBossSpawned(EnemyKind.Boss);
                    side = -side;
                    yield return new WaitForSeconds(wave.spawnDelay);
                }

            // Spawning giữ true tới khi Boss 2 đã sinh => GameManager không kết thúc wave lúc sân tạm trống.
            if (final) yield return MiniBossToBoss2(finalWave.boss2Delay);
            Spawning = false;
        }

        // Chờ mini boss (nếu có) chết => thưởng => sau delay giây: cảnh báo BOSS rồi sinh Boss 2.
        private IEnumerator MiniBossToBoss2(float delay)
        {
            if (miniBoss)
            {
                while (miniBoss.gameObject.activeSelf && miniBoss.Health > 0f) yield return null;
                GrantMiniBossReward();
            }
            float lead = Mathf.Min(finalWave.bossAlertLead, delay);
            if (delay - lead > 0f) yield return new WaitForSeconds(delay - lead);
            FinalWaveEvents.RaiseBossIncoming(finalWave.bossAlertSeconds);
            if (lead > 0f) yield return new WaitForSeconds(lead);
            SpawnBoss2();
        }

        /// <summary>
        /// Test/demo: chạy luồng boss trong wave phòng thủ đang diễn ra (gọi sau GameManager.BeginWave).
        /// withMiniBoss = true: sinh mini boss, hạ xong mới thưởng và gọi Boss 2. false: cảnh báo và sinh Boss 2 ngay.
        /// </summary>
        public bool BeginBossTest(bool withMiniBoss)
        {
            if (!finalWave || Spawning) return false;
            StopAllCoroutines();
            ResetFinalWave();
            ManualDefense = true;
            StartCoroutine(BossTest(withMiniBoss));
            return true;
        }

        private IEnumerator BossTest(bool withMiniBoss)
        {
            Spawning = true;
            if (withMiniBoss)
            {
                var basePosition = pool.target.transform.position;
                var position = new Vector3(basePosition.x + config.spawnDistance, pool.target.GroundEnemyY, 0f);
                miniBoss = pool.Spawn(EnemyKind.Boss, position, 1f, 1f);
            }
            yield return MiniBossToBoss2(withMiniBoss ? finalWave.boss2Delay : 0f);
            Spawning = false;
        }

        private void GrantMiniBossReward()
        {
            if (rewarded) return;
            rewarded = true;
            int healed = 0;
            var dome = pool.target;
            if (dome && dome.Current > 0)
            {
                int before = dome.Current;
                int amount = Mathf.CeilToInt(dome.Maximum * finalWave.baseHealFraction);
                dome.RestoreHealth(Mathf.Min(dome.Maximum, dome.Current + amount), dome.Maximum);
                healed = dome.Current - before;
                SpawnVfx(finalWave.baseHealVfx, dome.transform.position + (Vector3)finalWave.baseHealVfxOffset);
            }

            var gun = FindTurret();
            int ammo = 0;
            if (gun)
            {
                ammo = finalWave.ammoReward;
                // Ammunition: 1 Axit, 2 Lửa, 3 Băng (0 là đạn thường vô hạn).
                for (int i = 1; i < gun.Ammunition.Length; i++) gun.Ammunition[i] += ammo;
                SpawnVfx(finalWave.ammoRefillVfx, gun.transform.position);
            }
            Fx.Shake(finalWave.shakeAmplitude, finalWave.shakeDuration);
            FinalWaveEvents.RaiseMiniBossRewarded(healed, ammo);
        }

        private void SpawnBoss2()
        {
            boss2Spawned = true;
            if (!pool.config.Stats(EnemyKind.Boss2).prefab)
            {
                Debug.LogWarning("[WaveSpawner] DefenseConfig chưa gắn prefab cho dòng Boss2 " +
                                 "(Boss2.prefab cần component Enemy ở gốc). Bỏ qua Boss 2.", this);
                return;
            }
            // Sinh ngoài mép phải; Boss2Controller tự lo vị trí và hành vi sau đó.
            var basePosition = pool.target.transform.position;
            var position = new Vector3(basePosition.x + config.spawnDistance, pool.target.GroundEnemyY, 0f);
            if (pool.Spawn(EnemyKind.Boss2, position, 1f, 1f))
                FinalWaveEvents.RaiseFinalBossSpawned(EnemyKind.Boss2);
        }

        private Turret FindTurret()
        {
            if (!turret) turret = GetComponentInChildren<Turret>(true);
            if (!turret) turret = FindAnyObjectByType<Turret>();
            return turret;
        }

        private static void SpawnVfx(GameObject prefab, Vector3 position)
        {
            if (prefab) Instantiate(prefab, position, Quaternion.identity);
        }
    }
}
