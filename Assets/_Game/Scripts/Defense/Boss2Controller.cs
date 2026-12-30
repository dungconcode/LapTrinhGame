using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Underlab.Art;
using Underlab.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Underlab.Defense
{
    [RequireComponent(typeof(Enemy), typeof(Animator))]
    public sealed class Boss2Controller : MonoBehaviour
    {
        [SerializeField] private Boss2Config config;
        [SerializeField] private Boss2Meteor meteorPrefab;
        [SerializeField] private Transform mouth, hornTip, chest, frontHoof, ground;

        public enum Phase { Entrance, Right, Flight, Left, Charge, Dead }
        public Phase CurrentPhase { get; private set; }
        public bool Targetable => !invincible && CurrentPhase != Phase.Dead;
        public bool Vulnerable => Targetable && shield <= 0;
        public Boss2Meteor Meteor { get; private set; }
        public int RefDamage { get; private set; }
        public int ShieldRemaining => shield;
        internal bool Shielded => airShield || shield > 0;

        private CombatPool pool;
        private Enemy enemy;
        private Animator animator;
        private AudioSource sfx;
        private readonly Dictionary<string, AnimationClip> clips = new();
        private readonly Queue<float> crystalHits = new();
        private string action;
        private bool invincible, aura, airShield, charging, dust, shaking, burning;
        private bool tookOff, landed, stunnedOnce, deathImpact, phasePending;
        private int shield, crack, summonedMeteors;
        private bool shieldBroken;
        private float baseX, floor, halfView, scale, shakeAt;
        private const string RoarPoint = "Boss2_RoarPoint", MidPoint = "Boss2_MidPoint";
        private float roarDistance, station, stopDistance;
        private int HeavyDamage => RefDamage * config.heavyMultiplier;
        internal Vector3 Center => chest.position;
        internal Vector2 AirShieldOffset => config.airShieldOffset;
#if UNITY_EDITOR
        private int debugIndex;
#endif

        internal void Begin(Enemy owner, CombatPool combat)
        {
            StopAllCoroutines();
            enemy = owner;
            pool = combat;
            animator = GetComponent<Animator>();
            animator.speed = 1;
            animator.Rebind();
            clips.Clear();
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
                clips[clip.name] = clip;
            baseX = pool.target.transform.position.x;
            floor = pool.target.GroundEnemyY;
            halfView = pool.config.combatCameraSize * config.viewAspect;
            scale = Mathf.Abs(transform.localScale.x);
            roarDistance = PointDistance(RoarPoint, config.roarFraction);
            station = PointDistance(MidPoint, config.stationFraction);
            // Đo ngang đúng cao độ đầu sừng trong frame ChargeHit trên mặt cong của kính.
            var horn = new Vector3(baseX - halfView, floor + config.hornHeight * scale, 0);
            stopDistance = GlassDistance(horn) + config.hornReach * scale;
            transform.position = new Vector3(baseX + halfView + config.entryMargin, floor, 0);
            CurrentPhase = Phase.Entrance;
            invincible = true;
            tookOff = landed = stunnedOnce = deathImpact = phasePending = false;
            shield = crack = summonedMeteors = 0;
            action = null;
            RefDamage = config.ReferenceDamage(pool.config);
            Debug.Log($"[Boss2] refDamage={RefDamage} (wave {config.referenceWave}), heavy={HeavyDamage}", this);
#if UNITY_EDITOR
            debugIndex = 0;
#endif
            BeginCinematic();
            StartCoroutine(Entrance());
        }

        private float PointDistance(string name, float fallback)
        {
            var point = pool.target.transform.parent?.Find(name);
            return point ? Mathf.Abs(point.position.x - baseX) : halfView * fallback;
        }

        private float GlassDistance(Vector3 from)
        {
            var to = new Vector3(baseX, from.y, from.z);
            return pool.target.TryTraceHit(from, to, out var hit) ? Mathf.Abs(hit.x - baseX)
                : Mathf.Max(0, pool.target.MeleeStopDistance - pool.config.hitRadius);
        }

        internal float CrystalDistance(Vector3 from, int direction)
        {
            if (!pool || !pool.target) return float.PositiveInfinity;
            var dome = pool.target.GetComponent<DomeVisual>();
            if (!dome)
                return Mathf.Max(0, (baseX - from.x) * direction - GlassDistance(from));

            // Chi?u m?p ngo?i c?a v?m xu?ng m?t ??t ?? c? ph?n b?ng nh? cao d?ng ngo?i base.
            var edge = DomeVisual.ArcCenter - Vector2.right * (direction * DomeVisual.DomeRadiusX);
            return Mathf.Max(0, (dome.transform.TransformPoint(edge).x - from.x) * direction);
        }

#if UNITY_EDITOR
        [UnityEditor.DrawGizmo(UnityEditor.GizmoType.Selected | UnityEditor.GizmoType.NonSelected)]
        private static void DrawPoints(BaseHealth home, UnityEditor.GizmoType type)
        {
            var root = home.transform.parent;
            if (!root) return;
            var color = Gizmos.color;
            void Draw(string marker, Color tint)
            {
                var point = root.Find(marker);
                if (!point) return;
                Gizmos.color = tint;
                Gizmos.DrawWireCube(point.position, new Vector3(.65f, .65f, 0));
                UnityEditor.Handles.Label(point.position + Vector3.up * .6f, marker);
            }
            Draw(RoarPoint, new Color(1, .55f, .1f));
            Draw(MidPoint, Color.cyan);
            Gizmos.color = color;
        }
#endif

        private void Emit(Boss2Fx fx, Vector3 point, int value = 0) =>
            Boss2Events.RaiseFx(transform, fx, point, value);

        private void EndGroundEffects()
        {
            if (aura) Emit(Boss2Fx.AuraEnd, Center);
            if (charging) Emit(Boss2Fx.CastChargeEnd, mouth.position);
            if (dust) Emit(Boss2Fx.ChargeDustEnd, ground.position);
            ExpireShield();
            aura = charging = dust = false;
        }

        private void EndAir()
        {
            if (airShield) Emit(Boss2Fx.AirShieldEnd, Center);
            airShield = shaking = false;
        }

        private void OnDisable()
        {
            EndCinematic();
            if (!enemy) return;
            StopAllCoroutines();
            EndGroundEffects();
            EndAir();
            if (Meteor) Meteor.Cancel();
            Meteor = null;
            crystalHits.Clear();
            if (burning) Boss2Events.RaiseSkyBurning(false);
            burning = false;
            invincible = true;
            if (animator) animator.speed = 1;
            pool = null;
        }

        internal bool TraceShield(Vector3 from, Vector3 to, out float fraction)
        {
            // Khiên bay tròn quanh ngực. Khiên đất là nửa elip quanh Anchor_Ground.
            if (airShield)
                return Boss2Meteor.TraceCircle(from, to, chest.TransformPoint(config.airShieldOffset),
                    config.airShieldRadius * scale, out fraction);
            Vector2 origin = ground.TransformPoint(config.shieldOffset);
            Vector2 radii = config.shieldRadii * scale;
            Vector2 a = ((Vector2)from - origin) / radii;
            Vector2 b = ((Vector2)to - origin) / radii;
            return Boss2Meteor.TraceCircle(a, b, Vector2.zero, 1, out fraction)
                && Mathf.Lerp(a.y, b.y, fraction) >= 0;
        }

        internal bool Absorb(int ammoIndex, Vector3 contact)
        {
            if (airShield) Emit(Boss2Fx.AirShieldHit, contact);
            else if (shield > 0)
            {
                Emit(ammoIndex == (int)AmmoType.Acid ? Boss2Fx.ShieldHitAcid : Boss2Fx.ShieldHit, contact);
                shield = Mathf.Max(0, shield - config.shield.Cost(ammoIndex));
                float lost = (config.shield.total - shield) / (float)config.shield.total;
                while (crack < 3 && lost >= config.cracks[crack])
                    Emit(Boss2Fx.ShieldCrack, Center, ++crack);
                if (shield == 0)
                {
                    shieldBroken = true;
                    Emit(Boss2Fx.ShieldBreak, Center);
                }
            }
            else return !Targetable;
            return true;
        }

        // Khóa mốc ngay trong lần trúng, kể cả nhiều đạn trong một frame.
        internal float LimitHealth(float hp)
        {
            if (CurrentPhase == Phase.Right && hp <= enemy.Maximum * config.flightThreshold)
            {
                CurrentPhase = Phase.Flight;
                invincible = phasePending = true;
                return enemy.Maximum * config.flightThreshold;
            }
            if (CurrentPhase == Phase.Left && hp <= enemy.Maximum * config.chargeThreshold)
            {
                CurrentPhase = Phase.Charge;
                phasePending = true;
                return enemy.Maximum * config.chargeThreshold;
            }
            if (hp <= 0)
            {
                CurrentPhase = Phase.Dead;
                invincible = phasePending = true;
                return 0;
            }
            if (CurrentPhase == Phase.Charge && !stunnedOnce && hp < enemy.Maximum * config.stunThreshold &&
                (action == "ChargeRun" || action == "ChargeWindup" || action == "ChargeScrapeLoop" ||
                 action == "ChargeScrapeLoopToChargeRun"))
            {
                stunnedOnce = phasePending = true;
            }
            return hp;
        }

        private void Update()
        {
            if (!pool || Time.deltaTime <= 0) return;
#if UNITY_EDITOR
            if (!ownsCinematic && UnityEngine.InputSystem.Keyboard.current?.f6Key.wasPressedThisFrame == true &&
                CurrentPhase != Phase.Dead && debugIndex < 3)
            {
                ExpireShield();
                enemy.DebugBossHealth(config.debugHealth[debugIndex++]);
            }
#endif
            if (phasePending)
            {
                phasePending = false;
                StopAllCoroutines();
                EndGroundEffects();
                crystalHits.Clear();
                if (CurrentPhase == Phase.Dead) StartCoroutine(Death());
                else if (CurrentPhase == Phase.Flight) StartCoroutine(Flight());
                else StartCoroutine(Charges(stunnedOnce));
            }
            if (shaking && Time.time >= shakeAt)
            {
                Fx.Shake(config.airShake, config.shakeDuration);
                shakeAt = Time.time + config.shakeInterval;
            }
            while (crystalHits.Count > 0 && Time.time >= crystalHits.Peek())
            {
                crystalHits.Dequeue();
                if (pool.target && pool.target.Current > 0)
                    pool.target.DamageFromEnemy(RefDamage, mouth.position);
            }
        }

        // Các clip nối nằm trong state machine con. Phát trực tiếp, không crossfade sprite.
        private float Play(string name, float speed = 1)
        {
            action = name;
            var clip = clips["Boss2_" + name];
            string path = name.Contains("To") ? "Base Layer.Transitions." : "Base Layer.";
            animator.speed = speed;
            animator.Play(path + clip.name, 0, 0);
            return clip.length / speed;
        }

        private IEnumerator Once(string name)
        {
            float duration = Play(name);
            yield return new WaitForSeconds(duration);
        }

        private IEnumerator Travel(string name, float x, float speed, float stride)
        {
            // Tốc độ clip và quãng đường gốc dùng chung một chu kỳ chân.
            float rate = stride > 0 ? speed * clips["Boss2_" + name].length / (stride * scale) : 1;
            float cycle = Play(name, rate);
            float repeatAt = Time.time + cycle;
            while (transform.position.x != x)
            {
                yield return null;
                if (name == "StepBack" && Time.time >= repeatAt)
                {
                    // StepBack không bật LoopTime. Giữ phần dư để không trượt khi lặp.
                    float progress = Mathf.Repeat((Time.time - repeatAt) / cycle, 1);
                    animator.Play("Base Layer.Boss2_StepBack", 0, progress);
                    repeatAt = Time.time + (1 - progress) * cycle;
                }
                var pos = transform.position;
                pos.x = Mathf.MoveTowards(pos.x, x, speed * Time.deltaTime);
                transform.position = pos;
            }
        }

        private IEnumerator Entrance()
        {
            yield return Once("IdleToWalk");
            yield return Travel("Walk", baseX + roarDistance, config.walkSpeed, config.walkStride);
            yield return Once("WalkToRoar");
            yield return Once("Roar");
            CurrentPhase = Phase.Right;
            invincible = false;
            EndCinematic();
            yield return Once("RoarToWalk");
            float stopX = baseX + Mathf.Lerp(roarDistance, station, config.summonStopFraction);
            yield return Travel("Walk", stopX, config.walkSpeed, config.walkStride);
            yield return Once("WalkToRoar");
            yield return ShieldCycle(walkToStation: true);
            while (CurrentPhase == Phase.Right) yield return ShieldCycle();
        }

        private IEnumerator ShieldCycle(bool walkToStation = false)
        {
            yield return SummonAndShield();
            yield return WaitForShield(walkToStation);
        }

        private IEnumerator SummonAndShield()
        {
            aura = true;
            Emit(Boss2Fx.AuraStart, Center);
            yield return Once("Roar");
            aura = false;
            Emit(Boss2Fx.AuraEnd, Center);
            shield = config.shield.total;
            shieldBroken = false;
            crack = 0;
            Emit(Boss2Fx.ShieldSpawn, Center);
        }

        private void ExpireShield()
        {
            if (shield <= 0) return;
            shield = 0;
            Emit(Boss2Fx.ShieldExpire, Center);
        }

        private IEnumerator WalkToStation(string transition)
        {
            yield return Once(transition);
            yield return Travel("Walk", baseX + station, config.walkSpeed, config.walkStride);
            yield return Once("WalkToIdle");
            Play("Idle");
        }

        private IEnumerator WaitForShield(bool walkToStation)
        {
            // Đồng hồ chạy cả trong clip nối và khi đi. Chỉ vỡ khiên mới ngắt bước.
            float end = Time.time + config.shieldSeconds;
            Coroutine walk = null;
            if (walkToStation) walk = StartCoroutine(WalkToStation("RoarToWalk"));
            else Play("Idle");
            while (shield > 0 && Time.time < end) yield return null;
            if (phasePending) yield break;
            if (shieldBroken)
            {
                if (walk != null) StopCoroutine(walk);
                yield return Stun();
                if (walkToStation && transform.position.x != baseX + station)
                    yield return WalkToStation("IdleToWalk");
                yield break;
            }
            ExpireShield();
            if (walk != null && action != "Idle") yield return walk;
            yield return Cast();
        }

        private IEnumerator Stun()
        {
            yield return Once("StunIn");
            Play("StunLoop");
            yield return new WaitForSeconds(config.stunSeconds);
            yield return Once("StunRecover");
        }

        private IEnumerator Cast()
        {
            charging = true;
            Emit(Boss2Fx.CastCharge, mouth.position);
            yield return Once("CastStart");
            Play("CastHold");
            yield return new WaitForSeconds(config.castHoldSeconds);
            for (int i = 0; i < config.castShots; i++) yield return Once("CastFire");
            charging = false;
            Emit(Boss2Fx.CastChargeEnd, mouth.position);
            yield return Once("CastFireToIdle");
            Play("Idle");
        }

        private void PlayRoarSfx()
        {
            if (!config || !config.roarSfx) return;
            if (!sfx && !TryGetComponent(out sfx))
            {
                sfx = gameObject.AddComponent<AudioSource>();
                sfx.playOnAwake = false;
                sfx.spatialBlend = 0f;
            }
            sfx.PlayOneShot(config.roarSfx, config.roarSfxVolume);
        }

        public void RoarPeak()
        {
#if UNITY_EDITOR
            if (!pool) { PlayRoarSfx(); Emit(Boss2Fx.Roar, mouth.position); return; }
#endif
            if (action != "Roar" || phasePending) return;
            PlayRoarSfx();
            Fx.Shake(config.roarShake, config.roarShakeSeconds);
            Emit(Boss2Fx.Roar, mouth.position);
            if (!aura || config.summonKinds.Length == 0) return;
            var waves = config.waves;
            // WaveSpawner chỉ sinh Boss2 ở wave cuối, hpScale của riêng boss luôn bằng 1.
            int index = waves.waves.Length - 1;
            for (int i = 0; i < config.summonCount; i++)
            {
                var kind = config.summonKinds[Random.Range(0, config.summonKinds.Length)];
                if (kind == EnemyKind.Boss2) continue;
                int side = i % 2 == 0 ? 1 : -1;
                float x = baseX + side * (halfView + (i / 2) * config.summonSpacing);
                float y = floor + (kind == EnemyKind.Flying ? waves.flyingHeight : 0);
                pool.Spawn(kind, new Vector3(x, y, 0), waves.GetHealthScale(index), waves.GetSpeedScale(index));
            }
        }

        public void FireOrb()
        {
            if (!charging || action != "CastFire" || phasePending) return;
            int direction = transform.localScale.x > 0 ? -1 : 1;
            Emit(Boss2Fx.CastSlash, mouth.position, direction);
            StartCoroutine(CastCrystalAfterSlash(direction));
        }

        private IEnumerator CastCrystalAfterSlash(int direction)
        {
            yield return new WaitForSeconds(config.crystalSlashLead);
            if (phasePending) yield break;
            Emit(Boss2Fx.CrystalAttack, ground.position, direction);
            crystalHits.Enqueue(Time.time + config.crystalHitDelay);
        }

        private IEnumerator Flight()
        {
            yield return Once("Roar");
            burning = shaking = true;
            Boss2Events.RaiseSkyBurning(true);
            shakeAt = Time.time;
            float duration = Play("FlyUp");
            float start = Time.time;
            while (Time.time - start < duration)
            {
                if (tookOff) SetHeight(Mathf.SmoothStep(0, config.hoverHeight,
                    Mathf.InverseLerp(takeOffTime, start + duration, Time.time)));
                yield return null;
            }
            SetHeight(config.hoverHeight);
            Play("Fly");
            airShield = true;
            Emit(Boss2Fx.AirShieldSpawn, Center);
            float lead = clips["Boss2_FlyRoar"].events[0].time;
            float nextMeteor = Time.time + lead;
            yield return null;
            while (summonedMeteors < config.maxMeteors)
            {
                if (Time.time + lead < nextMeteor) { yield return null; continue; }
                float roarEnd = Time.time + Play("FlyRoar");
                while (!Meteor || !Meteor.Finished)
                {
                    if (Time.time >= roarEnd && action == "FlyRoar")
                    {
                        // Bù event nếu Animator bỏ qua mốc gọi thiên thạch khi hết clip.
                        if (!Meteor) SummonMeteor();
                        Play("Fly");
                    }
                    yield return null;
                }
                nextMeteor = Meteor.ResolvedAt + config.meteorGap;
                Meteor.Cancel();
                Meteor = null;
                while (Time.time < Mathf.Min(roarEnd, nextMeteor - lead))
                    yield return null;
                Play("Fly");
            }
            yield return Once("FlyToFlyForward");
            yield return Travel("FlyForward", baseX - roarDistance, config.flySpeed, 0);
            duration = Play("Land");
            start = Time.time;
            float contactAt = clips["Boss2_Land"].events[0].time;
            while (Time.time - start < duration)
            {
                SetHeight(Mathf.SmoothStep(config.hoverHeight, 0, (Time.time - start) / contactAt));
                yield return null;
            }
            if (!landed) Landed();
            transform.localScale = new Vector3(-scale, scale, scale);
            yield return Once("LandToWalk");
            yield return Travel("Walk", baseX - station, config.walkSpeed, config.walkStride);
            yield return Once("WalkToRoar");
            CurrentPhase = Phase.Left;
            invincible = false;
            while (CurrentPhase == Phase.Left) yield return ShieldCycle();
        }

        private float takeOffTime;
        private void SetHeight(float height)
        {
            var p = transform.position;
            p.y = floor + height;
            transform.position = p;
        }

        public void TakeOff()
        {
            if (tookOff || action != "FlyUp") return;
            tookOff = true;
            takeOffTime = Time.time;
            Emit(Boss2Fx.WingGust, ground.position);
        }

        public void SummonMeteor()
        {
#if UNITY_EDITOR
            if (!pool) { PlayRoarSfx(); Emit(Boss2Fx.Roar, mouth.position, 1); return; }
#endif
            if (action == "FlyRoar")
            {
                PlayRoarSfx();
                Emit(Boss2Fx.Roar, mouth.position, 1);
            }
            if (action != "FlyRoar" || Meteor || summonedMeteors >= config.maxMeteors) return;
            Fx.Shake(config.roarShake, config.roarShakeSeconds);
            // Chừa cả vòng cảnh báo và biên rung. Không lấy vị trí camera đang theo thợ dưới hầm.
            float margin = Mathf.Max(config.meteorRadius, meteorPrefab.WarningRadius) + config.roarShake;
            float halfHeight = pool.config.combatCameraSize;
            var cam = Camera.main;
            float width = cam && cam.orthographic ? Mathf.Min(halfView, halfHeight * cam.aspect) : halfView;
            float y = config.combatCenterY + halfHeight - margin;
            float dy = y - Center.y;
            float clearance = config.minDistanceFromBoss * scale + config.meteorRadius;
            float exclusion = Mathf.Sqrt(Mathf.Max(0, clearance * clearance - dy * dy));
            // Boss bay bên phải. Chừa đường bắn từ vòm để khiên bay không che thiên thạch.
            float left = baseX - width + margin;
            float right = Mathf.Min(baseX + width - margin, Center.x - exclusion);
            right = Mathf.Min(right, chest.TransformPoint(config.airShieldOffset).x
                - config.airShieldRadius * scale - margin);
            float x = Random.Range(left, Mathf.Max(left, right));
            Meteor = Instantiate(meteorPrefab, new Vector3(x, y, 0), Quaternion.identity);
            Meteor.Begin(config, pool.target, HeavyDamage);
            summonedMeteors++;
        }

        public void Landed()
        {
            if (action != "Land" || landed) return;
            landed = true;
            SetHeight(0);
            Emit(Boss2Fx.LandDust, ground.position);
            EndAir();
        }

        private IEnumerator Retreat()
        {
            float goal = baseX - stopDistance - config.chargeBackoffDistance;
            if (transform.position.x <= goal) goal = transform.position.x - config.backStride * scale;
            yield return Travel("StepBack", goal, config.backSpeed, config.backStride);
        }

        private IEnumerator Charges(bool interrupt)
        {
            if (interrupt)
            {
                yield return Once(action == "ChargeRun" ? "ChargeRunToStunIn" : "ChargeWindupToStunIn");
                yield return Stun();
                yield return Retreat();
            }
            while (CurrentPhase == Phase.Charge)
            {
                yield return Once("ChargeWindup");
                int count = Random.Range(config.scrapeLoops.x, config.scrapeLoops.y + 1);
                for (int i = 0; i < count; i++)
                {
                    Emit(Boss2Fx.ChargeScrape, frontHoof.position);
                    yield return Once("ChargeScrapeLoop");
                }
                yield return Once("ChargeScrapeLoopToChargeRun");
                dust = true;
                Emit(Boss2Fx.ChargeDust, ground.position);
                yield return Travel("ChargeRun", baseX - stopDistance, config.chargeSpeed, config.chargeStride);
                dust = false;
                Emit(Boss2Fx.ChargeDustEnd, ground.position);
                yield return Once("ChargeImpact");
                yield return Retreat();
            }
        }

        public void ChargeHit()
        {
            if (action != "ChargeImpact" || phasePending) return;
            Emit(Boss2Fx.ChargeImpact, hornTip.position);
            Fx.Shake(config.impactShake, config.impactSeconds);
            pool.target.DamageFromEnemy(HeavyDamage, hornTip.position);
        }

        public void Footstep()
        {
            if (pool && !phasePending && action != "Land")
                Fx.Shake(config.footShake, config.footSeconds);
        }

        private IEnumerator Death()
        {
            if (action == "StunLoop" || action == "StunIn" || action == "StunRecover") yield return Once("StunLoopToDeath");
            else if (action == "ChargeRun") yield return Once("ChargeRunToDeath");
            yield return Once("Death");
            DeathEnd();
        }

        public void DeathImpact()
        {
            if (deathImpact || action != "Death") return;
            deathImpact = true;
            Fx.Shake(config.impactShake, config.impactSeconds);
            Emit(Boss2Fx.Death, Center);
        }

        public void DeathEnd()
        {
            if (action == "Death") gameObject.SetActive(false);
        }

        private bool ownsCinematic;
        private readonly List<System.Action> resume = new();

        // Hai component trong pool chưa có API tạm dừng. Lưu lại đòn bị OnDisable
        // xóa và các hạn dùng Time.time, chỉ truy cập một lần khi vào/ra cảnh.
        private const BindingFlags PrivateField = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo PendingAttack = typeof(Enemy).GetField("pendingAttack", PrivateField);
        private static readonly FieldInfo ProjectileExpiry = typeof(Projectile).GetField("expires", PrivateField);
        private static readonly FieldInfo[] EnemyTimers = System.Array.ConvertAll(
            new[] { "poisonUntil", "burnUntil", "iceUntil", "hurtUntil", "flashUntil", "chargeUntil", "nextChargeDust" },
            name => typeof(Enemy).GetField(name, PrivateField));

        private void HoldDeadline(MonoBehaviour owner, FieldInfo field)
        {
            if (field == null) return;
            float remaining = (float)field.GetValue(owner) - Time.time;
            if (remaining <= 0) return;
            resume.Add(() => { if (owner) field.SetValue(owner, Time.time + remaining); });
        }

        private void HoldAnimation(Component owner)
        {
            foreach (var art in owner.GetComponentsInChildren<ArtSprite>())
            {
                float speed = art.Speed;
                art.Speed = 0;
                resume.Add(() => { if (art) art.Speed = speed; });
            }
            foreach (var anim in owner.GetComponentsInChildren<Animator>())
            {
                float speed = anim.speed;
                anim.speed = 0;
                resume.Add(() => { if (anim) anim.speed = speed; });
            }
        }

        private void BeginCinematic()
        {
            ownsCinematic = true;
            Boss2Events.RaiseCinematic(true);
            foreach (var mob in pool.Enemies)
            {
                if (!mob || mob == enemy || !mob.isActiveAndEnabled || mob.Health <= 0) continue;
                var attack = PendingAttack?.GetValue(mob);
                foreach (var field in EnemyTimers) HoldDeadline(mob, field);
                HoldAnimation(mob);
                mob.enabled = false;
                resume.Add(() =>
                {
                    if (!mob) return;
                    if (mob.gameObject.activeSelf) PendingAttack?.SetValue(mob, attack);
                    mob.enabled = true;
                });
            }
            // Giữ cả đạn đang bay của pháo để không đánh trúng quái đã đứng hình.
            foreach (var shot in pool.GetComponentsInChildren<Projectile>())
            {
                if (!shot.isActiveAndEnabled) continue;
                HoldDeadline(shot, ProjectileExpiry);
                HoldAnimation(shot);
                shot.enabled = false;
                resume.Add(() => { if (shot) shot.enabled = true; });
            }
        }

        private void EndCinematic()
        {
            if (!ownsCinematic) return;
            ownsCinematic = false;
            try
            {
                foreach (var restore in resume) restore();
            }
            finally
            {
                resume.Clear();
                Boss2Events.RaiseCinematic(false);
            }
        }
    }
}
