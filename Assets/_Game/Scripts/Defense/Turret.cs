using System;
using System.Collections.Generic;
using Underlab.Core;
using Underlab.Game;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Underlab.Defense
{
    public class Turret : MonoBehaviour
    {
        [Serializable]
        public class AmmoVisualSet
        {
            public string label;
            public Projectile bulletPrefab;
            public GameObject muzzleFlashPrefab;
            public GameObject hitVfxPrefab;
            [Min(0.02f)] public float muzzleFlashDuration = 0.08f;
            [Tooltip("Góc bù hướng sprite đạn (-90 nếu sprite hướng lên +Y).")]
            public float bulletAngleOffset = -90f;
        }

        public Transform barrel;
        [SerializeField, Min(0f)] private float barrelExtendTime = .2f;
        [SerializeField, Min(0f)] private float barrelRetractTime = .15f;
        [SerializeField, Min(0f)] private float autoBarrelHoldTime = .6f;
        [FormerlySerializedAs("muzzle")]
        public Transform firePoint;
        public Camera aimCamera;
        public CombatPool pool;
        public DefenseShop shop;
        public GameManager game;
        public InputActionAsset inputActions;
        public GameObject playerRoot;

        [Header("Weapons & VFX (0: Năng lượng, 1: Axit, 2: Lửa, 3: Băng)")]
        public AmmoVisualSet[] ammoVisuals = new AmmoVisualSet[4];
        [Tooltip("Tốc độ đạn (<= 0 sẽ dùng DefenseConfig.projectileSpeed).")]
        [Min(0f)] public float bulletSpeed = 24f;
        [Tooltip("Tốc độ bắn cơ bản (viên/giây; <= 0 sẽ dùng DefenseConfig.fireSeconds).")]
        [Min(0f)] public float fireRate = 0f;

        [Header("Dome Rail Movement")]
        [Tooltip("Tâm mái vòm (tọa độ local theo DefenseRoot nếu có parent, ngược lại là world).")]
        public Vector2 domeCenter = new Vector2(0f, -0.24f);
        [SerializeField] private float boardingAnchorX;
        [SerializeField] private float boardingAnchorY = 2f + DomeVisual.DomeOffsetY;
        [Min(0.1f)] public float radiusX = 2.28f;
        [Min(0.1f)] public float radiusY = 1.83f;
        [Range(0f, 180f)] public float minAngle = 0f;
        [Range(0f, 180f)] public float maxAngle = 180f;
        [Tooltip("Tốc độ trượt tối đa trên ray (độ/giây).")]
        [Min(1f)] public float moveSpeed = 120f;
        [Tooltip("Gia tốc trượt tạo cảm giác đầm tay (độ/giây²).")]
        [Min(1f)] public float acceleration = 480f;
        [Tooltip("Hệ số giảm tốc độ trượt khi đang giữ nút bắn.")]
        [Range(0.05f, 1f)] public float firingSpeedMultiplier = 0.35f;
        [Tooltip("Góc bù hướng sprite súng mặc định (-90 nếu sprite hướng lên +Y).")]
        public float spriteAngleOffset = -90f;
        [Tooltip("Ngưỡng di chuyển chuột (px) để chuyển từ bàn phím sang bám chuột.")]
        [Min(0.5f)] public float mouseMoveThreshold = 2.5f;

        [Header("Recoil & Camera")]
        [SerializeField, Min(0f)] private float cameraZoomSmoothTime = 0.25f;
        [SerializeField, Min(0f)] private float recoilDistance = 0.14f;
        [FormerlySerializedAs("recoilReturnSpeed")]
        [SerializeField, Min(1f)] private float recoilRecoverySpeed = 16f;

        public Transform muzzle { get => firePoint; set => firePoint = value; }
        public bool IsMounted { get; private set; }
        public float CurrentAngle => currentAngle;
        public Vector2 DomeCenterWorld => transform.parent
            ? (Vector2)transform.parent.TransformPoint(domeCenter)
            : domeCenter;

        // Ghế máy tính cố định trong vòm, độc lập với vị trí pháo trên ray.
        public Vector2 BoardingPosition
        {
            get
            {
                Vector2 anchor = transform.parent
                    ? (Vector2)transform.parent.TransformPoint(new Vector3(boardingAnchorX, boardingAnchorY, 0f))
                    : initialWorldAnchor;
                return anchor + pool.config.turretBoardingOffset;
            }
        }

        public bool CanMount
        {
            get
            {
                if (Boss2Events.InCinematic) return false;
                // Scene đã mở trước khi thêm field có thể chưa nhận reference mới.
                if (!playerRoot)
                    foreach (var root in gameObject.scene.GetRootGameObjects())
                        if (root.name == "Player") { playerRoot = root; break; }
                return playerRoot && playerRoot.activeInHierarchy && game.Started && !game.Paused && !game.EntryInProgress && !game.PlayerSpawning &&
                    (game.Phase == GamePhase.Mining || game.Phase == GamePhase.Defense) && !shop.Open && !Underlab.Lab.LabStation.IsOpen &&
                    Vector2.Distance(playerRoot.transform.position, BoardingPosition) <= pool.config.turretBoardingRadius;
            }
        }

        public AmmoType Selected { get; private set; }
        public readonly int[] Ammunition = new int[4];

        private InputActionAsset controls;
        private InputAction attack;
        private float cooldown;
        private float previousCameraSize;
        private float cameraZoomVelocity;
        private bool controlsCameraZoom;
        private DomePlayerOcclusion dome;
        private int damageLevel, rotationLevel;
        private bool waitingForRelease;
        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        private PointerEventData uiPointer;

        private float currentAngle = 90f;
        private float angularVelocity;
        private bool usingMouseAim;
        private Vector2 lastMouseScreenPos;
        private bool hasMouseSnapshot;
        private Vector2 initialWorldAnchor;
        private SpriteRenderer barrelRenderer;
        private float barrelExtension;
        private float autoBarrelUntil = float.NegativeInfinity;
        private float currentRecoil;
        private float aimAngle = 90f;
        private GameObject activeMuzzleFlash;
        [SerializeField] private SpriteRenderer computerGlow;
        private float glowStrength;

        private void UpdateComputerGlow()
        {
            if (!computerGlow) return;
            bool near = !IsMounted && CanMount;
            glowStrength = Mathf.MoveTowards(glowStrength, near ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            computerGlow.enabled = glowStrength > 0f;
            if (!computerGlow.enabled) return;
            float pulse = .65f + .1f * Mathf.Sin(Time.unscaledTime * 4f);
            computerGlow.color = new Color(.24f, .94f, 1f, glowStrength * pulse);
        }

        private void Awake()
        {
            initialWorldAnchor = transform.position;
            if (computerGlow)
            {
                var sprite = Underlab.Art.ArtDatabase.GetSprite("base_computer_glow");
                if (!sprite) sprite = Underlab.Art.ArtDatabase.GetSprite("lab_reactor_glow");
                computerGlow.sprite = sprite;
            }
            if (barrel) barrelRenderer = barrel.GetComponent<SpriteRenderer>();
            SetBarrel(0f);
            if (inputActions)
            {
                controls = Instantiate(inputActions);
                attack = controls.FindAction("Player/Attack", true);
            }
            currentAngle = Mathf.Clamp(90f, minAngle, maxAngle);
            ApplyRailPose();
        }

        private void OnEnable()
        {
            controls?.Enable();
            GameEvents.UpgradePurchased += Purchased;
            GameEvents.PhaseChanged += PhaseChanged;
            Boss2Events.CinematicChanged += OnCinematicChanged;
            if (Boss2Events.InCinematic) OnCinematicChanged(true);
        }

        private void OnDisable()
        {
            Boss2Events.CinematicChanged -= OnCinematicChanged;
            OnCinematicChanged(false);
            Dismount();
            autoBarrelUntil = float.NegativeInfinity;
            SetBarrel(0f);
            if (controlsCameraZoom && aimCamera) aimCamera.orthographicSize = previousCameraSize;
            controlsCameraZoom = false;
            cameraZoomVelocity = 0f;
            if (computerGlow) computerGlow.enabled = false;
            controls?.Disable();
            GameEvents.UpgradePurchased -= Purchased;
            GameEvents.PhaseChanged -= PhaseChanged;
        }

        private void OnDestroy()
        {
            if (controls) Destroy(controls);
        }

        private void OnValidate()
        {
            radiusX = Mathf.Max(0.1f, radiusX);
            radiusY = Mathf.Max(0.1f, radiusY);
            minAngle = Mathf.Clamp(minAngle, 0f, 180f);
            maxAngle = Mathf.Clamp(maxAngle, minAngle, 180f);
            currentAngle = Mathf.Clamp(currentAngle, minAngle, maxAngle);
            if (ammoVisuals == null || ammoVisuals.Length != 4)
            {
                var resized = new AmmoVisualSet[4];
                string[] labels = { "Pháo Năng Lượng (0)", "Pháo Axit (1)", "Pháo Lửa (2)", "Pháo Băng (3)" };
                for (int i = 0; i < 4; i++)
                    resized[i] = (ammoVisuals != null && i < ammoVisuals.Length && ammoVisuals[i] != null)
                        ? ammoVisuals[i]
                        : new AmmoVisualSet { label = labels[i] };
                ammoVisuals = resized;
            }
        }

        private void PhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.Victory || phase == GamePhase.GameOver) Dismount();
        }

        public bool TryMount()
        {
            if (IsMounted || !CanMount) return false;
            autoBarrelUntil = float.NegativeInfinity;
            IsMounted = true;
            waitingForRelease = true;
            usingMouseAim = Mouse.current != null;
            hasMouseSnapshot = false;
            if (Mouse.current != null)
            {
                lastMouseScreenPos = Mouse.current.position.ReadValue();
                hasMouseSnapshot = true;
            }
            var body = playerRoot.GetComponent<Rigidbody2D>();
            if (body) { body.linearVelocity = Vector2.zero; body.angularVelocity = 0; }
            // Ẩn nhân vật và giữ vị trí ghế làm điểm trở lại.
            playerRoot.SetActive(false);
            Vector3 seat = BoardingPosition;
            seat.z = playerRoot.transform.position.z;
            playerRoot.transform.position = seat;
            if (!aimCamera) aimCamera = Camera.main;
            return true;
        }

        private float? sizeBeforeEntrance;
        private readonly List<Behaviour> suspendedInputs = new();

        // Khi lên pháo, Player bị tắt nhưng các phím của trạm vẫn được đọc riêng.
        private void SuspendStationInput(Behaviour input)
        {
            if (!input || !input.enabled) return;
            suspendedInputs.Add(input);
            input.enabled = false;
        }

        private void OnCinematicChanged(bool on)
        {
            if (on)
            {
                if (shop) shop.Open = false;
                angularVelocity = 0f;
                var systems = Underlab.Mining.MiningUpgrades.Instance;
                if (systems)
                {
                    SuspendStationInput(systems);
                    SuspendStationInput(systems.GetComponent<Underlab.Mining.LiftSystem>());
                    SuspendStationInput(systems.GetComponent<Underlab.Mining.BlastMining>());
                    SuspendStationInput(systems.GetComponent<Underlab.Lab.LabStation>());
                }
                if (!aimCamera) aimCamera = Camera.main;
                if (!aimCamera || !pool) return;
                sizeBeforeEntrance ??= aimCamera.orthographicSize;
                aimCamera.orthographicSize = pool.config.combatCameraSize;
            }
            else
            {
                foreach (var input in suspendedInputs)
                    if (input) input.enabled = true;
                suspendedInputs.Clear();
                if (aimCamera && sizeBeforeEntrance.HasValue) aimCamera.orthographicSize = sizeBeforeEntrance.Value;
                sizeBeforeEntrance = null;
                hasMouseSnapshot = false;
                waitingForRelease = false;
            }
        }

        private bool NeedsCombatZoom()
        {
            if (!game || !game.Started || !pool || !pool.target) return false;
            if (game.Phase == GamePhase.Victory || game.Phase == GamePhase.GameOver) return false;
            if (IsMounted && game.Phase == GamePhase.Defense) return true;

            if (!dome) dome = pool.target.GetComponent<DomePlayerOcclusion>();
            if (!IsMounted && (!dome || !dome.IsInside())) return false;
            foreach (var enemy in pool.Enemies)
                if (enemy && enemy.gameObject.activeSelf && enemy.Health > 0f) return true;
            return false;
        }

        private void UpdateCameraZoom()
        {
            bool combatZoom = NeedsCombatZoom();
            if (!controlsCameraZoom && !combatZoom) return;
            if (!aimCamera) aimCamera = Camera.main;
            if (!aimCamera || !aimCamera.orthographic) return;
            if (!controlsCameraZoom)
            {
                previousCameraSize = aimCamera.orthographicSize;
                controlsCameraZoom = true;
            }
            float targetSize = combatZoom ? pool.config.combatCameraSize : previousCameraSize;
            float size = Mathf.SmoothDamp(aimCamera.orthographicSize, targetSize, ref cameraZoomVelocity,
                cameraZoomSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            if (Mathf.Abs(size - targetSize) < 0.001f)
            {
                size = targetSize;
                cameraZoomVelocity = 0f;
                controlsCameraZoom = combatZoom;
            }
            aimCamera.orthographicSize = size;
        }

        public void Dismount()
        {
            if (!IsMounted) return;
            IsMounted = false;
            waitingForRelease = false;
            angularVelocity = 0f;
            usingMouseAim = false;
            hasMouseSnapshot = false;
            if (playerRoot) playerRoot.SetActive(true);
        }

        internal int DamageLevel => damageLevel;
        internal int RotationLevel => rotationLevel;

        internal void RestoreBuild(int damage, int rotation, int[] ammunition, AmmoType selected)
        {
            autoBarrelUntil = float.NegativeInfinity;
            SetBarrel(0f);
            damageLevel = damage;
            rotationLevel = rotation;
            System.Array.Copy(ammunition, Ammunition, Ammunition.Length);
            Selected = selected;
        }

        /// <summary>Cấp Tốc độ bắn / Tự động bắn đọc thẳng từ cây nâng cấp (đã lưu trong save qua DefenseShop).</summary>
        internal int FireRateLevel => shop ? shop.Level(UpgradeTreeIds.TurretFireRate) : 0;
        public bool AutoFireLocked => game && game.Phase == GamePhase.Defense && game.spawner && game.spawner.ManualDefense;
        public bool AutoFire => !AutoFireLocked && !Boss2Events.InCinematic && shop && shop.Owns(UpgradeTreeIds.AutoFire);

        public float FireInterval
        {
            get
            {
                float baseInterval = fireRate > 0f
                    ? 1f / fireRate
                    : (pool && pool.config ? pool.config.fireSeconds : 0.3f);
                float upgradeScale = pool && pool.config
                    ? Mathf.Max(.2f, 1f - FireRateLevel * pool.config.fireRateUpgrade)
                    : 1f;
                return baseInterval * upgradeScale;
            }
        }

        private float UpgradeSpeedMultiplier => 1f + rotationLevel * (pool && pool.config ? pool.config.rotationUpgrade : 0.2f);
        private float EffectiveMoveSpeed => moveSpeed * UpgradeSpeedMultiplier;
        private float EffectiveAcceleration => acceleration * UpgradeSpeedMultiplier;

        private void Purchased(string id)
        {
            if (id == UpgradeTreeIds.TurretDamage) damageLevel++;
            if (id == UpgradeTreeIds.TurretRotate) rotationLevel++;
        }

        public void Select(int index)
        {
            if (!Boss2Events.InCinematic) Selected = (AmmoType)Mathf.Clamp(index, 0, 3);
        }

        /// <summary>Chế đạn nhanh đã bỏ: mọi đạn đặc biệt giờ phải TỰ LÀM THÍ NGHIỆM (Underlab.Lab).</summary>
        public bool Craft(int index) => false;

        private void SetBarrel(float extension)
        {
            if (!barrelRenderer) return;
            barrelExtension = extension;
            var scale = barrel.localScale;
            scale.y = Mathf.Lerp(.6f, 1f, extension);
            barrel.localScale = scale;
            barrelRenderer.enabled = extension > 0f;
        }

        private void UpdateBarrel()
        {
            bool ended = !game || !game.Started || game.Phase == GamePhase.Victory || game.Phase == GamePhase.GameOver;
            bool show = !ended && (IsMounted || Time.time < autoBarrelUntil);
            float target = show ? 1f : 0f;
            if (barrelExtension == target) return;
            // Khi thắng/thua game dừng thời gian, nòng vẫn phải thu hết.
            float dt = ended ? Time.unscaledDeltaTime : Time.deltaTime;
            float duration = show ? barrelExtendTime : barrelRetractTime;
            SetBarrel(duration > 0f ? Mathf.MoveTowards(barrelExtension, target, dt / duration) : target);
        }

        private void Update()
        {
            UpdateComputerGlow();
            UpdateBarrel();
            if (Time.timeScale == 0f) return;
            if (Boss2Events.InCinematic)
            {
                cooldown = Mathf.Max(0f, cooldown - Time.deltaTime);
                return;
            }
            UpdateCameraZoom();
            UpdateRecoil();
            if (!game || !game.Started || game.Paused || game.PlayerSpawning || game.Phase == GamePhase.Victory || game.Phase == GamePhase.GameOver) return;
            cooldown -= Time.deltaTime;

            // Tự động bắn chạy cả khi người chơi đang đào, ở shop hay phòng thí nghiệm; ngồi máy tính thì tạm nghỉ.
            if (!IsMounted && AutoFire) AutoFireTick();
            if (Underlab.Lab.LabStation.IsOpen) return; // đang làm thí nghiệm: chuột/phím dành cho phòng thí nghiệm

            var keyboard = Keyboard.current;
            if (IsMounted && keyboard != null && keyboard.qKey.wasPressedThisFrame) { Dismount(); return; }
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) Select(0);
                if (keyboard.digit2Key.wasPressedThisFrame) Select(1);
                if (keyboard.digit3Key.wasPressedThisFrame) Select(2);
                if (keyboard.digit4Key.wasPressedThisFrame) Select(3);
                if (!IsMounted && keyboard.eKey.wasPressedThisFrame && shop.Available) shop.Open = !shop.Open;
            }
            if (shop.Open || Mouse.current == null) return;

            if (!IsMounted)
            {
                if (Mouse.current.leftButton.wasPressedThisFrame && (!Cursor.visible || !IsOverUiButton()))
                    TryMount();
                return;
            }

            // Hỗ trợ giữ chuột trái (Player/Attack) hoặc Space để bắn liên tục.
            bool spacePressed = keyboard != null && keyboard.spaceKey.isPressed;
            bool mousePressed = attack != null && attack.IsPressed() && !IsOverUiButton();
            bool isFiring = false;
            if (waitingForRelease)
            {
                if ((attack == null || !attack.IsPressed()) && !spacePressed) waitingForRelease = false;
            }
            else
            {
                isFiring = mousePressed || spacePressed;
            }

            UpdateRailControl(keyboard, isFiring);

            if (!isFiring || cooldown > 0f) return;
            int index = (int)Selected;
            if (index != 0 && Ammunition[index] <= 0) return;
            Fire(index);
        }

        private bool IsOverUiButton()
        {
            var events = EventSystem.current;
            if (!events) return false;
            uiPointer ??= new PointerEventData(events);
            uiPointer.position = Mouse.current.position.ReadValue();
            events.RaycastAll(uiPointer, uiHits);
            foreach (var hit in uiHits)
                if (hit.gameObject.GetComponentInParent<Button>()) return true;
            return false;
        }

        private void UpdateRailControl(Keyboard keyboard, bool isFiring)
        {
            float dt = Time.deltaTime;
            float maxSpeed = EffectiveMoveSpeed * (isFiring ? firingSpeedMultiplier : 1f);
            float accel = EffectiveAcceleration;

            // Đọc phím A/Left (tăng góc sang trái về 180°) và D/Right (giảm góc sang phải về 0°).
            float keyDir = 0f;
            if (keyboard != null)
            {
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) keyDir += 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) keyDir -= 1f;
            }

            Vector2 mouseScreen = Mouse.current.position.ReadValue();
            if (!hasMouseSnapshot)
            {
                lastMouseScreenPos = mouseScreen;
                hasMouseSnapshot = true;
            }
            float mouseDelta = Vector2.Distance(mouseScreen, lastMouseScreenPos);
            lastMouseScreenPos = mouseScreen;

            // Bấm A/D ưu tiên bàn phím; chuột di chuyển vượt ngưỡng khi không giữ A/D thì bám chuột.
            if (Mathf.Abs(keyDir) > 0.01f)
            {
                usingMouseAim = false;
            }
            else if (mouseDelta >= mouseMoveThreshold)
            {
                usingMouseAim = true;
            }

            if (usingMouseAim && aimCamera)
            {
                Vector3 pointer = aimCamera.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, -aimCamera.transform.position.z));
                pointer.z = transform.position.z;
                pointer.y = Mathf.Max(0f, pointer.y);
                float targetAngle = AngleForWorldTarget(pointer);
                StepAngleToward(targetAngle, maxSpeed, accel, dt);
                ApplyRailPose(pointer);
            }
            else
            {
                float targetVelocity = keyDir * maxSpeed;
                angularVelocity = Mathf.MoveTowards(angularVelocity, targetVelocity, accel * dt);
                IntegrateAngle(dt);
                ApplyRailPose();
            }
        }

        /// <summary>Tính góc ray [minAngle, maxAngle] từ tâm mái vòm tới một điểm trong thế giới.</summary>
        private float AngleForWorldTarget(Vector3 worldTarget)
        {
            Vector2 delta = (Vector2)worldTarget - DomeCenterWorld;
            if (delta.sqrMagnitude < 0.0001f) return currentAngle;
            if (delta.y < 0f) return delta.x < 0f ? maxAngle : minAngle;
            float angle = Mathf.Atan2(delta.y / radiusY, delta.x / radiusX) * Mathf.Rad2Deg;
            return Mathf.Clamp(angle, minAngle, maxAngle);
        }

        /// <summary>Trượt mượt có gia tốc và hãm quán tính về góc mục tiêu, không vượt tốc độ tối đa.</summary>
        private void StepAngleToward(float targetAngle, float maxSpeed, float accel, float dt)
        {
            float diff = targetAngle - currentAngle;
            float absDiff = Mathf.Abs(diff);
            if (absDiff < 0.05f && Mathf.Abs(angularVelocity) < 1f)
            {
                currentAngle = targetAngle;
                angularVelocity = 0f;
                return;
            }

            // Vận tốc phanh an toàn v = sqrt(2 * a * d) để dừng mượt đúng góc đích, không vọt lố.
            float brakeSpeed = Mathf.Sqrt(2f * accel * absDiff);
            float desiredSpeed = Mathf.Min(maxSpeed, brakeSpeed) * Mathf.Sign(diff);
            angularVelocity = Mathf.MoveTowards(angularVelocity, desiredSpeed, accel * dt);
            IntegrateAngle(dt);
        }

        private void IntegrateAngle(float dt)
        {
            currentAngle += angularVelocity * dt;
            if (currentAngle <= minAngle)
            {
                currentAngle = minAngle;
                if (angularVelocity < 0f) angularVelocity = 0f;
            }
            else if (currentAngle >= maxAngle)
            {
                currentAngle = maxAngle;
                if (angularVelocity > 0f) angularVelocity = 0f;
            }
        }

        /// <summary>Turret bám theo viền vòm và luôn bắn thẳng theo hướng mặt Turret (pháp tuyến hướng ra ngoài).</summary>
        private void ApplyRailPose(Vector3? worldTarget = null)
        {
            float rad = currentAngle * Mathf.Deg2Rad;
            float outwardDeg = OutwardNormalAngle(rad);
            aimAngle = outwardDeg;
            transform.rotation = Quaternion.Euler(0f, 0f, outwardDeg + spriteAngleOffset);
            UpdateMuzzlePose();
        }

        private float OutwardNormalAngle(float rad)
        {
            // Pháp tuyến hướng ra ngoài của elip (rx*cos(a), ry*sin(a)) là (ry*cos(a), rx*sin(a)).
            float nx = radiusY * Mathf.Cos(rad);
            float ny = radiusX * Mathf.Sin(rad);
            return Mathf.Atan2(ny, nx) * Mathf.Rad2Deg;
        }

        private void UpdateRecoil()
        {
            if (currentRecoil > 0f)
            {
                currentRecoil = Mathf.MoveTowards(currentRecoil, 0f, recoilRecoverySpeed * Time.deltaTime);
                UpdateMuzzlePose();
            }
        }

        private void UpdateMuzzlePose()
        {
            transform.position = RailPointWorld(currentAngle) - (Vector3)FireDirection * currentRecoil;
        }

        private Vector2 FireDirection
        {
            get
            {
                float rad = aimAngle * Mathf.Deg2Rad;
                return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            }
        }

        /// <summary>Pháo tự trượt về phía quái gần nhất trong tầm và bắn đạn đang chọn; hết đạn đó thì dùng đạn thường.</summary>
        private void AutoFireTick()
        {
            Vector3 aim = default;
            float rangeSquared = pool.config.autoFireRange * pool.config.autoFireRange;
            float best = rangeSquared;
            bool found = false;
            Vector2 center = DomeCenterWorld;
            foreach (var e in pool.Enemies)
            {
                if (!e.gameObject.activeSelf) continue;
                var meteor = e.Boss2 ? e.Boss2.Meteor : null;
                if (meteor && meteor.Flying && ((Vector2)meteor.transform.position - center).sqrMagnitude <= rangeSquared)
                {
                    aim = meteor.transform.position;
                    found = true;
                    break;
                }
                if (!e.Targetable) continue;
                Vector3 enemyCenter = e.HitCenter;
                float distance = ((Vector2)enemyCenter - center).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                aim = enemyCenter;
                found = true;
            }
            if (!found) return;
            autoBarrelUntil = Time.time + autoBarrelHoldTime;

            float targetAngle = AngleForWorldTarget(aim);
            float multiplier = pool.config.autoFireStatMultiplier;
            StepAngleToward(targetAngle, EffectiveMoveSpeed * multiplier, EffectiveAcceleration * multiplier, Time.deltaTime);
            ApplyRailPose(aim);

            if (cooldown > 0f || Mathf.Abs(targetAngle - currentAngle) > pool.config.autoFireAimTolerance) return;
            Fire(AutoAmmoIndex, multiplier, aim);
        }

        private AmmoVisualSet GetVisualSet(int index)
        {
            if (ammoVisuals == null || index < 0 || index >= ammoVisuals.Length) return null;
            return ammoVisuals[index];
        }

        private void SpawnMuzzleFlash(AmmoVisualSet visual, Vector3 firePos)
        {
            if (visual != null && visual.muzzleFlashPrefab)
            {
                Transform anchor = firePoint ? firePoint : transform;
                var flashObj = Instantiate(visual.muzzleFlashPrefab, anchor, false);
                flashObj.transform.localPosition = Vector3.zero;
                flashObj.transform.localRotation = Quaternion.identity;
                var vfx = flashObj.GetComponent<TurretVfxSprite>();
                if (vfx)
                {
                    vfx.destroyOnFinish = true;
                    vfx.Restart(vfx.frames != null && vfx.frames.Length > 1 ? -1f : visual.muzzleFlashDuration);
                }
                else
                {
                    Destroy(flashObj, Mathf.Max(0.05f, visual.muzzleFlashDuration));
                }
                activeMuzzleFlash = flashObj;
                return;
            }

            if (activeMuzzleFlash) Destroy(activeMuzzleFlash);
            // Fallback về ArtFx cũ nếu chưa gắn prefab muzzle flash.
            var flash = Underlab.Art.ArtFx.Spawn("fx_muzzle_flash", firePos, 16, 0.9f, rotationZ: aimAngle);
            activeMuzzleFlash = flash;
            if (activeMuzzleFlash) activeMuzzleFlash.transform.SetParent(transform, true);
        }

        private int AutoAmmoIndex => Ammunition[(int)Selected] > 0 ? (int)Selected : 0;
        public float SelectedDamage => !IsMounted && AutoFire
            ? ShotDamage(AutoAmmoIndex) * pool.config.autoFireStatMultiplier
            : ShotDamage((int)Selected);

        private float ShotDamage(int index) =>
            pool.config.ammo[index].damage * (1 + damageLevel * pool.config.damageUpgrade);

        private void Fire(int index, float multiplier = 1f, Vector2? autoTarget = null)
        {
            SetBarrel(1f);
            if (index != 0) Ammunition[index]--;
            cooldown = FireInterval / multiplier;
            currentRecoil = recoilDistance;
            UpdateMuzzlePose();
            if (pool.audioFx) pool.audioFx.Shot();
            AmmoVisualSet visual = GetVisualSet(index);
            Vector3 firePos = MuzzlePosition;
            Vector2 fireDirection = FireDirection;
            // Luôn quét từ thân pháo để bắt quái đứng giữa thân và miệng nòng.
            Vector3 traceStart = transform.position;
            Vector3 launchPos = firePos;
            if (autoTarget.HasValue)
            {
                Vector2 toTarget = autoTarget.Value - (Vector2)firePos;
                // Quái sát kính có thể nằm sau miệng nòng đã duỗi. Bắt đầu đường đạn
                // từ thân pháo trong trường hợp đó để không bắn ngược từ đầu nòng.
                if (Vector2.Dot(toTarget, fireDirection) <= 0f)
                {
                    launchPos = traceStart;
                    toTarget = autoTarget.Value - (Vector2)traceStart;
                }
                if (toTarget.sqrMagnitude > .000001f) fireDirection = toTarget.normalized;
            }

            SpawnMuzzleFlash(visual, firePos);
            if (visual != null && visual.muzzleFlashPrefab)
                Underlab.Art.Fx.Shake(0.025f, 0.055f);
            else
                Underlab.Art.Fx.Muzzle(firePos, aimAngle, index);

            float dmg = ShotDamage(index) * multiplier;
            float speed = bulletSpeed > 0f ? bulletSpeed : pool.config.projectileSpeed;

            pool.Shoot(
                launchPos,
                fireDirection,
                dmg,
                index,
                false,
                traceStart,
                visual != null ? visual.bulletPrefab : null,
                speed,
                visual != null ? (float?)visual.bulletAngleOffset : null,
                visual != null ? visual.hitVfxPrefab : null);
        }

        private Vector3 MuzzlePosition => firePoint ? firePoint.position : transform.position;

        private void OnDrawGizmosSelected()
        {
            Vector3 center = DomeCenterWorld;
            const int segments = 48;

            // Vẽ đường ray cung elip trong khoảng [minAngle, maxAngle].
            Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.95f);
            Vector3 prev = RailPointWorld(minAngle);
            for (int i = 1; i <= segments; i++)
            {
                float a = Mathf.Lerp(minAngle, maxAngle, (float)i / segments);
                Vector3 next = RailPointWorld(a);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }

            // Vẽ tâm dome và 2 tia góc giới hạn minAngle / maxAngle.
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(center, 0.1f);
            Gizmos.DrawLine(center, RailPointWorld(minAngle));
            Gizmos.DrawLine(center, RailPointWorld(maxAngle));

            // Vẽ hướng bắn hiện tại của nòng pháo.
            float previewAngle = Application.isPlaying ? currentAngle : Mathf.Clamp(90f, minAngle, maxAngle);
            Vector3 pos = Application.isPlaying ? MuzzlePosition : MuzzlePosition;
            Vector3 dir = Application.isPlaying ? (Vector3)FireDirection : Vector3.up;
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(pos, 0.08f);
            Gizmos.DrawLine(pos, pos + dir * 1.1f);
        }

        private Vector3 RailPointWorld(float angleDeg)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector2 center = DomeCenterWorld;
            return new Vector3(center.x + radiusX * Mathf.Cos(rad), center.y + radiusY * Mathf.Sin(rad), transform.position.z);
        }
    }
}
