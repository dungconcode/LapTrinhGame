using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Underlab.Lab
{
    /// <summary>
    /// Thanh kết quả & điều khiển phản ứng phía dưới cùng (LabResultPanel.prefab):
    /// tiến độ, ô kết quả (ui_mix_output_panel), nút XÓA Ô và nút PHẢN ỨNG / DỪNG.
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

        [Header("Action & Clear Buttons")]
        [SerializeField] private Button actionButton;
        internal RectTransform CraftTarget => (RectTransform)actionButton.transform;
        [SerializeField] private Image actionButtonImage;
        [SerializeField] private TextMeshProUGUI actionButtonText;
        [SerializeField] private Sprite greenButtonSprite;
        [SerializeField] private Sprite redButtonSprite;
        [SerializeField] private Sprite disabledButtonSprite;
        [SerializeField] private Button clearButton;

        public void BindAction(Action onClick)
        {
            if (!actionButton) return;
            actionButton.onClick.RemoveAllListeners();
            actionButton.onClick.AddListener(() => onClick?.Invoke());
        }

        public void BindClear(Action onClear)
        {
            if (!clearButton) return;
            clearButton.onClick.RemoveAllListeners();
            clearButton.onClick.AddListener(() => onClear?.Invoke());
        }

        public void SetClearInteractable(bool interactable)
        {
            if (clearButton) clearButton.interactable = interactable;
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
                    ? $"{ammoName} <color=#46D8E6>(Vô hạn)</color>"
                    : previewOutput > 0
                        ? $"{ammoName} <color=#F7CA72>×{previewOutput}</color>"
                        : $"{ammoName} <color=#AEB8CF>×0</color>";
            }
        }

        public void SetProgress(float normalizedProgress, float durationSeconds, string statusMessage, Color statusColor)
        {
            float ratio = Mathf.Clamp01(normalizedProgress);
            if (progressFill)
            {
                progressFill.fillAmount = ratio;
                progressFill.color = Color.white; // ui_bar_fill_acid đã có màu xanh sẵn
            }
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
                if (isRunning && redButtonSprite)
                {
                    actionButtonImage.sprite = redButtonSprite;
                    actionButtonImage.color = Color.white;
                }
                else if (canStart && greenButtonSprite)
                {
                    actionButtonImage.sprite = greenButtonSprite;
                    actionButtonImage.color = Color.white;
                }
                else if (disabledButtonSprite)
                {
                    actionButtonImage.sprite = disabledButtonSprite;
                    actionButtonImage.color = new Color(0.65f, 0.70f, 0.78f, 0.85f);
                }
            }
            if (actionButtonText)
            {
                actionButtonText.text = !string.IsNullOrEmpty(labelOverride) ? labelOverride :
                                        isRunning ? "DỪNG" : "PHẢN ỨNG";
            }
        }
    }
}
