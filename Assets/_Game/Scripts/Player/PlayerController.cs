using UnityEngine;
using UnityEngine.InputSystem;
using Underlab.Art;
using Underlab.Core;
using Underlab.Mining;

namespace Underlab.Player
{
    /// <summary>
    /// Thợ mỏ: đi trái/phải (A/D, mũi tên), giữ Space để bay bằng jetpack (leo khỏi hố).
    /// Input lấy từ project-wide actions (Assets/InputSystem_Actions): Player/Move, Player/Jump.
    ///
    /// Các hệ thống khác dùng:
    ///   SpeedMultiplier  — Carrier (A04) giảm khi mang nặng, Upgrade tăng
    ///   MoveInput/Facing — Drill (A03) lấy hướng khoan
    ///   AnimLocked       — Drill bật để tự chạy anim khoan
    ///   Skeleton         — Rig xương runtime (trộn tư thế + lò xo procedural)
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private PlayerConfig config;
        [SerializeField] private SkeletonAnimator skeleton;
        [SerializeField] private ArtSprite art;

        public const string DefaultWalkAnim = "char_player_walk";
        public const string DefaultIdleAnim = "char_player_idle";

        /// <summary>Hệ số do tải (Carrier đặt).</summary>
        public float SpeedMultiplier { get; set; } = 1f;
        /// <summary>Hệ số do nâng cấp (MiningUpgrades đặt). Tốc độ thật = base × tải × nâng cấp.</summary>
        public float SpeedUpgrade { get; set; } = 1f;
        public float ThrustUpgrade { get; set; } = 1f;
        /// <summary>Anim khi đi bộ — Carrier đổi sang char_player_carry khi mang nặng.</summary>
        public string WalkAnimId { get; set; } = DefaultWalkAnim;
        /// <summary>Anim khi đứng yên — PlayerVitals đổi sang ngạt thở khi hết oxy.</summary>
        public string IdleAnimId { get; set; } = DefaultIdleAnim;
        public float ThrustMultiplier { get; set; } = 1f;
        public Vector2 MoveInput { get; private set; }
        public int Facing { get; private set; } = 1;
        public bool IsGrounded { get; private set; }
        public bool IsThrusting { get; private set; }
        public bool AnimLocked { get; set; }
        public int Depth { get; private set; } = -1;
        public Rigidbody2D Body => body;
        public SkeletonAnimator Skeleton => EnsureSkeleton();

        private Rigidbody2D body;
        private CapsuleCollider2D capsule;
        private ProceduralRig proceduralRig;
        private bool skeletonInitialized;
        private InputAction moveAction, jumpAction;
        private readonly RaycastHit2D[] hits = new RaycastHit2D[4];
        private ContactFilter2D groundFilter;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            capsule = GetComponent<CapsuleCollider2D>();
            EnsureSkeleton();
            if (skeleton == null && art == null) art = GetComponentInChildren<ArtSprite>();
            if (GetComponent<JetpackFlame>() == null) gameObject.AddComponent<JetpackFlame>();

            body.gravityScale = config.gravityScale;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            // Không ma sát => không dính vào tường khi vừa bay vừa giữ phím sang ngang.
            if (capsule.sharedMaterial == null)
                capsule.sharedMaterial = new PhysicsMaterial2D("PlayerNoFriction") { friction = 0f, bounciness = 0f };

            groundFilter = new ContactFilter2D { useTriggers = false };
            groundFilter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));

            moveAction = InputSystem.actions?.FindAction("Player/Move");
            jumpAction = InputSystem.actions?.FindAction("Player/Jump");
            if (moveAction == null || jumpAction == null)
                Debug.LogError("[Player] Không tìm thấy action Player/Move hoặc Player/Jump trong project-wide Input Actions", this);
        }

        /// <summary>
        /// Tự gắn và cấu hình bộ 3 SkeletonRenderer + ProceduralRig + SkeletonAnimator từ PlayerConfig.skeletonConfig
        /// (không bắt buộc sửa tay từng scene Game / Sandbox_A / Sandbox_B).
        /// </summary>
        public SkeletonAnimator EnsureSkeleton()
        {
            if (skeletonInitialized) return skeleton;
            skeletonInitialized = true;

            if (skeleton == null) skeleton = GetComponent<SkeletonAnimator>();
            var skelCfg = config != null ? config.skeletonConfig : null;

            if (skeleton == null && skelCfg != null && skelCfg.skeletonJson != null)
            {
                var oldSr = GetComponent<SpriteRenderer>();
                int order = oldSr != null ? oldSr.sortingOrder : 10;
                int layerId = oldSr != null ? oldSr.sortingLayerID : 0;

                if (oldSr != null) oldSr.enabled = false;
                if (art == null) art = GetComponent<ArtSprite>();
                if (art != null) art.enabled = false;

                var skelRenderer = GetComponent<SkeletonRenderer>();
                if (skelRenderer == null) skelRenderer = gameObject.AddComponent<SkeletonRenderer>();
                // Dùng Sprites/Default đồng nhất cho cả SpriteRenderer và MeshRenderer (chest/hip)
                skelRenderer.Configure(skelCfg.skeletonJson, skelCfg.partSprites, null, order, layerId);

                proceduralRig = GetComponent<ProceduralRig>();
                if (proceduralRig == null) proceduralRig = gameObject.AddComponent<ProceduralRig>();
                proceduralRig.Configure(skelCfg, GetComponent<Rigidbody2D>());

                skeleton = gameObject.AddComponent<SkeletonAnimator>();
                skeleton.Configure(skelCfg, "char_player_idle");
            }
            else if (skeleton != null)
            {
                var oldSr = GetComponent<SpriteRenderer>();
                if (oldSr != null) oldSr.enabled = false;
                if (art == null) art = GetComponent<ArtSprite>();
                if (art != null) art.enabled = false;
                proceduralRig = GetComponent<ProceduralRig>();
            }

            return skeleton;
        }

        private void OnEnable()
        {
            moveAction?.Enable();
            jumpAction?.Enable();
        }

        private void Update()
        {
            if (Time.timeScale == 0f) { MoveInput = Vector2.zero; IsThrusting = false; return; }
            MoveInput = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
            IsThrusting = jumpAction != null && jumpAction.IsPressed();
            if (MoveInput.x > 0.1f) Facing = 1;
            else if (MoveInput.x < -0.1f) Facing = -1;

            if (proceduralRig != null) proceduralRig.IsGrounded = IsGrounded;

            UpdateAnimation();
            UpdateDepth();
        }

        private void FixedUpdate()
        {
            IsGrounded = capsule.Cast(Vector2.down, groundFilter, hits, config.groundCheckDistance) > 0;

            var v = body.linearVelocity;

            float target = MoveInput.x * config.moveSpeed * SpeedMultiplier * SpeedUpgrade;
            float accel = IsGrounded ? config.groundAccel : config.airAccel;
            v.x = Mathf.MoveTowards(v.x, target, accel * Time.fixedDeltaTime);

            if (ThrustActive)
            {
                // Tải chỉ làm GIẢM tốc độ bay lên tối đa, không bao giờ làm jetpack thua trọng lực.
                // Lực đẩy = bù trọng lực + thrustAccel => luôn bay lên được, kể cả túi đầy.
                float thrust = ThrustMultiplier * ThrustUpgrade;
                float gravity = Mathf.Abs(Physics2D.gravity.y) * body.gravityScale;
                float lift = gravity + config.thrustAccel * Mathf.Max(0.3f, thrust);
                v.y = Mathf.MoveTowards(v.y, config.maxRiseSpeed * thrust, lift * Time.fixedDeltaTime);
            }
            v.y = Mathf.Max(v.y, -config.maxFallSpeed);

            body.linearVelocity = v;
        }

        private void UpdateAnimation()
        {
            if (skeleton == null && art == null) return;

            bool flip = Facing < 0;
            if (skeleton != null) skeleton.SetFlipX(flip);
            else art.SetFlipX(flip);

            if (AnimLocked) return;

            // Khoan giữ quyền ưu tiên qua AnimLocked; chỉ hiện phản lực khi không khoan.
            // Rơi đủ nhanh rồi chạm đất => nhún chân 1 nhịp (bị ngắt nếu đi/bay tiếp).
            float vy = body.linearVelocity.y;
            if (!IsGrounded) { if (vy < minFallSpeed) minFallSpeed = vy; }
            else if (!wasGrounded && minFallSpeed < -4f) landUntil = Time.time + 0.25f;
            if (IsGrounded) minFallSpeed = 0f;
            wasGrounded = IsGrounded;

            // Bấm bay khi đang đứng/chạy trên đất => 1 nhịp lấy đà rồi mới vào anim bay
            if (IsThrusting && !wasThrusting && (IsGrounded || wasGroundedAtThrust))
            {
                takeoffUntil = Time.time + 0.24f;
                crouchUntil = Time.time + 0.1f;   // nhún thật: chưa đẩy trong nhịp này
            }
            if (!IsThrusting) crouchUntil = 0f;
            wasThrusting = IsThrusting;
            wasGroundedAtThrust = IsGrounded;

            if (IsThrusting)
            {
                landUntil = stopUntil = 0f;
                string flyId = Time.time < takeoffUntil ? "char_player_takeoff" : "char_player_jetpack";
                if (skeleton != null) { skeleton.Speed = 1f; skeleton.Play(flyId); }
                else { art.Speed = 1f; art.Play(flyId); }
                return;
            }

            bool walking = IsGrounded && Mathf.Abs(MoveInput.x) > 0.1f;
            string nextId;
            if (!IsGrounded && vy < -2f) nextId = "char_player_fall";
            else if (!walking && Time.time < landUntil) nextId = "char_player_land";
            else if (!walking && Time.time < stopUntil) nextId = "char_player_stop";
            else nextId = walking ? WalkAnimId : IdleAnimId;

            // Nhịp chân theo vận tốc thật => bớt cảm giác trượt
            float animSpeed = walking ? Mathf.Clamp(Mathf.Abs(body.linearVelocity.x) / config.moveSpeed, 0.45f, 1.3f) : 1f;
            if (skeleton != null)
            {
                skeleton.Speed = animSpeed;
                skeleton.Play(nextId);
            }
            else
            {
                art.Speed = animSpeed;
                art.Play(nextId);
            }

            // Đang chạy nhanh mà buông phím => 1 nhịp quá đà
            if (walking) wasRunning = WalkAnimId == DefaultWalkAnim;
            else if (wasRunning && IsGrounded) { wasRunning = false; if (Time.time >= landUntil) stopUntil = Time.time + 0.3f; }
        }

        private bool wasGrounded = true;
        private float minFallSpeed, landUntil, stopUntil;
        private bool wasRunning, wasThrusting, wasGroundedAtThrust;
        private float takeoffUntil, crouchUntil;
        /// <summary>Đang nhún lấy đà (đã bấm bay nhưng chưa đẩy).</summary>
        public bool IsCrouching => IsThrusting && Time.time < crouchUntil;
        /// <summary>Jetpack đang thật sự đẩy (sau nhịp nhún).</summary>
        public bool ThrustActive => IsThrusting && Time.time >= crouchUntil;
        /// <summary>True trong nhịp lấy đà cất cánh (JetpackFlame bùng lửa).</summary>
        public bool IsTakingOff => IsThrusting && Time.time < takeoffUntil;

        private void UpdateDepth()
        {
            int d = TerrainGenerator.DepthOf(transform.position);
            if (d == Depth) return;
            Depth = d;
            GameEvents.RaiseDepthChanged(d);
        }
    }
}
