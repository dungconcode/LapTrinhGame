using System;
using Underlab.Core;
using UnityEngine;

namespace Underlab.Defense
{
    public enum UpgradeCategory { Player = 0, Base = 1, Attack = 2, Support = 3 }

    /// <summary>Id các nâng cấp mới chưa có trong Core.UpgradeIds (không sửa Core).</summary>
    public static class UpgradeTreeIds
    {
        public const string BaseHp = "base_hp";
        public const string Repair = "repair";
        public const string ShieldRepair = "shield_repair";
        public const string DomeShield = "dome_shield";
        public const string TurretDamage = "turret_damage";
        public const string TurretFireRate = "turret_firerate";
        public const string TurretRotate = "turret_rotate";
        public const string AutoFire = "autofire";
        public const string Teleporter = "teleporter"; // khớp Underlab.Mining.MiningUpgrades.TeleporterId
    }

    [Serializable]
    public struct UpgradeCost
    {
        public ResourceType resource;
        [Min(0)] public int amount;
        public UpgradeCost(ResourceType resource, int amount) { this.resource = resource; this.amount = amount; }
    }

    [Serializable]
    public class UpgradeLevel
    {
        public UpgradeCost[] costs = { new UpgradeCost(ResourceType.Iron, 5) };
        [Tooltip("Chỉ số SAU khi mua cấp này, chỉ để hiển thị (vd \"×1,5\"). Hiệu quả thật nằm ở MiningUpgradeConfig / DefenseConfig")]
        public string stat;
        [Tooltip("Giá tạm, chờ nhóm chốt.")]
        public bool placeholderPrice;
    }

    [Serializable]
    public class UpgradeNode
    {
        [Tooltip("Id phát qua GameEvents.UpgradePurchased — giữ nguyên để không hỏng save")]
        public string id;
        public string displayName;
        [TextArea(2, 4)] public string description;
        public UpgradeCategory category;
        [Tooltip("Phần giữa art id: ui_upg_icon_<icon>_<cấp> và ui_upg_icon_<icon>_<cấp>_locked")]
        public string icon;
        [Tooltip("Mua lặp lại không giới hạn (sửa base, bom). Mỗi lần dùng giá levels[0]")]
        public bool repeatable;
        [Tooltip("Tên chỉ số, vd \"Sát thương khoan\"")]
        public string statLabel;
        [Tooltip("Chỉ số khi chưa mua cấp nào")]
        public string baseStat;
        public UpgradeLevel[] levels = { new UpgradeLevel() };

        public int MaxLevel => repeatable ? int.MaxValue : levels.Length;
        public int NodeCount => repeatable ? 1 : levels.Length;
        public UpgradeLevel LevelData(int index) => levels[Mathf.Clamp(index, 0, levels.Length - 1)];
    }

    /// <summary>
    /// Cây nâng cấp kiểu Dome Keeper: 4 nhóm (Thợ mỏ, Căn cứ, Pháo, Hỗ trợ), mỗi nhánh là 1 UpgradeNode.
    /// Giá + mô tả + chỉ số hiển thị chỉnh ở asset Data/Defense/UpgradeTree.asset.
    /// Cấp 1–2 trả bằng Sắt (giá GDD 01/12), cấp 3–4 trả bằng Vàng.
    /// </summary>
    [CreateAssetMenu(menuName = "Underlab/Defense/Upgrade Tree", fileName = "UpgradeTree")]
    public class UpgradeTreeConfig : ScriptableObject
    {
        public UpgradeNode[] nodes = Defaults();

        public UpgradeNode Find(string id) => nodes == null ? null : Array.Find(nodes, n => n != null && n.id == id);

        public static UpgradeTreeConfig CreateDefault()
        {
            var config = CreateInstance<UpgradeTreeConfig>();
            config.name = "UpgradeTree (mặc định)";
            return config;
        }

        private static UpgradeCost[] Fe(int amount) => new[] { new UpgradeCost(ResourceType.Iron, amount) };

        private static UpgradeCost[] Au(int amount) => new[] { new UpgradeCost(ResourceType.Gold, amount) };

        private const int GoldStep = 4; // mỗi cấp trả bằng Vàng đắt hơn cấp liền trước bấy nhiêu

        /// <summary>4 cấp: cấp 1–2 trả bằng Sắt. Cấp 3 = giá Sắt cấp 2 + 4 Vàng, cấp 4 = giá cấp 3 + 4 Vàng.</summary>
        private static UpgradeLevel[] Four(int c1, int c2, string s1, string s2, string s3, string s4) => new[]
        {
            new UpgradeLevel { costs = Fe(c1), stat = s1 },
            new UpgradeLevel { costs = Fe(c2), stat = s2 },
            new UpgradeLevel { costs = Au(c2 + GoldStep), stat = s3 },
            new UpgradeLevel { costs = Au(c2 + GoldStep * 2), stat = s4 },
        };

        private static UpgradeLevel[] One(int cost, string stat, int gold = 0) =>
            new[] { new UpgradeLevel { costs = gold > 0 ? new[] { new UpgradeCost(ResourceType.Iron, cost), new UpgradeCost(ResourceType.Gold, gold) } : Fe(cost), stat = stat } };

        public static UpgradeNode[] Defaults() => new[]
        {
            // ---- Thợ mỏ ----
            new UpgradeNode { id = UpgradeIds.Drill, displayName = "Khoan", category = UpgradeCategory.Player, icon = "drill",
                description = "Tăng sát thương mũi khoan và mở quyền đào tầng sâu hơn.",
                statLabel = "Sát thương khoan", baseStat = "×1",
                levels = Four(8, 16, "×1,5", "×2,2", "×3", "×4") },
            new UpgradeNode { id = UpgradeIds.Move, displayName = "Di chuyển", category = UpgradeCategory.Player, icon = "boot",
                description = "Đi và bay nhanh hơn, về base sớm hơn.",
                statLabel = "Tốc độ di chuyển", baseStat = "×1",
                levels = Four(6, 12, "×1,15", "×1,3", "×1,45", "×1,6") },
            new UpgradeNode { id = "oxygen", displayName = "Bình oxy", category = UpgradeCategory.Player, icon = "oxygen",
                description = "Tăng dung tích bình, ở dưới lòng đất lâu hơn.",
                statLabel = "Dung tích oxy", baseStat = "100",
                levels = Four(6, 14, "140", "190", "250", "320") },
            new UpgradeNode { id = UpgradeIds.Carry, displayName = "Sức mang", category = UpgradeCategory.Player, icon = "pack",
                description = "Túi chứa được nhiều khối lượng hơn và đỡ chậm khi mang nặng.",
                statLabel = "Sức chứa túi", baseStat = "30",
                levels = Four(8, 16, "42", "54", "69", "90") },

            // ---- Căn cứ ----
            new UpgradeNode { id = UpgradeTreeIds.BaseHp, displayName = "Tăng máu", category = UpgradeCategory.Base, icon = "shield",
                description = "Tăng máu tối đa của căn cứ, hồi luôn phần tăng thêm.",
                statLabel = "Máu căn cứ", baseStat = "500",
                levels = Four(10, 20, "600", "700", "800", "900") },
            new UpgradeNode { id = UpgradeTreeIds.Repair, displayName = "Sửa căn cứ", category = UpgradeCategory.Base, icon = "wrench",
                description = "Hồi máu căn cứ. Mua được nhiều lần khi căn cứ chưa đầy máu.",
                statLabel = "Hồi máu", baseStat = "", repeatable = true,
                levels = One(12, "+20% máu") },
            new UpgradeNode { id = UpgradeTreeIds.ShieldRepair, displayName = "Sửa khiên", category = UpgradeCategory.Base, icon = "shieldfix",
                description = "Hồi đầy khiên mái vòm.",
                statLabel = "Khiên mái vòm", baseStat = "", repeatable = true,
                levels = One(8, "Khiên đầy") },
            new UpgradeNode { id = UpgradeTreeIds.DomeShield, displayName = "Nâng cấp khiên", category = UpgradeCategory.Base, icon = "domeshield",
                description = "Mái vòm chặn thêm đòn đánh trước khi căn cứ mất máu.",
                statLabel = "Khiên chịu", baseStat = "2 phát",
                levels = Four(10, 20, "3 phát", "4 phát", "6 phát", "8 phát") },

            // ---- Pháo ----
            new UpgradeNode { id = UpgradeTreeIds.TurretDamage, displayName = "Sát thương", category = UpgradeCategory.Attack, icon = "burst",
                description = "Mọi loại đạn của pháo gây thêm sát thương.",
                statLabel = "Sát thương đạn", baseStat = "+0%",
                levels = Four(8, 16, "+25%", "+50%", "+75%", "+100%") },
            new UpgradeNode { id = UpgradeTreeIds.TurretFireRate, displayName = "Tốc độ bắn", category = UpgradeCategory.Attack, icon = "bolt",
                description = "Rút ngắn nhịp bắn của pháo, kể cả khi pháo tự bắn.",
                statLabel = "Nhịp bắn", baseStat = "0,30 giây",
                levels = Four(8, 16, "0,27 giây", "0,24 giây", "0,21 giây", "0,18 giây") },
            new UpgradeNode { id = UpgradeTreeIds.TurretRotate, displayName = "Tốc độ xoay", category = UpgradeCategory.Attack, icon = "rotate",
                description = "Nòng pháo xoay nhanh hơn, dễ theo kịp quái bay.",
                statLabel = "Tốc độ xoay", baseStat = "180°/giây",
                levels = Four(6, 12, "216°/giây", "252°/giây", "288°/giây", "324°/giây") },

            // ---- Hỗ trợ ----
            new UpgradeNode { id = UpgradeTreeIds.AutoFire, displayName = "Tự động bắn", category = UpgradeCategory.Support, icon = "radar",
                description = "Pháo tự bắn quái gần nhất bằng loại đạn đang chọn khi bạn không ngồi máy tính.",
                statLabel = "Pháo tự bắn", baseStat = "Không",
                levels = One(30, "Có", gold: 10) },
            new UpgradeNode { id = UpgradeIds.Blast, displayName = "Bom phá đá", category = UpgradeCategory.Support, icon = "bomb",
                description = "Thêm 1 quả bom dùng dưới lòng đất. Phá cả đá vượt cấp khoan.",
                statLabel = "Bom", baseStat = "", repeatable = true,
                levels = One(6, "+1 quả") },
            new UpgradeNode { id = UpgradeTreeIds.Teleporter, displayName = "Dịch chuyển", category = UpgradeCategory.Support, icon = "portal",
                description = "Phím R: dịch chuyển về base. Hồi 60 giây, không mang quá nửa túi.",
                statLabel = "Teleporter", baseStat = "Không",
                levels = One(40, "Có") },
            new UpgradeNode { id = UpgradeIds.Lift, displayName = "Thang máy", category = UpgradeCategory.Support, icon = "lift",
                description = "Đặt trạm dưới đất để gửi quặng lên kho.",
                statLabel = "Thang máy", baseStat = "Không",
                levels = One(30, "Có") },
        };
    }
}
