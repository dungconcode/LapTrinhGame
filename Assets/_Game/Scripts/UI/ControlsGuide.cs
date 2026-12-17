using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlab.UI
{
    // Gắn trên vùng bấm thu gọn để nhận hover riêng cho mũi tên.
    public sealed class ControlsGuide : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image panel;
        [SerializeField] private Button openButton, closeButton;
        [SerializeField] private CanvasGroup buttonFace, heading, rows;
        [SerializeField] private RectTransform arrow;
        [SerializeField, Min(0f)] private float openDuration = .3f, closeDuration = .2f;

        private Vector2 expanded, collapsed, arrowRest;
        private Color panelColor;
        private Image arrowImage;
        private Color arrowColor;
        private int lastToggleFrame = -1;
        private float progress;
        private Tween transition, hover;

        public bool OwnsSelection(GameObject selected) =>
            selected == openButton.gameObject || selected == closeButton.gameObject;

        private void Awake()
        {
            expanded = panel.rectTransform.sizeDelta;
            collapsed = ((RectTransform)openButton.transform).sizeDelta;
            panelColor = panel.color;
            arrowRest = arrow.anchoredPosition;
            arrowImage = arrow.GetComponent<Image>();
            arrowColor = arrowImage.color;
            openButton.onClick.AddListener(() => Toggle(true));
            closeButton.onClick.AddListener(() => Toggle(false));
            Draw(0f);
            SetInput(false);
        }

        private void Toggle(bool opening)
        {
            if (lastToggleFrame == Time.frameCount) return;
            lastToggleFrame = Time.frameCount;
            transition?.Kill();
            SetInput(opening);
            if (EventSystem.current)
                EventSystem.current.SetSelectedGameObject((opening ? closeButton : openButton).gameObject);

            float target = opening ? 1f : 0f;
            float duration = (opening ? openDuration : closeDuration) * Mathf.Abs(target - progress);
            transition = DOTween.To(() => progress, Draw, target, duration)
                .SetEase(Ease.Linear).SetUpdate(true).SetLink(gameObject);
        }

        private void SetInput(bool opening)
        {
            buttonFace.interactable = buttonFace.blocksRaycasts = !opening;
            rows.interactable = rows.blocksRaycasts = opening;
            panel.raycastTarget = opening;
            if (!opening)
            {
                hover?.Kill();
                arrow.anchoredPosition = arrowRest;
                arrowImage.color = arrowColor;
            }
        }

        private void Draw(float value)
        {
            progress = value;
            // Chỉ nở nền. Chữ giữ kích thước gốc và xuất hiện khi khung đã đủ chỗ.
            float size = DOVirtual.EasedValue(0f, 1f, value, Ease.OutCubic);
            panel.rectTransform.sizeDelta = Vector2.Lerp(collapsed, expanded, size);
            float blend = Mathf.SmoothStep(0f, 1f, value / .72f);
            buttonFace.alpha = 1f - blend;
            var color = panelColor;
            color.a *= blend;
            panel.color = color;
            heading.alpha = Mathf.InverseLerp(.48f, .78f, value);
            rows.alpha = Mathf.InverseLerp(.65f, 1f, value);
        }

        public void OnPointerEnter(PointerEventData eventData) => MoveArrow(2f);
        public void OnPointerExit(PointerEventData eventData) => MoveArrow(0f);

        private void MoveArrow(float offset)
        {
            if (!closeButton.IsInteractable()) return;
            arrowImage.color = offset > 0f ? Color.white : arrowColor;
            hover?.Kill();
            hover = arrow.DOAnchorPosY(arrowRest.y + offset, .1f)
                .SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
        }
    }
}
