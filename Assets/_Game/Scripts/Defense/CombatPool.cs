using System.Collections.Generic;
using Underlab.Art;
using UnityEngine;

namespace Underlab.Defense
{
    public class CombatPool : MonoBehaviour
    {
        public DefenseConfig config;
        public BaseHealth target;
        public DefenseAudio audioFx;
        public readonly List<Enemy> Enemies = new List<Enemy>();
        private readonly List<Projectile> projectiles = new List<Projectile>();
        private readonly Dictionary<Projectile, List<Projectile>> prefabPools = new Dictionary<Projectile, List<Projectile>>();

        public Enemy Spawn(EnemyKind kind, Vector3 position, float healthScale = 1, float speedScale = 1)
        {
            var prefab = config.Stats(kind).prefab;
            var enemy = Enemies.Find(e => !e.gameObject.activeSelf && e.SourcePrefab == prefab);
            if (!enemy && prefab)
            {
                enemy = Instantiate(prefab, transform);
                enemy.SourcePrefab = prefab;
                Enemies.Add(enemy);
            }
            if (!enemy)
            {
                var go = new GameObject("Enemy", typeof(SpriteRenderer), typeof(ArtSprite));
                go.transform.SetParent(transform);
                go.GetComponent<SpriteRenderer>().sortingOrder = 12;
                enemy = go.AddComponent<Enemy>();
                Enemies.Add(enemy);
            }
            enemy.transform.position = position;
            enemy.gameObject.SetActive(true);
            enemy.Initialize(this, kind, healthScale, speedScale);
            return enemy;
        }

        public void Shoot(Vector3 position, Vector3 direction, float damage, int ammoIndex, bool hostile, Vector3? traceStart = null,
            Projectile bulletPrefab = null, float speed = -1f, float? angleOffset = null, GameObject hitVfxPrefab = null)
        {
            Projectile projectile;
            if (!hostile && bulletPrefab)
            {
                if (!prefabPools.TryGetValue(bulletPrefab, out var list))
                {
                    list = new List<Projectile>();
                    prefabPools[bulletPrefab] = list;
                }
                projectile = list.Find(p => p && !p.gameObject.activeSelf);
                if (!projectile)
                {
                    projectile = Instantiate(bulletPrefab, transform);
                    list.Add(projectile);
                }
            }
            else
            {
                projectile = projectiles.Find(p => p && !p.gameObject.activeSelf);
                if (!projectile)
                {
                    var go = new GameObject("Projectile", typeof(SpriteRenderer), typeof(ArtSprite));
                    go.transform.SetParent(transform);
                    go.GetComponent<SpriteRenderer>().sortingOrder = 15;
                    projectile = go.AddComponent<Projectile>();
                    projectiles.Add(projectile);
                }
            }

            projectile.Initialize(this, position, direction, damage, ammoIndex, hostile, traceStart, speed, angleOffset, hitVfxPrefab);
            projectile.gameObject.SetActive(true);
        }

        public int Alive => Enemies.FindAll(e => e.gameObject.activeSelf).Count;

        public void Clear()
        {
            foreach (var e in Enemies) e.gameObject.SetActive(false);
            foreach (var p in projectiles) if (p) p.gameObject.SetActive(false);
            foreach (var list in prefabPools.Values)
                foreach (var p in list)
                    if (p) p.gameObject.SetActive(false);
        }
    }
}
