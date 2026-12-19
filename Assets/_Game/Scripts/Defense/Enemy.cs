using System.Collections.Generic;
using Underlab.Art;
using UnityEngine;

namespace Underlab.Defense
{
    public class Enemy : MonoBehaviour
    {
        private enum AttackAction { None, Strike, Spit, CrystalShot, Summon, Charge }

        public EnemyKind Kind { get; private set; }
        public float Health { get; private set; }
        public float Maximum { get; private set; }
        public Boss2Controller Boss2 { get; private set; }
        public bool Targetable => Health > 0 && (!Boss2 || Boss2.Targetable);
        private static readonly Dictionary<Sprite, Bounds> frameBounds = new();
        private static readonly List<Vector2> outline = new();
        private SpriteRenderer bodyRenderer;
        internal Vector3 HitCenter => Boss2 ? Boss2.Center : transform.TransformPoint(LocalHitBounds().center);
        private float VisualScale => stats.visualScale;

        private Bounds LocalHitBounds()
        {
            var sprite = bodyRenderer.sprite;
            if (!sprite) return new Bounds(Vector3.zero, Vector3.one * pool.config.hitRadius * 2f);
            if (!frameBounds.TryGetValue(sprite, out var bounds))
            {
                // Ô ảnh có viền trong suốt. Lấy khung bao các đường viền vật lý của frame.
                bounds = sprite.bounds;
                bool found = false;
                for (int i = 0; i < sprite.GetPhysicsShapeCount(); i++)
                {
                    sprite.GetPhysicsShape(i, outline);
                    foreach (var point in outline)
                    {
                        if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                        else bounds.Encapsulate(point);
                    }
                }
                bounds.Expand(2f / sprite.pixelsPerUnit);
                frameBounds.Add(sprite, bounds);
            }
            var center = bounds.center;
            if (bodyRenderer.flipX) center.x = -center.x;
            if (bodyRenderer.flipY) center.y = -center.y;
            bounds.center = center;
            return bounds;
        }

        internal bool TraceShot(Vector3 from, Vector3 to, out float fraction)
        {
            if (Boss2)
            {
                if (Boss2.Shielded) return Boss2.TraceShield(from, to, out fraction);
                if (!Boss2.Targetable) { fraction = 0; return false; }
            }
            var bounds = LocalHitBounds();
            Vector3 origin = transform.InverseTransformPoint(from);
            Vector3 delta = transform.InverseTransformPoint(to) - origin;
            origin.z = bounds.center.z;
            delta.z = 0f;
            fraction = 0f;
            if (bounds.Contains(origin)) return true;
            float length = delta.magnitude;
            if (length == 0f || !bounds.IntersectRay(new Ray(origin, delta / length), out float distance))
                return false;
            fraction = distance / length;
            return fraction <= 1f;
        }

        private CombatPool pool;
        private DefenseConfig.EnemyStats stats;
        private ArtSprite art;
        [SerializeField] private ArtSprite statusArt;
        [SerializeField] private Animator bossAnimator;
        [SerializeField] private SpriteRenderer slamVfx, cleaveVfx;
        [SerializeField] private Sprite idlePose;
        [SerializeField, Min(.01f)] private float walkStride;
        private float walkDuration;
        internal Enemy SourcePrefab { get; set; }
        private string bossState;
        private float nextHurt, fadeStart;
        private bool hurtQueued, impactPending;
        private DefenseConfig.BossAttack currentAttack;
        private float healthScale = 1f, speedScale = 1f, attackClock, patternClock, chargeUntil;
        private float poisonUntil, burnUntil, iceUntil, poisonDps, burnDps, slow = 1;
        private int pattern;
        private AttackAction pendingAttack;
        private int impactFrame;
        private float hurtUntil, flashUntil, nextChargeDust;
        private const float HurtSeconds = 0.2f;   // hiện anim bị thương bao lâu (không chặn di chuyển)
        private const float CorpseLinger = 0.8f;  // xác nằm lại rồi mờ dần
        private float bossHalfWidth;
        private float flyingStopDistance;
        private float meleeStopDistance;
        private const float MeleeGlassClearance = .12f;
        private Vector3? meleeGlassContact;
        private string Prefix;
        private string DefaultPrefix => Kind == EnemyKind.Flying ? "enemy_flying" : Kind == EnemyKind.Ranged ? "enemy_ranged" : "enemy_melee";
        private string MoveAnim => Prefix + (Kind == EnemyKind.Flying ? "_fly" : "_walk");
        private string AttackAnim => Prefix + "_attack";
        private bool AttackAnimating => pendingAttack != AttackAction.None || (art.CurrentId == AttackAnim && art.IsPlaying);
        private float StopDistance => Kind switch
        {
            EnemyKind.Boss => Mathf.Max(stats.range, pool.target.MeleeStopDistance - pool.config.hitRadius + bossHalfWidth),
            EnemyKind.Melee => meleeStopDistance,
            EnemyKind.Flying => flyingStopDistance,
            _ => stats.range
        };
        private bool Hurting => Time.time < hurtUntil;
        public void Initialize(CombatPool owner, EnemyKind kind, float hpScale, float movementScale)
        {
            pool = owner; Kind = kind; stats = pool.config.Stats(kind);
            healthScale = hpScale; speedScale = movementScale;
            Maximum = Health = stats.health * hpScale;
            attackClock = patternClock = chargeUntil = poisonUntil = burnUntil = iceUntil = 0;
            poisonDps = burnDps = 0; slow = 1; pattern = 0; hurtUntil = flashUntil = 0;
            pendingAttack = AttackAction.None;
            art = GetComponent<ArtSprite>();
            Prefix = ArtDatabase.Get(stats.art + (Kind == EnemyKind.Flying ? "_fly" : "_walk")) != null ? stats.art : DefaultPrefix;
            transform.localScale = Vector3.one * VisualScale;
            bodyRenderer = GetComponent<SpriteRenderer>();
            bodyRenderer.color = stats.tint;
            Boss2 = kind == EnemyKind.Boss2 ? GetComponent<Boss2Controller>() : null;
            if (kind == EnemyKind.Boss2)
            {
                if (Boss2) Boss2.Begin(this, owner);
                else
                {
                    Debug.LogError("DefenseConfig cần gắn prefab có Boss2Controller cho Boss2.", this);
                    gameObject.SetActive(false);
                }
                return;
            }
            if (bossAnimator)
            {
                statusArt.gameObject.SetActive(false);
                bodyRenderer.sprite = idlePose;
                bodyRenderer.flipX = false;
                bossHalfWidth = -LocalHitBounds().min.x * VisualScale;
                nextHurt = Maximum * (1f - stats.hurtHealthStep);
                hurtQueued = impactPending = false;
                slamVfx.sprite = cleaveVfx.sprite = null;
                FaceTarget(pool.target.transform.position.x > transform.position.x);
                bossAnimator.Rebind();
                bossState = null;
                PlayBoss("Boss1_Walk");
                bossAnimator.Update(0f);
                // Đọc độ dài khi speed = 1 để tránh tốc độ khung hình dao động khi bị làm chậm.
                walkDuration = bossAnimator.GetCurrentAnimatorStateInfo(0).length;
                return;
            }
            if (!statusArt)
            {
                var status = new GameObject("Status", typeof(SpriteRenderer), typeof(ArtSprite));
                status.transform.SetParent(transform, false); status.transform.localPosition = Vector3.up * 2;
                status.GetComponent<SpriteRenderer>().sortingOrder = 14;
                statusArt = status.GetComponent<ArtSprite>();
            }
            statusArt.gameObject.SetActive(false);
            art.Play(MoveAnim, restart: true);
            if (Kind == EnemyKind.Melee) PrepareMeleeApproach();
            if (Kind == EnemyKind.Flying) PrepareFlyingApproach();
            if (Kind == EnemyKind.Boss)
                bossHalfWidth = GetComponent<SpriteRenderer>().bounds.extents.x;
        }

        private void PrepareMeleeApproach()
        {
            var target = pool.target;
            meleeStopDistance = Mathf.Max(stats.range, target.MeleeStopDistance);
            meleeGlassContact = null;
            if (AttackAnim != "enemy_melee_attack" || stats.attackImpactFrame != 5 ||
                !target.TryGetComponent<DomeVisual>(out var dome)) return;

            var frame = ArtDatabase.GetSprite(AttackAnim, stats.attackImpactFrame - 1);
            if (!frame) return;

            // Đầu húc ở frame chạm đòn, tính từ góc trên trái của sprite.
            Vector2 tip = (new Vector2(66f, frame.rect.height - 223f) - frame.pivot) / frame.pixelsPerUnit;
            Vector3 offset = transform.TransformVector(tip);
            float side = transform.position.x < target.transform.position.x ? -1f : 1f;
            var atBase = new Vector3(target.transform.position.x, transform.position.y + offset.y, transform.position.z);
            var from = atBase + Vector3.right * (side * (target.MeleeStopDistance + Mathf.Abs(offset.x)));
            if (!dome.TryTraceGlass(from, atBase, out var contact)) return;

            float distance = Mathf.Abs(contact.x - atBase.x) + Mathf.Abs(offset.x) + MeleeGlassClearance;
            if (distance < stats.range) return;
            meleeStopDistance = distance;
            meleeGlassContact = contact;
        }

        private void PrepareFlyingApproach()
        {
            flyingStopDistance = stats.range;
            var target = pool.target;
            if (!target || !target.TryGetComponent<DomeVisual>(out var dome)) return;

            Vector3 aim = target.transform.position + Vector3.up;
            Vector3 offset = transform.position - aim;
            Vector3 outward = offset.sqrMagnitude > .00001f ? offset.normalized : Vector3.up;
            bool flip = outward.x < 0f;
            art.SetFlipX(flip);
            float reach = Mathf.Max(offset.magnitude, target.MeleeStopDistance * 2f);
            if (!dome.TryTraceGlass(aim + outward * reach, aim, out var hit, out var normal)) return;
            if (Vector2.Dot(normal, outward) < 0f) normal = -normal;

            // Chiếu viền các frame lên pháp tuyến kính một lần khi spawn.
            // Dùng chung khoảng dừng để quái không giật khi vỗ cánh hoặc bị thương.
            Vector2 inward = transform.localToWorldMatrix.transpose.MultiplyVector(-normal);
            if (flip) inward.x = -inward.x;
            float clearance = 0f;
            void Measure(string id)
            {
                var frames = ArtDatabase.Get(id)?.frames;
                if (frames == null) return;
                foreach (var sprite in frames)
                {
                    if (!sprite) continue;
                    // Chừa một pixel cho phần viền mềm ngoài đường bao vật lý.
                    float border = inward.magnitude / sprite.pixelsPerUnit;
                    for (int i = 0; i < sprite.GetPhysicsShapeCount(); i++)
                    {
                        sprite.GetPhysicsShape(i, outline);
                        foreach (var point in outline)
                            clearance = Mathf.Max(clearance, Vector2.Dot(point, inward) + border);
                    }
                }
            }
            Measure(MoveAnim);
            Measure(AttackAnim);
            Measure(Prefix + "_hurt");
            if (clearance <= 0f) clearance = pool.config.hitRadius;
            float approach = Mathf.Max(.001f, Vector2.Dot(normal, outward));
            flyingStopDistance = Mathf.Max(stats.range, Vector3.Distance(aim, hit) + clearance / approach);
            if (offset.magnitude < flyingStopDistance)
                transform.position = aim + outward * flyingStopDistance;
        }

        private void OnDisable() => pendingAttack = AttackAction.None;

#if UNITY_EDITOR
        internal void DebugBossHealth(float ratio) => Health = Boss2.LimitHealth(Maximum * ratio);
#endif

        public void Hit(float damage, DefenseConfig.AmmoStats ammo = null, int ammoIndex = 0, Vector3? hitPoint = null)
        {
            if (Health <= 0f) return;
            if (Boss2 && Boss2.Absorb(ammoIndex, hitPoint ?? Boss2.Center)) return;
            Health = Boss2 ? Boss2.LimitHealth(Health - damage) : Mathf.Max(0f, Health - damage);
            if (bossAnimator && Health > 0f && Health <= nextHurt)
            {
                hurtQueued = true;
                float step = Maximum * Mathf.Max(.01f, stats.hurtHealthStep);
                while (nextHurt >= Health) nextHurt -= step;
            }
            if (ammo != null)
            {
                if (ammoIndex == 1) { poisonUntil = Time.time + ammo.statusSeconds; poisonDps = ammo.damagePerSecond; }
                if (ammoIndex == 2) { burnUntil = Time.time + ammo.statusSeconds; burnDps = ammo.damagePerSecond; }
                if (ammoIndex == 3 && !Boss2) { iceUntil = Time.time + ammo.statusSeconds; slow = ammo.speedMultiplier; }
                // Trúng đạn (không phải sát thương độc/cháy theo thời gian) => anim bị thương / chớp đỏ
                flashUntil = Time.time + 0.1f;
                Fx.Flash(bodyRenderer);
                if (!Boss2 && Kind != EnemyKind.Boss && Health > 0)
                {
                    pendingAttack = AttackAction.None;
                    hurtUntil = Time.time + HurtSeconds;
                    art.Play(Prefix + "_hurt", loop: false, restart: true);
                }
            }
            if (!Boss2 && Health <= 0) Die();
        }
        private void Die()
        {
            if (bossAnimator)
            {
                impactPending = false;
                statusArt.gameObject.SetActive(false);
                bodyRenderer.color = Color.white;
                PlayBoss("Boss1_Death");
                fadeStart = 0f;
                if (pool.audioFx) pool.audioFx.Explosion();
                return;
            }
            // Xác chạy anim chết ở object riêng => quái thật tắt ngay (wave/pool đếm đúng như cũ).
            bool flip = GetComponent<SpriteRenderer>().flipX;
            Fx.EnemyDeath(HitCenter,
                VisualScale, Kind == EnemyKind.Boss);
            if (Kind == EnemyKind.Boss)
            {
                Fx.Dissolve(ArtFx.Spawn(Prefix + "_death", transform.position, 11, VisualScale, flip, CorpseLinger * 2f), true);
                ArtFx.Spawn("fx_explosion", HitCenter, 30, VisualScale);
            }
            else
                Fx.Dissolve(ArtFx.Spawn(Prefix + "_death", transform.position, 11, VisualScale, flip, CorpseLinger));
            if (pool.audioFx) pool.audioFx.Explosion();
            statusArt.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }
        private void Update()
        {
            if (Health <= 0f)
            {
                if (bossAnimator && BossClipEnded())
                {
                    if (fadeStart == 0f) fadeStart = Time.time + CorpseLinger * .5f;
                    float alpha = 1f - Mathf.Clamp01((Time.time - fadeStart) / (CorpseLinger * .5f));
                    bodyRenderer.color = new Color(1f, 1f, 1f, alpha);
                    if (alpha <= 0f) gameObject.SetActive(false);
                }
                return;
            }
            if (!pool.target || pool.target.Current <= 0) return;
            float dot = (Time.time < poisonUntil ? poisonDps : 0) + (Time.time < burnUntil ? burnDps : 0);
            if (dot > 0 && (!Boss2 || Boss2.Vulnerable)) { Hit(dot * Time.deltaTime); if (Health <= 0f) return; }
            if (Boss2) return;
            float statusSpeed = Time.time < iceUntil ? slow : 1;
            bodyRenderer.color = Time.time < flashUntil ? new Color(1f, .45f, .45f) :
                Time.time < iceUntil ? Color.cyan : Time.time < burnUntil ? new Color(1, .5f, .2f) : Time.time < poisonUntil ? Color.green : stats.tint;
            string statusId = Time.time < iceUntil ? "fx_status_frozen" : Time.time < burnUntil ? "fx_status_burn" : Time.time < poisonUntil ? "fx_status_poison" : null;
            statusArt.gameObject.SetActive(statusId != null);
            if (statusId != null) statusArt.Play(statusId);
            Vector3 aim = pool.target.transform.position + Vector3.up;
            Vector3 delta = aim - transform.position;
            if (bossAnimator)
            {
                UpdateBoss(delta.x, statusSpeed);
                return;
            }
            art.SetFlipX(delta.x > 0);
            if (Kind == EnemyKind.Boss && stats.enableBossSkills)
            {
                patternClock += Time.deltaTime;
                if (patternClock >= pool.config.bossPatternSeconds && !AttackAnimating)
                {
                    patternClock = 0; pattern = (pattern + 1) % 3;
                    BeginAttack(pattern switch { 1 => AttackAction.CrystalShot, 2 => AttackAction.Summon, _ => AttackAction.Charge });
                }
            }
            float distance = DistanceToTarget(delta);
            float stopDistance = StopDistance;
            if (distance > stopDistance && !Mathf.Approximately(distance, stopDistance))
            {
                if (pendingAttack == AttackAction.Strike || pendingAttack == AttackAction.Spit)
                    pendingAttack = AttackAction.None;
                Vector3 direction = Kind == EnemyKind.Flying ? delta.normalized : Vector3.right * Mathf.Sign(delta.x);
                float step = stats.speed * speedScale * statusSpeed * Time.deltaTime *
                    (Time.time < chargeUntil ? pool.config.bossChargeMultiplier : 1);
                transform.position += direction * Mathf.Min(step, distance - stopDistance);
                if (!Hurting && !(Kind == EnemyKind.Boss && AttackAnimating))
                    art.Play(MoveAnim);
                // boss lao húc: bụi tung sau chân
                if (Kind == EnemyKind.Boss && Time.time < chargeUntil && Time.time >= nextChargeDust)
                {
                    nextChargeDust = Time.time + 0.08f;
                    Fx.FootDust(transform.position + Vector3.up * 0.1f, (int)Mathf.Sign(delta.x));
                    Fx.Shake(0.03f, 0.08f);
                }
            }
            else
            {
                attackClock -= Time.deltaTime * statusSpeed;
                if (Hurting) return;
                // Bị thương xong khi đang đứng đánh => về tư thế đánh (đứng yên frame đầu) thay vì kẹt ở frame bị thương
                if (Kind != EnemyKind.Boss && Kind != EnemyKind.Flying && art.CurrentId == Prefix + "_hurt")
                {
                    art.Play(AttackAnim, loop: false, restart: true);
                    art.SetFrame(0);
                }
                if (attackClock <= 0 && !AttackAnimating)
                {
                    attackClock = stats.attackSeconds;
                    BeginAttack(Kind == EnemyKind.Ranged ? AttackAction.Spit : AttackAction.Strike);
                }

                else if (Kind == EnemyKind.Flying && !AttackAnimating)
                {
                    art.Play(MoveAnim);
                }
            }
        }

        private void FaceTarget(bool right)
        {
            bodyRenderer.flipX = slamVfx.flipX = cleaveVfx.flipX = right;
        }

        private void PlayBoss(string state)
        {
            if (bossState == state) return;
            bossState = state;
            bossAnimator.speed = 1f;
            bossAnimator.Play(state, 0, 0f);
        }

        private bool BossClipEnded()
        {
            var state = bossAnimator.GetCurrentAnimatorStateInfo(0);
            return state.IsName(bossState) && state.normalizedTime >= 1f;
        }

        private void UpdateBoss(float dx, float statusSpeed)
        {
            FaceTarget(dx > 0f);
            float gap = Mathf.Abs(dx) - StopDistance;
            if (gap <= .0001f) attackClock -= Time.deltaTime * statusSpeed;
            if (bossState == "Boss1_Hurt") bodyRenderer.color = Color.white;
            if (bossState != "Boss1_Walk" && bossState != "Boss1_Idle" && !BossClipEnded()) return;

            // Dời phản ứng trúng đạn đến cuối đòn để không mất sự kiện sát thương.
            if (hurtQueued && bossState != "Boss1_Hurt")
            {
                hurtQueued = false;
                bodyRenderer.color = Color.white;
                PlayBoss("Boss1_Hurt");
                return;
            }
            if (gap > .0001f)
            {
                PlayBoss("Boss1_Walk");
                float speed = stats.speed * speedScale * statusSpeed;
                transform.position += Vector3.right * (Mathf.Sign(dx) * Mathf.Min(gap, speed * Time.deltaTime));
                // Một chu kỳ bước chân đi được walkStride đơn vị trong hệ tọa độ sprite.
                bossAnimator.speed = speed * walkDuration / (walkStride * VisualScale);
                return;
            }
            if (attackClock > 0f || stats.attackCycle == null || stats.attackCycle.Length == 0)
            {
                PlayBoss("Boss1_Idle");
                return;
            }
            currentAttack = stats.attackCycle[pattern % stats.attackCycle.Length];
            pattern = (pattern + 1) % stats.attackCycle.Length;
            impactPending = true;
            attackClock = stats.attackSeconds;
            PlayBoss(currentAttack == DefenseConfig.BossAttack.Slam ? "Boss1_Attack1_Slam" : "Boss1_Attack2_Cleave");
        }

        public void AttackImpact()
        {
            if (!impactPending || Health <= 0f || !pool.target || pool.target.Current <= 0) return;
            impactPending = false;
            if (Mathf.Abs(pool.target.transform.position.x - transform.position.x) > StopDistance + .0001f) return;
            bool slam = currentAttack == DefenseConfig.BossAttack.Slam;
            pool.target.DamageFromEnemy(slam ? stats.slamDamage : stats.damage, HitCenter);
            if (slam) Fx.Shake(.14f, .28f);
        }

        private float DistanceToTarget(Vector3 delta) => Kind == EnemyKind.Flying ? delta.magnitude : Mathf.Abs(delta.x);

        private void BeginAttack(AttackAction action)
        {
            pendingAttack = action;
            art.Play(AttackAnim, loop: false, restart: true);
            if (art.FrameCount <= 1 || ArtDatabase.Get(art.CurrentId).fps <= 0f)
            {
                // Art tĩnh vẫn cho đánh và không giữ quái mãi trong trạng thái chạy clip.
                impactFrame = 0;
                art.Stop();
            }
            else impactFrame = Mathf.Clamp(stats.attackImpactFrame - 1, 0, art.FrameCount - 1);
        }

        private void LateUpdate()
        {
            if (pendingAttack == AttackAction.None || Time.deltaTime <= 0f) return;
            if (art.CurrentId != AttackAnim || !pool.target || pool.target.Current <= 0)
            {
                pendingAttack = AttackAction.None;
                return;
            }

            // Đọc frame sau khi ArtSprite cập nhật. Dùng >= để vẫn phát đòn nếu bỏ qua frame khi FPS thấp.
            if (art.Frame < impactFrame) return;

            var action = pendingAttack;
            pendingAttack = AttackAction.None;
            PerformAttack(action);
        }

        private void PerformAttack(AttackAction action)
        {
            Vector3 position = transform.position;
            Vector3 toBase = pool.target.transform.position - position;
            Vector3 delta = toBase + Vector3.up;
            switch (action)
            {
                case AttackAction.Strike:
                    float distance = DistanceToTarget(delta);
                    if (distance > StopDistance && !Mathf.Approximately(distance, StopDistance)) return;
                    Vector3 source = Kind == EnemyKind.Flying ? position : position + Vector3.up * (.35f * VisualScale);
                    Vector3 contact;
                    if (Kind == EnemyKind.Melee && meleeGlassContact.HasValue)
                    {
                        contact = meleeGlassContact.Value;
                        pool.target.DamageAtGlass(stats.damage, contact);
                    }
                    else contact = pool.target.DamageFromEnemy(stats.damage, source);
                    Fx.EnemyBite(contact, contact - source);
                    break;
                case AttackAction.Spit:
                    Vector3 mouth = RangedMouthPosition();
                    Vector3 aim = pool.target.transform.position + Vector3.up - mouth;
                    pool.Shoot(mouth, aim, stats.damage, 0, true);
                    Fx.EnemySpit(mouth, aim);
                    break;
                case AttackAction.CrystalShot:
                    pool.Shoot(position + Vector3.up, toBase, stats.damage, -1, true);
                    Fx.BossShot(position + Vector3.up * 1.5f, toBase);
                    break;
                case AttackAction.Summon:
                    for (int i = 0; i < pool.config.bossSummonCount; i++)
                    {
                        Vector3 spawn = position + Vector3.right * i;
                        pool.Spawn(EnemyKind.Melee, spawn, healthScale, speedScale);
                        Fx.Summon(spawn + Vector3.up * 0.4f);
                    }
                    break;
                case AttackAction.Charge:
                    chargeUntil = Time.time + stats.attackSeconds;
                    break;
            }
        }

        // Tọa độ miệng trên từng frame 256×256 của enemy_ranged_attack, gốc trên trái.
        private static readonly Vector2[] RangedMouthPixels =
        {
            new(32, 149), new(34, 210), new(27, 207), new(35, 172), new(33, 171), new(33, 172)
        };

        private Vector3 RangedMouthPosition()
        {
            var sprite = bodyRenderer.sprite;
            if (!sprite || art.CurrentId != "enemy_ranged_attack") return transform.position + Vector3.up;

            var pixel = RangedMouthPixels[Mathf.Clamp(art.Frame, 0, RangedMouthPixels.Length - 1)];
            pixel.y = sprite.rect.height - pixel.y;
            Vector2 local = (pixel - sprite.pivot) / sprite.pixelsPerUnit;
            if (bodyRenderer.flipX) local.x = -local.x;
            return bodyRenderer.transform.TransformPoint(local);
        }
    }
}
