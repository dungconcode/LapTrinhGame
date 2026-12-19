using Underlab.Core;
using Underlab.Mining;
using Underlab.Defense;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Underlab.Player
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D), typeof(Animator))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private PlayerConfig config;

        public const string DefaultWalkAnim = "char_player_walk";
        public float SpeedMultiplier { get; set; } = 1f;
        public float SpeedUpgrade { get; set; } = 1f;
        public float ThrustUpgrade { get; set; } = 1f;
        public float ThrustMultiplier { get; set; } = 1f;
        public string WalkAnimId { get; set; } = DefaultWalkAnim;
        public Vector2 MoveInput { get; private set; }
        public int Facing { get; private set; } = 1;
        public bool IsGrounded { get; private set; }
        public bool IsFlying { get; private set; }
        public bool IsThrusting => !ControlsLocked && IsFlying && Time.timeScale > 0f;
        public bool ThrustActive => IsThrusting;
        public bool IsTakingOff => IsThrusting && Time.time < flyLockUntil;
        public bool WantsUpwardDrill => (IsFlying ? FlightInput().y : MoveInput.y) > 0.1f;
        public int Depth { get; private set; } = -1;
        public Rigidbody2D Body { get; private set; }
        public SpriteRenderer VisualRenderer => transform.Find("PlayerVisual/Sprite")?.GetComponent<SpriteRenderer>();

        private Vector2 lowerOpening;
        private float baseHalfWidth, upperFloor;
        private bool flightLocked;
        public bool InBase { get; private set; }

        internal void BindBase(Vector2 opening, float halfWidth, float deck)
        {
            lowerOpening = opening;
            baseHalfWidth = halfWidth;
            upperFloor = deck;
            RefreshBase();
        }

        private void RefreshBase()
        {
            if (baseHalfWidth <= 0f) return;
            var bounds = capsule.bounds;
            InBase = Mathf.Abs(bounds.center.x - lowerOpening.x) <= baseHalfWidth &&
                bounds.min.y >= lowerOpening.y + (InBase ? -.14f : IsFlying ? .002f : -.012f);
            flightLocked = InBase && bounds.min.y >= upperFloor + (flightLocked ? -.06f : IsFlying ? 0f : -.012f);
            if (flightLocked && IsFlying)
            {
                SetFlight(false);
                Body.linearVelocity = Vector2.zero;
            }
        }

        private CapsuleCollider2D capsule;
        private Carrier carrier;
        private TerrainGenerator terrain;
        private SpriteRenderer visualRenderer;
        private Animator animator;
        private InputAction moveAction, jumpAction;
        private readonly RaycastHit2D[] hits = new RaycastHit2D[8];
        private ContactFilter2D groundFilter;
        private int pendingTaps;
        private float lastTap = float.NegativeInfinity;
        private float flyLockUntil;
        private bool jumpedSinceLanding;
        private int digDirection;

        private static readonly int GroundedParam = Animator.StringToHash("IsGrounded");
        private static readonly int FlyingParam = Animator.StringToHash("IsFlying");
        private static readonly int SpeedParam = Animator.StringToHash("Speed");
        private static readonly int JumpParam = Animator.StringToHash("Jump");
        private static readonly int StartFlyParam = Animator.StringToHash("StartFly");
        private static readonly int DiggingParam = Animator.StringToHash("IsDigging");
        private static readonly int DigDirectionParam = Animator.StringToHash("DigDirection");
        private static readonly int FlyDirectionParam = Animator.StringToHash("FlyDirection");
        private static readonly int FaintedParam = Animator.StringToHash("IsFainted");
        private static readonly int SuffocatingParam = Animator.StringToHash("IsSuffocating");
        private static readonly int CarryingParam = Animator.StringToHash("IsCarrying");

        private void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            capsule = GetComponent<CapsuleCollider2D>();
            carrier = GetComponent<Carrier>();
            terrain = FindFirstObjectByType<TerrainGenerator>();
            animator = GetComponent<Animator>();
            visualRenderer = VisualRenderer;
            var exhaust = GetComponent<JetpackFlame>() ?? gameObject.AddComponent<JetpackFlame>();
            exhaust.enabled = true;
            Body.gravityScale = config.gravityScale;
            Body.freezeRotation = true;
            Body.interpolation = RigidbodyInterpolation2D.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            if (!capsule.sharedMaterial)
                capsule.sharedMaterial = new PhysicsMaterial2D("PlayerNoFriction") { friction = 0f, bounciness = 0f };

            groundFilter = new ContactFilter2D { useTriggers = false };
            groundFilter.SetLayerMask(config.groundLayer.value & Physics2D.GetLayerCollisionMask(gameObject.layer));
            groundFilter.SetNormalAngle(50f, 130f);
            moveAction = InputSystem.actions?.FindAction("Player/Move");
            jumpAction = InputSystem.actions?.FindAction("Player/Jump");
            if (moveAction == null || jumpAction == null)
                Debug.LogError("[Player] Thiếu Input Action Player/Move hoặc Player/Jump", this);
        }

        private void OnEnable()
        {
            RefreshBase();
            moveAction?.Enable();
            jumpAction?.Enable();
            Boss2Events.CinematicChanged += OnCinematicChanged;
            OnCinematicChanged(Boss2Events.InCinematic);
        }

        private void OnDisable()
        {
            Boss2Events.CinematicChanged -= OnCinematicChanged;
            OnCinematicChanged(false);
            MoveInput = Vector2.zero;
            pendingTaps = 0;
            jumpedSinceLanding = false;
            lastTap = float.NegativeInfinity;
            SetFlight(false);
            SetDrilling(false, 0);
            if (animator)
            {
                animator.ResetTrigger(JumpParam);
                animator.ResetTrigger(StartFlyParam);
            }
        }

        private bool cinematic;
        public bool IsSpawning { get; private set; }
        private bool ControlsLocked => cinematic || IsSpawning;
        private RigidbodyConstraints2D savedConstraints;
        private Vector2 savedVelocity;
        private float savedAnimatorSpeed;
        private readonly List<Behaviour> suspended = new();

        private void Suspend(Behaviour component)
        {
            if (!component || !component.enabled) return;
            suspended.Add(component);
            component.enabled = false;
        }

        private void OnCinematicChanged(bool on)
        {
            if (cinematic == on) return;
            bool wasLocked = ControlsLocked;
            cinematic = on;
            RefreshControlLock(wasLocked);
        }

        internal void SetSpawnLock(bool on)
        {
            if (IsSpawning == on) return;
            bool wasLocked = ControlsLocked;
            IsSpawning = on;
            if (on && !wasLocked)
            {
                // Một số scene đặt spawn cao hơn sàn vài pixel; đặt chân xuống trước khi khóa physics.
                Physics2D.SyncTransforms();
                float floorDistance = GroundDistance(config.groundCheckRadius + .1f);
                if (floorDistance < float.PositiveInfinity)
                {
                    Vector2 position = Body.position + Vector2.down * Mathf.Max(0f, floorDistance - .005f);
                    Body.position = position;
                    transform.position = new Vector3(position.x, position.y, transform.position.z);
                    IsGrounded = true;
                }
                UpdateAnimator();
                animator.Play("Idle", 0, 0f);
                animator.Update(0f);
            }
            RefreshControlLock(wasLocked);
            if (!ControlsLocked && Body) Body.WakeUp();
        }

        private void RefreshControlLock(bool wasLocked)
        {
            if (wasLocked == ControlsLocked) return;
            MoveInput = Vector2.zero;
            pendingTaps = 0;
            lastTap = float.NegativeInfinity;
            if (!ControlsLocked)
            {
                if (Body)
                {
                    Body.constraints = savedConstraints;
                    Body.linearVelocity = savedVelocity;
                }
                if (animator) animator.speed = savedAnimatorSpeed;
                foreach (var component in suspended)
                    if (component) component.enabled = true;
                suspended.Clear();
                return;
            }

            savedConstraints = Body.constraints;
            savedVelocity = Body.linearVelocity;
            Body.linearVelocity = Vector2.zero;
            Body.constraints = RigidbodyConstraints2D.FreezeAll;
            savedAnimatorSpeed = animator.speed;
            animator.speed = 0;
            // Không hao oxy hoặc tiếp tục đào khi camera rời người chơi.
            Suspend(GetComponent<PlayerVitals>());
            Suspend(GetComponent<Drill>());
            Suspend(GetComponent<OreDropper>());
        }

        internal void RefreshRestoredPose()
        {
            RefreshBase();
            // Trong lúc màn đen mờ đi, FixedUpdate chưa cập nhật tiếp đất.
            IsGrounded = Body.linearVelocity.y <= .05f && CheckGround();
            UpdateAnimator();
            string pose = animator.GetBool(FaintedParam) ? "Faint" : IsGrounded ? "Idle" : "Jump";
            animator.Play(pose, 0, 0f);
            animator.Update(0f);
        }

        private void Update()
        {
            if (ControlsLocked || Time.timeScale == 0f)
            {
                MoveInput = Vector2.zero;
                pendingTaps = 0;
                return;
            }

            MoveInput = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
            if (jumpAction != null && jumpAction.WasPressedThisFrame()) pendingTaps++;
            if (Mathf.Abs(MoveInput.x) > 0.1f) Facing = MoveInput.x > 0f ? 1 : -1;
            UpdateAnimator();
            int depth = terrain ? terrain.DepthAt(transform.position) : Mathf.Max(0, Mathf.CeilToInt(-transform.position.y));
            if (depth != Depth)
            {
                Depth = depth;
                GameEvents.RaiseDepthChanged(depth);
            }
        }

        private void FixedUpdate()
        {
            if (ControlsLocked) return;
            RefreshBase();
            Vector2 velocity = Body.linearVelocity;
            IsGrounded = velocity.y <= 0.05f && CheckGround();
            if (IsGrounded && !IsFlying) jumpedSinceLanding = false;
            bool launch = false;
            while (pendingTaps > 0)
            {
                pendingTaps--;
                if (!flightLocked && !IsFlying && (Time.time - lastTap <= config.doubleTapWindow || (!IsGrounded && (jumpedSinceLanding || InBase))))
                {
                    SetFlight(true);
                    launch = true;
                    IsGrounded = false;
                }
                else if (!IsFlying && IsGrounded)
                {
                    float load = carrier ? carrier.Load01 : 0f;
                    velocity.y = config.jumpForce * Mathf.Lerp(1f, config.fullLoadJumpMultiplier, load);
                    jumpedSinceLanding = true;
                    IsGrounded = false;
                    animator.SetTrigger(JumpParam);
                }
                lastTap = Time.time;
            }

            if (IsFlying)
            {
                Vector2 direction = FlightInput();
                if (IsGrounded && direction.y <= 0f && Time.time >= flyLockUntil && digDirection != 1)
                {
                    SetFlight(false);
                    jumpedSinceLanding = false;
                }
                else
                {
                    float speed = config.flySpeed * ThrustMultiplier * ThrustUpgrade;
                    Vector2 target = direction * speed;
                    target.x *= SpeedUpgrade;
                    if (!config.useJetpackLoadForHorizontalFlight) target.x *= SpeedMultiplier;
                    if (launch) velocity.y = Mathf.Max(velocity.y, speed);
                    // Giới hạn cả đà nhảy lúc bật jetpack và đà bay khi vừa nhặt quặng.
                    if (config.useJetpackLoadForHorizontalFlight) velocity.y = Mathf.Min(velocity.y, speed);
                    Body.linearVelocity = Vector2.MoveTowards(velocity, target, config.thrustAccel * Time.fixedDeltaTime);
                    return;
                }
            }

            float walkMultiplier = SpeedMultiplier;
            if (IsGrounded && carrier)
                walkMultiplier = Mathf.Max(0f, walkMultiplier - config.extraGroundLoadPenalty * carrier.Load01);
            float targetX = MoveInput.x * config.walkSpeed * walkMultiplier * SpeedUpgrade;
            float accel = IsGrounded ? config.groundAccel : config.airAccel;
            velocity.x = Mathf.MoveTowards(velocity.x, targetX, accel * Time.fixedDeltaTime);
            velocity.y = Mathf.Max(velocity.y, -config.maxFallSpeed);
            Body.linearVelocity = velocity;
        }

        private bool CheckGround() => GroundDistance(config.groundCheckRadius) < float.PositiveInfinity;

        private float GroundDistance(float range)
        {
            float distance = float.PositiveInfinity;
            int count = capsule.Cast(Vector2.down, groundFilter, hits, range);
            for (int i = 0; i < count; i++)
                if (hits[i].rigidbody != Body && hits[i].normal.y >= 0.65f)
                    distance = Mathf.Min(distance, hits[i].distance);
            return distance;
        }

        internal float FlightCeilingOverlap(float visualTop)
        {
            float overhang = visualTop - capsule.bounds.max.y;
            if (overhang <= 0f) return 0f;

            var ceilingFilter = groundFilter;
            ceilingFilter.SetNormalAngle(230f, 310f);
            int count = capsule.Cast(Vector2.up, ceilingFilter, hits, overhang);
            float overlap = 0f;
            for (int i = 0; i < count; i++)
                if (hits[i].rigidbody != Body && hits[i].normal.y <= -0.65f)
                    overlap = Mathf.Max(overlap, visualTop - hits[i].point.y);
            return overlap;
        }

        private Vector2 FlightInput()
        {
            Vector2 input = MoveInput;
            if (Mathf.Abs(input.y) < 0.1f && jumpAction != null && jumpAction.IsPressed()) input.y = 1f;
            return Vector2.ClampMagnitude(input, 1f);
        }

        private void SetFlight(bool flying)
        {
            if (!Body || (flying && flightLocked) || IsFlying == flying) return;
            IsFlying = flying;
            Body.gravityScale = flying ? 0f : config.gravityScale;
            animator.SetBool(FlyingParam, flying);
            if (flying)
            {
                flyLockUntil = Time.time + config.flyLockDuration;
                animator.ResetTrigger(JumpParam);
                animator.SetTrigger(StartFlyParam);
            }
            else
            {
                animator.ResetTrigger(StartFlyParam);
            }
        }

        public void EndFlight() => SetFlight(false);

        public void SetDrilling(bool drilling, int direction)
        {
            digDirection = drilling ? direction : 0;
            if (isActiveAndEnabled && drilling && direction == 1 && Body && Body.linearVelocity.y >= -0.05f)
                SetFlight(true);
            if (!animator) return;
            animator.SetBool(DiggingParam, drilling);
            animator.SetInteger(DigDirectionParam, digDirection);
            if (drilling) animator.ResetTrigger(StartFlyParam);
        }

        public void SetSuffocating(bool value) => animator.SetBool(SuffocatingParam, value);
        public void SetFainted(bool value) => animator.SetBool(FaintedParam, value);

        private void UpdateAnimator()
        {
            if (visualRenderer)
            {
                var root = visualRenderer.transform.parent;
                Vector3 scale = root.localScale;
                scale.x = Mathf.Abs(scale.x) * Facing;
                root.localScale = scale;
            }
            Vector2 flight = FlightInput();
            int direction = Mathf.Abs(flight.y) >= Mathf.Abs(flight.x) && Mathf.Abs(flight.y) > 0.1f
                ? (flight.y > 0f ? 1 : -1) : Mathf.Abs(flight.x) > 0.1f ? 2 : 0;
            animator.SetBool(GroundedParam, IsGrounded && !IsFlying);
            animator.SetBool(FlyingParam, IsFlying);
            animator.SetFloat(SpeedParam, Mathf.Abs(Body.linearVelocity.x));
            animator.SetBool(CarryingParam, WalkAnimId != DefaultWalkAnim);
            animator.SetInteger(FlyDirectionParam, direction);
        }
    }
}
