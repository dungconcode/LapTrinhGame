using UnityEngine;

namespace Underlab.Defense
{
    /// <summary>
    /// Chạy chuỗi sprite VFX nhẹ cho đạn, muzzle flash và hiệu ứng nổ (không cần Animator Controller).
    /// Hỗ trợ easing, fade curve, random flip/rotation và giữ object sống cho đến khi ParticleSystem con chạy xong.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class TurretVfxSprite : MonoBehaviour
    {
        public enum ScaleEasing
        {
            Linear = 0,
            SqrtOut = 1,    // p^0.5 (hit burst bung nhanh)
            EaseOut22 = 2,  // 1 - (1 - p)^2.2 (hit ring sóng xung kích)
        }

        public enum FadeMode
        {
            Linear = 0,
            Quadratic = 1,  // 1 - p^2 (muzzle flash năng lượng)
            FastLinear = 2, // 1 - p * 1.1 (hit burst)
            Power22 = 3,    // 1 - p^2.2
        }

        [Tooltip("Danh sách frame sprite (1 frame cho hiệu ứng tĩnh hoặc nhiều frame cho spritesheet).")]
        public Sprite[] frames;
        [Min(1f)] public float fps = 24f;
        public bool loop;
        [Tooltip("Tự hủy GameObject sau khi chạy xong (dùng cho muzzle flash / hit VFX).")]
        public bool destroyOnFinish = true;
        [Tooltip("Thời lượng (giây) nếu chỉ có 1 frame hoặc muốn ép thời lượng toàn clip (> 0 với single frame).")]
        [Min(0.01f)] public float singleFrameDuration = 0.08f;
        [Tooltip("Nếu > 0, giữ GameObject sống tối thiểu thời gian này (ẩn sprite sau khi hết frame) để ParticleSystem con tan hết.")]
        [Min(0f)] public float keepAliveTime = 0f;
        [Tooltip("Độ trễ trước khi bắt đầu hiển thị (giây).")]
        [Min(0f)] public float startDelay = 0f;

        [Header("Scale & Fade")]
        public bool animateScale;
        public float startScale = 0.7f;
        public float endScale = 1.25f;
        public ScaleEasing scaleEasing = ScaleEasing.Linear;
        public bool fadeOut;
        public FadeMode fadeMode = FadeMode.Linear;

        [Header("Ngẫu nhiên hóa khi spawn")]
        public bool randomFlipX;
        public bool randomRotation;
        [Range(0f, 0.35f)] public float randomScaleJitter;

        private SpriteRenderer sr;
        private float elapsed;
        private float duration;
        private float totalLifetime;
        private Vector3 baseScale = Vector3.one;
        private Vector3 activeScale = Vector3.one;
        private Color baseColor = Color.white;
        private bool initialized;
        private bool spriteFinished;

        private void Awake()
        {
            Cache();
        }

        private void OnEnable()
        {
            Restart();
        }

        private void Cache()
        {
            if (initialized) return;
            sr = GetComponent<SpriteRenderer>();
            baseScale = transform.localScale;
            baseColor = sr ? sr.color : Color.white;
            initialized = true;
        }

        /// <summary>Phóng to hiệu ứng nổ khi kết liễu quái (giống chế độ big trong preview art).</summary>
        public void ApplyImpactMultiplier(float multiplier)
        {
            Cache();
            if (multiplier <= 0f) return;
            activeScale = baseScale * multiplier;
            if (!animateScale) transform.localScale = activeScale;
        }

        public void Restart(float durationOverride = -1f)
        {
            Cache();
            elapsed = -startDelay;
            spriteFinished = false;

            int count = frames != null ? frames.Length : 0;
            if (durationOverride > 0f)
                duration = durationOverride;
            else if (count > 1)
                duration = count / Mathf.Max(1f, fps);
            else
                duration = Mathf.Max(0.02f, singleFrameDuration);

            totalLifetime = Mathf.Max(duration, keepAliveTime);

            float jitter = randomScaleJitter > 0f ? Random.Range(1f - randomScaleJitter, 1f + randomScaleJitter) : 1f;
            activeScale = baseScale * jitter;
            if (randomFlipX && Random.value < 0.5f)
                activeScale.x = -Mathf.Abs(activeScale.x);
            else if (randomFlipX)
                activeScale.x = Mathf.Abs(activeScale.x);

            // Đạn đã được xoay theo hướng bay trước khi phát lại sprite, kể cả khi lấy từ pool.
            if (randomRotation)
                transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

            if (sr)
            {
                sr.enabled = startDelay <= 0f;
                if (count > 0 && frames[0]) sr.sprite = frames[0];
                sr.color = baseColor;
            }
            transform.localScale = animateScale ? activeScale * startScale : activeScale;
        }

        private void Update()
        {
            if (!sr) return;
            elapsed += Time.deltaTime;
            if (elapsed < 0f) return;
            if (!spriteFinished && !sr.enabled) sr.enabled = true;

            int count = frames != null ? frames.Length : 0;

            if (loop)
            {
                if (count > 1)
                {
                    int idx = Mathf.FloorToInt(elapsed * fps) % count;
                    sr.sprite = frames[idx];
                }
                return;
            }

            if (!spriteFinished)
            {
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.001f, duration));
                if (count > 1)
                {
                    int idx = Mathf.Clamp(Mathf.FloorToInt(t * count), 0, count - 1);
                    sr.sprite = frames[idx];
                }
                if (animateScale)
                {
                    float st = EvaluateScaleEasing(t);
                    transform.localScale = activeScale * Mathf.Lerp(startScale, endScale, st);
                }
                if (fadeOut)
                {
                    Color c = baseColor;
                    c.a = baseColor.a * EvaluateFade(t);
                    sr.color = c;
                }

                if (elapsed >= duration)
                {
                    spriteFinished = true;
                    sr.enabled = false;
                }
            }

            if (elapsed >= totalLifetime)
            {
                if (destroyOnFinish) Destroy(gameObject);
                else gameObject.SetActive(false);
            }
        }

        private float EvaluateScaleEasing(float t)
        {
            switch (scaleEasing)
            {
                case ScaleEasing.SqrtOut:
                    return Mathf.Sqrt(t);
                case ScaleEasing.EaseOut22:
                    return 1f - Mathf.Pow(1f - t, 2.2f);
                default:
                    return t;
            }
        }

        private float EvaluateFade(float t)
        {
            switch (fadeMode)
            {
                case FadeMode.Quadratic:
                    return Mathf.Clamp01(1f - t * t);
                case FadeMode.FastLinear:
                    return Mathf.Clamp01(1f - t * 1.1f);
                case FadeMode.Power22:
                    return Mathf.Clamp01(1f - Mathf.Pow(t, 2.2f));
                default:
                    return Mathf.Clamp01(1f - t);
            }
        }
    }
}
