using System;
using TMPro;
using Underlab.Art;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlab.Lab
{
    public enum ReactionTempState
    {
        Low,
        Valid,
        Overheat
    }

    /// <summary>
    /// Thanh nhiệt độ phản ứng nhiều lớp (LabTemperatureBar.prefab):
    /// Frame, Gradient (ui_bar_fill_heat / lab_cold_gradient), TargetZone (động theo công thức),
    /// Indicator (kim chỉ động), giá trị nhiệt (0..100°), icon trạng thái, 3 nhãn Thấp/Tối ưu/Cao và 2 nút Tăng/Giảm.
    /// Hỗ trợ kéo & bấm trực tiếp trên thanh track.
    /// </summary>
    public class LabTemperatureBar : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        [Header("Layers")]
        [SerializeField] private RectTransform barTrack;
        [SerializeField] private RectTransform targetZoneRect;
        [SerializeField] private Image targetZoneImage;
        [SerializeField] private RectTransform indicatorRect;
        [SerializeField] private Image statusIcon;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI temperatureValueText;
        [SerializeField] private TextMeshProUGUI lowLabel;
        [SerializeField] private TextMeshProUGUI optimalLabel;
        [SerializeField] private TextMeshProUGUI highLabel;

        [Header("Controls")]
        [SerializeField] private Button heatUpButton;
        [SerializeField] private Button coolDownButton;

        [Header("Status Sprites")]
        [SerializeField] private Sprite lowSprite;
        [SerializeField] private Sprite validSprite;
        [SerializeField] private Sprite overheatSprite;

        public float ReactionTemperatureNormalized { get; private set; } = 0.5f;
        public float ReactionTemperatureValue { get; private set; } = 50f;
        public float OptimalMin { get; private set; } = 0.35f;
        public float OptimalMax { get; private set; } = 0.65f;
        public ReactionTempState CurrentState { get; private set; } = ReactionTempState.Valid;

        private Image gradientImage;
        private Sprite defaultGradient;
        private Action<float> setTemperature;
        private bool canAdjust;

        public void SetColdGradient(bool useColdGradient)
        {
            if (!gradientImage && barTrack)
            {
                var gradient = barTrack.Find("Gradient");
                if (gradient && gradient.TryGetComponent(out gradientImage))
                    defaultGradient = gradientImage.sprite;
            }

            if (!gradientImage) return;
            var coldGradient = useColdGradient ? (ArtDatabase.GetSprite("lab_cold_gradient") ?? ArtDatabase.GetSprite("ColdBar_Gradient")) : null;
            gradientImage.sprite = coldGradient ? coldGradient : defaultGradient;
            gradientImage.color = Color.white;
        }

        public void BindControls(Action onHeatUp, Action onCoolDown, Action<float> onSetTemperature)
        {
            setTemperature = onSetTemperature;
            if (heatUpButton)
            {
                heatUpButton.onClick.RemoveAllListeners();
                heatUpButton.onClick.AddListener(() => onHeatUp?.Invoke());
            }
            if (coolDownButton)
            {
                coolDownButton.onClick.RemoveAllListeners();
                coolDownButton.onClick.AddListener(() => onCoolDown?.Invoke());
            }
        }

        public void OnPointerDown(PointerEventData eventData) => AdjustFromPointer(eventData);
        public void OnDrag(PointerEventData eventData) => AdjustFromPointer(eventData);

        private void AdjustFromPointer(PointerEventData eventData)
        {
            if (!canAdjust || !barTrack || eventData.button != PointerEventData.InputButton.Left) return;
            var camera = eventData.pressEventCamera;
            if (!RectTransformUtility.RectangleContainsScreenPoint(barTrack, eventData.pressPosition, camera)) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(barTrack, eventData.position, camera, out var point))
                setTemperature?.Invoke(100f * Mathf.InverseLerp(barTrack.rect.xMin, barTrack.rect.xMax, point.x));
        }

        public void ConfigureZone(float minNorm, float maxNorm, bool moveLabel = false)
        {
            OptimalMin = Mathf.Clamp01(minNorm);
            OptimalMax = Mathf.Clamp(maxNorm, OptimalMin + 0.04f, 1f);

            if (moveLabel && optimalLabel && barTrack)
            {
                var label = optimalLabel.rectTransform;
                float x = barTrack.anchoredPosition.x + barTrack.rect.width * ((OptimalMin + OptimalMax) * .5f - .5f);
                label.anchoredPosition = new Vector2(x, label.anchoredPosition.y);
                // Dịch nhãn hai đầu ra ngoài nếu vùng nằm sát mép thanh.
                float half = optimalLabel.preferredWidth * .5f + 6f;
                float edge = barTrack.rect.width * .5f;
                if (lowLabel) PlaceEnd(lowLabel, Mathf.Min(-edge + lowLabel.preferredWidth / 2, x - half - lowLabel.preferredWidth / 2));
                if (highLabel) PlaceEnd(highLabel, Mathf.Max(edge - highLabel.preferredWidth / 2, x + half + highLabel.preferredWidth / 2));
            }

            if (targetZoneRect)
            {
                targetZoneRect.anchorMin = new Vector2(OptimalMin, 0f);
                targetZoneRect.anchorMax = new Vector2(OptimalMax, 1f);
                targetZoneRect.offsetMin = Vector2.zero;
                targetZoneRect.offsetMax = Vector2.zero;
            }
            SetTemperature(ReactionTemperatureValue);
        }

        /// <summary>Nhận nhiệt độ từ Backend (0..100).</summary>
        public void SetTemperature(float temp0To100)
        {
            ReactionTemperatureValue = Mathf.Clamp(temp0To100, 0f, 100f);
            ReactionTemperatureNormalized = ReactionTemperatureValue / 100f;

            if (indicatorRect)
            {
                indicatorRect.anchorMin = new Vector2(ReactionTemperatureNormalized, 0.5f);
                indicatorRect.anchorMax = new Vector2(ReactionTemperatureNormalized, 0.5f);
                indicatorRect.anchoredPosition = Vector2.zero;
            }

            if (ReactionTemperatureNormalized < OptimalMin - 0.0001f) CurrentState = ReactionTempState.Low;
            else if (ReactionTemperatureNormalized > OptimalMax + 0.0001f) CurrentState = ReactionTempState.Overheat;
            else CurrentState = ReactionTempState.Valid;

            if (temperatureValueText)
            {
                temperatureValueText.text = $"{ReactionTemperatureValue:0}°";
                temperatureValueText.color = CurrentState == ReactionTempState.Overheat
                    ? new Color32(245, 144, 154, 255)
                    : CurrentState == ReactionTempState.Low
                        ? new Color32(70, 216, 230, 255)
                        : new Color32(105, 224, 96, 255);
            }

            if (statusIcon)
            {
                statusIcon.sprite = CurrentState == ReactionTempState.Low ? lowSprite :
                                    CurrentState == ReactionTempState.Overheat ? overheatSprite : validSprite;
                statusIcon.enabled = statusIcon.sprite != null;
            }

            if (targetZoneImage)
            {
                targetZoneImage.color = CurrentState == ReactionTempState.Valid
                    ? new Color(1f, 1f, 1f, 1f)
                    : new Color(1f, 1f, 1f, 0.55f);
            }

            if (lowLabel)
                lowLabel.color = CurrentState == ReactionTempState.Low
                    ? new Color32(70, 216, 230, 255)
                    : new Color32(174, 184, 207, 150);

            if (optimalLabel)
                optimalLabel.color = CurrentState == ReactionTempState.Valid
                    ? new Color32(105, 224, 96, 255)
                    : new Color32(174, 184, 207, 150);

            if (highLabel)
                highLabel.color = CurrentState == ReactionTempState.Overheat
                    ? new Color32(245, 144, 154, 255)
                    : new Color32(174, 184, 207, 150);
        }

        private static void PlaceEnd(TMP_Text label, float x)
        {
            var t = label.rectTransform;
            t.localPosition = new Vector3(x, t.localPosition.y, t.localPosition.z);
        }

        public void SetInteractable(bool canAdjust)
        {
            this.canAdjust = canAdjust;
            if (heatUpButton) heatUpButton.interactable = canAdjust;
            if (coolDownButton) coolDownButton.interactable = canAdjust;
        }
    }
}
