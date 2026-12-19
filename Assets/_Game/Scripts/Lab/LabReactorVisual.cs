using UnityEngine;
using UnityEngine.UI;

namespace Underlab.Lab
{
    /// <summary>
    /// Bình phản ứng nhiều lớp độc lập (LabReactorVisual.prefab), tái sử dụng cho cả 3 loại đạn:
    /// ReactorBase, HeaterGlow, CoolerFan, GlassBack, Liquid, BubbleAnimation,
    /// GlassFront, VaporVFX, ReactionLight, SuccessVFX.
    /// Chỉ chạy animation khi Backend báo Reacting; tự tắt toàn bộ VFX khi Lab đóng.
    /// </summary>
    public class LabReactorVisual : MonoBehaviour
    {
        [Header("Reactor Layers (Back to Front)")]
        [SerializeField] private Image reactorBase;
        [SerializeField] private LabSpriteAnimator heaterGlow;
        [SerializeField] private LabSpriteAnimator coolerFan;
        [SerializeField] private Image glassBack;
        [SerializeField] private Image liquid;
        [SerializeField] private LabSpriteAnimator bubbleAnimation;
        [SerializeField] private Image glassFront;
        [SerializeField] private LabSpriteAnimator vaporVFX;
        [SerializeField] private Image reactionLight;
        [SerializeField] private LabSpriteAnimator successVFX;

        private float baseLightAlpha;
        private float pulseSpeed = 6f;
        private float pulseAmplitude = 0.14f;
        private bool pulsing;
        private Sprite defaultBase;
        private Vector2 defaultBasePosition;
        private Vector2 defaultBaseSize;
        private bool equipmentInitialized;
        private bool usesGlass = true;

        private void OnDisable()
        {
            StopAllVFX();
        }

        public void SetEquipment(Sprite equipment)
        {
            if (!reactorBase) return;
            var rect = reactorBase.rectTransform;
            if (!equipmentInitialized)
            {
                defaultBase = reactorBase.sprite;
                defaultBasePosition = rect.anchoredPosition;
                defaultBaseSize = rect.sizeDelta;
                equipmentInitialized = true;
            }

            var sprite = equipment ? equipment : defaultBase;
            if (reactorBase.sprite == sprite) return;
            usesGlass = equipment == null;
            reactorBase.sprite = sprite;
            rect.anchoredPosition = usesGlass ? defaultBasePosition : new Vector2(0f, 150f);
            rect.sizeDelta = usesGlass ? defaultBaseSize : new Vector2(274f, 256f);
            if (glassBack) glassBack.enabled = usesGlass;
            if (glassFront) glassFront.enabled = usesGlass;
        }

        public void SetLiquid(Color color, float fillAmount)
        {
            if (liquid)
            {
                liquid.color = color;
                liquid.enabled = usesGlass && color.a > 0.01f && fillAmount > 0.01f;
                var rt = liquid.rectTransform;
                rt.localScale = new Vector3(1f, Mathf.Clamp(fillAmount, 0.25f, 1f), 1f);
            }
            if (reactionLight)
            {
                var gc = color;
                gc.a = fillAmount > 0.05f ? 0.22f : 0.08f;
                reactionLight.color = gc;
                baseLightAlpha = gc.a;
            }
        }

        public void PlayReaction(Sprite[] mainFrames, Sprite[] vaporFrames, Color lightColor, float fps = 10f, bool dimmed = false)
        {
            pulsing = true;
            pulseSpeed = dimmed ? 3f : 6f;
            pulseAmplitude = dimmed ? 0.06f : 0.14f;

            float effFps = dimmed ? Mathf.Max(4f, fps * 0.55f) : fps;
            Color fxTint = dimmed ? new Color(0.65f, 0.8f, 1f, 0.55f) : Color.white;

            if (bubbleAnimation)
            {
                bubbleAnimation.SetTint(fxTint);
                bubbleAnimation.Play(mainFrames, effFps, shouldLoop: true, restart: false);
            }
            if (vaporVFX)
            {
                vaporVFX.SetTint(fxTint);
                vaporVFX.Play(vaporFrames, effFps, shouldLoop: true, restart: false);
            }
            if (reactionLight)
            {
                var gc = lightColor;
                gc.a = dimmed ? 0.26f : 0.56f;
                reactionLight.color = gc;
                baseLightAlpha = gc.a;
            }
        }

        public void SetOverheatEffect(bool overheating, Sprite[] smokeFrames)
        {
            if (overheating)
            {
                pulsing = true;
                pulseSpeed = 11f;
                pulseAmplitude = 0.22f;
                if (reactionLight)
                {
                    reactionLight.color = new Color(1f, 0.34f, 0.16f, 0.78f);
                    baseLightAlpha = 0.72f;
                }
                if (vaporVFX && smokeFrames != null && smokeFrames.Length > 0)
                {
                    vaporVFX.SetTint(Color.white);
                    vaporVFX.Play(smokeFrames, 10f, shouldLoop: true, restart: false);
                }
            }
        }

        public void StopReaction()
        {
            pulsing = false;
            if (bubbleAnimation) bubbleAnimation.Stop();
            if (vaporVFX) vaporVFX.Stop();
            if (reactionLight)
            {
                var c = reactionLight.color;
                c.a = 0.18f;
                reactionLight.color = c;
                baseLightAlpha = 0.18f;
            }
        }

        public void StopAllVFX()
        {
            StopReaction();
            if (heaterGlow) heaterGlow.Stop();
            if (coolerFan) coolerFan.Stop();
            if (successVFX) successVFX.Stop();
        }

        public void PlayResultVFX(Sprite[] frames, float fps = 12f)
        {
            if (successVFX)
            {
                successVFX.SetTint(Color.white);
                successVFX.Play(frames, fps, shouldLoop: false, restart: true);
            }
        }

        public void SetHeaterActive(bool active, Sprite[] heaterFrames)
        {
            if (!heaterGlow) return;
            if (active && heaterFrames != null && heaterFrames.Length > 0)
                heaterGlow.Play(heaterFrames, 10f, shouldLoop: true, restart: false);
            else
                heaterGlow.Stop();
        }

        public void SetCoolerActive(bool active, Sprite[] coolerFrames, Sprite idleSprite)
        {
            if (!coolerFan) return;
            if (active && coolerFrames != null && coolerFrames.Length > 0)
                coolerFan.Play(coolerFrames, 12f, shouldLoop: true, restart: false);
            else
                coolerFan.ShowStill(idleSprite);
        }

        private ChemistryLabUI labUi;
        private void OnEnable() => labUi = GetComponentInParent<ChemistryLabUI>();

        private void Update()
        {
            if (!pulsing || !reactionLight) return;
            var c = reactionLight.color;
            c.a = Mathf.Clamp01(baseLightAlpha + Mathf.Sin((labUi ? labUi.UiTime : Time.time) * pulseSpeed) * pulseAmplitude);
            reactionLight.color = c;
        }
    }
}
