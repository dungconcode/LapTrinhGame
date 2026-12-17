using TMPro;
using UnityEngine;
using UnityEngine.UI;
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

        private static readonly Color AmberLight = new Color32(247, 202, 114, 255);
        private static readonly Color CrimsonText = new Color32(245, 144, 154, 255);
        private readonly Vector3[] iconScales = new Vector3[5];
        private readonly Color[] iconColors = new Color[5], oreColors = new Color[5], cellColors = new Color[5];

        [SerializeField] private GameObject timerCard;
        [SerializeField] private Image loadFill, timerFill, oxyFill, oxyIcon, hpFill, lowOxyOverlay;
        [SerializeField] private RectTransform depthMarker;
        [SerializeField] private GameObject oxyWarningToast;
        [SerializeField] private TextMeshProUGUI loadText, timerText, phaseLabel, waveText, depthText;
        [SerializeField] private TextMeshProUGUI oxyText, hpText, tempText, oxyWarningText;
        private PlayerVitals vitals;
        [SerializeField] private TextMeshProUGUI[] oreTexts = new TextMeshProUGUI[5];
        [SerializeField] private Image[] oreIcons = new Image[5];
        [SerializeField] private Image[] oreCells = new Image[5];
        private float countdownMax = 60f;
        private bool warning;
        private int waveIndex = 1, nextWave = 1;

        private Color normalOxyFill, normalOxyText, normalTemp, normalTimer, normalTimerFill, normalLoad;
        private Vector3 oxyScale;
        private Vector2 markerAnchor;

        private void Awake()
        {
#if UNITY_EDITOR
            if (HudBindings.BindLegacy(this)) return;
#endif
            if (!HudBindings.Validate(this, nameof(dropper))) { enabled = false; return; }
            if (oreIcons.Length != 5 || oreCells.Length != 5 || oreTexts.Length != 5)
            {
                Debug.LogError("[MiningHud] oreIcons, oreCells và oreTexts cần đủ 5 phần tử.", this);
                enabled = false;
                return;
            }
            vitals = carrier.GetComponent<PlayerVitals>();
            if (!dropper) dropper = carrier.GetComponent<OreDropper>();
            normalOxyFill = oxyFill.color;
            normalOxyText = oxyText.color;
            normalTemp = tempText.color;
            normalTimer = timerText.color;
            normalTimerFill = timerFill.color;
            normalLoad = loadText.color;
            oxyScale = oxyIcon.rectTransform.localScale;
            markerAnchor = depthMarker.anchorMin;
            for (int i = 0; i < oreIcons.Length; i++)
            {
                iconScales[i] = oreIcons[i].rectTransform.localScale;
                iconColors[i] = oreIcons[i].color;
                oreColors[i] = oreTexts[i].color;
                cellColors[i] = oreCells[i].color;
            }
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
                oreIcons[i].rectTransform.localScale = iconScales[i] * (on ? 1.2f : 1f);
                oreIcons[i].color = sel.HasValue && !on ? iconColors[i] * new Color(1f, 1f, 1f, 0.45f) : iconColors[i];
                oreTexts[i].color = on ? AmberLight : oreColors[i];
                if (oreCells[i] != null)
                    oreCells[i].color = on ? new Color(1f, 0.92f, 0.72f, 1f) : cellColors[i];
            }
        }

        // ---------------- Event ----------------

        private void OnWeight(float cur, float max)
        {
            float t = max > 0 ? Mathf.Clamp01(cur / max) : 1f;
            loadFill.fillAmount = t;
            loadText.text = $"{cur:0.#} / {max:0.#}";
            loadText.color = t >= 0.85f ? CrimsonText : t >= 0.6f ? AmberLight : normalLoad;
        }

        private void OnDepth(int d)
        {
            depthText.text = d <= 0 ? "0 m" : $"{d} m";
            if (depthMarker != null)
            {
                float norm = Mathf.Clamp01(d / 100f);
                depthMarker.anchorMin = markerAnchor - Vector2.up * norm;
                depthMarker.anchorMax = markerAnchor - Vector2.up * norm;
            }
        }

        private void OnCountdown(float s)
        {
            if (s > countdownMax) countdownMax = s;
            timerFill.fillAmount = countdownMax > 0 ? s / countdownMax : 0f;
            int sec = Mathf.CeilToInt(Mathf.Max(0f, s));
            timerText.text = sec >= 60 ? $"{sec / 60}:{sec % 60:00}" : $"{sec}s";
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
            timerText.color = warning ? Color.Lerp(AmberLight, CrimsonText, pulse) : normalTimer;
            // ui_wave_timer_fill đã có màu cyan sẵn -> trắng khi bình thường, ánh đỏ nhẹ khi cảnh báo
            timerFill.color = warning ? Color.Lerp(normalTimerFill, loadHigh, 0.6f + 0.4f * pulse) : normalTimerFill;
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
            oxyFill.color = danger ? Color.Lerp(new Color(1f, 0.55f, 0.55f), normalOxyFill, pulse) : normalOxyFill;
            oxyIcon.rectTransform.localScale = oxyScale * (danger ? 1f + 0.16f * pulse : 1f);
            oxyText.text = $"{Mathf.CeilToInt(vitals.Oxygen)} / {vitals.MaxOxygen:0}";
            oxyText.color = danger ? CrimsonText : normalOxyText;

            hpFill.fillAmount = vitals.Hp01;
            hpText.text = $"{Mathf.CeilToInt(vitals.Hp)} / {vitals.MaxHp:0}";

            tempText.text = $"{vitals.Temperature:0}°C" + (vitals.IsHot ? $"  (×{vitals.HeatDrainMultiplier:0.0})" : "");
            tempText.color = vitals.IsHot ? AmberLight : normalTemp;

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
    }
}
