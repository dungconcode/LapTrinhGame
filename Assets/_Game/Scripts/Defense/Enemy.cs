using Underlab.Art;
using UnityEngine;

namespace Underlab.Defense
{
    public class Enemy : MonoBehaviour
    {
        public EnemyKind Kind { get; private set; }
        public float Health { get; private set; }
        public float Maximum { get; private set; }
        internal Vector3 HitCenter => transform.position + (Kind == EnemyKind.Flying ? Vector3.zero : Vector3.up);
        private CombatPool pool;
        private DefenseConfig.EnemyStats stats;
        private ArtSprite art;
        private ArtSprite statusArt;
        private float healthScale = 1f, speedScale = 1f, attackClock, patternClock, chargeUntil;
        private float poisonUntil, burnUntil, iceUntil, poisonDps, burnDps, slow = 1;
        private int pattern;
        private float hurtUntil, flashUntil, nextChargeDust;
        private const float HurtSeconds = 0.2f;   // hiện anim bị thương bao lâu (không chặn di chuyển)
        private const float CorpseLinger = 0.8f;  // xác nằm lại rồi mờ dần
        private string Prefix => Kind == EnemyKind.Flying ? "enemy_flying" : Kind == EnemyKind.Ranged ? "enemy_ranged" : "enemy_melee";
        private string MoveAnim => Kind == EnemyKind.Boss ? "boss_move" : Prefix + (Kind == EnemyKind.Flying ? "_fly" : "_walk");
        private bool Hurting => Time.time < hurtUntil;
        public void Initialize(CombatPool owner, EnemyKind kind, float hpScale, float movementScale)
        {
            pool = owner; Kind = kind; stats = pool.config.Stats(kind);
            healthScale = hpScale; speedScale = movementScale;
            Maximum = Health = stats.health * hpScale;
            attackClock = patternClock = chargeUntil = poisonUntil = burnUntil = iceUntil = 0;
            poisonDps = burnDps = 0; slow = 1; pattern = 0; hurtUntil = flashUntil = 0;
            art = GetComponent<ArtSprite>();
            if (!statusArt)
            {
                var status = new GameObject("Status", typeof(SpriteRenderer), typeof(ArtSprite));
                status.transform.SetParent(transform); status.transform.localPosition = Vector3.up * 2;
                status.GetComponent<SpriteRenderer>().sortingOrder = 14;
                statusArt = status.GetComponent<ArtSprite>();
            }
            statusArt.gameObject.SetActive(false);
            art.Play(MoveAnim);
        }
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
            Fx.EnemyDeath(transform.position + (Kind == EnemyKind.Flying ? Vector3.zero : Vector3.up * (Kind == EnemyKind.Boss ? 1.5f : 0.6f)),
                Kind == EnemyKind.Boss ? 2.5f : 1f, Kind == EnemyKind.Boss);
            if (Kind == EnemyKind.Boss)
            {
                Fx.Dissolve(ArtFx.Spawn("boss_death", transform.position, 11, 1f, flip, CorpseLinger * 2f), true);
                ArtFx.Spawn("fx_explosion", transform.position + Vector3.up * 1.5f, 30, 2.5f);
            }
            else
                Fx.Dissolve(ArtFx.Spawn(Prefix + "_death", transform.position, 11, 1f, flip, CorpseLinger));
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
                Time.time < iceUntil ? Color.cyan : Time.time < burnUntil ? new Color(1, .5f, .2f) : Time.time < poisonUntil ? Color.green : Color.white;
            string statusId = Time.time < iceUntil ? "fx_status_frozen" : Time.time < burnUntil ? "fx_status_burn" : Time.time < poisonUntil ? "fx_status_poison" : null;
            statusArt.gameObject.SetActive(statusId != null);
            if (statusId != null) statusArt.Play(statusId);
            Vector3 aim = pool.target.transform.position + Vector3.up;
            Vector3 delta = aim - transform.position;
            art.SetFlipX(delta.x > 0);
            if (Kind == EnemyKind.Boss)
            {
                patternClock += Time.deltaTime;
                if (patternClock >= pool.config.bossPatternSeconds)
                {
                    patternClock = 0; pattern = (pattern + 1) % 3;
                    art.Play("boss_skill", loop: false, restart: true);
                    if (pattern == 0) chargeUntil = Time.time + stats.attackSeconds;
                    if (pattern == 1)
                    {
                        pool.Shoot(transform.position + Vector3.up, aim - transform.position - Vector3.up, stats.damage, -1, true);
                        Fx.BossShot(transform.position + Vector3.up * 1.5f, aim - transform.position - Vector3.up);
                    }
                    if (pattern == 2)
                        for (int i = 0; i < pool.config.bossSummonCount; i++)
                        {
                            pool.Spawn(EnemyKind.Melee, transform.position + Vector3.right * i, healthScale, speedScale);
                            Fx.Summon(transform.position + Vector3.right * i + Vector3.up * 0.4f);
                        }
                }
            }
            float distance = Kind == EnemyKind.Flying ? delta.magnitude : Mathf.Abs(delta.x);
            float stopDistance = Kind == EnemyKind.Melee ? Mathf.Max(stats.range, pool.target.MeleeStopDistance) : stats.range;
            if (distance > stopDistance && !Mathf.Approximately(distance, stopDistance))
            {
                Vector3 direction = Kind == EnemyKind.Flying ? delta.normalized : Vector3.right * Mathf.Sign(delta.x);
                float step = stats.speed * speedScale * statusSpeed * Time.deltaTime *
                    (Time.time < chargeUntil ? pool.config.bossChargeMultiplier : 1);
                transform.position += direction * Mathf.Min(step, distance - stopDistance);
                if (!Hurting && !(Kind == EnemyKind.Boss && art.CurrentId == "boss_skill" && art.IsPlaying))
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
                // Bị thương xong khi đang đứng đánh => về tư thế đánh (đứng yên frame đầu) thay vì kẹt ở frame bị thương
                if (Kind != EnemyKind.Boss && !Hurting && art.CurrentId == Prefix + "_hurt")
                {
                    art.Play(Prefix + "_attack", loop: false, restart: true);
                    art.SetFrame(0);
                }
                attackClock -= Time.deltaTime * statusSpeed;
                if (attackClock <= 0)
                {
                    attackClock = stats.attackSeconds;
                    art.Play(Kind == EnemyKind.Boss ? "boss_skill" : Prefix + "_attack", loop: false, restart: true);
                    if (Kind == EnemyKind.Ranged)
                    {
                        pool.Shoot(transform.position + Vector3.up, aim - transform.position - Vector3.up, stats.damage, 0, true);
                        Fx.EnemySpit(transform.position + Vector3.up, aim - transform.position - Vector3.up);
                    }
                    else
                    {
                        pool.target.DamageFromEnemy(stats.damage,
                            Kind == EnemyKind.Flying ? transform.position : transform.position + Vector3.up * .35f);
                        Vector3 dirToBase = new Vector3(Mathf.Sign(delta.x), Kind == EnemyKind.Flying ? Mathf.Clamp(delta.y, -1f, 1f) : 0f, 0f);
                        Fx.EnemyBite(transform.position + (Kind == EnemyKind.Flying ? Vector3.zero : Vector3.up * 0.6f) + dirToBase.normalized * 0.8f, dirToBase);
                    }
                }
            }
        }
    }
}
