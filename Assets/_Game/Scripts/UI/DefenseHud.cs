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
    /// Cây nâng cấp trong prefab liên kết với cấu hình của shop theo id.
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

        [SerializeField] private RectTransform root, domePanel, ammoBar, hintBar;
        [SerializeField] private CanvasGroup ammoInput;
        [SerializeField, Min(0), Tooltip("Khoảng hạ dòng hướng dẫn khi ẩn đạn. Vị trí trong prefab là lúc hiện đạn.")]
        private float hintLift = 80f;
        private Vector2 domeRest, ammoRest, hintRest;
        private float domeProgress, ammoProgress, domeVelocity, ammoVelocity;
        private GameObject menuGroup;
        [SerializeField] private UpgradeTreeView upgradeTree;
        [SerializeField] private Button restartButton;
        [SerializeField] private TextMeshProUGUI restartLabel;
        [SerializeField] private TextMeshProUGUI damageText, autoText;
        [SerializeField] private Button[] ammoButtons = new Button[4];

        [SerializeField] private GameObject hudGroup, overlayGroup, shopGroup, bossGroup, hintGroup, defenseWaveGroup;
        [SerializeField] private PauseMenuController pauseMenu;
        [SerializeField] private TextMeshProUGUI overlaySaveError;
        [SerializeField] private TextMeshProUGUI waveText, hpText, hintText, bossText;
        [SerializeField] private TextMeshProUGUI defenseWaveTitle, defenseAliveText;
        [SerializeField] private TextMeshProUGUI overlayTitle, overlaySubtitle, overlayStatWave, overlayStatHp;
        [SerializeField] private Image hpFill, bossFill, crosshair, overlayBg, overlayDock, overlayStatWaveCard, overlayStatHpCard;
        [SerializeField] private Image[] ammoSlots = new Image[4];
        [SerializeField] private TextMeshProUGUI[] ammoCounts = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI[] ammoLabels = new TextMeshProUGUI[4];

        // =====================================================================

        private readonly Vector3[] ammoScales = new Vector3[4];
        private readonly Color[] countColors = new Color[4], labelColors = new Color[4];
        private Color autoLockedColor;

        private void Awake()
        {
            if (!HudBindings.Validate(this)) { enabled = false; return; }
            if (ammoButtons.Length != 4 || ammoSlots.Length != 4 || ammoCounts.Length != 4 || ammoLabels.Length != 4)
            {
                Debug.LogError("[DefenseHud] ammoButtons, ammoSlots, ammoCounts và ammoLabels cần đủ 4 phần tử.", this);
                enabled = false;
                return;
            }
            EnsureEventSystem();
            domeRest = domePanel.anchoredPosition;
            ammoRest = ammoBar.anchoredPosition;
            hintRest = hintBar.anchoredPosition;
            autoLockedColor = autoText.color;
            PositionPanels();
            ammoInput.interactable = ammoInput.blocksRaycasts = false;
            for (int i = 0; i < ammoButtons.Length; i++)
            {
                int index = i;
                ammoScales[i] = ammoSlots[i].rectTransform.localScale;
                slotColors[i] = ammoSlots[i].color;
                countColors[i] = ammoCounts[i].color;
                labelColors[i] = ammoLabels[i].color;
                ammoButtons[i].onClick.AddListener(() => turret.Select(index));
            }
            restartButton.onClick.AddListener(game.Restart);
            upgradeTree.Initialize(shop, bank, baseHealth);
            pauseMenu.Initialize(game);
            if (!game.IsGameplayScene)
            {
                restartLabel.text = "CHƠI LẠI";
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
            bool shopOpen = shop && shop.Open && shop.Available;
            shopGroup.SetActive(!Boss2Events.InCinematic && started && !game.Paused && !ended && shopOpen);
            RefreshCrosshair(started, ended, shopOpen);

            if (!started)
            {
                var k = Keyboard.current;
                if (!game.EntryInProgress && k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame))
                    game.StartRun();
                return;
            }

            RefreshPanelVisibility(ended);
            RefreshBase();
            RefreshDefenseBanner();
            RefreshAmmo();
            RefreshHint(ended);
            RefreshBoss();
            RefreshFinalWaveFx();
            if (overlayGroup.activeSelf) RefreshOverlay();
        }

        // ============================== HUD ==================================

        private void RefreshBase()
        {
            int total = game.config.waves.Length;
            waveText.text = $"W{Mathf.Min(game.Wave + 1, total)}/{total}";
            float t = baseHealth.Maximum > 0 ? (float)baseHealth.Current / baseHealth.Maximum : 0f;
            hpFill.fillAmount = t;
            hpText.text = $"{baseHealth.Current} / {baseHealth.Maximum}";
            damageText.text = turret.SelectedDamage.ToString("0.##");
            bool automatic = turret.AutoFire;
            autoText.text = turret.AutoFireLocked ? "TẮT" : Boss2Events.InCinematic ? "TẠM DỪNG" : automatic ? "CÓ" : "CHƯA MỞ";
            autoText.color = automatic ? Cyan : autoLockedColor;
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
                ammoSlots[i].rectTransform.localScale = ammoScales[i] * (sel ? 1.07f : 1f);
                int n = turret.Ammunition[i];
                ammoCounts[i].text = i == 0 ? "∞" : $"×{n}";
                ammoCounts[i].color = i != 0 && n == 0 ? CrimsonText : sel ? CyanHi : countColors[i];
                ammoLabels[i].color = sel ? Cyan : labelColors[i];
            }
        }

        private void RefreshPanelVisibility(bool ended)
        {
            bool playing = !Boss2Events.InCinematic && !game.Paused && !ended && !shop.Open && !Underlab.Lab.LabStation.IsOpen;
            bool mounted = turret.IsMounted;
            ammoInput.interactable = ammoInput.blocksRaycasts = playing;
            domeProgress = Slide(domeProgress, mounted || (playing && turret.AutoFireLocked), ref domeVelocity);
            ammoProgress = Slide(ammoProgress, playing, ref ammoVelocity);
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
            hintBar.anchoredPosition = hintRest + Vector2.down * ((1f - ammoProgress) * hintLift);
        }

        private void RefreshHint(bool ended)
        {
            if (Boss2Events.InCinematic) { hintGroup.SetActive(false); return; }
            string text = null;
            if (!game.Paused && !ended && !Underlab.Lab.LabStation.IsOpen)
            {
                if (turret.IsMounted) text = "<color=#46D8E6>PHÒNG THỦ</color>  ·  Chuột trái: bắn  ·  1–4: chọn đạn  ·  Q: rời máy tính";
                else if (shop.Available && !shop.Open && game.ShowLabTutorialHint)
                    text = "<color=#F7CA72>HƯỚNG DẪN PHA CHẾ</color>  ·  Bấm <color=#46D8E6>[T]</color> để mở Trạm trộn";
                else if (turret.CanMount) text = "<color=#46D8E6>CHUỘT TRÁI</color> để sử dụng máy tính pháo";
                else if (shop.Available && !shop.Open) text = "<color=#46D8E6>[E]</color> Cây nâng cấp   ·   <color=#46D8E6>[T]</color> Trạm trộn";
            }
            hintGroup.SetActive(text != null);
            if (text != null) hintText.text = text;
        }

        private void RefreshBoss()
        {
            // Thanh máu lớn dành cho Boss 2; mini boss (Kind Boss) dùng thanh nhỏ trên đầu.
            // Không có finalWave (Main_Scene_v1): dòng Boss là Boss1 => dùng thanh lớn như cũ.
            bool boss1 = !game.spawner.finalWave;
            Enemy boss = null;
            foreach (var e in game.spawner.pool.Enemies)
                if (e.gameObject.activeSelf && e.Health > 0f &&
                    (e.Kind == EnemyKind.Boss2 || boss1 && e.Kind == EnemyKind.Boss)) { boss = e; break; }
            bossGroup.SetActive(boss != null);
            if (boss == null) return;
            if (!bossMarkersBuilt) BuildBossMarkers();
            bossFill.fillAmount = boss.Maximum > 0 ? (float)boss.Health / boss.Maximum : 0f;
            bossText.text = $"BOSS  ·  {boss.Health:0} / {boss.Maximum:0}";
        }

        // ========================= WAVE CUỐI =================================

        private const float AmmoFlashSeconds = 1.4f, FloatSeconds = 1.6f;
        private static readonly float[] BossMarks = { .5f, .25f };
        private bool bossMarkersBuilt;
        private float ammoFlashUntil, bossAlertStart, bossAlertUntil;
        private GameObject bossAlert;
        private RectTransform bossAlertPanel;
        private TextMeshProUGUI alertTitle, alertSubtitle;
        private bool wasLocked;
        private readonly Color[] slotColors = new Color[4];
        private readonly System.Collections.Generic.List<(TextMeshProUGUI text, RectTransform anchor, Vector2 offset, float born)> floaters =
            new System.Collections.Generic.List<(TextMeshProUGUI, RectTransform, Vector2, float)>();

        private void OnEnable()
        {
            FinalWaveEvents.MiniBossRewarded += OnMiniBossRewarded;
            FinalWaveEvents.BossIncoming += OnBossIncoming;
        }

        private void OnDisable()
        {
            FinalWaveEvents.MiniBossRewarded -= OnMiniBossRewarded;
            FinalWaveEvents.BossIncoming -= OnBossIncoming;
            if (crosshair) crosshair.gameObject.SetActive(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // Vạch mốc 50% và 25% trên thanh máu lớn (con của bossFill nên vẽ đè lên ruột).
        private void BuildBossMarkers()
        {
            bossMarkersBuilt = true;
            foreach (float mark in BossMarks)
            {
                var img = Img(bossFill.rectTransform, $"Mark {mark:P0}", null, Vector2.zero, Vector2.zero, Vector2.zero);
                var rt = img.rectTransform;
                rt.anchorMin = new Vector2(mark, 0f);
                rt.anchorMax = new Vector2(mark, 1f);
                rt.pivot = new Vector2(.5f, .5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(3f, 4f);
                img.color = new Color(TextPrimary.r, TextPrimary.g, TextPrimary.b, .85f);
            }
        }

        private void OnMiniBossRewarded(int healed, int ammo)
        {
            if (ammo > 0)
            {
                ammoFlashUntil = Time.unscaledTime + AmmoFlashSeconds;
                for (int i = 1; i < ammoSlots.Length; i++)
                    Float(ammoSlots[i].rectTransform, $"+{ammo}", AmberLight, new Vector2(0f, 46f));
            }
            if (healed > 0) Float(hpFill.rectTransform, $"+{healed}", Cyan, new Vector2(0f, 28f));
        }

        private void OnBossIncoming(float seconds) => ShowBossAlert(seconds, false);

        private void ShowBossAlert(float seconds, bool waveStart)
        {
            if (!bossAlert) BuildBossAlert();
            alertTitle.text = waveStart ? "WAVE BOSS" : "BOSS";
            alertTitle.fontSize = waveStart ? 52 : 64;
            alertSubtitle.text = waveStart ? "VỀ BASE TỰ PHÒNG THỦ" : "Mối nguy lớn đang tiến tới căn cứ!";
            alertSubtitle.fontSize = waveStart ? 24 : 18;
            bossAlertStart = Time.unscaledTime;
            bossAlertUntil = bossAlertStart + Mathf.Max(.5f, seconds);
            bossAlert.SetActive(true);
        }

        private void BuildBossAlert()
        {
            bossAlert = Group("Boss Alert");
            var panel = Img(bossAlert.transform, "Panel", "ui_panel_alert_metal", new Vector2(.5f, .5f), new Vector2(0f, 150f),
                new Vector2(420f, 120f), new Vector2(.5f, .5f));
            panel.type = Image.Type.Sliced;
            bossAlertPanel = panel.rectTransform;
            alertTitle = Txt(panel.transform, "Title", "BOSS", 64, CrimsonText, TextAlignmentOptions.Center, new Vector2(.5f, .5f),
                new Vector2(0f, 12f), new Vector2(400f, 76f), new Vector2(.5f, .5f));
            alertSubtitle = Txt(panel.transform, "Subtitle", "Mối nguy lớn đang tiến tới căn cứ!", 18, AmberLight, TextAlignmentOptions.Center,
                new Vector2(.5f, .5f), new Vector2(0f, -36f), new Vector2(400f, 28f), new Vector2(.5f, .5f));
            bossAlert.SetActive(false);
        }

        private void Float(RectTransform anchor, string text, Color color, Vector2 offset)
        {
            var t = Txt(root, "Reward", text, 24, color, TextAlignmentOptions.Center, new Vector2(.5f, .5f), Vector2.zero,
                new Vector2(120f, 32f), new Vector2(.5f, .5f));
            floaters.Add((t, anchor, offset, Time.unscaledTime));
            PlaceFloater(t, anchor, offset, 0f);
        }

        // Bám theo tâm ô (thanh đạn có thể đang trượt ra), bay lên và mờ dần.
        private void PlaceFloater(TextMeshProUGUI text, RectTransform anchor, Vector2 offset, float p)
        {
            Vector2 local = root.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center));
            text.rectTransform.anchoredPosition = local - root.rect.center + offset + Vector2.up * (40f * p);
            var c = text.color;
            c.a = 1f - p * p;
            text.color = c;
        }

        private void RefreshFinalWaveFx()
        {
            float now = Time.unscaledTime;
            // Ô đạn Axit/Lửa/Băng lóe sáng theo nhịp khi vừa nhận thưởng.
            if (now < ammoFlashUntil)
            {
                float k = (ammoFlashUntil - now) / AmmoFlashSeconds;
                float pulse = .5f + .5f * Mathf.Sin(now * 18f);
                for (int i = 1; i < ammoSlots.Length; i++)
                {
                    ammoSlots[i].color = Color.Lerp(slotColors[i], AmberLight * 1.4f, k * pulse);
                    ammoSlots[i].rectTransform.localScale *= 1f + .12f * k * pulse;
                }
            }
            else for (int i = 1; i < ammoSlots.Length; i++) ammoSlots[i].color = slotColors[i];

            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                var (text, anchor, offset, born) = floaters[i];
                float p = (now - born) / FloatSeconds;
                if (!text || !anchor || p >= 1f)
                {
                    if (text) Destroy(text.gameObject);
                    floaters.RemoveAt(i);
                    continue;
                }
                PlaceFloater(text, anchor, offset, p);
            }

            bool locked = turret.AutoFireLocked;
            if (locked && !wasLocked) ShowBossAlert(game.spawner.pool.config.bossWaveAlertSeconds, true);
            wasLocked = locked;
            if (bossAlert && bossAlert.activeSelf)
            {
                if (!locked || now >= bossAlertUntil) bossAlert.SetActive(false);
                else
                {
                    float age = now - bossAlertStart;
                    float pop = age < .2f ? Mathf.Lerp(1.4f, 1f, age / .2f) : 1f + .04f * Mathf.Sin(age * 10f);
                    bossAlertPanel.localScale = Vector3.one * pop;
                }
            }
        }

        private void RefreshCrosshair(bool started, bool ended, bool shopOpen)
        {
            bool cinematic = Boss2Events.InCinematic;
            // Demo needs the system cursor for the wave and boss test buttons.
            bool showCursor = gameObject.scene.name == "Demo_Scene" || !started ||
                game.Paused || ended || shopOpen || Underlab.Lab.LabStation.IsOpen;

            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (Cursor.visible != showCursor) Cursor.visible = showCursor;

            bool show = !showCursor && !cinematic && turret && turret.IsMounted && Mouse.current != null;
            crosshair.gameObject.SetActive(show);
            if (!show) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, Mouse.current.position.ReadValue(), null, out var local);
            crosshair.rectTransform.anchoredPosition = local;
        }

        // ========================= OVERLAY (09 Thắng / 10 Thua) ==============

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
