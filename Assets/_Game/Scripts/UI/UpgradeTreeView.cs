using System.Collections.Generic;
using System.Linq;
using TMPro;
using Underlab.Art;
using Underlab.Core;
using Underlab.Defense;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Underlab.UI
{
    /// <summary>
    /// Cây nâng cấp theo bộ Kim loại HP (HTML 04 · Nâng cấp).
    /// Chuyển hoàn toàn từ bộ ui_upg_* cũ sang ui_panel_metal, ui_panel_inset_metal,
    /// ui_upgrade_node_*, ui_upgrade_tag_*, ui_pipe_*, ui_upgrade_root_frame, ui_footer_hint_bar.
    /// Giữ nguyên toàn bộ logic mua, phím tắt Q/Space, và dữ liệu từ DefenseShop/ResourceBank.
    /// </summary>
    public sealed class UpgradeTreeView : MonoBehaviour
    {
        private static readonly Color Cyan = new Color32(70, 216, 230, 255);
        private static readonly Color AmberLight = new Color32(247, 202, 114, 255);
        private static readonly Color TextMuted = new Color32(174, 184, 207, 255);
        private static readonly Color CrimsonText = new Color32(245, 144, 154, 255);

        private static readonly string[] Groups = { "THỢ MỎ · ĐÀO", "CĂN CỨ · MÁI VÒM", "VŨ KHÍ · PHÁO", "HỖ TRỢ · THIẾT BỊ" };
        private static readonly ResourceType[] Resources = { ResourceType.Iron, ResourceType.Sulfur, ResourceType.Magnesium, ResourceType.KCl, ResourceType.Water, ResourceType.Gold };
        private static readonly string[] OreIcons = { "icon Iron", "icon s", "icon Mg", "icon kcl", "Icon_Water", "icon_Gold" };

        [System.Serializable]
        private sealed class Cell
        {
            public string id;
            [System.NonSerialized] public UpgradeNode Node;
            public TMP_Text Name;
            public Image CostOre;
            [System.NonSerialized] public Image SecondOre;
            public Button PriceButton;
            public UpgradeTreePointer TagPointer, RingPointer;
            public int Tier;
            public Image Ring, Icon, Price, Path, OkPip;
            public TMP_Text PriceLabel;
            [System.NonSerialized] public Color IconColor, PriceColor;

            public bool Valid(UpgradeTreeView view)
            {
                bool Check(Object value, string field)
                {
                    if (value) return true;
                    Debug.LogError($"[UpgradeTreeView] Thiếu cells[{id}, {Tier}].{field}", view);
                    return false;
                }
                if (!Check(CostOre, nameof(CostOre)) || !Check(Name, nameof(Name)) || !Check(Path, nameof(Path)) || !Check(Ring, nameof(Ring)) ||
                    !Check(Icon, nameof(Icon)) || !Check(Price, nameof(Price)) || !Check(OkPip, nameof(OkPip)) ||
                    !Check(PriceLabel, nameof(PriceLabel)) || !Check(PriceButton, nameof(PriceButton)) ||
                    !Check(TagPointer, nameof(TagPointer)) || !Check(RingPointer, nameof(RingPointer))) return false;
                IconColor = Icon.color;
                PriceColor = PriceLabel.color;
                return true;
            }

            public void Hide()
            {
                if (Ring) Ring.gameObject.SetActive(false);
                if (Price) Price.gameObject.SetActive(false);
                if (Path) Path.gameObject.SetActive(false);
                if (Tier == 0 && Name) Name.gameObject.SetActive(false);
            }
        }

        [SerializeField] private List<Cell> cells = new();
        [SerializeField] private TMP_Text[] balances = new TMP_Text[Resources.Length], costs = new TMP_Text[Resources.Length];
        private DefenseShop shop;
        private ResourceBank bank;
        private BaseHealth health;
        [SerializeField] private RectTransform design;
        [SerializeField] private Image detailIcon;
        [SerializeField] private TMP_Text title, categoryBadge, description, stats, status;
        [SerializeField] private Button close, footerBuy;
        private Cell selected;
        private TextMeshProUGUI keyHint;
        private RectTransform hintPanel;

        private Vector3 designScale;
        private readonly List<Cell> boundCells = new();

        internal void Initialize(DefenseShop source, ResourceBank inventory, BaseHealth dome)
        {
            if (shop) return;
            if (!HudBindings.Validate(this)) { enabled = false; return; }
            if (balances.Length != Resources.Length || costs.Length != Resources.Length)
            {
                Debug.LogError("[UpgradeTreeView] balances và costs cần đủ 6 loại tài nguyên.", this);
                enabled = false;
                return;
            }
            shop = source;
            bank = inventory;
            health = dome;
            designScale = design.localScale;
            footerBuy.onClick.AddListener(Purchase);
            close.onClick.AddListener(() => shop.Open = false);

            foreach (var cell in cells)
            {
                var node = shop.Tree.Find(cell.id);
                if (node?.levels == null || cell.Tier < 0 || cell.Tier >= node.NodeCount)
                {
                    cell.Hide();
                    continue;
                }
                if (!cell.Valid(this)) continue;
                cell.Node = node;
                cell.Name.text = node.displayName;
                cell.Icon.sprite = NodeSprite(node.icon);
                var price = node.LevelData(cell.Tier).costs;
                if (cell.CostOre && price is { Length: > 0 })
                {
                    BindOre(cell.CostOre, price[0].resource);
                    if (price.Length == 2)
                    {
                        // Chia nhãn 76 px thành hai cặp biểu tượng và số lượng.
                        cell.SecondOre = Instantiate(cell.CostOre, cell.CostOre.transform.parent);
                        BindOre(cell.SecondOre, price[1].resource);
                        cell.CostOre.rectTransform.sizeDelta = cell.SecondOre.rectTransform.sizeDelta = new Vector2(14, 14);
                        cell.CostOre.rectTransform.anchoredPosition = new Vector2(9, 0);
                        cell.SecondOre.rectTransform.anchoredPosition = new Vector2(40, 0);
                        cell.PriceLabel.rectTransform.anchoredPosition = new Vector2(24, 0);
                        cell.PriceLabel.rectTransform.sizeDelta = new Vector2(49, 22);
                        cell.PriceLabel.alignment = TextAlignmentOptions.Left;
                    }
                }
                cell.TagPointer.Enter = cell.RingPointer.Enter = () => selected = cell;
                cell.RingPointer.Click = () => { selected = cell; Purchase(); };
                cell.PriceButton.onClick.AddListener(() => { selected = cell; Purchase(); });
                boundCells.Add(cell);
            }
            foreach (var node in shop.Tree.nodes)
            {
                if (node?.levels == null) continue;
                for (int i = 0; i < node.NodeCount; i++)
                    if (!boundCells.Any(cell => cell.id == node.id && cell.Tier == i))
                        Debug.LogWarning($"[UpgradeTreeView] Prefab thiếu node {node.id} cấp {i + 1}", this);
            }
            selected = boundCells.FirstOrDefault();
            var panel = DefenseHud.Img(design, "KeyHint", "ui_panel_inset_metal",
                Vector2.one * .5f, Vector2.zero, new Vector2(228f, 38f), Vector2.one * .5f);
            panel.type = Image.Type.Sliced;
            hintPanel = panel.rectTransform;
            keyHint = DefenseHud.Txt(panel.transform, "Binding", "", 17, AmberLight, TextAlignmentOptions.Center,
                Vector2.one * .5f, Vector2.zero, new Vector2(220f, 32f), Vector2.one * .5f);
            panel.gameObject.SetActive(false);
        }

        private static void BindOre(Image image, ResourceType resource)
        {
            int index = System.Array.IndexOf(Resources, resource);
            image.sprite = index >= 0 ? ArtDatabase.GetSprite(OreIcons[index]) : null;
            image.enabled = image.sprite != null;
        }

        private void LateUpdate()
        {
            var size = ((RectTransform)transform).rect.size;
            design.localScale = designScale * Mathf.Min((size.x - 24f) / design.rect.width,
                (size.y - 24f) / design.rect.height);
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.qKey.wasPressedThisFrame) { shop.Open = false; return; }
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) Purchase();
            Refresh();
        }

        private void Purchase()
        {
            if (shop.Open && selected != null && (selected.Node.repeatable || shop.Level(selected.Node.id) == selected.Tier))
                shop.Buy(selected.Node);
            Refresh();
        }

        private static string MapNodeIcon(string iconKey) => iconKey switch
        {
            "drill" => "icon_up_drill",
            "boot" => "icon_up_move",
            "jetpack" => "icon_up_jetpack",
            "oxygen" => "icon_up_oxygen",
            "pack" => "icon_up_carry",
            "shield" => "icon_up_base_hp",
            "wrench" => "icon_repair",
            "shieldfix" => "icon_repair_shield",
            "domeshield" => "icon_up_dome_shield",
            "burst" => "icon_up_turret_dmg",
            "bolt" => "icon_power",
            "rotate" => "icon_up_turret_rot",
            "radar" => "icon_up_autofire",
            "bomb" => "icon_blast",
            "portal" => "icon_teleporter",
            "lift" => "icon_lift",
            _ => "icon_up_drill"
        };

        // Icon khiên mới chờ chạy Generate Missing Placeholders => tạm dùng icon căn cứ có sẵn.
        private static Sprite NodeSprite(string iconKey) => ArtDatabase.GetSprite(MapNodeIcon(iconKey)) ??
            ArtDatabase.GetSprite(iconKey == "shieldfix" ? "icon_repair" : iconKey == "domeshield" ? "icon_up_base_hp" : "icon_up_drill");

        private void RefreshKeyHint()
        {
            bool bomb = selected.id == UpgradeIds.Blast;
            bool show = bomb || selected.id == UpgradeIds.Lift;
            hintPanel.gameObject.SetActive(show);
            if (!show) return;

            var action = InputSystem.actions?.FindAction(bomb ? "Player/Crouch" : "Player/Interact");
            int binding = action?.GetBindingIndex(InputBinding.MaskByGroup("Keyboard&Mouse")) ?? -1;
            const InputBinding.DisplayStringOptions options = InputBinding.DisplayStringOptions.DontIncludeInteractions;
            string key = binding >= 0 ? action.GetBindingDisplayString(binding, options) : action?.GetBindingDisplayString(options);
            keyHint.text = bomb ? $"Bấm [{key}] để đặt bom" : $"Bấm [{key}] ở thang để gọi";
            var price = selected.Price.rectTransform;
            if (hintPanel.parent != price)
            {
                hintPanel.SetParent(price, false);
                hintPanel.anchorMin = hintPanel.anchorMax = new Vector2(1f, .5f);
                hintPanel.pivot = new Vector2(0f, .5f);
                hintPanel.anchoredPosition = Vector2.right * 10f;
            }
        }

        private void Refresh()
        {
            foreach (var cell in boundCells)
            {
                int current = shop.Level(cell.Node.id);
                bool owned = !cell.Node.repeatable && cell.Tier < current;
                bool locked = !cell.Node.repeatable && (cell.Tier > current || cell.Tier >= shop.MaxLevel(cell.Node));
                bool isSel = cell == selected;

                string ringId = owned ? "ui_upgrade_node_bought"
                    : isSel ? "ui_upgrade_node_selected"
                    : locked ? "ui_upgrade_node_locked"
                    : "ui_upgrade_node_avail";
                string tagId = owned ? "ui_upgrade_tag_bought"
                    : isSel ? "ui_upgrade_tag_selected"
                    : locked ? "ui_upgrade_tag_locked"
                    : "ui_upgrade_tag_avail";
                string pipeId = owned ? "ui_pipe_done" : locked ? "ui_pipe_locked" : "ui_pipe_lit";

                cell.Ring.sprite = ArtDatabase.GetSprite(ringId);
                cell.Price.sprite = ArtDatabase.GetSprite(tagId);
                cell.Path.sprite = ArtDatabase.GetSprite(pipeId);
                cell.Icon.color = locked ? new Color(0.55f, 0.62f, 0.74f, 0.55f) : cell.IconColor;
                cell.OkPip.enabled = owned;

                var costOre = cell.CostOre;
                if (cell.SecondOre) cell.SecondOre.gameObject.SetActive(!owned);
                if (costOre) costOre.gameObject.SetActive(!owned && cell.Node.LevelData(cell.Tier).costs is { Length: > 0 });
                if (owned)
                {
                    cell.PriceLabel.text = "OK";
                    cell.PriceLabel.color = AmberLight;
                }
                else
                {
                    var price = cell.Node.LevelData(cell.Tier).costs ?? System.Array.Empty<UpgradeCost>();
                    cell.PriceLabel.text = price.Length == 2
                        ? $"{price[0].amount}<pos=31>{price[1].amount}"
                        : string.Join("+", price.Select(c => c.amount));
                    cell.PriceLabel.color = locked ? TextMuted : cell.PriceColor;
                }
            }

            if (selected == null) return;
            RefreshKeyHint();
            var node = selected.Node;
            var target = node.LevelData(selected.Tier);
            int level = shop.Level(node.id);

            detailIcon.sprite = NodeSprite(node.icon);
            title.text = node.repeatable ? node.displayName : $"{node.displayName} · Cấp {selected.Tier + 1}";
            int catIdx = Mathf.Clamp((int)node.category, 0, Groups.Length - 1);
            categoryBadge.text = Groups[catIdx];
            description.text = node.description;

            string before = level == 0 ? node.baseStat : node.LevelData(level - 1).stat;
            if (node.id == UpgradeTreeIds.Repair && health)
                stats.text = $"Máu căn cứ\n<color=#46D8E6>{health.Current} → {Mathf.Min(health.Maximum, health.Current + health.UpgradeRepairAmount)}</color> / {health.Maximum}";
            else if (node.id == UpgradeTreeIds.ShieldRepair && health)
                stats.text = $"Khiên mái vòm\n<color=#46D8E6>{health.ShieldCharges} → {health.ShieldMax}</color> / {health.ShieldMax} phát";
            else if (node.id == UpgradeTreeIds.DomeShield && health)
                stats.text = $"{node.statLabel}\n<color=#46D8E6>{health.ShieldMax} → {health.config.ShieldHits(Mathf.Max(level, selected.Tier + 1))} phát</color>";
            else if (node.id == UpgradeTreeIds.BaseHp && health)
                stats.text = $"Máu tối đa\n<color=#46D8E6>{health.Maximum} → {health.Maximum + Mathf.Max(0, selected.Tier + 1 - level) * health.config.baseHealthBonus}</color>";
            else
                stats.text = $"{node.statLabel}\n<color=#46D8E6>{(node.repeatable ? target.stat : $"{before} → {target.stat}")}</color>";

            var reason = !node.repeatable && selected.Tier < level ? "Đã mua" :
                !node.repeatable && selected.Tier > level ? "Cần mua cấp trước" : shop.BlockReason(node);
            status.text = (reason ?? "Sẵn sàng nâng cấp") + (target.placeholderPrice ? "  (* Giá tạm)" : "");
            status.color = reason == null ? Cyan : reason == "Đã mua" ? AmberLight : CrimsonText;

            for (int i = 0; i < Resources.Length; i++)
            {
                int amount = 0;
                if (target.costs != null)
                    foreach (var cost in target.costs)
                        if (cost.resource == Resources[i]) amount += cost.amount;
                int have = bank ? bank.Balance(Resources[i]) : 0;
                balances[i].text = bank ? have.ToString() : "—";
                costs[i].text = amount > 0 ? amount.ToString() : "—";
                costs[i].color = amount > 0 && bank && have < amount ? CrimsonText : AmberLight;
            }
        }
    }
}
