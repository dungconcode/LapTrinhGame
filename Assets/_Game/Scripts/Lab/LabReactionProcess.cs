using System;
using TMPro;
using Underlab.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Underlab.Lab
{
    /// <summary>
    /// Bảng Quy Trình Phản Ứng (LabReactionProcess.prefab):
    /// hiển thị chuỗi giai đoạn phản ứng từ CurrentRecipe.processSteps (highlight theo Backend ReactionStage),
    /// ô xúc tác V2O5 có thể bật/tắt (gửi lệnh sang LabStation.SetCatalystEnabled),
    /// và thanh nhiệt độ phản ứng.
    /// </summary>
    public class LabReactionProcess : MonoBehaviour
    {
        [Serializable]
        public class StepSlot
        {
            public GameObject root;
            public Image slotBackground;
            public Image iconImage;
            public TextMeshProUGUI labelText;
            public GameObject arrowAfter;
        }

        [SerializeField] private StepSlot[] stepSlots = new StepSlot[4];
        [SerializeField] private GameObject catalystGroup;
        [SerializeField] private Button catalystButton;
        [SerializeField] private Image catalystSlotBackground;
        [SerializeField] private Image catalystIcon;
        [SerializeField] private TextMeshProUGUI catalystLabel;
        [SerializeField] private TextMeshProUGUI catalystStateText;
        [SerializeField] private LabSpriteAnimator catalystGlowAnimator;
        [SerializeField] private LabTemperatureBar temperatureBar;

        public LabTemperatureBar TemperatureBar => temperatureBar;

        private Sprite[] cachedCatalystGlowFrames;
        private int activeStageIndex = -1;
        private bool stageRunning;
        private int activeStepCount;

        public void BindCatalystToggle(Action onToggle)
        {
            if (!catalystButton) return;
            catalystButton.onClick.RemoveAllListeners();
            catalystButton.onClick.AddListener(() => onToggle?.Invoke());
        }

        public void DisplayRecipe(
            ChemistryLabRecipeConfig.AmmoRecipeData recipe,
            Func<string, Sprite> spriteLookup,
            Sprite catalystSprite,
            Sprite[] catalystGlowFrames)
        {
            if (recipe == null) return;
            cachedCatalystGlowFrames = catalystGlowFrames;

            int count = recipe.processSteps != null ? recipe.processSteps.Length : 0;
            activeStepCount = Mathf.Min(count, stepSlots.Length);
            for (int i = 0; i < stepSlots.Length; i++)
            {
                var slot = stepSlots[i];
                if (slot == null || !slot.root) continue;
                bool active = i < activeStepCount;
                slot.root.SetActive(active);
                if (!active)
                {
                    if (slot.arrowAfter) slot.arrowAfter.SetActive(false);
                    continue;
                }

                var info = recipe.processSteps[i];
                if (slot.iconImage)
                {
                    slot.iconImage.sprite = spriteLookup != null ? spriteLookup(info.spriteName) : null;
                    slot.iconImage.enabled = slot.iconImage.sprite != null;
                }
                if (slot.labelText) slot.labelText.text = info.label;
                if (slot.arrowAfter) slot.arrowAfter.SetActive(i < activeStepCount - 1);
                if (slot.slotBackground) slot.slotBackground.color = Color.white;
            }

            if (catalystGroup) catalystGroup.SetActive(recipe.requiresCatalyst);
            if (recipe.requiresCatalyst)
            {
                if (catalystIcon) catalystIcon.sprite = catalystSprite;
                if (catalystLabel) catalystLabel.text = recipe.catalystSymbol;
            }
            else if (catalystGlowAnimator)
            {
                catalystGlowAnimator.Stop();
            }

            if (temperatureBar)
            {
                temperatureBar.gameObject.SetActive(recipe.craftable);
                temperatureBar.SetColdGradient(recipe.ammoType == AmmoType.Ice);
                temperatureBar.ConfigureZone(recipe.optimalTempMin, recipe.optimalTempMax);
            }

            SetActiveStage(-1, false);
        }

        /// <summary>Cập nhật trạng thái bật/tắt của xúc tác V2O5 từ Backend.</summary>
        public void SetCatalystState(bool enabled, bool interactable)
        {
            if (catalystButton) catalystButton.interactable = interactable;

            if (catalystSlotBackground)
                catalystSlotBackground.color = enabled ? Color.white : new Color(0.55f, 0.55f, 0.65f, 0.85f);

            if (catalystIcon)
                catalystIcon.color = enabled ? Color.white : new Color(0.55f, 0.55f, 0.65f, 0.55f);

            if (catalystStateText)
            {
                catalystStateText.text = enabled ? "ĐÃ GẮN" : "BẤM GẮN";
                catalystStateText.color = enabled ? new Color(0.84f, 0.65f, 1f) : new Color(0.95f, 0.82f, 0.45f);
            }

            if (catalystGlowAnimator)
            {
                if (enabled && cachedCatalystGlowFrames != null && cachedCatalystGlowFrames.Length > 0)
                    catalystGlowAnimator.Play(cachedCatalystGlowFrames, 8f, shouldLoop: true, restart: false);
                else
                    catalystGlowAnimator.Stop();
            }
        }

        /// <summary>Highlight đúng giai đoạn phản ứng dựa trên Backend ReactionStage (-1 khi nghỉ).</summary>
        public void SetActiveStage(int stageIndex, bool isRunning)
        {
            activeStageIndex = stageIndex;
            stageRunning = isRunning;
            RefreshStageColors();
        }

        private void Update()
        {
            if (stageRunning && activeStageIndex >= 0 && activeStageIndex < activeStepCount)
                RefreshStageColors();
        }

        private void RefreshStageColors()
        {
            for (int i = 0; i < activeStepCount; i++)
            {
                var bg = stepSlots[i].slotBackground;
                if (!bg) continue;
                if (!stageRunning || activeStageIndex < 0)
                {
                    bg.color = Color.white;
                }
                else if (i < activeStageIndex)
                {
                    bg.color = new Color(0.65f, 1f, 0.72f, 1f);
                }
                else if (i == activeStageIndex)
                {
                    float pulse = 0.86f + 0.14f * Mathf.Sin(Time.time * 8f);
                    bg.color = new Color(1f, 0.92f * pulse, 0.42f, 1f);
                }
                else
                {
                    bg.color = new Color(0.62f, 0.68f, 0.78f, 0.82f);
                }
            }
        }
    }
}
