using UnityEngine;
using UnityEngine.UI;
using Underlab.Art;
using Underlab.Core;
using Underlab.Mining;

namespace Underlab.UI
{
    /// <summary>
    /// HUD phần đào (A09). Tự dựng UI bằng code lúc chạy — sprite lấy theo art id nên thay art là tự đổi.
    ///  Trái trên: thanh tải + số quặng đang mang
    ///             + thanh oxy + thanh máu thợ mỏ (PlayerVitals)
    ///  Phải trên: đồng hồ wave (tròn) + số giây + độ sâu + nhiệt độ
    ///  Cả màn hình: viền ngạt thở + dòng cảnh báo khi oxy thấp
    /// Chỉ nghe GameEvents + đọc Carrier (cùng phần Dev A).
    /// </summary>
    public class MiningHud : MonoBehaviour
    {
        [SerializeField] private Carrier carrier;
        [SerializeField] private OreDropper dropper;
        [SerializeField] private Color loadLow = new Color(0.35f, 0.9f, 0.5f);
        [SerializeField] private Color loadMid = new Color(1f, 0.75f, 0.25f);
        [SerializeField] private Color loadHigh = new Color(1f, 0.3f, 0.25f);

        private static Font font;
        private Image loadFill, timerFill;
        private Text loadText, timerText, waveText, depthText;
        private PlayerVitals vitals;
        private Image oxyFill, oxyIcon, hpFill, lowOxyOverlay;
        private Text oxyText, hpText, tempText, oxyWarning;
        private static readonly Color OxyColor = new Color(0.3f, 0.85f, 1f);
        private readonly Text[] oreTexts = new Text[5];
        private readonly Image[] oreIcons = new Image[5];
        private float countdownMax = 60f;
        private bool warning;
        private int waveIndex = 1, nextWave = 1;

        private void Awake()
        {
            if (font == null) font = Underlab.UI.GameFonts.Main;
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

        /// <summary>Làm nổi icon loại quặng đang chọn để vứt.</summary>
        private void OnSelected(ResourceType? sel)
        {
            for (int i = 0; i < oreIcons.Length; i++)
            {
                bool on = sel.HasValue && (int)sel.Value == i;
                oreIcons[i].rectTransform.localScale = Vector3.one * (on ? 1.3f : 1f);
                oreIcons[i].color = sel.HasValue && !on ? new Color(1f, 1f, 1f, 0.5f) : Color.white;
                oreTexts[i].color = on ? new Color(1f, 0.9f, 0.4f) : Color.white;
            }
        }

        // ---------------- Event ----------------

        private void OnWeight(float cur, float max)
        {
            float t = max > 0 ? Mathf.Clamp01(cur / max) : 1f;
            loadFill.fillAmount = t;
            loadFill.color = t < 0.6f ? Color.Lerp(loadLow, loadMid, t / 0.6f) : Color.Lerp(loadMid, loadHigh, (t - 0.6f) / 0.4f);
            loadText.text = $"TẢI  {cur:0.#} / {max:0.#}";
        }

        private void OnDepth(int d) => depthText.text = d <= 0 ? "MẶT ĐẤT" : $"ĐỘ SÂU  {d} m";

        private void OnCountdown(float s)
        {
            if (s > countdownMax) countdownMax = s;
            timerFill.fillAmount = countdownMax > 0 ? s / countdownMax : 0f;
            timerText.text = Mathf.CeilToInt(s).ToString();
            var c = warning ? Color.Lerp(Color.white, loadHigh, 0.5f + 0.5f * Mathf.Sin(Time.time * 10f)) : Color.white;
            timerText.color = c;
            timerFill.color = warning ? loadHigh : new Color(0.4f, 0.9f, 1f);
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
                waveText.text = $"WAVE {nextWave} TỚI SAU";
            }
            else if (p == GamePhase.Defense)
            {
                timerFill.fillAmount = 0f;
                timerText.text = "!";
                waveText.text = $"WAVE {waveIndex} ĐANG TẤN CÔNG";
            }
        }

        private void RefreshOres()
        {
            for (int i = 0; i < oreTexts.Length; i++)
                oreTexts[i].text = i == (int)ResourceType.Ice ? IceCount() : carrier.Get((ResourceType)i).ToString();
        }

        private string IceCount() =>
            $"{CarrierFeedback.DisplayName(ResourceType.Ice, carrier ? carrier.Config : null)} {(carrier ? carrier.Get(ResourceType.Ice) : 0)}";

        private void RefreshVitals()
        {
            if (vitals == null) return;
            float o = vitals.Oxygen01;
            bool danger = vitals.IsLow && !vitals.IsSafe;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (vitals.IsCritical ? 12f : 6f));

            oxyFill.fillAmount = o;
            oxyFill.color = danger ? Color.Lerp(loadHigh, Color.white, pulse * 0.5f) : o < 0.5f ? Color.Lerp(loadMid, OxyColor, o * 2f) : OxyColor;
            oxyIcon.rectTransform.localScale = Vector3.one * (danger ? 1f + 0.2f * pulse : 1f);
            oxyText.text = $"OXY  {Mathf.CeilToInt(vitals.Oxygen)} / {vitals.MaxOxygen:0}";

            hpFill.fillAmount = vitals.Hp01;
            hpFill.color = Color.Lerp(loadHigh, loadLow, vitals.Hp01);
            hpText.text = $"MÁU  {Mathf.CeilToInt(vitals.Hp)} / {vitals.MaxHp:0}";

            tempText.text = $"NHIỆT ĐỘ  {vitals.Temperature:0}°C" + (vitals.IsHot ? $"  (hao x{vitals.HeatDrainMultiplier:0.0#})" : "");
            tempText.color = vitals.IsHot ? Color.Lerp(loadMid, loadHigh, (vitals.HeatDrainMultiplier - 1f) * 2f) : Color.white;

            oxyWarning.enabled = danger && !vitals.IsFainted;
            if (oxyWarning.enabled)
            {
                oxyWarning.text = vitals.IsSuffocating ? "HẾT OXY — ĐANG MẤT MÁU, VỀ BASE!" : "OXY THẤP — VỀ BASE!";
                oxyWarning.color = Color.Lerp(loadHigh, Color.white, pulse * 0.7f);
            }
            if (lowOxyOverlay != null)
            {
                // Càng thiếu oxy viền càng đậm; hết oxy thì nhịp mạnh nhất.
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

            // --- Thanh tải (trái trên)
            var frame = MakeImage(root, "LoadFrame", "ui_bar_frame", new Vector2(0, 1), new Vector2(40, -40), new Vector2(460, 56));
            frame.type = Image.Type.Sliced;
            loadFill = MakeImage(frame.transform, "LoadFill", "ui_bar_fill", new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(444, 40));
            loadFill.rectTransform.pivot = new Vector2(0, 0.5f);
            loadFill.type = Image.Type.Filled;
            loadFill.fillMethod = Image.FillMethod.Horizontal;
            loadFill.fillAmount = 0f;
            loadText = MakeText(frame.transform, "LoadText", "TẢI 0 / 10", 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(444, 40));

            // --- Số quặng đang mang
            string[] icons = { "icon_ore_iron", "icon_ore_sulfur", "icon_ore_mg", "icon_ore_kcl", RockArt.Or("Icon_Ice", "icon_ore_kcl") };
            for (int i = 0; i < icons.Length; i++)
            {
                var pos = new Vector2(40 + i * 92, -110);
                oreIcons[i] = MakeImage(root, icons[i], icons[i], new Vector2(0, 1), pos, new Vector2(48, 48));
                bool ice = i == (int)ResourceType.Ice;
                oreTexts[i] = MakeText(root, ((ResourceType)i) + "_n", ice ? IceCount() : "0", ice ? 18 : 30,
                    TextAnchor.MiddleLeft, new Vector2(0, 1), pos + new Vector2(48, 0), new Vector2(52, 48));
            }
            MakeText(root, "DropHint", "Q: chọn loại  ·  G: vứt", 20, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(40, -165), new Vector2(460, 30))
                .color = new Color(1f, 1f, 1f, 0.7f);

            if (vitals != null) BuildVitals(root);

            // --- Đồng hồ wave (phải trên)
            var timerBg = MakeImage(root, "WaveTimer", "ui_wave_timer", new Vector2(1, 1), new Vector2(-40, -40), new Vector2(150, 150));
            timerBg.rectTransform.pivot = new Vector2(1, 1);
            // Vòng trắng cùng kích thước nền => khớp vị trí các vạch trên ui_wave_timer
            timerFill = MakeImage(timerBg.transform, "WaveTimerFill", "ui_wave_timer_fill", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 150));
            timerFill.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            timerFill.type = Image.Type.Filled;
            timerFill.fillMethod = Image.FillMethod.Radial360;
            timerFill.fillOrigin = (int)Image.Origin360.Top;
            timerFill.fillClockwise = false;
            timerText = MakeText(timerBg.transform, "WaveTimerText", "--", 54, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 150));
            timerText.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            waveText = MakeText(root, "WaveText", "WAVE 1 TỚI SAU", 26, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-40, -200), new Vector2(460, 40));
            waveText.rectTransform.pivot = new Vector2(1, 1);
            depthText = MakeText(root, "DepthText", "MẶT ĐẤT", 34, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-40, -245), new Vector2(460, 44));
            depthText.rectTransform.pivot = new Vector2(1, 1);
        }

        private void BuildVitals(Transform root)
        {
            // Viền ngạt thở nằm dưới mọi thứ khác của HUD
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

            oxyFill = MakeBar(root, "Oxygen", "icon_oxygen", -205f, out oxyText, out oxyIcon);
            hpFill = MakeBar(root, "Hp", "icon_hp", -259f, out hpText, out _);

            tempText = MakeText(root, "TempText", "", 26, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-40, -292), new Vector2(460, 36));
            tempText.rectTransform.pivot = new Vector2(1, 1);
            oxyWarning = MakeText(root, "OxygenWarning", "", 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(1100, 60));
            oxyWarning.rectTransform.pivot = new Vector2(0.5f, 1);
            oxyWarning.enabled = false;
        }

        private static Image MakeBar(Transform root, string name, string iconId, float y, out Text label, out Image icon)
        {
            icon = MakeImage(root, name + "Icon", iconId, new Vector2(0, 1), new Vector2(64, y - 24), new Vector2(48, 48));
            icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            icon.enabled = icon.sprite != null;
            var frame = MakeImage(root, name + "Frame", "ui_bar_frame", new Vector2(0, 1), new Vector2(96, y), new Vector2(404, 48));
            frame.type = Image.Type.Sliced;
            var fill = MakeImage(frame.transform, name + "Fill", "ui_bar_fill", new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(388, 32));
            fill.rectTransform.pivot = new Vector2(0, 0.5f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            label = MakeText(frame.transform, name + "Text", "", 23, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(388, 32));
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            return fill;
        }

        private static Image MakeImage(Transform parent, string name, string artId, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = ArtDatabase.GetSprite(artId);
            img.raycastTarget = false;
            return img;
        }

        private static Text MakeText(Transform parent, string name, string text, int size, TextAnchor align,
                                     Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = align;
            t.color = Color.white;
            t.text = text;
            t.raycastTarget = false;
            go.GetComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            return t;
        }
    }
}
