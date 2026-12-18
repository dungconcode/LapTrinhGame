using Underlab.Art;
using UnityEngine;

namespace Underlab.Defense
{
    public class Projectile : MonoBehaviour
    {
        [Header("Visual & Physics")]
        [Tooltip("Góc bù hướng sprite gốc của đạn (-90 nếu sprite hướng lên +Y, 0 nếu hướng sang +X).")]
        public float spriteAngleOffset = -90f;
        [Tooltip("Tốc độ riêng của prefab đạn (<= 0 sẽ dùng tốc độ từ Turret/DefenseConfig).")]
        public float speedOverride = 0f;
        [Tooltip("Prefab hiệu ứng nổ/trúng mục tiêu tương ứng với loại đạn này.")]
        public GameObject hitVfxPrefab;
        [Tooltip("Bật vệt TrailRenderer mặc định (tắt khi prefab đạn đã có ParticleSystem trail riêng theo art).")]
        public bool useDefaultTrail = true;

        private CombatPool pool;
        private Vector3 velocity;
        private Vector3? traceStart;
        private float damage, expires;
        private int ammo;
        private bool hostile;
        private Camera boundsCamera;
        private TurretVfxSprite vfxSprite;
        private ArtSprite artSprite;
        private ParticleSystem[] childParticles;
        private const float GroundY = 0f;
        private const float OffscreenPadding = 2.5f;

        // Hiệu ứng dự phòng khi chưa gắn hitVfxPrefab (0 thường, 1 axit, 2 lửa, 3 băng)
        private static readonly string[] HitFx = { "fx_hit_normal", "fx_hit_acid", "fx_hit_fire", "fx_hit_ice" };

        private void Awake()
        {
            EnsurePhysics();
            vfxSprite = GetComponent<TurretVfxSprite>();
            artSprite = GetComponent<ArtSprite>();
            childParticles = GetComponentsInChildren<ParticleSystem>(true);
        }

        private void EnsurePhysics()
        {
            var rb = GetComponent<Rigidbody2D>();
            if (!rb) rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = GetComponent<Collider2D>();
            if (!col)
            {
                var circle = gameObject.AddComponent<CircleCollider2D>();
                circle.radius = 0.25f;
                col = circle;
            }
            col.isTrigger = true;
        }

        public void Initialize(CombatPool owner, Vector3 position, Vector3 direction, float hitDamage, int ammoIndex, bool enemy,
            Vector3? firstTraceStart = null, float speed = -1f, float? angleOffsetOverride = null, GameObject hitVfxOverride = null)
        {
            EnsurePhysics();
            if (!vfxSprite) vfxSprite = GetComponent<TurretVfxSprite>();
            if (!artSprite) artSprite = GetComponent<ArtSprite>();

            pool = owner;
            transform.position = position;
            Vector3 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.up;
            float finalSpeed = speedOverride > 0f ? speedOverride : (speed > 0f ? speed : owner.config.projectileSpeed);
            velocity = dir * finalSpeed;
            damage = hitDamage;
            ammo = ammoIndex;
            hostile = enemy;
            traceStart = firstTraceStart;
            expires = Time.time + owner.config.projectileLifetime;
            boundsCamera = Camera.main;

            if (hitVfxOverride) hitVfxPrefab = hitVfxOverride;

            float offset = angleOffsetOverride ?? (vfxSprite ? spriteAngleOffset : 0f);
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + offset);

            if (useDefaultTrail || hostile)
            {
                SetupTrail(hostile
                    ? (ammoIndex < 0 ? new Color(0.8f, 0.5f, 1f) : new Color(0.5f, 1f, 0.3f))
                    : Fx.AmmoColor[Mathf.Clamp(ammo, 0, Fx.AmmoColor.Length - 1)]);
            }
            else if (trail != null)
            {
                trail.emitting = false;
                trail.Clear();
            }

            if (childParticles == null) childParticles = GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < childParticles.Length; i++)
            {
                var ps = childParticles[i];
                if (!ps) continue;
                ps.Clear(true);
                ps.Play(true);
            }

            if (vfxSprite && vfxSprite.frames != null && vfxSprite.frames.Length > 0)
            {
                vfxSprite.Restart();
            }
            else if (artSprite)
            {
                artSprite.Play(hostile ? (ammoIndex < 0 ? "boss_projectile" : "proj_enemy") : pool.config.ammo[ammo].artId);
            }
        }

        // Vệt đạn theo màu loại đạn; pool tái dùng object => xoá vệt cũ khi bắn lại
        private TrailRenderer trail;
        private static Material trailMat;
        private void SetupTrail(Color c)
        {
            if (trail == null)
            {
                trail = gameObject.AddComponent<TrailRenderer>();
                if (trailMat == null) trailMat = new Material(Shader.Find("Sprites/Default"));
                trail.sharedMaterial = trailMat;
                trail.time = 0.12f; trail.minVertexDistance = 0.05f;
                trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.14f), new Keyframe(1f, 0f));
                trail.sortingOrder = 15;
            }
            trail.startColor = new Color(c.r, c.g, c.b, 0.85f);
            trail.endColor = new Color(c.r, c.g, c.b, 0f);
            trail.Clear();
        }
        private void SpawnHitVfx(Vector3 contact, bool bigImpact)
        {
            if (hitVfxPrefab)
            {
                var fx = Instantiate(hitVfxPrefab, contact, Quaternion.identity);
                if (bigImpact)
                {
                    var vfx = fx.GetComponent<TurretVfxSprite>();
                    if (vfx) vfx.ApplyImpactMultiplier(1.3f);
                    else fx.transform.localScale *= 1.3f;
                }
                fx.SetActive(true);
                return;
            }
            ArtFx.Spawn(HitFx[Mathf.Clamp(ammo, 0, HitFx.Length - 1)], contact, 16, ammo == 2 ? 1.2f : 1f);
            Fx.EnemyHit(contact, ammo, velocity);
        }

        private bool IsOffScreen(Vector3 pos)
        {
            if (!boundsCamera || !boundsCamera.orthographic) return false;
            float halfH = boundsCamera.orthographicSize + OffscreenPadding;
            float halfW = boundsCamera.orthographicSize * boundsCamera.aspect + OffscreenPadding;
            Vector3 cam = boundsCamera.transform.position;
            return pos.x < cam.x - halfW || pos.x > cam.x + halfW || pos.y > cam.y + halfH || pos.y < cam.y - halfH;
        }

        private void Update()
        {
            // Quái đứng sát có thể nằm ngay giữa gốc nòng và miệng nòng khi vừa khai hỏa.
            Vector3 from = traceStart ?? transform.position;
            Vector3 to = transform.position + velocity * Time.deltaTime;
            traceStart = null;
            bool hitGround = to.y <= GroundY;
            if (hitGround)
            {
                // Cắt đoạn bay tại mặt đất y = 0 để không xuyên qua đất mà vẫn bắt va chạm phía trên.
                float t = from.y > GroundY && from.y != to.y ? Mathf.Clamp01((GroundY - from.y) / (to.y - from.y)) : 0f;
                to = Vector3.Lerp(from, to, t);
            }
            transform.position = to;
            if (hostile)
            {
                if (pool.target.TryTraceHit(from, to, out var contact))
                {
                    pool.target.DamageAtGlass(Mathf.CeilToInt(damage), contact);
                    // axit của quái bắn xa / mảnh pha lê của boss văng vào base
                    if (ammo < 0) { ArtFx.Spawn("fx_explosion", contact, 16, 1.2f); Fx.CrystalShatter(contact); }
                    else { ArtFx.Spawn("fx_hit_acid", contact, 16, 1f); Fx.AcidSplash(contact); }
                    gameObject.SetActive(false);
                    return;
                }
            }
            else
            {
                // Kiểm tra cả đoạn đường để đạn nhanh không xuyên qua quái.
                Enemy nearest = null;
                Boss2Meteor meteor = null;
                float along = float.MaxValue;
                foreach (var e in pool.Enemies)
                {
                    if (!e.gameObject.activeSelf || e.Health <= 0f) continue;
                    var rock = e.Boss2 ? e.Boss2.Meteor : null;
                    if (rock && rock.Trace(from, to, out float hit) && hit < along)
                    {
                        meteor = rock;
                        nearest = null;
                        along = hit;
                    }
                    if (e.TraceShot(from, to, out float fraction) && fraction < along)
                    {
                        nearest = e;
                        meteor = null;
                        along = fraction;
                    }
                }
                if (meteor)
                {
                    meteor.Hit(ammo, Vector3.Lerp(from, to, along));
                    gameObject.SetActive(false);
                    return;
                }
                if (nearest)
                {
                    bool bigImpact = nearest.Health <= damage;
                    var contact = Vector3.Lerp(from, to, along);
                    if (!nearest.Boss2 || !nearest.Boss2.Shielded) SpawnHitVfx(contact, bigImpact);
                    nearest.Hit(damage, pool.config.ammo[ammo], ammo, contact);
                    gameObject.SetActive(false);
                    return;
                }
            }
            if (hitGround || Time.time >= expires || IsOffScreen(to)) gameObject.SetActive(false);
        }
    }
}
