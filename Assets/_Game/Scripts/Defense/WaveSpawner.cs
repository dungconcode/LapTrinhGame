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
                    float height = enemyKind == EnemyKind.Flying ? config.flyingHeight : pool.target.GroundEnemyY;
                    pool.Spawn(enemyKind, new Vector3(side * config.spawnDistance, height, 0), hpScale, speedScale);
                    side = -side;
                    yield return new WaitForSeconds(wave.spawnDelay);
                }
            Spawning = false;
        }
    }
}
