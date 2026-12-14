using UnityEngine;
using Underlab.Art;
using Underlab.Core;
using Underlab.Mining;

namespace Underlab.Player
{
    /// <summary>Camera bám theo player, mượt, không đi ra ngoài map.</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private TerrainGenerator terrain;
        [SerializeField] private Vector2 offset = new Vector2(0f, 0.5f);
        [SerializeField, Min(0f)] private float smoothTime = 0.15f;
        [Tooltip("Cho camera nhìn lên trời bao nhiêu ô phía trên mặt đất")]
        [SerializeField] private float skyMargin = 6f;
        [SerializeField] private float combatCameraY = 9f;
        [SerializeField, Min(0f)] private float verticalSmoothTime = 0.25f;

        private Camera cam;
        private float horizontalVelocity, verticalVelocity;

        public Transform Target { get => target; set => target = value; }

        private Vector3 basePos;
        private float shakeAmp, shakeTime, shakeDuration;
        private int lastBaseHp = -1;
        private bool defensePhase;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            basePos = transform.position;
        }

        private void OnEnable()
        {
            GameEvents.BaseHpChanged += OnBaseHpChanged;
            GameEvents.PhaseChanged += OnPhaseChanged;
            Fx.ShakeRequested += Shake;
        }

        private void OnDisable()
        {
            GameEvents.BaseHpChanged -= OnBaseHpChanged;
            GameEvents.PhaseChanged -= OnPhaseChanged;
            Fx.ShakeRequested -= Shake;
            lastBaseHp = -1;
        }

        private void OnPhaseChanged(GamePhase phase) => defensePhase = phase == GamePhase.Defense;

        private void OnBaseHpChanged(int current, int maximum)
        {
            if (lastBaseHp >= 0 && current < lastBaseHp) Shake(.09f, .18f);
            lastBaseHp = current;
        }

        /// <summary>Rung camera (vd cảnh báo wave, nổ). amplitude tính bằng ô.</summary>
        public void Shake(float amplitude, float duration)
        {
            if (amplitude >= shakeAmp * (shakeTime / Mathf.Max(0.0001f, shakeDuration)))
            {
                shakeAmp = amplitude;
                shakeTime = shakeDuration = duration;
            }
        }

        private void LateUpdate()
        {
            if (target == null) return;
            var desired = (Vector3)((Vector2)target.position + offset);
            bool surfaceView = !target.gameObject.activeInHierarchy;
            if (surfaceView) desired.y += 2f;
            // Kẹp đích trước khi làm mượt để camera không bị kéo giật theo biên map khi đổi zoom.
            desired = Clamp(desired, surfaceView);
            float desiredY = surfaceView && defensePhase ? combatCameraY : desired.y;
            float cameraY = Mathf.SmoothDamp(basePos.y, desiredY, ref verticalVelocity,
                verticalSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            if (Mathf.Abs(cameraY - desiredY) < 0.001f)
            {
                cameraY = desiredY;
                verticalVelocity = 0f;
            }
            basePos.x = Mathf.SmoothDamp(basePos.x, desired.x, ref horizontalVelocity, smoothTime);
            basePos.y = cameraY;
            basePos.z = transform.position.z;

            var shake = Vector3.zero;
            if (shakeTime > 0f)
            {
                shakeTime -= Time.deltaTime;
                float k = shakeAmp * Mathf.Clamp01(shakeTime / shakeDuration);
                shake = (Vector3)(Random.insideUnitCircle * k);
            }
            transform.position = basePos + shake;
        }

        private Vector3 Clamp(Vector3 p, bool surfaceView)
        {
            if (terrain == null || !cam.orthographic) return p;
            var b = terrain.WorldBounds;
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;

            float minX = b.min.x + halfW, maxX = b.max.x - halfW;
            float minY = b.min.y + halfH, maxY = b.max.y + skyMargin - halfH;
            p.x = minX > maxX ? b.center.x : Mathf.Clamp(p.x, minX, maxX);
            if (!surfaceView) p.y = minY > maxY ? b.center.y : Mathf.Clamp(p.y, minY, maxY);
            return p;
        }
    }
}
