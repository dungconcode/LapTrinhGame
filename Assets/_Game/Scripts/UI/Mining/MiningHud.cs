using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Underlab.Art;
using Underlab.Core;
using Underlab.Mining;

namespace Underlab.UI
{
    /// <summary>
    /// HUD phần đào theo bộ Kim loại HP (HTML 02 · Đào quặng).
    ///  Giữa trên: thẻ đồng hồ wave tròn + đếm ngược
    ///  Phải: thước đo độ sâu dọc + nhiệt độ lòng đất
    ///  Dưới trái: kho quặng đang mang + thẻ sinh tồn (Oxy, Máu, Tải trọng) + cảnh báo oxy nổi
    ///  Toàn màn hình: viền ngạt thở khi thiếu oxy
    /// Không trùng vị trí với BasePanel của DefenseHud (góc trên trái).
    /// </summary>
    public class MiningHud : MonoBehaviour
    {
        [SerializeField] private Carrier carrier;
        [SerializeField] private OreDropper dropper;
        [SerializeField] private Color loadLow = new Color(0.35f, 0.9f, 0.5f);
        [SerializeField] private Color loadMid = new Color(1f, 0.75f, 0.25f);
        [SerializeField] private Color loadHigh = new Color(1f, 0.35f, 0.25f);

        private static readonly Color Cyan = new Color32(70, 216, 230, 255);
        private static readonly Color CyanHi = new Color32(184, 252, 255, 255);
        private static readonly Color Amber = new Color32(224, 158, 56, 255);
        private static readonly Color AmberLight = new Color32(247, 202, 114, 255);
        private static readonly Color CrimsonText = new Color32(245, 144, 154, 255);
        private static readonly Color TextPrimary = new Color32(240, 237, 230, 255);
        private static readonly Color TextMuted = new Color32(174, 184, 207, 255);

        private GameObject timerCard;
        private Image loadFill, timerFill, oxyFill, oxyIcon, hpFill, lowOxyOverlay;
        private RectTransform depthMarker;
        private GameObject oxyWarningToast;
        private TextMeshProUGUI loadText, timerText, phaseLabel, waveText, depthText;
        private TextMeshProUGUI oxyText, hpText, tempText, oxyWarningText;
        private PlayerVitals vitals;
        private readonly TextMeshProUGUI[] oreTexts = new TextMeshProUGUI[5];
        private readonly Image[] oreIcons = new Image[5];
        private readonly Image[] oreCells = new Image[5];
        private float countdownMax = 60f;
        private bool warning;
        private int waveIndex = 1, nextWave = 1;

        private void Awake()
        {
            if (carrier != null) vitals = carrier.GetComponent<PlayerVitals>();
            BuildUi();
        }

        private void Update() => RefreshVitals();

        private void OnEnable()
        {
            GameEvents.CarryWeightChanged += OnWeight;
            GameEvents.DepthChanged += OnDepth;
            GameEvents.WaveCountdown += OnCountdown;
            GameEvents.WaveWarning += OnWarning;
            GameEvents.PhaseChanged += OnPhase;
            GameEvents.WaveStarted += OnWaveStarted;
            GameEvents.WaveCleared += OnWaveCleared;
            if (carrier != null) carrier.Changed += RefreshOres;
            if (dropper != null) dropper.SelectedChanged += OnSelected;
        }

        private void OnDisable()
        {
            GameEvents.CarryWeightChanged -= OnWeight;
            GameEvents.DepthChanged -= OnDepth;
            GameEvents.WaveCountdown -= OnCountdown;
            GameEvents.WaveWarning -= OnWarning;
            GameEvents.PhaseChanged -= OnPhase;
            GameEvents.WaveStarted -= OnWaveStarted;
            GameEvents.WaveCleared -= OnWaveCleared;
            if (carrier != null) carrier.Changed -= RefreshOres;
            if (dropper != null) dropper.SelectedChanged -= OnSelected;
        }

        /// <summary>Làm nổi ô loại quặng đang chọn để vứt.</summary>
        private void OnSelected(ResourceType? sel)
        {
            for (int i = 0; i < oreIcons.Length; i++)
            {
                bool on = sel.HasValue && (int)sel.Value == i;
                oreIcons[i].rectTransform.localScale = Vector3.one * (on ? 1.2f : 1f);
                oreIcons[i].color = sel.HasValue && !on ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
                oreTexts[i].color = on ? AmberLight : TextPrimary;
                if (oreCells[i] != null)
                    oreCells[i].color = on ? new Color(1f, 0.92f, 0.72f, 1f) : Color.white;
            }
        }

        // ---------------- Event ----------------

        private void OnWeight(float cur, float max)
        {
            float t = max > 0 ? Mathf.Clamp01(cur / max) : 1f;
            loadFill.fillAmount = t;
            // Thanh ui_bar_fill_weight đã có màu hổ phách phân đốt sẵn -> để Color.white
            loadFill.color = Color.white;
            loadText.text = $"{cur:0.#} / {max:0.#}";
            loadText.color = t >= 0.85f ? CrimsonText : t >= 0.6f ? AmberLight : TextPrimary;
        }

        private void OnDepth(int d)
        {
            depthText.text = d <= 0 ? "0 m" : $"{d} m";
            if (depthMarker != null)
            {
                float norm = Mathf.Clamp01(d / 100f);
                depthMarker.anchorMin = new Vector2(0.5f, 1f - norm);
                depthMarker.anchorMax = new Vector2(0.5f, 1f - norm);
                depthMarker.anchoredPosition = Vector2.zero;
            }
        }

        private void OnCountdown(float s)
        {
            if (s > countdownMax) countdownMax = s;
            timerFill.fillAmount = countdownMax > 0 ? s / countdownMax : 0f;
            int sec = Mathf.CeilToInt(Mathf.Max(0f, s));
            timerText.text = sec >= 60 ? $"{sec / 60}:{sec % 60:00}" : $"{sec}s";
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
            timerText.color = warning ? Color.Lerp(AmberLight, CrimsonText, pulse) : CyanHi;
            // ui_wave_timer_fill đã có màu cyan sẵn -> trắng khi bình thường, ánh đỏ nhẹ khi cảnh báo
            timerFill.color = warning ? Color.Lerp(Color.white, loadHigh, 0.6f + 0.4f * pulse) : Color.white;
            waveText.text = $"Wave {nextWave} tới sau <color=#F7CA72>{sec}s</color>";
        }

        private void OnWarning(int wave) => warning = true;

        private void OnWaveStarted(int wave) => waveIndex = wave;
        private void OnWaveCleared(int wave) => nextWave = wave + 1;

        private void OnPhase(GamePhase p)
        {
            if (p == GamePhase.Mining)
            {
                warning = false;
                countdownMax = 0f;
                if (timerCard != null) timerCard.SetActive(true);
                phaseLabel.text = "PHA ĐÀO QUẶNG";
                phaseLabel.color = Amber;
                waveText.text = $"Wave {nextWave} tới sau --";
            }
            else if (p == GamePhase.Defense)
            {
                // Khi phòng thủ, DefenseHud hiện banner đỏ ở giữa trên -> ẩn thẻ đếm ngược đào để không đè nhau
                if (timerCard != null) timerCard.SetActive(false);
                timerFill.fillAmount = 0f;
                timerText.text = "!";
            }
        }

        private void RefreshOres()
        {
            for (int i = 0; i < oreTexts.Length; i++)
                oreTexts[i].text = carrier ? carrier.Get((ResourceType)i).ToString() : "0";
        }

        private void RefreshVitals()
        {
            if (vitals == null) return;
            float o = vitals.Oxygen01;
            bool danger = vitals.IsLow && !vitals.IsSafe;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (vitals.IsCritical ? 12f : 6f));

            oxyFill.fillAmount = o;
            // ui_bar_fill_cyan đã có màu xanh cyan sẵn -> trắng bình thường, nhấp nháy nhẹ khi nguy hiểm
            oxyFill.color = danger ? Color.Lerp(new Color(1f, 0.55f, 0.55f), Color.white, pulse) : Color.white;
            oxyIcon.rectTransform.localScale = Vector3.one * (danger ? 1f + 0.16f * pulse : 1f);
            oxyText.text = $"{Mathf.CeilToInt(vitals.Oxygen)} / {vitals.MaxOxygen:0}";
            oxyText.color = danger ? CrimsonText : CyanHi;

            hpFill.fillAmount = vitals.Hp01;
            hpFill.color = Color.white;
            hpText.text = $"{Mathf.CeilToInt(vitals.Hp)} / {vitals.MaxHp:0}";

            tempText.text = $"{vitals.Temperature:0}°C" + (vitals.IsHot ? $"  (×{vitals.HeatDrainMultiplier:0.0})" : "");
            tempText.color = vitals.IsHot ? AmberLight : TextMuted;

            if (oxyWarningToast != null)
            {
                bool showToast = danger && !vitals.IsFainted;
                if (oxyWarningToast.activeSelf != showToast) oxyWarningToast.SetActive(showToast);
                if (showToast)
                {
                    oxyWarningText.text = vitals.IsSuffocating
                        ? "● HẾT OXY — ĐANG MẤT MÁU, QUAY VỀ BASE NGAY!"
                        : "● OXY THẤP — CÂN NHẮC QUAY VỀ BASE";
                    oxyWarningText.color = vitals.IsSuffocating ? Color.Lerp(CrimsonText, Color.white, pulse * 0.5f) : AmberLight;
                }
            }
            if (lowOxyOverlay != null)
            {
                float strength = danger ? Mathf.Lerp(0.95f, 0.35f, o / vitals.LowThreshold) * Mathf.Lerp(0.6f, 1f, pulse) : 0f;
                lowOxyOverlay.color = new Color(1f, 1f, 1f, strength);
                lowOxyOverlay.enabled = strength > 0.01f;
            }
        }

        // ---------------- Dựng UI ----------------

        private void BuildUi()
        {
            var canvasGo = new GameObject("MiningHudCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.transform;

            // --- 1. Thẻ đồng hồ wave tròn (giữa trên, HTML 02)
            var tCard = MakeImage(root, "WaveTimerCard", "ui_panel_metal", new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(420, 96), new Vector2(0.5f, 1));
            tCard.type = Image.Type.Sliced;
            tCard.pixelsPerUnitMultiplier = 1.4f;
            timerCard = tCard.gameObject;

            var timerBg = MakeImage(tCard.transform, "WaveTimer", "ui_wave_timer", new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(76, 76), new Vector2(0, 0.5f));
            timerFill = MakeImage(timerBg.transform, "WaveTimerFill", "ui_wave_timer_fill", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76, 76), new Vector2(0.5f, 0.5f));
            timerFill.type = Image.Type.Filled;
            timerFill.fillMethod = Image.FillMethod.Radial360;
            timerFill.fillOrigin = (int)Image.Origin360.Top;
            timerFill.fillClockwise = false;
            timerFill.color = Color.white;
            timerText = MakeTmp(timerBg.transform, "WaveTimerText", "--", 22, CyanHi, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76, 40), new Vector2(0.5f, 0.5f));

            phaseLabel = MakeTmp(tCard.transform, "PhaseLabel", "PHA ĐÀO QUẶNG", 16, Amber, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(108, -16), new Vector2(290, 24));
            waveText = MakeTmp(tCard.transform, "WaveText", "Wave 1 tới sau --", 23, TextPrimary, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 0), new Vector2(108, 16), new Vector2(295, 34), new Vector2(0, 0));

            // --- 2. Thước đo độ sâu dọc (bên phải, HTML 02)
            var depthCard = MakeImage(root, "DepthPanel", "ui_panel_metal", new Vector2(1, 1), new Vector2(-22, -22), new Vector2(168, 436), new Vector2(1, 1));
            depthCard.type = Image.Type.Sliced;
            depthCard.pixelsPerUnitMultiplier = 1.4f;
            MakeTmp(depthCard.transform, "DepthHeader", "ĐỘ SÂU", 15, Amber, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(146, 22), new Vector2(0.5f, 1));
            depthText = MakeTmp(depthCard.transform, "DepthText", "0 m", 32, CyanHi, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1), new Vector2(0, -38), new Vector2(146, 38), new Vector2(0.5f, 1));
            tempText = MakeTmp(depthCard.transform, "TempText", "20°C", 17, TextMuted, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1), new Vector2(0, -78), new Vector2(150, 24), new Vector2(0.5f, 1));

            var meter = MakeImage(depthCard.transform, "DepthMeter", "ui_depth_meter", new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(76, 304), new Vector2(0.5f, 0));
            var markerImg = MakeImage(meter.transform, "DepthMarker", "ui_depth_marker", new Vector2(0.5f, 1), Vector2.zero, new Vector2(108, 16), new Vector2(0.5f, 0.5f));
            depthMarker = markerImg.rectTransform;

            // --- 3. Thẻ quặng đang mang trong túi (dưới trái, trên thẻ sinh tồn)
            var bagCard = MakeImage(root, "CarriedOresPanel", "ui_panel_metal", new Vector2(0, 0), new Vector2(22, 232), new Vector2(468, 128), new Vector2(0, 0));
            bagCard.type = Image.Type.Sliced;
            bagCard.pixelsPerUnitMultiplier = 1.4f;
            MakeTmp(bagCard.transform, "BagTitle", "QUẶNG ĐANG MANG", 15, Amber, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(18, -12), new Vector2(210, 22));
            MakeTmp(bagCard.transform, "DropHint", "Q: chọn  ·  G: vứt", 14, TextMuted, TextAlignmentOptions.MidlineRight,
                new Vector2(1, 1), new Vector2(-18, -12), new Vector2(190, 22), new Vector2(1, 1));

            string[] icons = { "icon_ore_iron", "icon_ore_sulfur", "icon_ore_mg", "icon_ore_kcl", RockArt.Or("Icon_Ice", "icon_ore_kcl") };
            string[] shortNames = { "Sắt", "S", "Mg", "KCl", "Băng" };
            for (int i = 0; i < icons.Length; i++)
            {
                var cell = MakeImage(bagCard.transform, "OreCell_" + i, "ui_panel_inset_metal",
                    new Vector2(0, 0), new Vector2(16 + i * 88, 14), new Vector2(82, 76), new Vector2(0, 0));
                cell.type = Image.Type.Sliced;
                cell.pixelsPerUnitMultiplier = 1.8f;
                oreCells[i] = cell;

                oreIcons[i] = MakeImage(cell.transform, icons[i], icons[i],
                    new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(36, 36), new Vector2(0.5f, 1));
                oreIcons[i].preserveAspect = true;
                oreTexts[i] = MakeTmp(cell.transform, ((ResourceType)i) + "_n", "0", 19, TextPrimary, TextAlignmentOptions.Center,
                    new Vector2(0.5f, 0), new Vector2(0, 17), new Vector2(74, 22), new Vector2(0.5f, 0));
                MakeTmp(cell.transform, "Lbl_" + i, shortNames[i], 12, TextMuted, TextAlignmentOptions.Center,
                    new Vector2(0.5f, 0), new Vector2(0, 3), new Vector2(74, 15), new Vector2(0.5f, 0));
            }

            // --- 4. Thẻ sinh tồn & khối lượng túi (góc dưới trái, HTML 02)
            var vitalsCard = MakeImage(root, "VitalsPanel", "ui_panel_metal", new Vector2(0, 0), new Vector2(22, 22), new Vector2(468, 198), new Vector2(0, 0));
            vitalsCard.type = Image.Type.Sliced;
            vitalsCard.pixelsPerUnitMultiplier = 1.4f;

            loadFill = MakeBarRow(vitalsCard.transform, "Load", "TẢI TÚI", "icon_up_carry", "ui_bar_fill_weight", 22f, out loadText, out _);
            loadText.text = "0 / 10";

            if (vitals != null)
                BuildVitals(root, vitalsCard.transform);
        }

        private void BuildVitals(Transform root, Transform vitalsCard)
        {
            if (ArtDatabase.GetSprite("ui_low_oxygen") != null)
            {
                lowOxyOverlay = MakeImage(root, "LowOxygen", "ui_low_oxygen", Vector2.zero, Vector2.zero, Vector2.zero);
                var rt = lowOxyOverlay.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                rt.SetAsFirstSibling();
                lowOxyOverlay.enabled = false;
            }

            oxyFill = MakeBarRow(vitalsCard, "Oxygen", "OXY", "icon_oxygen", "ui_bar_fill_cyan", 136f, out oxyText, out oxyIcon);
            hpFill = MakeBarRow(vitalsCard, "Hp", "MÁU", "icon_hp", "ui_bar_fill_hp", 79f, out hpText, out _);

            // Thanh cảnh báo Oxy nổi (ui_toast_warning) ngay phía trên thẻ túi quặng
            var toast = MakeImage(root, "OxygenWarningToast", "ui_toast_warning", new Vector2(0, 0), new Vector2(22, 370), new Vector2(540, 48), new Vector2(0, 0));
            toast.type = Image.Type.Sliced;
            toast.pixelsPerUnitMultiplier = 1.2f;
            oxyWarningToast = toast.gameObject;
            oxyWarningText = MakeTmp(toast.transform, "OxygenWarning", "", 19, AmberLight, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(500, 36), new Vector2(0, 0.5f));
            oxyWarningToast.SetActive(false);
        }

        private static Image MakeBarRow(Transform parent, string name, string caption, string iconId, string fillId,
            float yFromBottom, out TextMeshProUGUI valueLabel, out Image icon)
        {
            icon = MakeImage(parent, name + "Icon", iconId, new Vector2(0, 0), new Vector2(36, yFromBottom + 20), new Vector2(36, 36), new Vector2(0.5f, 0.5f));
            icon.preserveAspect = true;
            icon.enabled = icon.sprite != null;

            MakeTmp(parent, name + "Caption", caption, 14, TextMuted, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 0), new Vector2(64, yFromBottom + 26), new Vector2(160, 20), new Vector2(0, 0));
            valueLabel = MakeTmp(parent, name + "Value", "", 16, TextPrimary, TextAlignmentOptions.MidlineRight,
                new Vector2(1, 0), new Vector2(-20, yFromBottom + 26), new Vector2(180, 22), new Vector2(1, 0));

            var frame = MakeImage(parent, name + "Frame", "ui_bar_frame", new Vector2(0, 0), new Vector2(64, yFromBottom), new Vector2(384, 24), new Vector2(0, 0));
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.2f;
            var fill = MakeImage(frame.transform, name + "Fill", fillId, new Vector2(0, 0.5f), new Vector2(5, 0), new Vector2(374, 15), new Vector2(0, 0.5f));
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.color = Color.white;
            return fill;
        }

        private static Image MakeImage(Transform parent, string name, string artId, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0, 1);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = ArtDatabase.GetSprite(artId);
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI MakeTmp(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions align, Vector2 anchor, Vector2 pos, Vector2 box, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0, 1);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var t = go.GetComponent<TextMeshProUGUI>();
            t.font = GameFonts.MainTMP;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.richText = true;
            t.raycastTarget = false;
            return t;
        }
    }
}
