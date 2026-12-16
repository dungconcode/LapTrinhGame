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
        private static readonly Dictionary<Sprite, Bounds> frameBounds = new();
        private static readonly List<Vector2> outline = new();
        private SpriteRenderer bodyRenderer;
        internal Vector3 HitCenter => transform.TransformPoint(LocalHitBounds().center);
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
        private ArtSprite statusArt;
        private float healthScale = 1f, speedScale = 1f, attackClock, patternClock, chargeUntil;
        private float poisonUntil, burnUntil, iceUntil, poisonDps, burnDps, slow = 1;
        private int pattern;
        private AttackAction pendingAttack;
        private int impactFrame;
        private float hurtUntil, flashUntil, nextChargeDust;
        private const float HurtSeconds = 0.2f;   // hiện anim bị thương bao lâu (không chặn di chuyển)
        private const float CorpseLinger = 0.8f;  // xác nằm lại rồi mờ dần
        private float bossHalfWidth;
        private string Prefix;
        private string DefaultPrefix => Kind == EnemyKind.Flying ? "enemy_flying" : Kind == EnemyKind.Ranged ? "enemy_ranged" : "enemy_melee";
        private string MoveAnim => Prefix + (Kind == EnemyKind.Flying ? "_fly" : "_walk");
        private string AttackAnim => Prefix + "_attack";
        private bool AttackAnimating => pendingAttack != AttackAction.None || (art.CurrentId == AttackAnim && art.IsPlaying);
        private float StopDistance => Kind switch
        {
            EnemyKind.Boss => Mathf.Max(stats.range, pool.target.MeleeStopDistance - pool.config.hitRadius + bossHalfWidth),
            EnemyKind.Melee => Mathf.Max(stats.range, pool.target.MeleeStopDistance),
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
            if (!statusArt)
            {
                var status = new GameObject("Status", typeof(SpriteRenderer), typeof(ArtSprite));
                status.transform.SetParent(transform, false); status.transform.localPosition = Vector3.up * 2;
                status.GetComponent<SpriteRenderer>().sortingOrder = 14;
                statusArt = status.GetComponent<ArtSprite>();
            }
            statusArt.gameObject.SetActive(false);
            art.Play(MoveAnim, restart: true);
            if (Kind == EnemyKind.Boss)
                bossHalfWidth = GetComponent<SpriteRenderer>().bounds.extents.x;
        }

        private void OnDisable() => pendingAttack = AttackAction.None;

        public void Hit(float damage, DefenseConfig.AmmoStats ammo = null, int ammoIndex = 0)
        {
            Health -= damage;
            if (ammo != null)
            {
                if (ammoIndex == 1) { poisonUntil = Time.time + ammo.statusSeconds; poisonDps = ammo.damagePerSecond; }
                if (ammoIndex == 2) { burnUntil = Time.time + ammo.statusSeconds; burnDps = ammo.damagePerSecond; }
                if (ammoIndex == 3) { iceUntil = Time.time + ammo.statusSeconds; slow = ammo.speedMultiplier; }
                // Trúng đạn (không phải sát thương độc/cháy theo thời gian) => anim bị thương / chớp đỏ
                flashUntil = Time.time + 0.1f;
                Fx.Flash(GetComponent<SpriteRenderer>());
                if (Kind != EnemyKind.Boss && Health > 0)
                {
                    pendingAttack = AttackAction.None;
                    hurtUntil = Time.time + HurtSeconds;
                    art.Play(Prefix + "_hurt", loop: false, restart: true);
                }
            }
            if (Health <= 0) Die();
        }
        private void Die()
        {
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
            if (!pool.target || pool.target.Current <= 0) return;
            float dot = (Time.time < poisonUntil ? poisonDps : 0) + (Time.time < burnUntil ? burnDps : 0);
            if (dot > 0) { Hit(dot * Time.deltaTime); if (!gameObject.activeSelf) return; }
            float statusSpeed = Time.time < iceUntil ? slow : 1;
            GetComponent<SpriteRenderer>().color = Time.time < flashUntil ? new Color(1f, .45f, .45f) :
                Time.time < iceUntil ? Color.cyan : Time.time < burnUntil ? new Color(1, .5f, .2f) : Time.time < poisonUntil ? Color.green : stats.tint;
            string statusId = Time.time < iceUntil ? "fx_status_frozen" : Time.time < burnUntil ? "fx_status_burn" : Time.time < poisonUntil ? "fx_status_poison" : null;
            statusArt.gameObject.SetActive(statusId != null);
            if (statusId != null) statusArt.Play(statusId);
            Vector3 aim = pool.target.transform.position + Vector3.up;
            Vector3 delta = aim - transform.position;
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
                if (Kind != EnemyKind.Boss && art.CurrentId == Prefix + "_hurt")
                {
                    art.Play(AttackAnim, loop: false, restart: true);
                    art.SetFrame(0);
                }
                if (attackClock <= 0 && !AttackAnimating)
                {
                    attackClock = stats.attackSeconds;
                    BeginAttack(Kind == EnemyKind.Ranged ? AttackAction.Spit : AttackAction.Strike);
                }
            }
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
                    Vector3 contact = pool.target.DamageFromEnemy(stats.damage, source);
                    Fx.EnemyBite(contact, contact - source);
                    break;
                case AttackAction.Spit:
                    pool.Shoot(position + Vector3.up, toBase, stats.damage, 0, true);
                    Fx.EnemySpit(position + Vector3.up, toBase);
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
    }
}
