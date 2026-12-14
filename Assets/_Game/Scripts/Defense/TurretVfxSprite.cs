using UnityEngine;

namespace Underlab.Defense
{
    /// <summary>
    /// Chạy chuỗi sprite VFX nhẹ cho đạn, muzzle flash và hiệu ứng nổ (không cần Animator Controller).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class TurretVfxSprite : MonoBehaviour
    {
        [Tooltip("Danh sách frame sprite (1 frame cho hiệu ứng tĩnh hoặc nhiều frame cho spritesheet).")]
        public Sprite[] frames;
        [Min(1f)] public float fps = 24f;
        public bool loop;
        [Tooltip("Tự hủy GameObject sau khi chạy xong (dùng cho muzzle flash / hit VFX).")]
        public bool destroyOnFinish = true;
        [Tooltip("Thời lượng tối thiểu (giây) nếu chỉ có 1 frame (vd 0.08s cho muzzle flash).")]
        [Min(0.01f)] public float singleFrameDuration = 0.08f;

        [Header("Scale & Fade (tùy chọn cho hiệu ứng 1 frame)")]
        public bool animateScale;
        public float startScale = 0.7f;
        public float endScale = 1.25f;
        public bool fadeOut;

        private SpriteRenderer sr;
        private float elapsed;
        private float duration;
        private Vector3 baseScale = Vector3.one;
        private Color baseColor = Color.white;
        private bool initialized;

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

        public void Restart(float durationOverride = -1f)
        {
            Cache();
            elapsed = 0f;
            int count = frames != null ? frames.Length : 0;
            if (durationOverride > 0f)
                duration = durationOverride;
            else if (count > 1)
                duration = count / Mathf.Max(1f, fps);
            else
                duration = Mathf.Max(0.02f, singleFrameDuration);

            if (sr)
            {
                if (count > 0 && frames[0]) sr.sprite = frames[0];
                sr.color = baseColor;
            }
            transform.localScale = animateScale ? baseScale * startScale : baseScale;
        }

        private void Update()
        {
            if (!sr) return;
            elapsed += Time.deltaTime;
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

            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.001f, duration));
            if (count > 1)
            {
                int idx = Mathf.Clamp(Mathf.FloorToInt(t * count), 0, count - 1);
                sr.sprite = frames[idx];
            }
            if (animateScale)
                transform.localScale = baseScale * Mathf.Lerp(startScale, endScale, t);
            if (fadeOut)
            {
                Color c = baseColor;
                c.a = baseColor.a * (1f - t);
                sr.color = c;
            }

            if (elapsed >= duration)
            {
                if (destroyOnFinish) Destroy(gameObject);
                else gameObject.SetActive(false);
            }
        }
    }
}
