using UnityEngine;
using DG.Tweening;
using Underlab.Art;
using Underlab.Core;
using Underlab.Defense;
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

        [SerializeField] private Vector3 baseAnchor = new Vector3(.57f, 1.49f, -10f);
        [SerializeField, Min(.01f)] private float transitionSeconds = 1f;
        [SerializeField] private Ease transitionEase = Ease.InOutSine;
        private Tween transition;
        private float baseWeight;
        private bool anchoring;
        private PlayerController player;
        private Camera cam;
        private float normalSize, lastSize;
        private float horizontalVelocity, verticalVelocity;

        public Transform Target { get => target; set => target = value; }
        public Vector3 ShakeOffset { get; private set; }

        private Vector3 basePos;
        private float shakeAmp, shakeTime, shakeDuration;
        private int lastBaseHp = -1;
        private bool defensePhase;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            lastSize = normalSize = cam.orthographicSize;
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
            ShakeOffset = Vector3.zero;
            lastBaseHp = -1;
            transition?.Kill();
            anchoring = false;
            baseWeight = 0f;
        }

        private void OnPhaseChanged(GamePhase phase) => defensePhase = phase == GamePhase.Defense;

        internal void SnapToTarget()
        {
            if (!target) return;
            player = target.GetComponent<PlayerController>();
            var desired = Clamp((Vector2)target.position + offset, false);
            desired.z = transform.position.z;
            basePos = desired;
            horizontalVelocity = verticalVelocity = 0f;
            transition?.Kill();
            anchoring = player && player.InBase;
            baseWeight = anchoring ? 1f : 0f;
            transform.position = Vector3.Lerp(basePos, baseAnchor, baseWeight);
        }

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
            // Giữ nguyên vị trí theo dõi dưới hầm để trả camera ngay sau tiếng gầm.
            if (Boss2Events.InCinematic)
            {
                ShakeOffset = SampleShake();
                transform.position = new Vector3(baseAnchor.x, combatCameraY, basePos.z) + ShakeOffset;
                return;
            }
            if (target == null) return;
            var desired = (Vector3)((Vector2)target.position + offset);
            if (!player || player.transform != target) player = target.GetComponent<PlayerController>();
            bool mounted = !target.gameObject.activeInHierarchy;
            bool inBase = player && player.InBase;
            // Hạ góc nhìn ngay khi pháo bắt đầu thu zoom để người chơi vẫn nằm trong khung.
            bool wideView = cam.orthographicSize > normalSize && cam.orthographicSize >= lastSize;
            lastSize = cam.orthographicSize;
            bool combatView = (mounted && defensePhase) || (inBase && wideView);
            bool surfaceView = mounted || combatView;
            // Khi lên pháo, nhân vật ẩn ở ghế bên phải. Giữ khung hình theo tâm base.
            if (surfaceView) desired = baseAnchor;
            // Kẹp đích trước khi làm mượt để camera không bị kéo giật theo biên map khi đổi zoom.
            desired = Clamp(desired, surfaceView);
            if (inBase && !mounted && !combatView && cam.orthographicSize > normalSize)
                desired = baseAnchor;
            float desiredY = combatView ? combatCameraY : desired.y;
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

            bool inside = !combatView && (inBase || mounted);
            if (anchoring != inside)
            {
                anchoring = inside;
                transition?.Kill();
                float goal = inside ? 1f : 0f;
                transition = DOTween.To(() => baseWeight, value => baseWeight = value, goal,
                    transitionSeconds * Mathf.Abs(goal - baseWeight)).SetEase(transitionEase).SetUpdate(true);
            }
            ShakeOffset = SampleShake();
            transform.position = Vector3.Lerp(basePos, baseAnchor, baseWeight) + ShakeOffset;
        }

        private Vector3 SampleShake()
        {
            if (Time.timeScale == 0f) return ShakeOffset;
            if (shakeTime <= 0f) return Vector3.zero;
            shakeTime -= Time.deltaTime;
            return Random.insideUnitCircle * (shakeAmp * Mathf.Clamp01(shakeTime / shakeDuration));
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
