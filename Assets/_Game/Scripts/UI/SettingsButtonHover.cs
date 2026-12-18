using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlab.UI
{
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class SettingsButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler
    {
        private Button button;

        private void Awake() => button = GetComponent<Button>();

        public void OnPointerEnter(PointerEventData eventData) => ShowHighlight(true);
        public void OnPointerExit(PointerEventData eventData) => ShowHighlight(false);
        private void OnDisable() => ShowHighlight(false);

        public void OnSelect(BaseEventData eventData)
        {
            // Giữ dấu chọn khi điều hướng bằng phím, không bật sáng khi trả focus lúc đóng bảng.
            ShowHighlight(eventData is AxisEventData || eventData is PointerEventData);
        }

        private void ShowHighlight(bool visible)
        {
            if (!button || button.transition != Selectable.Transition.SpriteSwap) return;
            // Unity ưu tiên Selected hơn Highlighted kể cả khi chuột đã rời nút.
            var state = button.spriteState;
            state.selectedSprite = visible ? state.highlightedSprite : null;
            button.spriteState = state;
        }
    }
}
