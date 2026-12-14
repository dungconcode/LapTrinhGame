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
    /// Frame, Gradient, TargetZone (động theo công thức), Indicator (kim chỉ động),
    /// Text giá trị nhiệt (0..100°), Warning Icon, 3 nhãn vùng và 2 nút Tăng/Giảm nhiệt.
    /// Nhiệt độ lấy trực tiếp từ Backend API (LabStation.ReactionTemperature).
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
            var coldGradient = useColdGradient ? ArtDatabase.GetSprite("ColdBar_Gradient") : null;
            gradientImage.sprite = coldGradient ? coldGradient : defaultGradient;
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

        public void ConfigureZone(float minNorm, float maxNorm)
        {
            OptimalMin = Mathf.Clamp01(minNorm);
            OptimalMax = Mathf.Clamp(maxNorm, OptimalMin + 0.04f, 1f);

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
                    ? new Color(1f, 0.36f, 0.32f)
                    : CurrentState == ReactionTempState.Low
                        ? new Color(0.45f, 0.85f, 1f)
                        : new Color(0.55f, 1f, 0.52f);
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
                    ? new Color(0.48f, 0.88f, 1f)
                    : new Color(0.65f, 0.78f, 0.9f, 0.55f);

            if (optimalLabel)
                optimalLabel.color = CurrentState == ReactionTempState.Valid
                    ? new Color(0.55f, 1f, 0.48f)
                    : new Color(0.85f, 0.88f, 0.92f, 0.55f);

            if (highLabel)
                highLabel.color = CurrentState == ReactionTempState.Overheat
                    ? new Color(1f, 0.4f, 0.35f)
                    : new Color(0.95f, 0.65f, 0.58f, 0.55f);
        }

        public void SetInteractable(bool canAdjust)
        {
            this.canAdjust = canAdjust;
            if (heatUpButton) heatUpButton.interactable = canAdjust;
            if (coolDownButton) coolDownButton.interactable = canAdjust;
        }
    }
}
