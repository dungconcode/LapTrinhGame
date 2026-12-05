using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Underlab.Art;
using Underlab.Core;
using Underlab.Player;

namespace Underlab.Mining
{
    /// <summary>
    /// A07 + A08 — Áp dụng nâng cấp phần đào.
    /// Nghe GameEvents.UpgradePurchased(id) với id trong UpgradeIds (drill, move, carry, jetpack) và PlayerVitals.OxygenUpgradeId (oxygen).
    /// Shop (Dev B) chỉ cần phát event; hỏi cấp hiện tại / cấp tối đa qua Level() / MaxLevel().
    /// Debug (chỉ Editor): F5 khoan · F6 tốc độ · F7 sức mang · F8 jetpack.
    /// </summary>
    public class MiningUpgrades : MonoBehaviour
    {
        [SerializeField] private MiningUpgradeConfig config;
        [SerializeField] private PlayerController player;
        [SerializeField] private Drill drill;
        [SerializeField] private Carrier carrier;

        /// <summary>Id nâng cấp Teleporter (để ở đây, không sửa UpgradeIds trong Core).</summary>
        public const string TeleporterId = "teleporter";

        public static MiningUpgrades Instance { get; private set; }
        public bool HasTeleporter => Level(TeleporterId) > 0;
        /// <summary>Giây còn lại trước khi dịch chuyển được lần nữa.</summary>
        public float TeleportCooldown => Mathf.Max(0f, teleportReadyAt - Time.time);
        private float teleportReadyAt;

        private readonly Dictionary<string, int> levels = new Dictionary<string, int>();

        private void Awake() => Instance = this;

        // Start (không phải Awake): đợi Carrier/Player Awake xong rồi mới áp giá trị.
        private void Start() => Apply();

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnEnable() => GameEvents.UpgradePurchased += OnPurchased;
        private void OnDisable() => GameEvents.UpgradePurchased -= OnPurchased;

        internal Underlab.Game.GameSaveData.Upgrade[] CaptureLevels()
        {
            var result = new Underlab.Game.GameSaveData.Upgrade[levels.Count];
            int index = 0;
            foreach (var entry in levels)
                result[index++] = new Underlab.Game.GameSaveData.Upgrade { id = entry.Key, level = entry.Value };
            return result;
        }

        internal void RestoreLevels(Underlab.Game.GameSaveData.Upgrade[] saved)
        {
            levels.Clear();
            foreach (var entry in saved) levels[entry.id] = entry.level;
            Apply();
        }

        public int Level(string id) => levels.TryGetValue(id, out var l) ? l : 0;

        /// <summary>Cấp tối đa; -1 nếu id không thuộc phần đào.</summary>
        public int MaxLevel(string id)
        {
            var arr = Table(id);
            return arr == null ? -1 : arr.Length - 1;
        }

        public bool CanUpgrade(string id) => MaxLevel(id) > Level(id);

        private void OnPurchased(string id)
        {
            if (id == TeleporterId)
            {
                if (HasTeleporter) return;
                levels[id] = 1; // lưu cùng các cấp khác => save/load giữ được
                if (player != null)
                    FloatingText.Spawn("TELEPORTER! Phím R để về base", player.transform.position + Vector3.up * 1.4f,
                        new Color(0.5f, 1f, 1f), duration: 2f);
                return;
            }
            if (Table(id) == null) return; // không phải upgrade phần đào
            if (!CanUpgrade(id)) return;
            levels[id] = Level(id) + 1;
            Apply();
            if (player != null)
                FloatingText.Spawn($"{DisplayName(id)} CẤP {Level(id)}!", player.transform.position + Vector3.up * 1.4f,
                    new Color(0.5f, 1f, 1f), duration: 1.4f);
        }

        private void Apply()
        {
            if (config == null) return;
            if (drill != null)
            {
                drill.DamageMultiplier = Value(config.drillDamage, UpgradeIds.Drill);
                drill.Level = Level(UpgradeIds.Drill);
            }
            if (player != null)
            {
                player.SpeedUpgrade = Value(config.moveSpeed, UpgradeIds.Move);
                player.ThrustUpgrade = Value(config.jetpackThrust, UpgradeIds.Jetpack);
                if (player.TryGetComponent<PlayerVitals>(out var vitals))
                    vitals.SetOxygenCapacity(Value(config.oxygenCapacity, PlayerVitals.OxygenUpgradeId));
            }
            if (carrier != null) carrier.CapacityBonus = Value(config.carryBonus, UpgradeIds.Carry);
        }

        private float Value(float[] table, string id) =>
            table == null || table.Length == 0 ? 1f : table[Mathf.Clamp(Level(id), 0, table.Length - 1)];

        private float[] Table(string id)
        {
            if (config == null) return null;
            switch (id)
            {
                case UpgradeIds.Drill: return config.drillDamage;
                case UpgradeIds.Move: return config.moveSpeed;
                case UpgradeIds.Carry: return config.carryBonus;
                case UpgradeIds.Jetpack: return config.jetpackThrust;
                case PlayerVitals.OxygenUpgradeId: return config.oxygenCapacity;
                default: return null;
            }
        }

        public static string DisplayName(string id)
        {
            switch (id)
            {
                case UpgradeIds.Drill: return "KHOAN";
                case UpgradeIds.Move: return "TỐC ĐỘ";
                case UpgradeIds.Carry: return "SỨC MANG";
                case UpgradeIds.Jetpack: return "JETPACK";
                case PlayerVitals.OxygenUpgradeId: return "BÌNH OXY";
                default: return id.ToUpperInvariant();
            }
        }

        private void Update()
        {
            if (Time.timeScale == 0f) return;
            var k = Keyboard.current;
            if (k == null) return;
            if (k.rKey.wasPressedThisFrame) TryTeleport();
#if UNITY_EDITOR
            DebugKeys(k);
#endif
        }

        /// <summary>Teleporter: về base ngay, giữ quặng; có thời gian hồi và giới hạn tải.</summary>
        private void TryTeleport()
        {
            if (!HasTeleporter || player == null || !player.enabled || Time.timeScale <= 0f) return;
            if (!player.TryGetComponent<PlayerVitals>(out var vitals) || vitals.IsSafe) return;
            string warning = null;
            if (TeleportCooldown > 0f) warning = $"Teleporter đang hồi: {TeleportCooldown:0} giây";
            else if (carrier != null && config != null && carrier.Load01 > config.teleportMaxLoad + 0.0001f)
                warning = $"Túi quá nặng (tối đa {config.teleportMaxLoad * 100f:0}%)";
            if (warning != null)
            {
                FloatingText.Spawn(warning, player.transform.position + Vector3.up * 1.4f, new Color(1f, 0.6f, 0.4f), duration: 1.4f);
                return;
            }
            if (!vitals.TeleportHome()) return;
            teleportReadyAt = Time.time + (config != null ? config.teleportCooldown : 60f);
            FloatingText.Spawn("DỊCH CHUYỂN VỀ BASE", player.transform.position + Vector3.up * 1.4f, new Color(0.5f, 1f, 1f), duration: 1.4f);
        }

#if UNITY_EDITOR
        private void DebugKeys(Keyboard k)
        {
            if (k.f5Key.wasPressedThisFrame) GameEvents.RaiseUpgradePurchased(UpgradeIds.Drill);
            if (k.f6Key.wasPressedThisFrame) GameEvents.RaiseUpgradePurchased(UpgradeIds.Move);
            if (k.f7Key.wasPressedThisFrame) GameEvents.RaiseUpgradePurchased(UpgradeIds.Carry);
            if (k.f8Key.wasPressedThisFrame) GameEvents.RaiseUpgradePurchased(UpgradeIds.Jetpack);
        }
#endif
    }
}
