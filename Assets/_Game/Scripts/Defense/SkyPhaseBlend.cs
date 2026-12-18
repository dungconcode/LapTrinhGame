using Underlab.Art;
using Underlab.Core;
using UnityEngine;

namespace Underlab.Defense
{
    /// <summary>
    /// Gắn vào lớp trời (object nền "1"). Nghe Boss2Events.SkyBurning(true) rồi chuyển dần sang trời cam đỏ:
    /// crossfade sang sprite skyArtId bằng một SpriteRenderer chồng lên (con của lớp trời => cùng vị trí, scale, parallax),
    /// đồng thời nhuộm các lớp back/fog. Chưa có sprite thì nhuộm chính lớp trời.
    /// Đã chuyển thì giữ tới hết lượt; vào wave mới, về pha đào hoặc tải lại scene thì trả về ban đầu.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SkyPhaseBlend : MonoBehaviour
    {
        [SerializeField] private FinalWaveConfig config;
        [Tooltip("Các lớp núi (back 1/2/3) nhuộm theo backTint")]
        [SerializeField] private SpriteRenderer[] backLayers = new SpriteRenderer[0];
        [Tooltip("Các lớp sương (Fog1/Fog2) nhuộm theo fogTint")]
        [SerializeField] private SpriteRenderer[] fogLayers = new SpriteRenderer[0];

        private SpriteRenderer sky, overlay;
        private Color skyColor;
        private Color[] backColors, fogColors;
        private bool burning;
        private float progress;

        private void Awake()
        {
            sky = GetComponent<SpriteRenderer>();
            skyColor = sky.color;
            backColors = Capture(backLayers);
            fogColors = Capture(fogLayers);
        }

        private void OnEnable()
        {
            Boss2Events.SkyBurning += OnSkyBurning;
            GameEvents.WaveStarted += OnWaveStarted;
            GameEvents.PhaseChanged += OnPhaseChanged;
        }

        private void OnDisable()
        {
            Boss2Events.SkyBurning -= OnSkyBurning;
            GameEvents.WaveStarted -= OnWaveStarted;
            GameEvents.PhaseChanged -= OnPhaseChanged;
        }

        // Chỉ bật một chiều: false không đổi lại nền (theo thiết kế).
        private void OnSkyBurning(bool on)
        {
            if (!on || burning) return;
            burning = true;
            if (!overlay) overlay = CreateOverlay();
        }

        private void OnWaveStarted(int wave) => ResetSky();

        private void OnPhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.Mining) ResetSky();
        }

        public void ResetSky()
        {
            burning = false;
            progress = 0f;
            Apply(0f);
        }

        private void Update()
        {
            if (!burning || progress >= 1f) return;
            float seconds = config ? config.skyBlendSeconds : 2f;
            progress = Mathf.Min(1f, progress + Time.deltaTime / Mathf.Max(.01f, seconds));
            Apply(Mathf.SmoothStep(0f, 1f, progress));
        }

        private void Apply(float t)
        {
            if (!sky) return;
            // Mảng lớp có thể được gán sau Awake (thêm component lúc chạy) => chụp lại màu gốc.
            if (backColors == null || backColors.Length != backLayers.Length) backColors = Capture(backLayers);
            if (fogColors == null || fogColors.Length != fogLayers.Length) fogColors = Capture(fogLayers);
            Color skyTint = config ? config.skyFallbackTint : new Color(1f, .5f, .32f);
            Color backTint = config ? config.backTint : Color.white;
            Color fogTint = config ? config.fogTint : Color.white;
            if (overlay)
            {
                var c = skyColor;
                c.a *= t;
                overlay.color = c;
                overlay.enabled = t > 0f;
                sky.color = skyColor;
            }
            else sky.color = Color.Lerp(skyColor, skyColor * skyTint, t);
            Tint(backLayers, backColors, backTint, t);
            Tint(fogLayers, fogColors, fogTint, t);
        }

        private SpriteRenderer CreateOverlay()
        {
            string id = config ? config.skyArtId : "sky_0v2";
            var sprite = string.IsNullOrEmpty(id) ? null : ArtDatabase.GetSprite(id);
            if (!sprite) return null; // chưa có hình => nhuộm lớp trời gốc
            var go = new GameObject("SkyBurningOverlay", typeof(SpriteRenderer));
            go.transform.SetParent(transform, false);
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = sky.sharedMaterial;
            sr.sortingLayerID = sky.sortingLayerID;
            sr.sortingOrder = sky.sortingOrder + 1;
            sr.flipX = sky.flipX;
            sr.flipY = sky.flipY;
            // Phủ đúng khung lớp trời dù hình mới khác kích thước.
            Vector2 from = sky.sprite ? (Vector2)sky.sprite.bounds.size : Vector2.one;
            Vector2 to = sprite.bounds.size;
            if (to.x > 0f && to.y > 0f) go.transform.localScale = new Vector3(from.x / to.x, from.y / to.y, 1f);
            if (sky.sprite) go.transform.localPosition = sky.sprite.bounds.center - sprite.bounds.center;
            sr.color = new Color(skyColor.r, skyColor.g, skyColor.b, 0f);
            return sr;
        }

        private static Color[] Capture(SpriteRenderer[] layers)
        {
            var colors = new Color[layers.Length];
            for (int i = 0; i < layers.Length; i++) colors[i] = layers[i] ? layers[i].color : Color.white;
            return colors;
        }

        private static void Tint(SpriteRenderer[] layers, Color[] baseColors, Color tint, float t)
        {
            for (int i = 0; i < layers.Length; i++)
                if (layers[i]) layers[i].color = Color.Lerp(baseColors[i], baseColors[i] * tint, t);
        }
    }
}
