using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Underlab.Core;
using Underlab.Player;
using Underlab.UI;

namespace Underlab.Mining
{
    /// <summary>
    /// A10 — Cảnh báo wave cho người đang ở DƯỚI ĐẤT:
    ///  - Từ lúc WaveWarning: bíp mỗi giây (3s cuối bíp cao + dồn), viền đỏ nhịp đập, rung nhẹ
    ///  - Khi wave bắt đầu mà vẫn dưới đất: banner cảnh báo ui_wave_warning "WAVE ĐẾN — VỀ BASE!", rung mạnh
    /// Ở trên mặt đất thì im (người chơi đã thấy đồng hồ).
    /// </summary>
    public class WaveAlert : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private CameraFollow cameraFollow;
        [SerializeField] private Color vignetteColor = new Color(0.80f, 0.26f, 0.33f, 1f);
        [SerializeField, Range(0f, 1f)] private float vignetteMaxAlpha = 0.55f;
        [SerializeField, Range(0f, 1f)] private float volume = 0.35f;

        [SerializeField] private AudioSource audioSource;
        private AudioClip beepLow, beepHigh;
        [SerializeField] private RawImage vignette;
        [SerializeField] private GameObject bannerRoot;
        [SerializeField] private TextMeshProUGUI bannerText;
        private Vector3 bannerScale;
        private bool warning, defense;
        private int lastBeepSecond = -1;
        private float bannerTime;

        private bool Underground => player != null && player.Depth > 0;

        private void Awake()
        {
#if UNITY_EDITOR
            if (HudBindings.BindLegacy(this)) return;
#endif
            if (!HudBindings.Validate(this)) { enabled = false; return; }
            bannerScale = bannerRoot.transform.localScale;
            beepLow = MakeBeep(660f, 0.12f);
            beepHigh = MakeBeep(990f, 0.1f);
        }

        private void OnEnable()
        {
            GameEvents.WaveWarning += OnWarning;
            GameEvents.WaveCountdown += OnCountdown;
            GameEvents.PhaseChanged += OnPhase;
        }

        private void OnDisable()
        {
            GameEvents.WaveWarning -= OnWarning;
            GameEvents.WaveCountdown -= OnCountdown;
            GameEvents.PhaseChanged -= OnPhase;
        }

        private void OnWarning(int wave) => warning = true;

        private void OnCountdown(float seconds)
        {
            if (!warning || !Underground) return;
            int s = Mathf.CeilToInt(seconds);
            if (s == lastBeepSecond) return;
            lastBeepSecond = s;
            bool last = s <= 3;
            audioSource.PlayOneShot(last ? beepHigh : beepLow, volume);
            if (cameraFollow != null) cameraFollow.Shake(last ? 0.12f : 0.06f, 0.25f);
        }

        private void OnPhase(GamePhase p)
        {
            defense = p == GamePhase.Defense;
            if (p == GamePhase.Mining)
            {
                warning = false;
                lastBeepSecond = -1;
            }
            if (defense && Underground)
            {
                bannerTime = 2.5f;
                audioSource.PlayOneShot(beepHigh, volume);
                if (cameraFollow != null) cameraFollow.Shake(0.3f, 0.6f);
            }
        }

        private void Update()
        {
            bool show = (warning || defense) && Underground;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (defense ? 9f : 6f));
            var c = vignetteColor;
            c.a = show ? Mathf.Lerp(0.25f, 1f, pulse) * vignetteMaxAlpha : 0f;
            vignette.color = c;

            bannerTime -= Time.deltaTime;
            bool showBanner = bannerTime > 0f;
            if (bannerRoot.activeSelf != showBanner) bannerRoot.SetActive(showBanner);
            if (showBanner) bannerRoot.transform.localScale = bannerScale * (1f + 0.04f * pulse);
        }

        // ---------------- Tạo tài nguyên bằng code ----------------

        private static AudioClip MakeBeep(float freq, float seconds)
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float env = Mathf.Min(1f, i / (rate * 0.005f)) * (1f - (float)i / n);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.8f;
            }
            var clip = AudioClip.Create($"beep_{freq}", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
