using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Underlab.Lab
{
    /// <summary>
    /// Ô nguyên liệu đặt trên bàn thí nghiệm (LabIngredientSlot.prefab):
    /// sprite lọ, ký hiệu hóa học (TMP), số lượng hiện có, số lượng đang chọn, nút [-] và [+].
    /// Chỉ gửi lệnh tăng/giảm sang Backend (LabStation), không tự tính công thức.
    /// </summary>
    public class LabIngredientSlot : MonoBehaviour
    {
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

            if (quantityText)
            {
                quantityText.text = SelectedAmount.ToString();
                bool overLimit = AvailableAmount < int.MaxValue && SelectedAmount > AvailableAmount;
                quantityText.color = overLimit ? new Color(1f, 0.42f, 0.38f) : Color.white;
            }

            if (availableText)
            {
                availableText.text = AvailableAmount == int.MaxValue
                    ? "Có: <color=#7BE8FF>∞</color>"
                    : $"Có: <color=#F2D35B>{AvailableAmount}</color>";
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
