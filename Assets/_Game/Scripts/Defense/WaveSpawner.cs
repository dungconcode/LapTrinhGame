using System.Collections;
using UnityEngine;

namespace Underlab.Defense
{
    public class WaveSpawner : MonoBehaviour
    {
        public WaveConfig config;
        public CombatPool pool;
        public bool Spawning { get; private set; }
        public void Begin(int index) { StopAllCoroutines(); StartCoroutine(Spawn(index)); }
        public void Stop() { StopAllCoroutines(); Spawning = false; pool.Clear(); }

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
#endif

        private IEnumerator Spawn(int index)
        {
            Spawning = true;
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
                    pool.Spawn(enemyKind, position, hpScale, speedScale);
                    side = -side;
                    yield return new WaitForSeconds(wave.spawnDelay);
                }
            Spawning = false;
        }
    }
}
