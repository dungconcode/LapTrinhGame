using System.Collections.Generic;
using System.Linq;
using TMPro;
using Underlab.Art;
using Underlab.Core;
using Underlab.Defense;
using UnityEngine;
using UnityEngine.EventSystems;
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
        private static readonly Color CyanHi = new Color32(184, 252, 255, 255);
        private static readonly Color Amber = new Color32(224, 158, 56, 255);
        private static readonly Color AmberLight = new Color32(247, 202, 114, 255);
        private static readonly Color TextPrimary = new Color32(240, 237, 230, 255);
        private static readonly Color TextMuted = new Color32(174, 184, 207, 255);
        private static readonly Color CrimsonText = new Color32(245, 144, 154, 255);

        private static readonly string[] Groups = { "THỢ MỎ · ĐÀO", "CĂN CỨ · MÁI VÒM", "VŨ KHÍ · PHÁO", "HỖ TRỢ · THIẾT BỊ" };
        private static readonly string[] RootIcons = { "icon_up_drill", "icon_up_base_hp", "icon_up_turret_dmg", "icon_teleporter" };
        private static readonly ResourceType[] Resources = { ResourceType.Iron, ResourceType.Sulfur, ResourceType.Magnesium, ResourceType.KCl, ResourceType.Water };
        private static readonly string[] OreNames = { "Sắt", "Lưu huỳnh", "Magiê", "Kali clorua", "Nước" };
        private static readonly string[] OreIcons = { "icon_ore_iron", "icon_ore_sulfur", "icon_ore_mg", "icon_ore_kcl", "Icon_Water" };

        private sealed class Cell
        {
            public UpgradeNode Node;
            public int Tier;
            public Image Ring, Icon, Price, Path, OkPip;
            public TMP_Text PriceLabel;
        }

        private readonly List<Cell> cells = new();
        private readonly TMP_Text[] balances = new TMP_Text[5], costs = new TMP_Text[5];
        private DefenseShop shop;
        private ResourceBank bank;
        private BaseHealth health;
        private RectTransform design;
        private Image detailIcon;
        private TMP_Text title, categoryBadge, description, stats, status;
        private Button buy;
        private Cell selected;

        internal static void Build(GameObject group, DefenseShop shop, ResourceBank bank, BaseHealth health)
        {
            if (!shop) return;
            var view = group.AddComponent<UpgradeTreeView>();
            view.shop = shop;
            view.bank = bank;
            view.health = health;
            view.BuildLayout();
            view.selected = view.cells.FirstOrDefault();
        }

        private void LateUpdate()
        {
            var size = ((RectTransform)transform).rect.size;
            design.localScale = Vector3.one * Mathf.Min((size.x - 24f) / 1140f, (size.y - 24f) / 640f);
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
            "burst" => "icon_up_turret_dmg",
            "bolt" => "icon_power",
            "rotate" => "icon_up_turret_rot",
            "radar" => "icon_up_autofire",
            "bomb" => "icon_blast",
            "portal" => "icon_teleporter",
            "lift" => "icon_lift",
            _ => "icon_up_drill"
        };

        private void BuildLayout()
        {
            var backdrop = DefenseHud.Stretch(DefenseHud.Img(transform, "Backdrop", null, Vector2.one * .5f, Vector2.zero, Vector2.zero));
            backdrop.color = new Color(0.05f, 0.08f, 0.14f, 0.86f);
            backdrop.raycastTarget = true;

            design = Rect(transform, "Upgrade Tree", 0, 0, 1140, 640);
            design.anchorMin = design.anchorMax = design.pivot = Vector2.one * .5f;
            design.anchoredPosition = Vector2.zero;

            // Khung chính Kim loại HP
            var outer = Panel(design, "OuterPanel", "ui_panel_metal", 0, 0, 1140, 594, 1.1f);
            outer.raycastTarget = true;

            // Thanh tiêu đề trên cùng
            Label(design, "CÂY NÂNG CẤP", 28, 16, 320, 32, 24, TextPrimary);
            Legend("ui_upgrade_node_bought", "Đã mua", 706);
            Legend("ui_upgrade_node_avail", "Khả dụng", 820);
            Legend("ui_upgrade_node_selected", "Đang chọn", 936);
            Legend("ui_upgrade_node_locked", "Khóa", 1052);

            // Cột trái (320px): Chi tiết + Bảng kho/giá + Nút Mua (bố cục HTML 04)
            var leftCol = Panel(design, "DetailsPanel", "ui_panel_inset_metal", 22, 58, 322, 514, 1.3f);

            var iconBox = Panel(leftCol.transform, "DetailIconBox", "ui_ammo_slot", 16, 16, 60, 60, 1.0f);
            detailIcon = DefenseHud.Img(iconBox.transform, "Icon", "icon_up_drill", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40), new Vector2(0.5f, 0.5f));
            detailIcon.preserveAspect = true;

            title = Label(leftCol.transform, "", 86, 18, 222, 28, 18, TextPrimary);
            categoryBadge = Label(leftCol.transform, "ĐÀO", 86, 48, 222, 20, 12, Amber);
            description = Label(leftCol.transform, "", 16, 88, 290, 64, 13, TextMuted);

            var statCard = Panel(leftCol.transform, "StatCard", "ui_panel_inset_metal", 14, 158, 294, 58, 1.8f);
            stats = Label(statCard.transform, "", 12, 8, 270, 44, 14, CyanHi);

            // Bảng kho tài nguyên & giá
            var invCard = Panel(leftCol.transform, "InventoryCard", "ui_panel_inset_metal", 14, 224, 294, 178, 1.6f);
            Label(invCard.transform, "TÀI NGUYÊN", 12, 10, 136, 20, 12, Amber);
            Label(invCard.transform, "Trong kho", 148, 10, 74, 20, 11, TextMuted, TextAlignmentOptions.MidlineRight);
            Label(invCard.transform, "Giá", 224, 10, 56, 20, 11, TextMuted, TextAlignmentOptions.MidlineRight);

            for (int i = 0; i < Resources.Length; i++)
            {
                int y = 34 + i * 27;
                var ic = DefenseHud.Img(invCard.transform, OreIcons[i], OreIcons[i], new Vector2(0, 1), new Vector2(12, -y - 3), new Vector2(20, 20));
                ic.preserveAspect = true;
                Label(invCard.transform, OreNames[i], 38, y + 3, 110, 20, 13, TextPrimary);
                balances[i] = Label(invCard.transform, "0", 148, y + 3, 74, 20, 13, TextPrimary, TextAlignmentOptions.MidlineRight);
                costs[i] = Label(invCard.transform, "—", 224, y + 3, 56, 20, 13, AmberLight, TextAlignmentOptions.MidlineRight);
            }

            status = Label(leftCol.transform, "", 16, 408, 290, 34, 13, Cyan);

            // Nút Mua nâng cấp toàn chiều rộng
            var buyImg = DefenseHud.Img(leftCol.transform, "BuyButton", "ui_button", new Vector2(0, 1), new Vector2(14, -448), new Vector2(294, 52));
            buyImg.type = Image.Type.Sliced;
            buyImg.pixelsPerUnitMultiplier = 1.6f;
            buy = DefenseHud.MakeButton(buyImg);
            buy.onClick.AddListener(Purchase);
            DefenseHud.Txt(buyImg.transform, "Label", "MUA NÂNG CẤP", 18, TextPrimary, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(280, 46), new Vector2(0.5f, 0.5f));

            // Cột phải (766px): Khung cây nâng cấp cuộn dọc
            var treeFrame = Panel(design, "TreeContainer", "ui_panel_inset_metal", 356, 58, 762, 514, 1.3f);
            var scrollRoot = Rect(treeFrame.transform, "Scroll", 10, 10, 742, 494);
            var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            var viewport = Rect(scrollRoot, "Viewport", 0, 0, 722, 494);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect(viewport, "Groups", 0, 0, 722, 0);
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36;

            var track = Panel(scrollRoot, "ScrollTrack", "ui_slider_track_bg", 728, 4, 12, 486, 1.0f);
            track.raycastTarget = true;
            var thumb = DefenseHud.Img(track.transform, "ScrollThumb", "ui_slider_handle", Vector2.zero, Vector2.zero, Vector2.zero);
            thumb.rectTransform.anchorMin = Vector2.zero;
            thumb.rectTransform.anchorMax = Vector2.one;
            thumb.rectTransform.offsetMin = new Vector2(1, 0);
            thumb.rectTransform.offsetMax = new Vector2(-1, 0);
            thumb.raycastTarget = true;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = thumb.rectTransform;
            bar.targetGraphic = thumb;
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;

            int top = 4;
            for (int i = 0; i < Groups.Length; i++)
            {
                var rows = shop.Tree.nodes.Where(n => n != null && (int)n.category == i && n.levels is { Length: > 0 }).ToArray();
                int rowHeight = 56, height = 44 + rows.Length * rowHeight;
                var box = Panel(content, "Group_" + i, "ui_panel_inset_metal", 2, top, 714, height, 1.6f).transform;
                Label(box, Groups[i], 16, 9, 320, 22, 13, Amber);

                int center = 56 + (rows.Length - 1) * rowHeight / 2;
                var rootFrame = DefenseHud.Img(box, "RootFrame", "ui_upgrade_root_frame", new Vector2(0, 1), new Vector2(14, -(center - 28)), new Vector2(56, 56));
                rootFrame.preserveAspect = true;
                var rootIc = DefenseHud.Img(rootFrame.transform, "RootIcon", RootIcons[i], new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34), new Vector2(0.5f, 0.5f));
                rootIc.preserveAspect = true;

                // Ống nối từ khung gốc sang các hàng nhánh
                var stem = DefenseHud.Img(box, "StemH", "ui_pipe_lit", new Vector2(0, 1), new Vector2(68, -(center - 3)), new Vector2(20, 6));
                stem.type = Image.Type.Simple;
                if (rows.Length > 1)
                {
                    var vPipe = DefenseHud.Img(box, "StemV", "ui_pipe_lit", new Vector2(0, 1), new Vector2(86, -56), new Vector2(4, (rows.Length - 1) * rowHeight));
                    vPipe.color = new Color32(70, 216, 230, 160);
                }
                for (int row = 0; row < rows.Length; row++)
                    BuildRow(box, rows[row], 56 + row * rowHeight);
                top += height + 10;
            }
            content.sizeDelta = new Vector2(722, top + 6);
            scroll.verticalNormalizedPosition = 1f;

            // Thanh gợi ý phím nổi phía dưới cùng (HTML 04)
            var footer = Panel(design, "FooterHint", "ui_footer_hint_bar", 360, 602, 420, 36, 1.2f);
            ActionKey(footer.transform, "Q", "Đóng", 20, 6, 118, () => shop.Open = false);
            ActionKey(footer.transform, "Space / Click", "Mua nâng cấp", 156, 6, 244, Purchase);
        }

        private void Legend(string spriteId, string caption, int x)
        {
            var ic = DefenseHud.Img(design, "Leg_" + caption, spriteId, new Vector2(0, 1), new Vector2(x, -21), new Vector2(20, 20));
            ic.preserveAspect = true;
            Label(design, caption, x + 25, 21, 90, 22, 13, TextMuted);
        }

        private void BuildRow(Transform box, UpgradeNode node, int y)
        {
            Label(box, node.displayName, 96, y - 22, 112, 20, 12, TextPrimary);
            string nodeIconId = MapNodeIcon(node.icon);

            for (int tier = 0; tier < node.NodeCount; tier++)
            {
                int x = 204 + 124 * tier;
                var cell = new Cell { Node = node, Tier = tier };

                // Ống nối ui_pipe_*
                int pipeX = tier == 0 ? 88 : x - 20;
                int pipeW = tier == 0 ? 116 : 20;
                cell.Path = DefenseHud.Img(box, "Pipe", "ui_pipe_locked", new Vector2(0, 1), new Vector2(pipeX, -(y - 3)), new Vector2(pipeW, 6));

                // Tag giá ui_upgrade_tag_* (9-slice)
                var tag = DefenseHud.Img(box, "PriceTag", "ui_upgrade_tag_avail", new Vector2(0, 1), new Vector2(x + 28, -(y - 14)), new Vector2(76, 28));
                tag.type = Image.Type.Sliced;
                tag.pixelsPerUnitMultiplier = 1.2f;
                tag.raycastTarget = true;
                var btn = tag.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                cell.Price = tag;

                // Medallion lục giác ui_upgrade_node_*
                cell.Ring = DefenseHud.Img(box, "NodeRing", "ui_upgrade_node_avail", new Vector2(0, 1), new Vector2(x - 6, -(y - 23)), new Vector2(46, 46));
                cell.Ring.preserveAspect = true;
                cell.Ring.raycastTarget = true;

                cell.Icon = DefenseHud.Img(cell.Ring.transform, "NodeIcon", nodeIconId, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24, 24), new Vector2(0.5f, 0.5f));
                cell.Icon.preserveAspect = true;

                // Chấm OK khi đã mua
                cell.OkPip = DefenseHud.Img(tag.transform, "OkPip", "ui_pip_ok", new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(14, 14), new Vector2(0, 0.5f));
                cell.OkPip.preserveAspect = true;
                cell.OkPip.enabled = false;

                var price = node.LevelData(tier).costs ?? System.Array.Empty<UpgradeCost>();
                int resIdx = price.Length == 0 ? -1 : System.Array.IndexOf(Resources, price[0].resource);
                if (resIdx >= 0)
                {
                    var oreIc = DefenseHud.Img(tag.transform, "CostOre", OreIcons[resIdx], new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(15, 15), new Vector2(0, 0.5f));
                    oreIc.preserveAspect = true;
                }
                string priceText = string.Join("+", price.Select(c => c.amount)) + (node.LevelData(tier).placeholderPrice ? "*" : "");
                cell.PriceLabel = DefenseHud.Txt(tag.transform, "CostText", priceText, 12, TextPrimary, TextAlignmentOptions.MidlineLeft,
                    new Vector2(0, 0.5f), new Vector2(32, 0), new Vector2(40, 22), new Vector2(0, 0.5f));

                tag.gameObject.AddComponent<UpgradeTreePointer>().Enter = () => selected = cell;
                var pointer = cell.Ring.gameObject.AddComponent<UpgradeTreePointer>();
                pointer.Enter = () => selected = cell;
                pointer.Click = () => { selected = cell; Purchase(); };
                btn.onClick.AddListener(() => { selected = cell; Purchase(); });

                cells.Add(cell);
            }
        }

        private void Refresh()
        {
            foreach (var cell in cells)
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
                cell.Icon.color = locked ? new Color(0.55f, 0.62f, 0.74f, 0.55f) : Color.white;
                cell.OkPip.enabled = owned;

                var costOre = cell.Price.transform.Find("CostOre");
                if (costOre) costOre.gameObject.SetActive(!owned);
                if (owned)
                {
                    cell.PriceLabel.text = "OK";
                    cell.PriceLabel.color = AmberLight;
                }
                else
                {
                    var price = cell.Node.LevelData(cell.Tier).costs ?? System.Array.Empty<UpgradeCost>();
                    cell.PriceLabel.text = string.Join("+", price.Select(c => c.amount)) + (cell.Node.LevelData(cell.Tier).placeholderPrice ? "*" : "");
                    cell.PriceLabel.color = locked ? TextMuted : TextPrimary;
                }
            }

            if (selected == null) { buy.interactable = false; return; }
            var node = selected.Node;
            var target = node.LevelData(selected.Tier);
            int level = shop.Level(node.id);

            detailIcon.sprite = ArtDatabase.GetSprite(MapNodeIcon(node.icon));
            title.text = node.repeatable ? node.displayName : $"{node.displayName} · Cấp {selected.Tier + 1}";
            int catIdx = Mathf.Clamp((int)node.category, 0, Groups.Length - 1);
            categoryBadge.text = Groups[catIdx];
            description.text = node.description;

            string before = level == 0 ? node.baseStat : node.LevelData(level - 1).stat;
            if (node.id == UpgradeTreeIds.Repair && health)
                stats.text = $"Máu căn cứ\n<color=#46D8E6>{health.Current} → {Mathf.Min(health.Maximum, health.Current + health.UpgradeRepairAmount)}</color> / {health.Maximum}";
            else if (node.id == UpgradeTreeIds.BaseHp && health)
                stats.text = $"Máu tối đa\n<color=#46D8E6>{health.Maximum} → {health.Maximum + Mathf.Max(0, selected.Tier + 1 - level) * health.config.baseHealthBonus}</color>";
            else
                stats.text = $"{node.statLabel}\n<color=#46D8E6>{(node.repeatable ? target.stat : $"{before} → {target.stat}")}</color>";

            var reason = !node.repeatable && selected.Tier < level ? "Đã mua" :
                !node.repeatable && selected.Tier > level ? "Cần mua cấp trước" : shop.BlockReason(node);
            status.text = (reason ?? "Sẵn sàng nâng cấp") + (target.placeholderPrice ? "  (* Giá tạm)" : "");
            status.color = reason == null ? Cyan : reason == "Đã mua" ? AmberLight : CrimsonText;
            buy.interactable = reason == null;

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

        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            DefenseHud.Place(rect, new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            return rect;
        }

        private static Image Panel(Transform parent, string name, string artId, float x, float y, float w, float h, float ppuMul)
        {
            var image = DefenseHud.Img(parent, name, artId, new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = ppuMul;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Label(Transform parent, string caption, float x, float y, float w, float h, float size,
            Color color, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var text = DefenseHud.Txt(parent, caption, caption, size, color, align,
                new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            return text;
        }

        private static Button ActionKey(Transform parent, string key, string label, int x, int y, int width, UnityEngine.Events.UnityAction click)
        {
            var wrap = Rect(parent, "Key_" + key, x, y, width, 24);
            var hit = wrap.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            var btn = wrap.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(click);

            float keyW = Mathf.Max(28f, key.Length * 9f + 16f);
            var cap = Panel(wrap, "Cap", "ui_keycap", 0, 0, keyW, 24, 1.8f);
            DefenseHud.Txt(cap.transform, "KeyTxt", key, 11, CyanHi, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(keyW - 6, 20), new Vector2(0.5f, 0.5f));
            Label(wrap, label, keyW + 8, 3, width - keyW - 10, 20, 13, TextPrimary);
            return btn;
        }
    }

    internal sealed class UpgradeTreePointer : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        internal System.Action Enter, Click;
        public void OnPointerEnter(PointerEventData eventData) => Enter?.Invoke();
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Click?.Invoke();
        }
    }
}
