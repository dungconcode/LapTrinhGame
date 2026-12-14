using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Underlab.Lab
{
    /// <summary>
    /// Thanh kết quả & điều khiển phản ứng phía dưới cùng (LabResultPanel.prefab):
    /// icon đạn thành phẩm, sản lượng dự kiến (từ Backend API), trạng thái phản ứng,
    /// thanh tiến trình (0..1 từ Backend), nút PHẢN ỨNG / DỪNG.
    /// </summary>
    public class LabResultPanel : MonoBehaviour
    {
        [Header("Progress")]
        [SerializeField] private Image progressFill;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private TextMeshProUGUI timerText;

        [Header("Result Box")]
        [SerializeField] private Image outputAmmoIcon;
        [SerializeField] private TextMeshProUGUI outputNameText;

        [Header("Action Button")]
        [SerializeField] private Button actionButton;
        internal RectTransform CraftTarget => (RectTransform)actionButton.transform;
        [SerializeField] private Image actionButtonImage;
        [SerializeField] private TextMeshProUGUI actionButtonText;
        [SerializeField] private Sprite greenButtonSprite;
        [SerializeField] private Sprite redButtonSprite;
        [SerializeField] private Sprite disabledButtonSprite;

        public void BindAction(Action onClick)
        {
            if (!actionButton) return;
            actionButton.onClick.RemoveAllListeners();
            actionButton.onClick.AddListener(() => onClick?.Invoke());
        }

        public void SetOutput(Sprite ammoSprite, string ammoName, int previewOutput, bool craftable)
        {
            if (outputAmmoIcon)
            {
                outputAmmoIcon.sprite = ammoSprite;
                outputAmmoIcon.enabled = ammoSprite != null;
            }
            if (outputNameText)
            {
                outputNameText.text = !craftable
                    ? $"{ammoName} <color=#7BE8FF>(Vô hạn)</color>"
                    : previewOutput > 0
                        ? $"{ammoName} <color=#F2D35B>×{previewOutput}</color>"
                        : $"{ammoName} <color=#9AA4B8>×0</color>";
            }
        }

        public void SetProgress(float normalizedProgress, float durationSeconds, string statusMessage, Color statusColor)
        {
            float ratio = Mathf.Clamp01(normalizedProgress);
            if (progressFill) progressFill.fillAmount = ratio;
            if (timerText)
            {
                timerText.text = durationSeconds > 0.001f
                    ? $"{ratio * durationSeconds:0.0}s / {durationSeconds:0.0}s"
                    : "--";
            }
            if (statusText)
            {
                statusText.text = statusMessage;
                statusText.color = statusColor;
            }
        }

        public void SetButtonState(bool isRunning, bool canStart, string labelOverride = null)
        {
            if (actionButton) actionButton.interactable = isRunning || canStart;
            if (actionButtonImage)
            {
                if (isRunning && redButtonSprite) actionButtonImage.sprite = redButtonSprite;
                else if (canStart && greenButtonSprite) actionButtonImage.sprite = greenButtonSprite;
                else if (disabledButtonSprite) actionButtonImage.sprite = disabledButtonSprite;
            }
            if (actionButtonText)
            {
                actionButtonText.text = !string.IsNullOrEmpty(labelOverride) ? labelOverride :
                                        isRunning ? "■  DỪNG" : "▶  PHẢN ỨNG";
            }
        }
    }
}
