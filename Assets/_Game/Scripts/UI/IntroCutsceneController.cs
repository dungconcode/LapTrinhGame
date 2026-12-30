using DG.Tweening;
using TMPro;
using Underlab.Art;
using Underlab.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Underlab.UI
{
    public sealed class IntroCutsceneController : MonoBehaviour
    {
        private const string HoldRingArtId = "ui_hold_ring";

        [SerializeField] private CanvasGroup[] panels;
        [SerializeField] private CanvasGroup openingSpaceImage;
        [SerializeField] private GameObject comicBackground;
        [SerializeField, Min(0)] private float openingSpaceDuration = 2f, openingFadeOutDuration = .5f;
        [SerializeField, Min(1f)] private float openingZoomScale = 1.04f;
        [SerializeField] private CanvasGroup blackOverlay, closingQuote;
        [SerializeField, Min(0)] private float slideDuration = .75f, delayBetweenPanels = 3f, slideOffset = 40f;
        [SerializeField, Min(0)] private float waitAfterAllPanels = 2f, waitAfterRevealTogether = 1.2f, fadeToBlackDuration = 1f;
        [SerializeField, Min(0)] private float quoteFadeDuration = .8f, quoteHoldDuration = 2.5f, quoteFadeOutDuration = .6f;
        [SerializeField] private string gameplaySceneName = "Main_Scene";

        [Header("Hold Q Skip UI")]
        [SerializeField] private Image holdSkipRingTrack;
        [SerializeField] private Image holdSkipRingFill;
        [SerializeField] private TextMeshProUGUI skipPromptLabel;
        [SerializeField, Min(0.1f)] private float holdToRevealDuration = 0.85f;
        [SerializeField, Min(0.5f)] private float holdDecaySpeed = 2.5f;

        [Header("Audio")]
        [SerializeField] private AudioClip introMusic;
        [SerializeField, Range(0f, 1f)] private float musicVolume = .065f;

        private AudioSource music;
        private float musicGain;
        private Sequence sequence;
        private Vector2[] targets;
        private bool leaving, revealingTogether, closing, requireQRelease;
        private float holdProgress;

        private void Start()
        {
            AudioListener.pause = false;
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetInt("underlab.audio.master", 10) / 10f);
            if (introMusic)
            {
                music = gameObject.AddComponent<AudioSource>();
                music.clip = introMusic;
                music.loop = true;
                music.volume = 0f;
                music.Play();
            }

            foreach (var label in GetComponentsInChildren<TextMeshProUGUI>(true)) label.font = GameFonts.MainTMP;
            SetupHoldRingVisuals();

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

        private void SetupHoldRingVisuals()
        {
            var ringSprite = ArtDatabase.GetSprite(HoldRingArtId);
            if (holdSkipRingTrack != null)
            {
                if (ringSprite != null) holdSkipRingTrack.sprite = ringSprite;
                holdSkipRingTrack.type = Image.Type.Simple;
                holdSkipRingTrack.color = new Color(0.36f, 0.39f, 0.44f, 0.88f);
            }

            if (holdSkipRingFill != null)
            {
                if (ringSprite != null) holdSkipRingFill.sprite = ringSprite;
                holdSkipRingFill.type = Image.Type.Filled;
                holdSkipRingFill.fillMethod = Image.FillMethod.Radial360;
                holdSkipRingFill.fillOrigin = (int)Image.Origin360.Top;
                holdSkipRingFill.fillClockwise = true;
                holdSkipRingFill.fillAmount = 0f;
                holdSkipRingFill.color = Color.white;
            }

            if (skipPromptLabel != null)
                skipPromptLabel.text = "Giữ Q để bỏ qua";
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
            float holdAfter = together ? waitAfterRevealTogether : waitAfterAllPanels;
            if (holdAfter > 0f) sequence.AppendInterval(holdAfter);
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
            requireQRelease = true;
            sequence.Kill();
            openingSpaceImage.gameObject.SetActive(false);
            RevealPanels(true);
        }

        private void OnDestroy() => sequence?.Kill();

        private void Update()
        {
            if (music)
            {
                musicGain = Mathf.MoveTowards(musicGain, 1f, Time.unscaledDeltaTime / 2f);
                music.volume = musicGain * musicVolume * Mathf.Clamp01(PlayerPrefs.GetInt("underlab.audio.music", 9) / 10f);
            }
            if (leaving) return;

            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame))
            {
                Finish();
                return;
            }

            bool holdingQ = keyboard != null && keyboard.qKey.isPressed;
            UpdateHoldQ(holdingQ, Time.unscaledDeltaTime);
        }

        // Xử lý giữ phím Q: lấp đầy vòng tròn trắng từ 0 -> 1 rồi bung toàn bộ frame cùng lúc.
        // Nếu người chơi giữ tiếp lần nữa sau khi đã nhả Q, bỏ qua thẳng vào gameplay.
        private void UpdateHoldQ(bool holdingQ, float dt)
        {
            if (requireQRelease)
            {
                if (!holdingQ)
                {
                    requireQRelease = false;
                    holdProgress = 0f;
                    ApplyHoldRingVisual(0f);
                }
                return;
            }

            if (holdingQ)
            {
                holdProgress = Mathf.MoveTowards(holdProgress, 1f, dt / Mathf.Max(0.1f, holdToRevealDuration));
                ApplyHoldRingVisual(holdProgress);

                if (holdProgress >= 1f)
                {
                    if (!revealingTogether && !closing)
                        RevealTogether();
                    else
                        Finish();
                }
            }
            else if (holdProgress > 0f)
            {
                holdProgress = Mathf.MoveTowards(holdProgress, 0f, dt * holdDecaySpeed);
                ApplyHoldRingVisual(holdProgress);
            }
        }

        private void ApplyHoldRingVisual(float progress)
        {
            if (holdSkipRingFill != null)
                holdSkipRingFill.fillAmount = Mathf.Clamp01(progress);

            if (holdSkipRingTrack != null)
            {
                float scale = 1f + 0.08f * Mathf.Clamp01(progress);
                holdSkipRingTrack.transform.parent.localScale = new Vector3(scale, scale, 1f);
            }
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
