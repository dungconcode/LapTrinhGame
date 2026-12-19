using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Underlab.Art;
using Underlab.Core;
using Underlab.Mining;

namespace Underlab.UI
{
    /// <summary>
    /// HUD phần đào theo bộ Kim loại HP (HTML 02 · Đào quặng).
    ///  Giữa trên: thẻ đồng hồ wave tròn + đếm ngược
    ///  Phải trên: thước đo độ sâu dọc + nhiệt độ lòng đất
    ///  Phải dưới: kho quặng đang mang (+ ô bom)
    ///  Trái dưới: thẻ sinh tồn (Oxy, Máu, Tải trọng) + cảnh báo oxy nổi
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
        private Sprite selectedSlotSprite;
        private Color[] oreColors;

        [SerializeField] private GameObject timerCard;
        [SerializeField] private Image loadFill, timerFill, oxyFill, oxyIcon, hpFill, lowOxyOverlay;
        [SerializeField] private RectTransform depthMarker;
        [SerializeField] private GameObject oxyWarningToast;
        [SerializeField] private TextMeshProUGUI loadText, timerText, phaseLabel, waveText, depthText;
        [SerializeField] private TextMeshProUGUI oxyText, hpText, tempText, oxyWarningText;
        [SerializeField] private RectTransform oresPanel, vitalsPanel, depthPanel;
        [SerializeField] private Image scrollIcon;
        private PlayerVitals vitals;
        private BlastMining blast;
        [SerializeField] private TextMeshProUGUI[] oreTexts = new TextMeshProUGUI[OreDropper.SlotCount];
        [SerializeField] private Image goldIcon;
        [SerializeField] private Image[] oreCells = new Image[OreDropper.SlotCount];
        [SerializeField] private RectTransform bombCell;
        [SerializeField] private CanvasGroup bombCanvasGroup;
        [SerializeField] private Image bombIcon;
        [SerializeField] private TextMeshProUGUI bombCountText, bombKeyText;
        private float countdownMax = 60f;
        private bool warning;
        private int waveIndex = 1, nextWave = 1;

        private Color normalOxyFill, normalOxyText, normalTemp, normalTimer, normalTimerFill, normalLoad;
        private Vector3 oxyScale;
        private Vector2 markerAnchor;
        private Vector2 oresRest, vitalsRest, depthRest;
        private float panelHide, panelHideVelocity;
        private float rowLeft, rowY, rowHeight, rowSpan, rowGap;
        private float bombVisibility, bombVisibilityVel, bombTarget;
        private int shownBombs = -1;

        private void Awake()
        {
#if UNITY_EDITOR
            if (HudBindings.BindLegacy(this)) return;
#endif
            if (!HudBindings.Validate(this, nameof(dropper))) { enabled = false; return; }
            if (oreCells.Length != OreDropper.SlotCount || oreTexts.Length != OreDropper.SlotCount)
            {
                Debug.LogError("[MiningHud] Số ô quặng trong HUD phải khớp với OreDropper.", this);
                enabled = false;
                return;
            }
            vitals = carrier.GetComponent<PlayerVitals>();
            if (!dropper) dropper = carrier.GetComponent<OreDropper>();
            blast = GetComponentInParent<BlastMining>();
            if (!blast) blast = FindFirstObjectByType<BlastMining>();
            normalOxyFill = oxyFill.color;
            normalOxyText = oxyText.color;
            normalTemp = tempText.color;
            normalTimer = timerText.color;
            normalTimerFill = timerFill.color;
            normalLoad = loadText.color;
            oxyScale = oxyIcon.rectTransform.localScale;
            markerAnchor = depthMarker.anchorMin;
            oresRest = oresPanel.anchoredPosition;
            vitalsRest = vitalsPanel.anchoredPosition;
            depthRest = depthPanel.anchoredPosition;
            var firstRect = oreCells[0].rectTransform;
            var lastRect = oreCells[oreCells.Length - 1].rectTransform;
            rowLeft = firstRect.anchoredPosition.x;
            rowY = firstRect.anchoredPosition.y;
            rowHeight = firstRect.sizeDelta.y;
            rowSpan = (lastRect.anchoredPosition.x + lastRect.sizeDelta.x) - rowLeft;
            rowGap = oreCells.Length > 1
                ? oreCells[1].rectTransform.anchoredPosition.x - (rowLeft + firstRect.sizeDelta.x)
                : 8f;
            goldIcon.sprite = ArtDatabase.GetSprite(OrePickup.ItemArtId(ResourceType.Gold));
            scrollIcon.sprite = ArtDatabase.GetSprite("ui_mouse_scroll");
            bombIcon.sprite = ArtDatabase.GetSprite("icon_blast");
            bombKeyText.text = BombKeyDisplay();
            selectedSlotSprite = ArtDatabase.GetSprite("ui_ammo_slot_selected");
            oreColors = new Color[oreCells.Length];
            for (int i = 0; i < oreCells.Length; i++)
                oreColors[i] = oreTexts[i].color;
        }

        private void Update()
        {
            RefreshVitals();
            SlidePlayerPanels();
            UpdateBombSlot();
        }

        private void SlidePlayerPanels()
        {
            // Khi vào pháo (trạng thái tấn công), đối tượng Player được ẩn cho tới lúc rời ghế.
            float target = carrier.gameObject.activeInHierarchy ? 0f : 1f;
            panelHide = Mathf.SmoothDamp(panelHide, target, ref panelHideVelocity, 0.11f,
                Mathf.Infinity, Time.unscaledDeltaTime);
            if (Mathf.Abs(panelHide - target) < 0.001f)
            {
                panelHide = target;
                panelHideVelocity = 0f;
            }

            // Vitals ở góc dưới trái -> trượt sang trái; Túi đồ (dưới phải) và Độ sâu (trên phải) -> trượt sang phải.
            float vitalsDist = vitalsRest.x + vitalsPanel.rect.xMax + 8f;
            float oresDist = -(oresRest.x + oresPanel.rect.xMin) + 8f;
            float depthDist = -(depthRest.x + depthPanel.rect.xMin) + 8f;
            vitalsPanel.anchoredPosition = vitalsRest + Vector2.left * (panelHide * vitalsDist);
            oresPanel.anchoredPosition = oresRest + Vector2.right * (panelHide * oresDist);
            depthPanel.anchoredPosition = depthRest + Vector2.right * (panelHide * depthDist);
        }

        private void OnEnable()
        {
            if (!carrier || oreColors == null) return;
            GameEvents.CarryWeightChanged += OnWeight;
            GameEvents.DepthChanged += OnDepth;
            GameEvents.WaveCountdown += OnCountdown;
            GameEvents.WaveWarning += OnWarning;
            GameEvents.PhaseChanged += OnPhase;
            GameEvents.WaveStarted += OnWaveStarted;
            GameEvents.WaveCleared += OnWaveCleared;
            if (carrier != null) carrier.Changed += RefreshOres;
            if (dropper != null) dropper.SelectedChanged += OnSelected;
            if (blast != null) blast.ChargesChanged += OnBombChargesChanged;
            bombKeyText.text = BombKeyDisplay();
            OnSelected(dropper ? dropper.SelectedSlot : 0);
            RefreshOres();
            SyncBombs(immediate: true);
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
            if (blast != null) blast.ChargesChanged -= OnBombChargesChanged;
        }

        private static string BombKeyDisplay()
        {
            var action = InputSystem.actions?.FindAction("Player/Crouch");
            if (action == null) return string.Empty;
            int binding = action.GetBindingIndex(InputBinding.MaskByGroup("Keyboard&Mouse"));
            return binding >= 0 ? action.GetBindingDisplayString(binding) : action.GetBindingDisplayString();
        }

        private void SyncBombs(bool immediate)
        {
            int count = blast ? blast.Charges : 0;
            shownBombs = count;
            bombCountText.text = $"×{count}";
            bombTarget = count > 0 ? 1f : 0f;
            if (immediate)
            {
                bombVisibility = bombTarget;
                bombVisibilityVel = 0f;
                ApplyBagLayout(bombVisibility);
            }
            else if (bombTarget > 0f && !bombCell.gameObject.activeSelf)
            {
                bombCell.gameObject.SetActive(true);
            }
        }

        private void OnBombChargesChanged(int count)
        {
            shownBombs = count;
            bombCountText.text = $"×{count}";
            bombTarget = count > 0 ? 1f : 0f;
            if (bombTarget > 0f && !bombCell.gameObject.activeSelf)
                ApplyBagLayout(bombVisibility);
        }

        private void UpdateBombSlot()
        {
            if (blast != null && blast.Charges != shownBombs)
                OnBombChargesChanged(blast.Charges);
            if (Mathf.Approximately(bombVisibility, bombTarget)) return;

            bombVisibility = Mathf.SmoothDamp(bombVisibility, bombTarget, ref bombVisibilityVel, 0.14f,
                Mathf.Infinity, Time.unscaledDeltaTime);
            if (Mathf.Abs(bombVisibility - bombTarget) < 0.002f)
            {
                bombVisibility = bombTarget;
                bombVisibilityVel = 0f;
            }
            ApplyBagLayout(bombVisibility);
        }

        private void ApplyBagLayout(float visibility)
        {
            int oreCount = oreCells.Length;
            float t = Mathf.Clamp01(visibility);
            // Giãn mượt các ô quặng lấp toàn bộ chiều ngang khi ô bom ẩn/hiện (t trong [0, 1]).
            float totalGaps = rowGap * ((oreCount - 1) + t);
            float unitWidth = (rowSpan - totalGaps) / (oreCount + t);
            float x = rowLeft;
            for (int i = 0; i < oreCount; i++)
            {
                var rt = oreCells[i].rectTransform;
                rt.anchoredPosition = new Vector2(x, rowY);
                rt.sizeDelta = new Vector2(unitWidth, rowHeight);
                x += unitWidth + rowGap;
            }

            bool show = t > 0.001f || bombTarget > 0f;
            if (bombCell.gameObject.activeSelf != show)
                bombCell.gameObject.SetActive(show);
            if (show)
            {
                float bombWidth = unitWidth * t;
                float bombX = rowLeft + rowSpan - bombWidth;
                bombCell.anchoredPosition = new Vector2(bombX, rowY);
                bombCell.sizeDelta = new Vector2(bombWidth, rowHeight);
                bombCanvasGroup.alpha = Mathf.SmoothStep(0f, 1f, t);
            }
        }

        /// <summary>Làm nổi ô loại quặng đang chọn để vứt.</summary>
        private void OnSelected(int slot)
        {
            for (int i = 0; i < oreCells.Length; i++)
            {
                bool on = i == slot;
                oreCells[i].overrideSprite = on ? selectedSlotSprite : null;
                oreTexts[i].color = on ? Color.white : oreColors[i];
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
                oreTexts[i].text = carrier.Get(OreDropper.ResourceAt(i)).ToString();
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
