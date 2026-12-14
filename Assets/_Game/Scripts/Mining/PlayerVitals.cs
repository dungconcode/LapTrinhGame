using UnityEngine;
using UnityEngine.InputSystem;
using Underlab.Art;
using Underlab.Core;
using Underlab.Player;

namespace Underlab.Mining
{
    /// <summary>
    /// Sinh tồn của thợ mỏ: oxy, máu, nhiệt độ, khí độc.
    ///  - Dưới đất oxy giảm dần, càng sâu / càng nóng càng nhanh. Về base hoặc lên mặt đất thì nạp lại.
    ///  - Hết oxy: mất máu liên tục. Hết máu: ngất, mất quặng đang mang, được kéo về base.
    ///  - Vỡ túi khí độc gần người: oxy tụt ngay.
    /// Nâng cấp bình: GameEvents.UpgradePurchased(OxygenUpgradeId), MiningUpgrades gọi SetOxygenCapacity.
    /// Debug (chỉ Editor): F11 −25 oxy.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(Carrier))]
    public class PlayerVitals : MonoBehaviour
    {
        /// <summary>Id nâng cấp bình oxy (để ở đây, không sửa UpgradeIds trong Core).</summary>
        public const string OxygenUpgradeId = "oxygen";
        private const string ChokeAnim = "char_player_choke";

        [SerializeField] private VitalsConfig config;

        public float Oxygen { get; private set; }
        public float MaxOxygen { get; private set; }
        public float Hp { get; private set; }
        public float MaxHp => config.maxHp;
        public float Oxygen01 => MaxOxygen > 0f ? Oxygen / MaxOxygen : 0f;
        public float Hp01 => MaxHp > 0f ? Hp / MaxHp : 0f;
        public float LowThreshold => Mathf.Max(0.01f, config.lowOxygen);
        public bool IsLow => Oxygen01 <= config.lowOxygen;
        public bool IsCritical => Oxygen01 <= config.criticalOxygen;
        public bool IsSuffocating => Oxygen <= 0f && !IsSafe;
        public bool IsFainted { get; private set; }
        /// <summary>Ở base hoặc trên mặt đất: có không khí.</summary>
        public bool IsSafe => atBase || Depth <= 0;
        public int Depth => TerrainGenerator.DepthOf(transform.position);
        public float Temperature => config.TemperatureAt(Depth);
        /// <summary>Hệ số hao do nhiệt — hệ thống pin (khi có) nhân vào tốc độ hao pin.</summary>
        public float HeatDrainMultiplier => config.HeatMultiplierAt(Depth);
        public bool IsHot => Temperature > config.comfortTemperature;

        private PlayerController player;
        private Carrier carrier;
        private Drill drill;
        private ArtSprite art;
        private SpriteRenderer sprite;
        private TerrainGenerator terrain;
        private CameraFollow cameraFollow;
        private Vector3 home;
        private bool atBase, wasSuffocating;
        private float faintTimer;

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            carrier = GetComponent<Carrier>();
            drill = GetComponent<Drill>();
            art = GetComponent<ArtSprite>();
            sprite = GetComponent<SpriteRenderer>();
            terrain = FindFirstObjectByType<TerrainGenerator>();
            if (Camera.main != null) cameraFollow = Camera.main.GetComponent<CameraFollow>();
            if (config == null) config = ScriptableObject.CreateInstance<VitalsConfig>();
            home = transform.position;
            MaxOxygen = Oxygen = config.defaultOxygenCapacity;
            Hp = MaxHp;
        }

        private void OnEnable()
        {
            GameEvents.PlayerAtBaseChanged += OnAtBase;
            if (terrain != null) terrain.OnCellDestroyed += OnCellDestroyed;
        }

        private void OnDisable()
        {
            GameEvents.PlayerAtBaseChanged -= OnAtBase;
            if (terrain != null) terrain.OnCellDestroyed -= OnCellDestroyed;
        }

        private void OnAtBase(bool value) => atBase = value;

        /// <summary>Đổi dung tích bình; phần tăng thêm được nạp đầy luôn.</summary>
        internal float FaintTime => IsFainted ? faintTimer : 0f;

        internal void RestoreVitals(float hp, float oxygen, float faintTime)
        {
            Hp = Mathf.Clamp(hp, 0f, MaxHp);
            Oxygen = Mathf.Clamp(oxygen, 0f, MaxOxygen);
            if (Hp <= 0f)
            {
                Faint();
                faintTimer = faintTime;
            }
        }

        public void SetOxygenCapacity(float capacity)
        {
            capacity = Mathf.Max(1f, capacity);
            Oxygen = Mathf.Clamp(Oxygen + Mathf.Max(0f, capacity - MaxOxygen), 0f, capacity);
            MaxOxygen = capacity;
        }

        public void LoseOxygen(float amount) => Oxygen = Mathf.Clamp(Oxygen - Mathf.Max(0f, amount), 0f, MaxOxygen);

        public void Damage(float amount)
        {
            if (IsFainted || amount <= 0f) return;
            Hp = Mathf.Max(0f, Hp - amount);
            if (Hp <= 0f) Faint();
        }

        private void Update()
        {
            if (Time.timeScale == 0f) return;
#if UNITY_EDITOR
            if (Keyboard.current != null && Keyboard.current.f11Key.wasPressedThisFrame) LoseOxygen(25f);
#endif
            Tick(Time.deltaTime);
        }

        private void Tick(float dt)
        {
            if (IsFainted)
            {
                faintTimer -= dt;
                if (faintTimer <= 0f) Rescue();
                return;
            }

            if (IsSafe)
            {
                Oxygen = Mathf.Min(MaxOxygen, Oxygen + config.oxygenRefill * dt);
                Hp = Mathf.Min(MaxHp, Hp + config.hpRegen * dt);
            }
            else
            {
                LoseOxygen(config.OxygenDrainAt(Depth) * dt);
                if (IsSuffocating) Damage(config.suffocateDamage * dt);
            }
            if (!IsFainted) ShowSuffocation();
        }

        private void ShowSuffocation()
        {
            bool now = IsSuffocating;
            if (now && !wasSuffocating)
                FloatingText.Spawn("HẾT OXY! VỀ BASE!", transform.position + Vector3.up * 1.5f, new Color(1f, 0.35f, 0.3f), duration: 1.6f);
            if (now != wasSuffocating)
                player.IdleAnimId = now ? RockArt.Or(ChokeAnim, PlayerController.DefaultIdleAnim) : PlayerController.DefaultIdleAnim;
            wasSuffocating = now;

            // Nhấp nháy đỏ khi đang mất máu (PlayerJuice chép màu này sang hình hiển thị)
            if (sprite != null)
                sprite.color = now ? Color.Lerp(Color.white, new Color(1f, 0.4f, 0.4f), 0.5f + 0.5f * Mathf.Sin(Time.time * 10f)) : Color.white;
        }

        private void OnCellDestroyed(Vector3Int cell, TerrainCell data)
        {
            if (!data.gas) return;
            var center = terrain.CellCenter(cell);
            ArtFx.Spawn(RockArt.Or("fx_gas_burst", "fx_hit_acid"), center, 22, 1.2f);
            Vector2 body = (Vector2)transform.position + Vector2.up * 0.4f;
            if (IsFainted || Vector2.Distance(body, center) > config.gasRadius) return;

            LoseOxygen(config.gasOxygenLoss);
            FloatingText.Spawn($"KHÍ ĐỘC! -{config.gasOxygenLoss:0} OXY", transform.position + Vector3.up * 1.5f,
                new Color(0.6f, 1f, 0.3f), duration: 1.5f);
            if (cameraFollow != null) cameraFollow.Shake(0.2f, 0.35f);
        }

        private void Faint()
        {
            IsFainted = true;
            faintTimer = config.faintSeconds;
            SetControl(false);
            player.Body.linearVelocity = Vector2.zero;
            if (sprite != null) sprite.color = Color.white;
            if (player.Skeleton != null) player.Skeleton.Play("char_player_death", loop: false, restart: true);
            else if (art != null) art.Play("char_player_death", loop: false, restart: true);
            FloatingText.Spawn("NGẤT XỈU!", transform.position + Vector3.up * 1.4f, new Color(1f, 0.35f, 0.3f), duration: config.faintSeconds);
        }

        /// <summary>Teleporter: đưa về điểm xuất phát ở base, giữ nguyên quặng đang mang.</summary>
        public bool TeleportHome()
        {
            if (IsFainted || IsSafe) return false;
            transform.position = home;
            player.Body.position = home;
            player.Body.linearVelocity = Vector2.zero;
            ArtFx.Spawn("fx_teleport", home + Vector3.up * 0.5f, 22, 1.2f);
            return true;
        }

        /// <summary>Kéo về base: mất quặng đang mang, oxy đầy, hồi một phần máu.</summary>
        private void Rescue()
        {
            int lost = 0;
            foreach (var kv in carrier.TakeAll()) lost += kv.Value;

            transform.position = home;
            player.Body.position = home;
            player.Body.linearVelocity = Vector2.zero;
            Oxygen = MaxOxygen;
            Hp = MaxHp * config.reviveHp;
            IsFainted = false;
            wasSuffocating = false;
            player.IdleAnimId = PlayerController.DefaultIdleAnim;
            SetControl(true);
            FloatingText.Spawn(lost > 0 ? $"Được kéo về base (mất {lost} quặng)" : "Được kéo về base",
                home + Vector3.up * 1.5f, new Color(1f, 0.8f, 0.4f), duration: 2.2f);
        }

        private void SetControl(bool on)
        {
            if (drill != null) drill.enabled = on; // tắt khoan trước: OnDisable trả lại AnimLocked
            player.enabled = on;
        }
    }
}
