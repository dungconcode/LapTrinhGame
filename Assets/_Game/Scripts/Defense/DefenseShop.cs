using System.Collections.Generic;
using Underlab.Core;
using UnityEngine;

namespace Underlab.Defense
{
    /// <summary>
    /// Logic cây nâng cấp: cấp hiện tại, điều kiện mở khoá, giá, trừ tài nguyên.
    /// Mua xong phát GameEvents.UpgradePurchased(id); hệ thống tương ứng tự nghe và áp chỉ số
    /// (MiningUpgrades: khoan/di chuyển/oxy/sức mang/teleporter, Turret: pháo, LiftSystem, BlastMining).
    /// Giao diện: Underlab.UI.UpgradeTreeView.
    /// </summary>
    public class DefenseShop : MonoBehaviour
    {
        public ResourceBank bank;
        public BaseHealth baseHealth;
        [Tooltip("Cấu hình node: giá, mô tả, icon. Trống => dùng bảng mặc định trong code")]
        public UpgradeTreeConfig tree;

        public bool AtBase { get; private set; }
        public bool Open { get; set; }
        public GamePhase Phase { get; private set; }
        public bool Available => AtBase && Phase == GamePhase.Mining;
        public UpgradeTreeConfig Tree => tree ? tree : fallbackTree ??= UpgradeTreeConfig.CreateDefault();
        internal event System.Action PurchaseCompleted;

        private UpgradeTreeConfig fallbackTree;
        private readonly Dictionary<string, int> levels = new Dictionary<string, int>();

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
            if (saved == null) return;
            foreach (var entry in saved) levels[entry.id] = entry.level;
        }

        private void OnEnable() { GameEvents.PlayerAtBaseChanged += OnBase; GameEvents.PhaseChanged += OnPhase; GameEvents.UpgradePurchased += Purchased; }
        private void OnDisable() { GameEvents.PlayerAtBaseChanged -= OnBase; GameEvents.PhaseChanged -= OnPhase; GameEvents.UpgradePurchased -= Purchased; }
        private void OnBase(bool value) { AtBase = value; if (!value) Open = false; }
        private void OnPhase(GamePhase value) { Phase = value; if (value != GamePhase.Mining) Open = false; }
        // Đếm qua event để cả phím debug (F5…F10) cũng được tính.
        private void Purchased(string id) => levels[id] = Level(id) + 1;

        public int Level(string id) => levels.TryGetValue(id, out int n) ? n : 0;
        public bool Owns(string id) => Level(id) > 0;

        public bool IsMaxed(UpgradeNode node) => !node.repeatable && Level(node.id) >= MaxLevel(node);

        /// <summary>Cấp tối đa, giới hạn thêm bởi bảng hiệu quả bên phần đào nếu có.</summary>
        public int MaxLevel(UpgradeNode node)
        {
            if (node.repeatable) return int.MaxValue;
            var mining = Underlab.Mining.MiningUpgrades.Instance;
            int miningMax = mining != null ? mining.MaxLevel(node.id) : -1;
            return miningMax >= 0 ? Mathf.Min(node.levels.Length, miningMax) : node.levels.Length;
        }

        /// <summary>Giá cấp kế tiếp (repeatable: luôn levels[0]).</summary>
        public UpgradeCost[] Price(UpgradeNode node) =>
            node.LevelData(node.repeatable ? 0 : Level(node.id)).costs ?? System.Array.Empty<UpgradeCost>();

        public bool CanAfford(UpgradeNode node)
        {
            if (bank == null) return false;
            foreach (var cost in Totals(node))
                if (bank.Balance(cost.Key) < cost.Value) return false;
            return true;
        }

        /// <summary>Lý do không mua được (null = mua được). Dùng cho dòng trạng thái của UI.</summary>
        public string BlockReason(UpgradeNode node)
        {
            if (node == null) return "Không có nâng cấp";
            if ((node.id == UpgradeTreeIds.Repair || node.id == UpgradeTreeIds.BaseHp ||
                 node.id == UpgradeTreeIds.ShieldRepair || node.id == UpgradeTreeIds.DomeShield) && !baseHealth)
                return "Không tìm thấy căn cứ";
            if (IsMaxed(node)) return "Đã đạt cấp tối đa";
            if (!Available) return Phase != GamePhase.Mining ? "Chỉ mua trong pha đào" : "Phải ở trong căn cứ";
            if (node.id == UpgradeTreeIds.Repair && baseHealth && baseHealth.Current >= baseHealth.Maximum) return "Căn cứ đang đầy máu";
            if (node.id == UpgradeTreeIds.Repair && baseHealth && baseHealth.Current <= 0) return "Căn cứ đã bị phá hủy";
            // Sửa khiên độc lập với Sửa căn cứ: chỉ cần base còn và khiên chưa đầy.
            if (node.id == UpgradeTreeIds.ShieldRepair && baseHealth.Current <= 0) return "Căn cứ đã bị phá hủy";
            if (node.id == UpgradeTreeIds.ShieldRepair && baseHealth.ShieldFull) return "Khiên đang đầy";
            if (!CanAfford(node)) return "Không đủ tài nguyên";
            return null;
        }

        public bool CanBuy(UpgradeNode node) => node != null && BlockReason(node) == null;

        public bool Buy(string id) => Buy(Tree.Find(id));

        public bool Buy(UpgradeNode node)
        {
            if (!CanBuy(node) || !bank.TrySpendBatch(Totals(node), () =>
            {
                GameEvents.RaiseUpgradePurchased(node.id);
                if (node.id == UpgradeTreeIds.BaseHp) baseHealth.Upgrade();
                if (node.id == UpgradeTreeIds.Repair) baseHealth.RepairUpgrade();
                if (node.id == UpgradeTreeIds.DomeShield) baseHealth.UpgradeShield();
                if (node.id == UpgradeTreeIds.ShieldRepair) baseHealth.RefillShield();
            })) return false;
            PurchaseCompleted?.Invoke();
            return true;
        }

        /// <summary>Gộp chi phí theo loại tài nguyên (1 cấp có thể tốn nhiều loại).</summary>
        private Dictionary<ResourceType, int> Totals(UpgradeNode node)
        {
            var costBuffer = new Dictionary<ResourceType, int>();
            foreach (var cost in Price(node))
                if (cost.amount > 0)
                    costBuffer[cost.resource] = (costBuffer.TryGetValue(cost.resource, out int n) ? n : 0) + cost.amount;
            return costBuffer;
        }
    }
}
