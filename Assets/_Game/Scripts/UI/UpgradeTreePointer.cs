using UnityEngine;
using UnityEngine.EventSystems;

namespace Underlab.UI
{
    public sealed class UpgradeTreePointer : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        internal System.Action Enter, Click;
        public void OnPointerEnter(PointerEventData eventData) => Enter?.Invoke();
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Click?.Invoke();
        }
    }
}
