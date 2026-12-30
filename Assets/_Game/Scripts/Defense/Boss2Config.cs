using System;
using Underlab.Core;
using UnityEngine;

namespace Underlab.Defense
{
    [CreateAssetMenu(menuName = "Underlab/Defense/Boss 2")]
    public class Boss2Config : ScriptableObject
    {
        [Serializable]
        public struct Durability
        {
            [Min(1)] public int total, normal, acid, fire, ice;
            public int Cost(int ammo) => (AmmoType)ammo switch
            {
                AmmoType.Ice => ice, AmmoType.Fire => fire, AmmoType.Acid => acid, _ => normal
            };
        }

        [Header("Wave và sát thương")]
        public WaveConfig waves;
        [Min(1)] public int referenceWave = 9;
        [Min(0)] public float damageMultiplier = 1;
        [Min(1)] public int heavyMultiplier = 5;
        [Range(0,1)] public float flightThreshold = .5f, chargeThreshold = .25f, stunThreshold = .12f;
        [Header("Vị trí và bước chân (unit, giây)")]
        public float viewAspect = 16f/9f, combatCenterY = 7.5f;
        public float roarFraction = .8f, stationFraction = .6f, entryMargin = 3;
        [Min(.01f)] public float walkSpeed = .55f, walkStride = .4f;
        [Min(.01f)] public float chargeSpeed = 5, chargeStride = .83f;
        [Min(.01f)] public float backSpeed = .8f, backStride = .4f;
        public float hornReach = 1.71f, hornHeight = 1.05f, chargeBackoffDistance = 5;
        public Vector2Int scrapeLoops = new(1, 2);
        [Header("Khiên, triệu hồi và tinh thể")]
        [Range(0, 1)] public float summonStopFraction = .5f;
        public float shieldSeconds = 15, stunSeconds = 5;
        public Durability shield = new() { total = 120, normal = 8, ice = 15, fire = 15, acid = 24 };
        public Vector3 cracks = new(1f/3, 2f/3, .9f);
        public Vector2 shieldOffset = new(-.07f, .06f), shieldRadii = new(2.88f, 2.88f);
        public Vector2 airShieldOffset = new(.44f, .06f);
        [Min(.01f)] public float airShieldRadius = 2.08f;
        [Min(0)] public int summonCount = 4;
        public EnemyKind[] summonKinds = { EnemyKind.Melee, EnemyKind.Flying, EnemyKind.Ranged };
        public float summonSpacing = .8f;
        public float castHoldSeconds = 1, crystalHitDelay = .4f;
        [Min(1)] public int castShots = 2;
        [Min(0f)] public float crystalSlashLead = .15f;
        [Header("Bay và thiên thạch")]
        public float hoverHeight = 5, flySpeed = 6;
        public float meteorSpeed = 6, meteorRadius = 1.7f, minDistanceFromBoss = 6;
        public float warnSeconds = .5f, meteorGap = 1;
        [Min(1)] public int maxMeteors = 4;
        public Durability meteor = new() { total = 30, normal = 3, ice = 10, fire = 6, acid = 6 };
        [Header("Rung camera")]
        public float roarShake = .3f, roarShakeSeconds = 1.2f;
        public float airShake = .025f, shakeInterval = .12f, shakeDuration = .16f;
        public float footShake = .015f, footSeconds = .055f;
        public float impactShake = .2f, impactSeconds = .32f;
        [Header("Âm thanh")]
        public AudioClip roarSfx;
        [Range(0f, 1f)] public float roarSfxVolume = 1f;
#if UNITY_EDITOR
        public Vector3 debugHealth = new(.51f, .26f, .13f);
#endif

        public int ReferenceDamage(DefenseConfig defense)
        {
            var wave = waves.waves[referenceWave - 1];
            int max = 0;
            void Include(int count, EnemyKind kind)
            {
                if (count > 0) max = Mathf.Max(max, defense.Stats(kind).damage);
            }
            Include(wave.melee, EnemyKind.Melee);
            Include(wave.flying, EnemyKind.Flying);
            Include(wave.ranged, EnemyKind.Ranged);
            Include(wave.bosses, EnemyKind.Boss);
            Include(wave.armored, EnemyKind.Armored);
            Include(wave.lava, EnemyKind.Lava);
            Include(wave.swarm, EnemyKind.Swarm);
            Include(wave.divers, EnemyKind.Diver);
            Include(wave.pods, EnemyKind.Pod);
            Include(wave.burrowers, EnemyKind.Burrower);
            return Mathf.RoundToInt(max * damageMultiplier);
        }
    }
}

