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
    public sealed class UpgradeTreeView : MonoBehaviour
    {
        private const string Art = "ui_upg_";
        private static readonly Color Gold = new Color32(255, 202, 88, 255);
        private static readonly Color Pink = new Color32(255, 177, 211, 255);
        private static readonly string[] Groups = { "PLAYER", "CĂN CỨ", "TẤN CÔNG · PHÁO", "HỖ TRỢ" };
        private static readonly string[] Roots = { "miner", "dome", "turret", "module" };
        private static readonly ResourceType[] Resources = { ResourceType.Iron, ResourceType.Sulfur, ResourceType.Magnesium, ResourceType.KCl, ResourceType.Water };
        private static readonly string[] OreNames = { "Sắt", "Lưu huỳnh", "Magiê", "Kali clorua", "Nước" };
        private static readonly string[] OreIcons = { "resource_iron", "icon_ore_sulfur", "resource_mg", "resource_kcl", "resource_water" };

        private sealed class Cell
        {
            public UpgradeNode Node;
            public int Tier;
            public Image Ring, Icon, Price, Selection, Path;
        }

        private readonly List<Cell> cells = new();
        private readonly TMP_Text[] balances = new TMP_Text[5], costs = new TMP_Text[5];
        private DefenseShop shop;
        private ResourceBank bank;
        private BaseHealth health;
        private RectTransform design;
        private TMP_Text title, description, stats, status;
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
            design.localScale = Vector3.one * Mathf.Min(size.x / 960, size.y / 540);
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

        private void BuildLayout()
        {
            var backdrop = DefenseHud.Stretch(DefenseHud.Img(transform, "Backdrop", null, Vector2.one * .5f, Vector2.zero, Vector2.zero));
            backdrop.color = new Color32(33, 21, 59, 255);
            backdrop.raycastTarget = true;
            design = Rect(transform, "Upgrade Tree", 0, 0, 960, 540);
            design.anchorMin = design.anchorMax = design.pivot = Vector2.one * .5f;
            design.anchoredPosition = Vector2.zero;
            Sprite(design, "background", 0, 0, 960, 540);
            Sprite(design, "header", 0, 0, 960, 59);
            Sprite(design, "title_mark", 22, 16, 24, 26);
            Label(design, "CÂY NÂNG CẤP", 56, 10, 410, 35, 29, Gold);
            Legend("owned", "Đã mua", 650);
            Legend("available", "Khả dụng", 745);
            Legend("locked", "Đang khóa", 844);
            Sprite(design, "details", 20, 70, 224, 220);
            title = Label(design, "", 34, 85, 195, 31, 20, Gold);
            description = Label(design, "", 34, 119, 195, 77, 13, Color.white);
            stats = Label(design, "", 34, 195, 195, 45, 14, Gold);
            status = Label(design, "", 34, 246, 195, 34, 12, Pink);

            Sprite(design, "inventory", 20, 300, 224, 190);
            Label(design, "KHO TÀI NGUYÊN", 34, 309, 190, 22, 15, Pink);
            Label(design, "Hiện có      Tốn", 137, 335, 96, 18, 11, Pink);
            for (int i = 0; i < Resources.Length; i++)
            {
                int y = 356 + i * 24;
                Sprite(design, "inventory_row", 32, y, 200, 22);
                Sprite(design, OreIcons[i], 36, y + 2, 18, 18);
                Label(design, OreNames[i], 58, y + 2, 85, 19, 12, Color.white);
                balances[i] = Label(design, "", 152, y + 2, 38, 19, 12, Color.white);
                costs[i] = Label(design, "", 204, y + 2, 28, 19, 12, Gold);
            }

            var scrollRoot = Rect(design, "Scroll", 255, 69, 693, 423);
            var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            var viewport = Rect(scrollRoot, "Viewport", 0, 0, 675, 423);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect(viewport, "Groups", 0, 0, 675, 0);
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32;
            var track = Sprite(scrollRoot, "scroll_track", 681, 11, 10, 399);
            track.raycastTarget = true;
            var thumb = Sprite(track.transform, "scroll_thumb", 2, 0, 6, 0);
            thumb.rectTransform.anchorMin = Vector2.zero;
            thumb.rectTransform.anchorMax = Vector2.one;
            thumb.rectTransform.offsetMin = new Vector2(2, 0);
            thumb.rectTransform.offsetMax = new Vector2(-2, 0);
            thumb.raycastTarget = true;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = thumb.rectTransform;
            bar.targetGraphic = thumb;
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;
            Sprite(scrollRoot, "scroll_up", 681, 1, 10, 8);
            Sprite(scrollRoot, "scroll_down", 681, 412, 10, 8);

            int top = 0;
            for (int i = 0; i < Groups.Length; i++)
            {
                var rows = shop.Tree.nodes.Where(n => n != null && (int)n.category == i && n.levels is { Length: > 0 }).ToArray();
                int rowHeight = 47, height = 49 + rows.Length * rowHeight;
                var box = Sprite(content, "category", 1, top, 671, height).transform;
                Label(box, Groups[i], 15, 7, 310, 24, 16, Pink);
                int center = 64 + (rows.Length - 1) * rowHeight / 2;
                Sprite(box, "root", 13, center - 25, 51, 51);
                Sprite(box, $"root_icon_{Roots[i]}", 21, center - 17, 35, 35);
                Sprite(box, "connector_vertical", 65, center, 18, 2);
                if (rows.Length > 1) Sprite(box, "connector_vertical", 81, 64, 3, (rows.Length - 1) * rowHeight);
                for (int row = 0; row < rows.Length; row++) BuildRow(box, rows[row], 64 + row * rowHeight);
                top += height + 10;
            }
            content.sizeDelta = new Vector2(675, top);
            scroll.verticalNormalizedPosition = 1;
            Sprite(design, "footer", 0, 498, 960, 42);
            Action(design, "Q   Đóng", 22, 507, 97, () => shop.Open = false);
            buy = Action(design, "Space / Click   Mua", 129, 507, 170, Purchase);
        }

        private void Legend(string state, string caption, int x)
        {
            Sprite(design, $"node_{state}", x, 17, 16, 16);
            Label(design, caption, x + 22, 16, 77, 22, 13, Pink);
        }

        private void BuildRow(Transform box, UpgradeNode node, int y)
        {
            Sprite(box, "connector_joint", 80, y - 2, 5, 5);
            Label(box, node.displayName, 92, y - 20, 112, 22, 12, Color.white);
            for (int tier = 0; tier < node.NodeCount; tier++)
            {
                int x = 190 + 117 * tier;
                var cell = new Cell { Node = node, Tier = tier };
                cell.Path = Sprite(box, "connector_dim", tier == 0 ? 85 : x - 16, y, tier == 0 ? 105 : 16, 3);
                cell.Path.type = Image.Type.Tiled;
                cell.Path.pixelsPerUnitMultiplier = 2;
                cell.Selection = Sprite(box, "selection", x - 5, y - 22, 106, 44);
                var hit = Sprite(box, "price_available", x + 18, y - 13, 80, 27);
                var button = hit.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                hit.raycastTarget = true;
                cell.Price = hit;
                cell.Ring = Sprite(box, "node_available", x, y - 19, 39, 39);
                cell.Ring.raycastTarget = true;
                cell.Icon = Sprite(box, $"icon_{node.icon}_{tier + 1}", x + 7, y - 12, 24, 24);
                hit.gameObject.AddComponent<UpgradeTreePointer>().Enter = () => selected = cell;
                var pointer = cell.Ring.gameObject.AddComponent<UpgradeTreePointer>();
                pointer.Enter = () => selected = cell;
                pointer.Click = () => { selected = cell; Purchase(); };
                button.onClick.AddListener(() => { selected = cell; Purchase(); });
                var price = node.LevelData(tier).costs ?? System.Array.Empty<UpgradeCost>();
                int index = price.Length == 0 ? -1 : System.Array.IndexOf(Resources, price[0].resource);
                if (index >= 0)
                    Sprite(box, OreIcons[index], x + 37, y - 8, 16, 16);
                Label(box, string.Join("+", price.Select(c => c.amount)) + (node.LevelData(tier).placeholderPrice ? "*" : ""), x + 57, y - 9, 39, 20, 12, Color.white);
                if (node.repeatable) Sprite(box, "repeat", x + 80, y - 4, 14, 9);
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
                cell.Selection.enabled = cell == selected;
                cell.Ring.sprite = ArtDatabase.GetSprite(Art + (owned ? "node_owned" : locked ? "node_locked" : "node_available"));
                cell.Price.sprite = ArtDatabase.GetSprite(Art + (locked ? "price_locked" : "price_available"));
                cell.Path.sprite = ArtDatabase.GetSprite(Art + (locked ? "connector_dim" : "connector_lit"));
                cell.Icon.sprite = ArtDatabase.GetSprite($"{Art}icon_{cell.Node.icon}_{cell.Tier + 1}{(locked ? "_locked" : "")}");
            }
            if (selected == null) { buy.interactable = false; return; }
            var node = selected.Node;
            var target = node.LevelData(selected.Tier);
            int level = shop.Level(node.id);
            title.text = node.repeatable ? node.displayName : $"{node.displayName} · {selected.Tier + 1}";
            description.text = node.description;
            string before = level == 0 ? node.baseStat : node.LevelData(level - 1).stat;
            if (node.id == UpgradeTreeIds.Repair && health)
                stats.text = $"Máu căn cứ\n{health.Current} → {Mathf.Min(health.Maximum, health.Current + health.UpgradeRepairAmount)} / {health.Maximum}";
            else if (node.id == UpgradeTreeIds.BaseHp && health)
                stats.text = $"Máu tối đa\n{health.Maximum} → {health.Maximum + Mathf.Max(0, selected.Tier + 1 - level) * health.config.baseHealthBonus}";
            else stats.text = $"{node.statLabel}\n{(node.repeatable ? target.stat : $"{before} → {target.stat}")}";
            var reason = !node.repeatable && selected.Tier < level ? "Đã mua" :
                !node.repeatable && selected.Tier > level ? "Cần mua cấp trước" : shop.BlockReason(node);
            status.text = (reason ?? "Có thể mua") + (target.placeholderPrice ? "\n* Giá tạm" : "");
            buy.interactable = reason == null;
            for (int i = 0; i < Resources.Length; i++)
            {
                int amount = 0;
                if (target.costs != null)
                    foreach (var cost in target.costs)
                        if (cost.resource == Resources[i]) amount += cost.amount;
                balances[i].text = bank ? bank.Balance(Resources[i]).ToString() : "—";
                costs[i].text = amount > 0 ? amount.ToString() : "—";
            }
        }

        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            DefenseHud.Place(rect, new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            return rect;
        }

        private static Image Sprite(Transform parent, string id, float x, float y, float w, float h)
        {
            string key = id.StartsWith("icon_ore_") ? id : Art + id;
            var image = DefenseHud.Img(parent, id, key, new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            image.raycastTarget = false;
            if (image.sprite && image.sprite.border != Vector4.zero) { image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = 2; }
            return image;
        }

        private static TMP_Text Label(Transform parent, string caption, float x, float y, float w, float h, float size, Color color)
        {
            var text = DefenseHud.Txt(parent, caption, caption, size, color, TextAlignmentOptions.TopLeft,
                new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            return text;
        }

        private static Button Action(Transform parent, string text, int x, int y, int width, UnityEngine.Events.UnityAction click)
        {
            var image = Sprite(parent, "keycap", x, y, width, 26);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(click);
            Label(image.transform, text, 9, 4, width - 14, 20, 13, Gold);
            return button;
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
