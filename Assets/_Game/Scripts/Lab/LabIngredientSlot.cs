using System;
using TMPro;
using Underlab.Art;
using UnityEngine;
using UnityEngine.UI;

namespace Underlab.Lab
{
    /// <summary>
    /// Ô nguyên liệu đặt trên bàn thí nghiệm (LabIngredientSlot.prefab):
    /// khung ô (ui_mix_slot_empty/filled), sprite lọ vẽ tay, ký hiệu hóa học (TMP),
    /// số lượng có sẵn, số lượng đang chọn, nút [-] và [+].
    /// Chỉ gửi lệnh tăng/giảm sang Backend (LabStation), không tự tính công thức.
    /// </summary>
    public class LabIngredientSlot : MonoBehaviour
    {
        [SerializeField] private Image slotFrame;
        [SerializeField] private Image containerImage;
        [SerializeField] private TextMeshProUGUI symbolText;
        [SerializeField] private TextMeshProUGUI availableText;
        [SerializeField] private TextMeshProUGUI quantityText;
        [SerializeField] private Button minusButton;
        [SerializeField] private Button plusButton;

        internal RectTransform PlusTarget => (RectTransform)plusButton.transform;
        public int SelectedAmount { get; private set; }
        public int AvailableAmount { get; private set; }

        private bool canEdit = true;

        public void Bind(string symbol, Sprite containerSprite, Action onIncrease, Action onDecrease)
        {
            if (containerImage)
            {
                containerImage.sprite = containerSprite;
                containerImage.enabled = containerSprite != null;
            }
            if (symbolText) symbolText.text = symbol;

            if (minusButton)
            {
                minusButton.onClick.RemoveAllListeners();
                minusButton.onClick.AddListener(() => onDecrease?.Invoke());
            }
            if (plusButton)
            {
                plusButton.onClick.RemoveAllListeners();
                plusButton.onClick.AddListener(() => onIncrease?.Invoke());
            }
        }

        public void SetAmounts(int selected, int available, bool interactable)
        {
            SelectedAmount = Mathf.Max(0, selected);
            AvailableAmount = Mathf.Max(0, available);
            canEdit = interactable;

            if (slotFrame)
            {
                var spr = ArtDatabase.GetSprite(SelectedAmount > 0 ? "ui_mix_slot_filled" : "ui_mix_slot_empty");
                if (spr != null) slotFrame.sprite = spr;
            }

            if (quantityText)
            {
                quantityText.text = SelectedAmount.ToString();
                bool overLimit = AvailableAmount < int.MaxValue && SelectedAmount > AvailableAmount;
                quantityText.color = overLimit ? new Color32(245, 144, 154, 255)
                    : SelectedAmount > 0 ? new Color32(184, 252, 255, 255)
                    : new Color32(240, 237, 230, 255);
            }

            if (availableText)
            {
                availableText.text = AvailableAmount == int.MaxValue
                    ? "Kho: <color=#46D8E6>∞</color>"
                    : $"Kho: <color=#F7CA72>{AvailableAmount}</color>";
            }

            if (minusButton) minusButton.interactable = canEdit && SelectedAmount > 0;
            if (plusButton) plusButton.interactable = canEdit && (AvailableAmount == int.MaxValue || SelectedAmount < AvailableAmount);
        }

        public void SetInteractable(bool interactable)
        {
            SetAmounts(SelectedAmount, AvailableAmount, interactable);
        }
    }
}
