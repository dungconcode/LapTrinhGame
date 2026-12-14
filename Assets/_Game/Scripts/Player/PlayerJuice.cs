using System;
using UnityEngine;
using Underlab.Art;
using Underlab.Mining;

namespace Underlab.Player
{
    /// <summary>
    /// A15 — "Juice" cho thợ mỏ (chỉ hình ảnh, không đổi va chạm):
    ///  - Nhún khi tiếp đất (mạnh theo tốc độ rơi) + bụi
    ///  - Duỗi người khi bắt đầu bay jetpack, rung nhẹ khi đang khoan
    ///  - Rung camera nhẹ mỗi lần vỡ 1 ô đất
    /// Squash/stretch & jitter áp trực tiếp lên gốc hiển thị của SkeletonRenderer (đã bỏ Ghost fade cũ).
    /// </summary>
    [DefaultExecutionOrder(15)]
    [RequireComponent(typeof(PlayerController))]
    public class PlayerJuice : MonoBehaviour
    {
        [SerializeField] private float landSquash = 0.28f;
        [SerializeField] private float minLandSpeed = 3f;
        [SerializeField] private float springStiffness = 260f;
        [SerializeField] private float springDamping = 16f;
        [SerializeField] private float drillJitter = 0.03f;
        [SerializeField] private float breakShake = 0.06f;

        /// <summary>Tiếp đất (tốc độ rơi lúc chạm, ô/giây).</summary>
        public event Action<float> Landed;

        private PlayerController player;
        private Drill drill;
        private CameraFollow cam;
        private SkeletonAnimator skeleton;
        private SkeletonRenderer skelRenderer;
        private Vector2 scale = Vector2.one, scaleVel;
        private bool wasCrouching;
        private float nextFootDust;
        private bool wasGrounded = true, wasThrusting;
        private float lastFallSpeed;

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            drill = GetComponent<Drill>();
            if (Camera.main != null) cam = Camera.main.GetComponent<CameraFollow>();
            skeleton = player.Skeleton;
            skelRenderer = skeleton != null ? skeleton.Renderer : GetComponent<SkeletonRenderer>();
        }

        private void OnEnable()
        {
            if (drill != null) drill.OnCellBroken += OnBroken;
            wasGrounded = true;
        }

        private void OnDisable()
        {
            if (drill != null) drill.OnCellBroken -= OnBroken;
        }

        private void OnBroken(Vector3Int cell, TerrainCell data)
        {
            if (cam != null) cam.Shake(breakShake, 0.1f);
            Kick(new Vector2(0.12f, -0.12f));
        }

        private void FixedUpdate()
        {
            if (!player.IsGrounded) lastFallSpeed = Mathf.Max(0f, -player.Body.linearVelocity.y);
        }

        private void Update()
        {
            // Tiếp đất
            if (player.IsGrounded && !wasGrounded)
            {
                float speed = lastFallSpeed;
                if (speed >= minLandSpeed)
                {
                    float k = Mathf.Clamp01(speed / 12f);
                    Kick(new Vector2(landSquash * k, -landSquash * k));
                    ArtFx.Spawn("fx_block_break", transform.position + Vector3.up * 0.05f, 9, 0.45f + 0.3f * k);
                    Fx.LandDust(transform.position + Vector3.up * 0.05f, k);
                }
                Landed?.Invoke(speed);
                lastFallSpeed = 0f;
            }
            wasGrounded = player.IsGrounded;

            // Bắt đầu bay: nhún khi lấy đà, kéo dãn khi lửa bắt đầu đẩy
            if (player.IsCrouching && !wasCrouching) Kick(new Vector2(0.12f, -0.2f));
            wasCrouching = player.IsCrouching;
            if (player.ThrustActive && !wasThrusting)
            {
                Kick(new Vector2(-0.14f, 0.2f));
                if (player.IsGrounded) Fx.JetBurst(transform.position + Vector3.up * 0.05f);
            }
            // Bụi chân khi chạy nhanh trên đất
            if (player.IsGrounded && Mathf.Abs(player.Body.linearVelocity.x) > 2.5f && Time.time >= nextFootDust)
            {
                nextFootDust = Time.time + 0.16f;
                Fx.FootDust(transform.position + Vector3.up * 0.04f, player.Facing);
            }
            wasThrusting = player.ThrustActive;

            // Lò xo đưa scale về (1,1)
            Vector2 force = (Vector2.one - scale) * springStiffness - scaleVel * springDamping;
            scaleVel += force * Time.deltaTime;
            scale += scaleVel * Time.deltaTime;
        }

        private void LateUpdate()
        {
            if (skeleton == null) skeleton = player.Skeleton;
            if (skeleton == null && skelRenderer == null) skelRenderer = GetComponent<SkeletonRenderer>();
            if (skeleton == null && skelRenderer == null) return;

            Vector3 jitter = Vector3.zero;
            if (drill != null && drill.IsDrilling)
                jitter = (Vector3)(UnityEngine.Random.insideUnitCircle * drillJitter);

            // Scale quanh chân (gốc rig ở y=0) áp lên cả Rig 3/4 lẫn Rig 1/2
            if (skeleton != null) skeleton.SetRootScaleAndOffset(scale, jitter);
            else skelRenderer.SetRootScaleAndOffset(scale, jitter);
        }

        /// <summary>Đẩy scale lệch đi rồi lò xo tự kéo về (x dương = béo ra, y âm = lùn xuống).</summary>
        public void Kick(Vector2 delta)
        {
            scale += delta;
            scale.x = Mathf.Clamp(scale.x, 0.6f, 1.5f);
            scale.y = Mathf.Clamp(scale.y, 0.6f, 1.5f);
        }
    }
}
