using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Underlab.Art;
using Underlab.Core;
using Underlab.Defense;
using Underlab.Game;

namespace Underlab.UI
{
    /// <summary>
    /// HUD phòng thủ + menu/tạm dừng/thắng/thua — uGUI theo bộ Kim loại HP (UNDERLAB UI Kit).
    /// Cây nâng cấp (phím E ở base) do UpgradeTreeView dựng trong nhóm "Shop".
    /// Giữ nguyên toàn bộ field public và chữ ký Img/Txt/MakeButton/BigButton/Place/Stretch.
    /// Khung tham chiếu 1280x720.
    /// </summary>
    public class DefenseHud : MonoBehaviour
    {
        public GameManager game;
        public BaseHealth baseHealth;
        public ResourceBank bank;
        public DefenseShop shop;
        public Turret turret;

        // Bảng màu bộ UI mới (UNDERLAB_Palette_And_Slices.json)
        internal static readonly Color Cyan = new Color32(70, 216, 230, 255);
        internal static readonly Color CyanHi = new Color32(184, 252, 255, 255);
        internal static readonly Color Amber = new Color32(224, 158, 56, 255);
        internal static readonly Color AmberLight = new Color32(247, 202, 114, 255);
        internal static readonly Color Crimson = new Color32(204, 67, 85, 255);
        internal static readonly Color CrimsonText = new Color32(245, 144, 154, 255);
        internal static readonly Color TextPrimary = new Color32(240, 237, 230, 255);
        internal static readonly Color TextMuted = new Color32(174, 184, 207, 255);
        private static readonly Color Dim = new Color(0.04f, 0.06f, 0.11f, 0.78f);

        private static readonly string[] AmmoIcons = { "icon_ammo_normal", "icon_ammo_acid", "icon_ammo_fire", "icon_ammo_ice" };
        private static readonly string[] AmmoNames = { "Thường", "Axit", "Lửa", "Băng" };
        private static readonly string[] OreIcons = { "icon_ore_iron", "icon_ore_sulfur", "icon_ore_mg", "icon_ore_kcl" };
        private static readonly string[] OreShort = { "Fe", "S", "Mg", "KCl" };

        private RectTransform root, domePanel, ammoBar, hintBar;
        private CanvasGroup ammoInput;
        private Vector2 domeRest, ammoRest, hintRest;
        private float domeProgress, ammoProgress, domeVelocity, ammoVelocity;
        private bool ammoRequested;
        private bool warnedBank;
        private GameObject hudGroup, menuGroup, overlayGroup, shopGroup, bossGroup, hintGroup, defenseWaveGroup;
        private PauseMenuController pauseMenu;
        private TextMeshProUGUI overlaySaveError;
        private TextMeshProUGUI waveText, hpText, hintText, bossText;
        private TextMeshProUGUI defenseWaveTitle, defenseAliveText;
        private TextMeshProUGUI overlayTitle, overlaySubtitle, overlayStatWave, overlayStatHp;
        private Image hpFill, bossFill, crosshair, overlayBg, overlayDock, overlayStatWaveCard, overlayStatHpCard;
        private readonly TextMeshProUGUI[] bankTexts = new TextMeshProUGUI[5];
        private readonly Image[] ammoSlots = new Image[4];
        private readonly TextMeshProUGUI[] ammoCounts = new TextMeshProUGUI[4];
        private readonly TextMeshProUGUI[] ammoLabels = new TextMeshProUGUI[4];

        // =====================================================================

        private void Awake()
        {
            EnsureEventSystem();
            var canvasGo = new GameObject("Defense HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30; // trên MiningHud (10) và WaveAlert (20)
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            root = (RectTransform)canvasGo.transform;

            hudGroup = Group("HUD");
            BuildBasePanel();
            BuildDefenseWaveBanner();
            BuildAmmoBar();
            BuildHint();
            PositionPanels();
            BuildBossBar();
            crosshair = Img(hudGroup.transform, "Crosshair", "ui_crosshair", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42, 42), new Vector2(0.5f, 0.5f));
            crosshair.preserveAspect = true;
            crosshair.raycastTarget = false;

            shopGroup = Group("Shop");
            UpgradeTreeView.Build(shopGroup, shop, bank, baseHealth);

            overlayGroup = Group("Overlay");
            BuildOverlay();
            pauseMenu = PauseMenuController.Build(Group("Pause Menu"), game);

            if (!game.IsGameplayScene)
            {
                menuGroup = Group("Sandbox Menu");
                MainMenu.BuildView(menuGroup.transform, game.StartRun, null);
            }
        }

        private void LateUpdate()
        {
            bool started = game.Started;
            bool ended = game.Phase == GamePhase.Victory || game.Phase == GamePhase.GameOver;
            if (menuGroup) menuGroup.SetActive(!started);
            hudGroup.SetActive(started);
            overlayGroup.SetActive(started && ended);
            pauseMenu.Show(started && game.Paused && !ended);
            shopGroup.SetActive(started && !game.Paused && !ended && shop.Open && shop.Available);

            if (!started)
            {
                var k = Keyboard.current;
                if (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) game.StartRun();
                return;
            }

            RefreshPanelVisibility(ended);
            RefreshBase();
            RefreshDefenseBanner();
            RefreshAmmo();
            RefreshHint(ended);
            RefreshBoss();
            RefreshCrosshair(ended);
            if (overlayGroup.activeSelf) RefreshOverlay();
        }

        // ============================== HUD ==================================

        private void BuildBasePanel()
        {
            // Góc trên trái theo bố cục HTML 03 Phòng thủ — không chồng với MiningHud (dưới trái)
            var panel = Img(hudGroup.transform, "BasePanel", "ui_panel_metal", new Vector2(0, 1), new Vector2(14, -14), new Vector2(364, 108), new Vector2(0, 1));
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1.8f;
            domePanel = panel.rectTransform;
            domeRest = domePanel.anchoredPosition;
            var p = panel.transform;

            var domeIcon = Img(p, "BaseIcon", "icon_up_base_hp", new Vector2(0, 1), new Vector2(14, -10), new Vector2(22, 22));
            domeIcon.preserveAspect = true;
            Txt(p, "Title", "MÁI VÒM", 14, AmberLight, TextAlignmentOptions.MidlineLeft, new Vector2(0, 1), new Vector2(40, -10), new Vector2(110, 22));
            hpText = Txt(p, "HpText", "500 / 500", 14, TextPrimary, TextAlignmentOptions.MidlineRight, new Vector2(1, 1), new Vector2(-94, -10), new Vector2(110, 22), new Vector2(1, 1));
            waveText = Txt(p, "Wave", "W1/10", 13, Cyan, TextAlignmentOptions.MidlineRight, new Vector2(1, 1), new Vector2(-14, -10), new Vector2(74, 22), new Vector2(1, 1));

            waveText.transform.SetParent(hudGroup.transform, false);
            Place(waveText.rectTransform, new Vector2(0, 1), domeRest + new Vector2(domePanel.rect.width - 14, -10),
                new Vector2(74, 22), new Vector2(1, 1));

            // Thanh máu dùng ui_bar_fill_hp có màu sẵn -> Image.color = Color.white
            var frame = Img(p, "HpFrame", "ui_bar_frame", new Vector2(0, 1), new Vector2(14, -36), new Vector2(336, 20));
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.4f;
            hpFill = Img(frame.transform, "HpFill", "ui_bar_fill_hp", new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(328, 12), new Vector2(0, 0.5f));
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.color = Color.white;

            // Dải kho tài nguyên base (5 loại thực có trong ResourceBank)
            var bankStrip = Img(p, "BankStrip", "ui_panel_inset_metal", new Vector2(0, 1), new Vector2(12, -62), new Vector2(340, 34));
            bankStrip.transform.SetParent(hudGroup.transform, false);
            bankStrip.rectTransform.anchoredPosition += domeRest;
            bankStrip.type = Image.Type.Sliced;
            bankStrip.pixelsPerUnitMultiplier = 2.0f;

            float colW = 328f / bankTexts.Length;
            for (int i = 0; i < bankTexts.Length; i++)
            {
                bool water = i == OreIcons.Length;
                float x = 8f + i * colW;
                string iconId = water ? (ArtDatabase.Get("Icon_Water") != null ? "Icon_Water" : "icon_oxygen") : OreIcons[i];
                var ic = Img(bankStrip.transform, water ? "WaterIcon" : iconId, iconId, new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(20, 20), new Vector2(0, 0.5f));
                ic.preserveAspect = true;
                bankTexts[i] = Txt(bankStrip.transform, water ? "Water" : OreShort[i], "0", 14, TextPrimary,
                    TextAlignmentOptions.MidlineLeft, new Vector2(0, 0.5f), new Vector2(x + 23f, 0), new Vector2(colW - 24f, 24), new Vector2(0, 0.5f));
            }
        }

        private void BuildDefenseWaveBanner()
        {
            // Banner cảnh báo kim loại đỏ ở giữa trên trong pha Phòng thủ (HTML 03)
            var panel = Img(hudGroup.transform, "DefenseWaveBanner", "ui_panel_alert_metal", new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(264, 62), new Vector2(0.5f, 1));
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1.8f;
            defenseWaveGroup = panel.gameObject;
            defenseWaveTitle = Txt(panel.transform, "WaveTitle", "WAVE 1 / 10", 18, CrimsonText, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(244, 24), new Vector2(0.5f, 1));
            defenseAliveText = Txt(panel.transform, "AliveText", "Quái còn lại: 0", 13, TextPrimary, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(244, 20), new Vector2(0.5f, 0));
            defenseWaveGroup.SetActive(false);
        }

        private void BuildAmmoBar()
        {
            const float w = 78f, h = 82f, gap = 8f;
            var bar = new GameObject("AmmoBar", typeof(RectTransform));
            bar.transform.SetParent(hudGroup.transform, false);
            Place((RectTransform)bar.transform, new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(4 * w + 3 * gap, h), new Vector2(0.5f, 0));
            ammoBar = (RectTransform)bar.transform;
            ammoRest = ammoBar.anchoredPosition;
            ammoInput = bar.AddComponent<CanvasGroup>();
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                var slot = Img(bar.transform, "Slot" + i, "ui_ammo_slot", new Vector2(0, 0), new Vector2(i * (w + gap), 0), new Vector2(w, h), new Vector2(0, 0));
                slot.raycastTarget = true;
                ammoSlots[i] = slot;
                var btn = slot.gameObject.AddComponent<Button>();
                btn.targetGraphic = slot;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => turret.Select(index));

                var icon = Img(slot.transform, "Icon", AmmoIcons[i], new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(36, 38), new Vector2(0.5f, 0.5f));
                icon.preserveAspect = true;
                icon.raycastTarget = false;

                Txt(slot.transform, "Key", (i + 1).ToString(), 12, AmberLight, TextAlignmentOptions.TopLeft,
                    new Vector2(0, 1), new Vector2(8, -5), new Vector2(18, 16));
                ammoCounts[i] = Txt(slot.transform, "Count", "∞", 13, CyanHi, TextAlignmentOptions.TopRight,
                    new Vector2(1, 1), new Vector2(-8, -5), new Vector2(42, 16), new Vector2(1, 1));
                ammoLabels[i] = Txt(slot.transform, "Name", AmmoNames[i], 11, TextMuted, TextAlignmentOptions.Bottom,
                    new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(w - 10, 16), new Vector2(0.5f, 0));
            }
        }

        private void BuildHint()
        {
            var panel = Img(hudGroup.transform, "Hint", "ui_footer_hint_bar", new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(540, 32), new Vector2(0.5f, 0));
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1.4f;
            panel.raycastTarget = false;
            hintBar = panel.rectTransform;
            hintRest = hintBar.anchoredPosition;
            hintGroup = panel.gameObject;
            hintText = Txt(panel.transform, "Text", "", 13, TextPrimary, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 26), new Vector2(0.5f, 0.5f));
        }

        private void BuildBossBar()
        {
            var panel = Img(hudGroup.transform, "BossBar", "ui_panel_alert_metal", new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(520, 56), new Vector2(0.5f, 1));
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1.8f;
            bossGroup = panel.gameObject;

            bossText = Txt(panel.transform, "Text", "BOSS", 15, CrimsonText, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(496, 22), new Vector2(0.5f, 1));
            var frame = Img(panel.transform, "Frame", "ui_bar_frame", new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(488, 18), new Vector2(0.5f, 0));
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.4f;
            bossFill = Img(frame.transform, "Fill", "ui_bar_fill_hp", new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(480, 10), new Vector2(0, 0.5f));
            bossFill.type = Image.Type.Filled;
            bossFill.fillMethod = Image.FillMethod.Horizontal;
            bossFill.color = Color.white;
        }

        private void RefreshBase()
        {
            int total = game.config.waves.Length;
            waveText.text = $"W{Mathf.Min(game.Wave + 1, total)}/{total}";
            float t = baseHealth.Maximum > 0 ? (float)baseHealth.Current / baseHealth.Maximum : 0f;
            hpFill.fillAmount = t;
            // Thanh ui_bar_fill_hp đã có màu đỏ sẵn, giữ trắng để không nhân màu hai lần
            hpFill.color = Color.white;
            hpText.text = $"{baseHealth.Current} / {baseHealth.Maximum}";
            if (bank == null)
            {
                if (!warnedBank) Debug.LogError("[DefenseHud] Thiếu tham chiếu ResourceBank", this);
                warnedBank = true;
                bank = FindFirstObjectByType<ResourceBank>();
                if (bank == null) return;
            }
            for (int i = 0; i < bankTexts.Length; i++)
            {
                if (bankTexts[i] == null) { if (!warnedBank) Debug.LogError($"[DefenseHud] bankTexts[{i}] null", this); warnedBank = true; continue; }
                bankTexts[i].text = i == OreIcons.Length ? bank.Balance(ResourceType.Water).ToString()
                    : bank.Balance((ResourceType)i).ToString();
            }
        }

        private void RefreshDefenseBanner()
        {
            bool show = game.Phase == GamePhase.Defense && !bossGroup.activeSelf;
            defenseWaveGroup.SetActive(show);
            if (!show) return;
            int total = game.config.waves.Length;
            defenseWaveTitle.text = $"WAVE {Mathf.Min(game.Wave + 1, total)} / {total}";
            int alive = 0;
            if (game.spawner != null && game.spawner.pool != null)
            {
                foreach (var e in game.spawner.pool.Enemies)
                    if (e != null && e.gameObject.activeSelf) alive++;
            }
            defenseAliveText.text = game.spawner != null && game.spawner.Spawning
                ? $"Quái đang xuất hiện ({alive} trên sân)"
                : $"Quái còn lại: {alive}";
        }

        private void RefreshAmmo()
        {
            var normal = ArtDatabase.GetSprite("ui_ammo_slot");
            var selected = ArtDatabase.GetSprite("ui_ammo_slot_selected");
            for (int i = 0; i < 4; i++)
            {
                bool sel = (int)turret.Selected == i;
                ammoSlots[i].sprite = sel ? selected : normal;
                ammoSlots[i].rectTransform.localScale = Vector3.one * (sel ? 1.07f : 1f);
                int n = turret.Ammunition[i];
                ammoCounts[i].text = i == 0 ? "∞" : $"×{n}";
                ammoCounts[i].color = i != 0 && n == 0 ? CrimsonText : sel ? CyanHi : TextPrimary;
                ammoLabels[i].color = sel ? Cyan : TextMuted;
            }
        }

        private void RefreshPanelVisibility(bool ended)
        {
            bool playing = !game.Paused && !ended && !shop.Open && !Underlab.Lab.LabStation.IsOpen;
            bool mounted = playing && turret.IsMounted;
            if (!playing || turret.IsMounted || !shop.AtBase) ammoRequested = false;
            else if (Keyboard.current?.rKey.wasPressedThisFrame == true) ammoRequested = !ammoRequested;

            bool showAmmo = mounted || ammoRequested;
            ammoInput.interactable = ammoInput.blocksRaycasts = showAmmo;
            domeProgress = Slide(domeProgress, mounted, ref domeVelocity);
            ammoProgress = Slide(ammoProgress, showAmmo, ref ammoVelocity);
            PositionPanels();
        }

        private static float Slide(float progress, bool show, ref float velocity)
        {
            float target = show ? 1f : 0f;
            float value = Mathf.SmoothDamp(progress, target, ref velocity, .12f, Mathf.Infinity, Time.unscaledDeltaTime);
            if (Mathf.Abs(target - value) > .001f) return value;
            velocity = 0f;
            return target;
        }

        private void PositionPanels()
        {
            domePanel.anchoredPosition = domeRest + Vector2.left * ((1f - domeProgress) * (domeRest.x + domePanel.rect.width + 8f));
            ammoBar.anchoredPosition = ammoRest + Vector2.down * ((1f - ammoProgress) * (ammoRest.y + ammoBar.rect.height + 8f));
            float aboveAmmo = ammoRest.y + ammoBar.rect.height + 8f;
            hintBar.anchoredPosition = new Vector2(hintRest.x, Mathf.Lerp(hintRest.y, aboveAmmo, ammoProgress));
        }

        private void RefreshHint(bool ended)
        {
            string text = null;
            if (!game.Paused && !ended && !Underlab.Lab.LabStation.IsOpen)
            {
                if (turret.IsMounted) text = "<color=#46D8E6>PHÒNG THỦ</color>  ·  Chuột trái: bắn  ·  1–4: chọn đạn  ·  Q: rời máy tính";
                else if (shop.Available && !shop.Open && game.ShowLabTutorialHint)
                    text = "<color=#F7CA72>HƯỚNG DẪN PHA CHẾ</color>  ·  Bấm <color=#46D8E6>[T]</color> để mở Trạm trộn";
                else if (turret.CanMount) text = "<color=#46D8E6>CHUỘT TRÁI</color> để sử dụng máy tính pháo";
                else if (shop.Available && !shop.Open) text = "<color=#46D8E6>[E]</color> Cây nâng cấp   ·   <color=#46D8E6>[T]</color> Trạm trộn";
            }
            if (!game.Paused && !ended && shop.AtBase && !shop.Open && !turret.IsMounted && !Underlab.Lab.LabStation.IsOpen)
            {
                if (text != null) text += "   ·   ";
                text += ammoRequested ? "<color=#46D8E6>[R]</color> Đóng chọn đạn" : "<color=#46D8E6>[R]</color> Chọn đạn";
            }
            hintGroup.SetActive(text != null);
            if (text != null) hintText.text = text;
        }

        private void RefreshBoss()
        {
            Enemy boss = null;
            foreach (var e in game.spawner.pool.Enemies)
                if (e.gameObject.activeSelf && e.Kind == EnemyKind.Boss) { boss = e; break; }
            bossGroup.SetActive(boss != null);
            if (boss == null) return;
            bossFill.fillAmount = boss.Maximum > 0 ? (float)boss.Health / boss.Maximum : 0f;
            bossText.text = $"BOSS  ·  {boss.Health:0} / {boss.Maximum:0}";
        }

        private void RefreshCrosshair(bool ended)
        {
            bool show = turret.IsMounted && !shop.Open && !game.Paused && !ended && Mouse.current != null;
            crosshair.gameObject.SetActive(show);
            if (!show) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, Mouse.current.position.ReadValue(), null, out var local);
            crosshair.rectTransform.anchoredPosition = local;
        }

        // ========================= OVERLAY (09 Thắng / 10 Thua) ==============

        private void BuildOverlay()
        {
            Stretch(Img(overlayGroup.transform, "Dim", null, Vector2.zero, Vector2.zero, Vector2.zero)).color = Dim;
            overlayBg = Stretch(Img(overlayGroup.transform, "EndArt", null, Vector2.zero, Vector2.zero, Vector2.zero));
            overlayBg.color = new Color(1f, 1f, 1f, 0.85f);

            // Lớp làm tối nhẹ vùng chữ để dễ đọc trên ảnh nền
            var veil = Stretch(Img(overlayGroup.transform, "Veil", null, Vector2.zero, Vector2.zero, Vector2.zero));
            veil.color = new Color(0.05f, 0.07f, 0.13f, 0.42f);

            overlayTitle = Txt(overlayGroup.transform, "Title", "", 54, Cyan, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1), new Vector2(0, -56), new Vector2(920, 66), new Vector2(0.5f, 1));
            overlayTitle.outlineColor = new Color32(14, 20, 34, 255);
            overlayTitle.outlineWidth = 0.24f;
            overlaySubtitle = Txt(overlayGroup.transform, "Subtitle", "", 18, TextPrimary, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1), new Vector2(0, -126), new Vector2(860, 32), new Vector2(0.5f, 1));

            overlayDock = Img(overlayGroup.transform, "Panel", "ui_panel_metal", new Vector2(0.5f, 0), new Vector2(0, 44), new Vector2(540, 212), new Vector2(0.5f, 0));
            overlayDock.type = Image.Type.Sliced;
            overlayDock.pixelsPerUnitMultiplier = 1.5f;

            // Hai ô dữ liệu thật của run hiện tại (không vẽ số giả)
            overlayStatWaveCard = Img(overlayDock.transform, "StatWave", "ui_panel_inset_metal", new Vector2(0, 1), new Vector2(22, -20), new Vector2(238, 76));
            overlayStatWaveCard.type = Image.Type.Sliced;
            overlayStatWaveCard.pixelsPerUnitMultiplier = 1.8f;
            Txt(overlayStatWaveCard.transform, "Label", "WAVE ĐẠT ĐƯỢC", 12, TextMuted, TextAlignmentOptions.Top,
                new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(220, 18), new Vector2(0.5f, 1));
            overlayStatWave = Txt(overlayStatWaveCard.transform, "Value", "1 / 10", 26, Cyan, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(220, 34), new Vector2(0.5f, 0));

            overlayStatHpCard = Img(overlayDock.transform, "StatHp", "ui_panel_inset_metal", new Vector2(1, 1), new Vector2(-22, -20), new Vector2(238, 76), new Vector2(1, 1));
            overlayStatHpCard.type = Image.Type.Sliced;
            overlayStatHpCard.pixelsPerUnitMultiplier = 1.8f;
            Txt(overlayStatHpCard.transform, "Label", "MÁU MÁI VÒM", 12, TextMuted, TextAlignmentOptions.Top,
                new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(220, 18), new Vector2(0.5f, 1));
            overlayStatHp = Txt(overlayStatHpCard.transform, "Value", "500 / 500", 26, Cyan, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(220, 34), new Vector2(0.5f, 0));

            BigButton(overlayDock.transform, game.IsGameplayScene ? "VỀ MENU CHÍNH" : "CHƠI LẠI",
                new Vector2(0, 36), game.Restart, new Vector2(0.5f, 0));
            overlaySaveError = Txt(overlayDock.transform, "SaveError", "", 14, CrimsonText, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(500, 22), new Vector2(0.5f, 0));
        }

        private void RefreshOverlay()
        {
            bool win = game.Phase == GamePhase.Victory, lose = game.Phase == GamePhase.GameOver;
            overlayTitle.text = win ? "CHIẾN THẮNG" : lose ? "THẤT BẠI" : "TẠM DỪNG";
            overlayTitle.color = win ? CyanHi : lose ? CrimsonText : Cyan;
            overlaySubtitle.text = win
                ? "Lò phản ứng đã sống sót qua toàn bộ các đợt tấn công."
                : lose
                    ? "Mái vòm căn cứ đã bị phá hủy."
                    : "";
            overlayDock.sprite = ArtDatabase.GetSprite(lose ? "ui_panel_alert_metal" : "ui_panel_metal");
            var cardSprite = ArtDatabase.GetSprite(lose ? "ui_panel_inset_alert_metal" : "ui_panel_inset_metal");
            overlayStatWaveCard.sprite = cardSprite;
            overlayStatHpCard.sprite = cardSprite;

            int total = game.config.waves.Length;
            int reached = win ? total : Mathf.Min(game.Wave + 1, total);
            overlayStatWave.text = $"{reached} / {total}";
            overlayStatWave.color = lose ? AmberLight : Cyan;
            overlayStatHp.text = $"{baseHealth.Current} / {baseHealth.Maximum}";
            overlayStatHp.color = lose ? CrimsonText : Cyan;

            overlaySaveError.text = game.SaveError;
            var art = win ? ArtDatabase.GetSprite("ui_screen_victory") : lose ? ArtDatabase.GetSprite("ui_screen_gameover") : null;
            overlayBg.sprite = art;
            overlayBg.enabled = art != null;
        }

        // ============================== HELPERS ==============================

        internal static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private GameObject Group(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(root, false);
            Stretch((RectTransform)go.transform);
            return go;
        }

        internal static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0, 1);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        internal static Image Stretch(Image img)
        {
            Stretch(img.rectTransform);
            return img;
        }

        internal static Image Img(Transform parent, string name, string artId, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, anchor, pos, size, pivot);
            var img = go.GetComponent<Image>();
            if (artId != null) img.sprite = ArtDatabase.GetSprite(artId);
            img.raycastTarget = false;
            return img;
        }

        internal static TextMeshProUGUI Txt(Transform parent, string name, string text, float size, Color color,
                                           TextAlignmentOptions align, Vector2 anchor, Vector2 pos, Vector2 box, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, anchor, pos, box, pivot);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.font = GameFonts.MainTMP;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            t.richText = true;
            return t;
        }

        internal static Button MakeButton(Image img)
        {
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var hover = ArtDatabase.GetSprite("ui_button_hover");
            var pressed = ArtDatabase.GetSprite("ui_button_pressed");
            if (hover != null || pressed != null)
            {
                b.transition = Selectable.Transition.SpriteSwap;
                b.spriteState = new SpriteState
                {
                    highlightedSprite = hover,
                    selectedSprite = hover,
                    pressedSprite = pressed
                };
            }
            else
            {
                var c = b.colors;
                c.normalColor = Color.white;
                c.highlightedColor = new Color(1.12f, 1.12f, 1.12f);
                c.pressedColor = new Color(0.8f, 0.85f, 0.9f);
                c.disabledColor = new Color(0.45f, 0.45f, 0.5f, 0.8f);
                c.colorMultiplier = 1.1f;
                b.colors = c;
            }
            return b;
        }

        internal static Button BigButton(Transform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick, Vector2? anchor = null)
        {
            var a = anchor ?? new Vector2(0.5f, 0);
            var img = Img(parent, label, "ui_button", a, pos, new Vector2(260, 58), new Vector2(0.5f, 0));
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1.6f;
            var b = MakeButton(img);
            b.onClick.AddListener(onClick);
            Txt(img.transform, "Label", label, 20, TextPrimary, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(246, 52), new Vector2(0.5f, 0.5f));
            return b;
        }
    }
}
