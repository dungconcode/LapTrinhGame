using DG.Tweening;
using TMPro;
using Underlab.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Underlab.UI
{
    public sealed class IntroCutsceneController : MonoBehaviour
    {
        [SerializeField] private CanvasGroup[] panels;
        [SerializeField] private CanvasGroup openingSpaceImage;
        [SerializeField] private GameObject comicBackground;
        [SerializeField, Min(0)] private float openingSpaceDuration = 2f, openingFadeOutDuration = .5f;
        [SerializeField, Min(1f)] private float openingZoomScale = 1.04f;
        [SerializeField] private CanvasGroup blackOverlay, closingQuote;
        [SerializeField, Min(0)] private float slideDuration = .75f, delayBetweenPanels = 3f, slideOffset = 40f;
        [SerializeField, Min(0)] private float waitAfterAllPanels = 2f, fadeToBlackDuration = 1f;
        [SerializeField, Min(0)] private float quoteFadeDuration = .8f, quoteHoldDuration = 2.5f, quoteFadeOutDuration = .6f;
        [SerializeField] private string gameplaySceneName = "Main_Scene";
        private Sequence sequence;
        private Vector2[] targets;
        private bool leaving, revealingTogether, closing;

        private void Start()
        {
            foreach (var label in GetComponentsInChildren<TextMeshProUGUI>(true)) label.font = GameFonts.MainTMP;
            Canvas.ForceUpdateCanvases();
            var screen = GetComponentInParent<Canvas>().GetComponent<RectTransform>().rect.size;
            targets = new Vector2[panels.Length];
            for (int i = 0; i < panels.Length; i++)
            {
                var rect = (RectTransform)panels[i].transform;
                targets[i] = rect.anchoredPosition;
                Vector2 direction = i == 2 ? Vector2.down : (i == 0 || i == 3 ? Vector2.left : Vector2.right);
                rect.anchoredPosition += Vector2.Scale(direction, screen + Vector2.one * slideOffset);
                panels[i].alpha = 0;
            }
            blackOverlay.alpha = closingQuote.alpha = 0;
            openingSpaceImage.alpha = .5f;
            comicBackground.SetActive(false);
            openingSpaceImage.transform.localScale = Vector3.one;
            sequence = DOTween.Sequence().SetUpdate(true);
            sequence.Append(Fade(openingSpaceImage, 1f, openingSpaceDuration));
            sequence.Join(openingSpaceImage.transform.DOScale(openingZoomScale, openingSpaceDuration).SetEase(Ease.InOutSine));
            sequence.Append(Fade(openingSpaceImage, 0f, openingFadeOutDuration));
            sequence.OnComplete(() =>
            {
                openingSpaceImage.gameObject.SetActive(false);
                RevealPanels(false);
            });
        }

        private void RevealPanels(bool together)
        {
            comicBackground.SetActive(true);
            sequence = DOTween.Sequence().SetUpdate(true);
            for (int i = 0; i < panels.Length; i++)
            {
                var group = panels[i];
                if (together && group.alpha >= 1f) continue;
                var rect = (RectTransform)group.transform;
                float start = together ? 0f : i * (slideDuration + delayBetweenPanels);
                sequence.Insert(start, DOTween.To(() => rect.anchoredPosition,
                    value => rect.anchoredPosition = value, targets[i], slideDuration).SetEase(Ease.OutCubic));
                sequence.Insert(start, Fade(group, 1f, slideDuration));
            }
            if (!together) sequence.AppendInterval(waitAfterAllPanels);
            sequence.AppendCallback(() => closing = true);
            sequence.Append(Fade(blackOverlay, 1f, fadeToBlackDuration));
            sequence.Append(Fade(closingQuote, 1f, quoteFadeDuration));
            sequence.AppendInterval(quoteHoldDuration);
            sequence.Append(Fade(closingQuote, 0f, quoteFadeOutDuration));
            sequence.OnComplete(Finish);
        }

        private static Tween Fade(CanvasGroup group, float alpha, float duration) =>
            DOTween.To(() => group.alpha, value => group.alpha = value, alpha, duration).SetEase(Ease.InOutSine);

        private void RevealTogether()
        {
            if (leaving || closing || revealingTogether || sequence == null) return;
            revealingTogether = true;
            sequence.Kill();
            openingSpaceImage.gameObject.SetActive(false);
            RevealPanels(true);
        }

        private void OnDestroy() => sequence?.Kill();

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)) Finish();
            else if (keyboard != null && keyboard.qKey.wasPressedThisFrame) RevealTogether();
        }

        public void Finish()
        {
            if (leaving) return;
            leaving = true;
            sequence?.Kill();
            SaveManager.LoadScene($"Assets/_Game/Scenes/{gameplaySceneName}.unity");
        }
    }
}
