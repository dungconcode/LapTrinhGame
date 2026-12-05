using Underlab.Core;
using Underlab.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Underlab.Defense
{
    public class Turret : MonoBehaviour
    {
        public Transform barrel, muzzle;
        public Camera aimCamera;
        public CombatPool pool;
        public DefenseShop shop;
        public GameManager game;
        public InputActionAsset inputActions;
        public GameObject playerRoot;
        public bool IsMounted { get; private set; }
        public Vector2 BoardingPosition => (Vector2)transform.position + pool.config.turretBoardingOffset;
        public bool CanMount
        {
            get
            {
                // Scene đã mở trước khi thêm field có thể chưa nhận reference mới.
                if (!playerRoot)
                    foreach (var root in gameObject.scene.GetRootGameObjects())
                        if (root.name == "Player") { playerRoot = root; break; }
                return playerRoot && playerRoot.activeInHierarchy && game.Started && !game.Paused &&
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
        private bool combatZoom, controlsCameraZoom;
        [SerializeField, Min(0f)] private float cameraZoomSmoothTime = 0.25f;
        private int damageLevel, rotationLevel;
        private bool waitingForRelease;
        private Underlab.Art.ArtSprite barrelArt;
        private void Awake()
        {
            controls = Instantiate(inputActions);
            attack = controls.FindAction("Player/Attack", true);
            // Nòng giật (bld_turret_fire) chạy 1 lần rồi về hình nòng thường. DefenseVisual (-200) đã tạo ArtSprite trước.
            barrelArt = barrel ? barrel.GetComponent<Underlab.Art.ArtSprite>() : null;
            if (barrelArt) barrelArt.OnFinished += id => { if (id == "bld_turret_fire") barrelArt.Play("bld_turret_barrel"); };
        }
        private void OnEnable() { controls?.Enable(); GameEvents.UpgradePurchased += Purchased; GameEvents.PhaseChanged += PhaseChanged; }
        private void OnDisable()
        {
            Dismount();
            if (controlsCameraZoom && aimCamera) aimCamera.orthographicSize = previousCameraSize;
            controlsCameraZoom = false;
            cameraZoomVelocity = 0f;
            controls?.Disable();
            GameEvents.UpgradePurchased -= Purchased;
            GameEvents.PhaseChanged -= PhaseChanged;
        }
        private void OnDestroy() { if (controls) Destroy(controls); }
        private void PhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.Victory || phase == GamePhase.GameOver) Dismount();
            else SetCombatZoom(IsMounted && phase == GamePhase.Defense);
        }
        public bool TryMount()
        {
            if (IsMounted || !CanMount) return false;
            IsMounted = true; waitingForRelease = true;
            var body = playerRoot.GetComponent<Rigidbody2D>();
            if (body) { body.linearVelocity = Vector2.zero; body.angularVelocity = 0; }
            // Ẩn nhân vật và giữ vị trí ghế làm điểm trở lại.
            playerRoot.SetActive(false);
            Vector3 seat = BoardingPosition;
            seat.z = playerRoot.transform.position.z;
            playerRoot.transform.position = seat;
            if (!aimCamera) aimCamera = Camera.main;
            SetCombatZoom(game.Phase == GamePhase.Defense);
            return true;
        }
        private void SetCombatZoom(bool active)
        {
            if (active && !controlsCameraZoom)
            {
                if (!aimCamera || !aimCamera.orthographic) return;
                previousCameraSize = aimCamera.orthographicSize;
                controlsCameraZoom = true;
            }
            combatZoom = active;
        }
        private void UpdateCameraZoom()
        {
            if (!controlsCameraZoom || !aimCamera) return;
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
            IsMounted = false; waitingForRelease = false;
            SetCombatZoom(false);
            if (playerRoot) playerRoot.SetActive(true);
        }
        internal int DamageLevel => damageLevel;
        internal int RotationLevel => rotationLevel;

        internal void RestoreBuild(int damage, int rotation, int[] ammunition, AmmoType selected)
        {
            damageLevel = damage;
            rotationLevel = rotation;
            System.Array.Copy(ammunition, Ammunition, Ammunition.Length);
            Selected = selected;
        }

        /// <summary>Cấp Tốc độ bắn / Tự động bắn đọc thẳng từ cây nâng cấp (đã lưu trong save qua DefenseShop).</summary>
        internal int FireRateLevel => shop ? shop.Level(UpgradeTreeIds.TurretFireRate) : 0;
        public bool AutoFire => shop && shop.Owns(UpgradeTreeIds.AutoFire);
        public float FireInterval => pool.config.fireSeconds * Mathf.Max(.2f, 1f - FireRateLevel * pool.config.fireRateUpgrade);
        private float RotationSpeed => pool.config.rotationSpeed * (1 + rotationLevel * pool.config.rotationUpgrade);

        private void Purchased(string id)
        {
            if (id == UpgradeTreeIds.TurretDamage) damageLevel++;
            if (id == UpgradeTreeIds.TurretRotate) rotationLevel++;
        }
        public void Select(int index) => Selected = (AmmoType)Mathf.Clamp(index, 0, 3);
        /// <summary>Chế đạn nhanh đã bỏ: mọi đạn đặc biệt giờ phải TỰ LÀM THÍ NGHIỆM (Underlab.Lab).</summary>
        public bool Craft(int index) => false;
        private void Update()
        {
            UpdateCameraZoom();
            if (!game.Started || game.Paused || game.Phase == GamePhase.Victory || game.Phase == GamePhase.GameOver) return;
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
            float uiScale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            if (!IsMounted)
            {
                if (Mouse.current.position.y.ReadValue() >= 110 * uiScale && Mouse.current.leftButton.wasPressedThisFrame) TryMount();
                return;
            }
            // Nhả chuột sau khi dùng máy tính rồi bấm lại mới bắn.
            if (waitingForRelease)
            {
                if (!attack.IsPressed()) waitingForRelease = false;
                return;
            }
            if (!aimCamera) return;
            Vector3 pointer = aimCamera.ScreenToWorldPoint(new Vector3(Mouse.current.position.x.ReadValue(), Mouse.current.position.y.ReadValue(), -aimCamera.transform.position.z));
            Vector3 delta = pointer - barrel.position;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            barrel.rotation = Quaternion.RotateTowards(barrel.rotation, Quaternion.Euler(0, 0, angle), RotationSpeed * Time.deltaTime);
            int index = (int)Selected;
            if (Mouse.current.position.y.ReadValue() < 110 * uiScale) return;
            if (!attack.IsPressed() || cooldown > 0 || (index != 0 && Ammunition[index] <= 0)) return;
            Fire(index);
        }

        /// <summary>Pháo tự xoay về quái gần nhất trong tầm và bắn đạn đang chọn; hết đạn đó thì dùng đạn thường.</summary>
        private void AutoFireTick()
        {
            Vector3 aim = default;
            float best = pool.config.autoFireRange * pool.config.autoFireRange;
            bool found = false;
            foreach (var e in pool.Enemies)
            {
                if (!e.gameObject.activeSelf || e.Health <= 0) continue;
                // Cùng tâm trúng đạn với Projectile.
                Vector3 center = e.transform.position + (e.Kind == EnemyKind.Flying ? Vector3.zero : Vector3.up);
                float distance = ((Vector2)(center - barrel.position)).sqrMagnitude;
                if (distance >= best) continue;
                best = distance; aim = center; found = true;
            }
            if (!found) return;
            Vector3 delta = aim - barrel.position;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            barrel.rotation = Quaternion.RotateTowards(barrel.rotation, Quaternion.Euler(0, 0, angle), RotationSpeed * Time.deltaTime);
            if (cooldown > 0 || Mathf.Abs(Mathf.DeltaAngle(barrel.eulerAngles.z, angle)) > pool.config.autoFireAimTolerance) return;
            int index = (int)Selected;
            Fire(index != 0 && Ammunition[index] <= 0 ? 0 : index);
        }

        private void Fire(int index)
        {
            if (index != 0) Ammunition[index]--;
            cooldown = FireInterval;
            if (pool.audioFx) pool.audioFx.Shot();
            Underlab.Art.ArtFx.Spawn("fx_muzzle_flash", muzzle.position, 16, 0.9f, rotationZ: barrel.eulerAngles.z);
            if (barrelArt) barrelArt.Play("bld_turret_fire", loop: false, restart: true);
            pool.Shoot(muzzle.position, barrel.right, pool.config.ammo[index].damage * (1 + damageLevel * pool.config.damageUpgrade), index, false);
        }
    }
}
