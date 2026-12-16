using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Underlab.Core;

namespace Underlab.Lab
{
    /// <summary>
    /// Tab chọn loại đạn bên trái giao diện Trạm trộn (LabAmmoTab.prefab).
    /// Tab đang chọn sáng rõ (ui_button_hover + nhấn viền cyan/vàng).
    /// </summary>
    public class LabAmmoTab : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI labelText;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite selectedSprite;
        [SerializeField] private Sprite hoverSprite;
        [SerializeField] private Sprite disabledSprite;

        public AmmoType AmmoType { get; private set; }
        private bool selected;
        private bool hovered;
        private bool interactable = true;
        private Action<AmmoType> onClick;

        public void Bind(AmmoType type, string title, Sprite icon, Action<AmmoType> callback)
        {
            AmmoType = type;
            onClick = callback;
            if (labelText) labelText.text = title;
            if (iconImage)
            {
                iconImage.sprite = icon;
                iconImage.enabled = icon != null;
            }
            if (button)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => { if (interactable) onClick?.Invoke(AmmoType); });
            }
            RefreshVisual();
        }

        public void SetSprites(Sprite normal, Sprite selectedSpr, Sprite hover, Sprite disabled)
        {
            normalSprite = normal;
            selectedSprite = selectedSpr;
            hoverSprite = hover;
            disabledSprite = disabled;
            RefreshVisual();
        }

        public void SetSelected(bool isSelected)
        {
            selected = isSelected;
            RefreshVisual();
        }

        public void SetInteractable(bool canInteract)
        {
            interactable = canInteract;
            if (button) button.interactable = canInteract;
            RefreshVisual();
        }

        public void OnPointerEnter(PointerEventData eventData) { hovered = true; RefreshVisual(); }
        public void OnPointerExit(PointerEventData eventData) { hovered = false; RefreshVisual(); }

        private void RefreshVisual()
        {
            if (!background) return;
            // Giữ tab đang chọn luôn sáng nổi bật kể cả khi khóa tương tác lúc đang phản ứng
            if (selected && selectedSprite) background.sprite = selectedSprite;
            else if (!interactable && disabledSprite) background.sprite = disabledSprite;
            else if (hovered && hoverSprite) background.sprite = hoverSprite;
            else if (normalSprite) background.sprite = normalSprite;

            background.color = selected ? Color.white
                : !interactable ? new Color(0.65f, 0.68f, 0.75f, 0.85f)
                : hovered ? new Color(0.95f, 0.98f, 1f, 1f)
                : new Color(0.84f, 0.88f, 0.95f, 0.92f);

            if (labelText)
                labelText.color = selected ? new Color32(184, 252, 255, 255)
                    : !interactable ? new Color32(138, 148, 168, 255)
                    : new Color32(240, 237, 230, 255);
        }
    }
}
