using System;
using UnityEngine;
using UnityEngine.UI;

namespace Underlab.Lab
{
    /// <summary>
    /// Phát spritesheet pixel art trên UI Image theo FPS cấu hình (8-12 FPS),
    /// giữ tâm ổn định, hỗ trợ lặp liền mạch hoặc chạy 1 lần. Tự dừng khi đóng Lab.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class LabSpriteAnimator : MonoBehaviour
    {
        [SerializeField] private Image targetImage;
        [SerializeField] private Sprite[] frames;
        [SerializeField, Range(1f, 30f)] private float fps = 10f;
        [SerializeField] private bool loop = true;
        [SerializeField] private bool hideWhenStopped = true;

        public event Action OnCompleted;
        public bool IsPlaying { get; private set; }

        private float timer;
        private int index;

        private void Awake()
        {
            if (!targetImage) targetImage = GetComponent<Image>();
            if (hideWhenStopped && !IsPlaying && targetImage) targetImage.enabled = false;
        }

        private void OnDisable()
        {
            Stop();
        }

        public void Play(Sprite[] newFrames, float newFps = 10f, bool shouldLoop = true, bool restart = true)
        {
            if (!targetImage) targetImage = GetComponent<Image>();
            if (newFrames == null || newFrames.Length == 0)
            {
                Stop();
                return;
            }
            bool same = frames == newFrames && IsPlaying;
            frames = newFrames;
            fps = Mathf.Max(1f, newFps);
            loop = shouldLoop;
            if (restart || !same)
            {
                index = 0;
                timer = 0f;
            }
            IsPlaying = true;
            targetImage.enabled = true;
            targetImage.sprite = frames[index];
        }

        public void SetTint(Color color)
        {
            if (!targetImage) targetImage = GetComponent<Image>();
            if (targetImage) targetImage.color = color;
        }

        public void Stop()
        {
            IsPlaying = false;
            timer = 0f;
            index = 0;
            if (!targetImage) targetImage = GetComponent<Image>();
            if (targetImage && hideWhenStopped) targetImage.enabled = false;
        }

        public void ShowStill(Sprite sprite)
        {
            Stop();
            if (!targetImage || !sprite) return;
            targetImage.sprite = sprite;
            targetImage.enabled = true;
        }

        private ChemistryLabUI labUi;
        private void OnEnable() => labUi = GetComponentInParent<ChemistryLabUI>();

        private void Update()
        {
            if (!IsPlaying || frames == null || frames.Length == 0) return;
            timer += labUi && labUi.Unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            float frameDuration = 1f / fps;
            if (timer < frameDuration) return;
            timer -= frameDuration;
            index++;
            if (index >= frames.Length)
            {
                if (loop)
                {
                    index = 0;
                }
                else
                {
                    Stop();
                    OnCompleted?.Invoke();
                    return;
                }
            }
            if (targetImage) targetImage.sprite = frames[index];
        }
    }
}
