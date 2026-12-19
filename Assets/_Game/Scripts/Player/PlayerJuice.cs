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
        private SpriteRenderer visual;
        private Animator animator;
        private Transform visualRoot;
        private Vector2 scale = Vector2.one, scaleVel;
        private float nextFootDust;
        private bool wasGrounded = true, wasThrusting;
        private float lastFallSpeed;
        private float fallTime;
        private ArtDatabase.Entry fallArt;

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            drill = GetComponent<Drill>();
            if (Camera.main != null) cam = Camera.main.GetComponent<CameraFollow>();
            visual = player.VisualRenderer;
            animator = GetComponent<Animator>();
            fallArt = ArtDatabase.Get("char_player_fall");
            if (visual) visualRoot = visual.transform.parent;
        }

        private void OnEnable()
        {
            if (drill != null) drill.OnCellBroken += OnBroken;
            wasGrounded = true;
            fallTime = 0f;
        }

        private void OnDisable()
        {
            if (drill != null) drill.OnCellBroken -= OnBroken;
            if (visualRoot) ResetVisual();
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
                bool continuousDownDrill = drill != null && drill.IsHoldingDownDrillPose;
                if (continuousDownDrill)
                {
                    // Đang đào thẳng xuống qua ô kế tiếp: chỉ nhún nhẹ thay vì bật hiệu ứng rơi mạnh.
                    Kick(new Vector2(0.06f, -0.06f));
                }
                else
                {
                    if (speed >= minLandSpeed)
                    {
                        float k = Mathf.Clamp01(speed / 12f);
                        Kick(new Vector2(landSquash * k, -landSquash * k));
                        var feet = transform.position + Vector3.up * .05f;
                        if (drill && drill.FacetedDebris && player.Depth > 0)
                        {
                            Fx.RockDust(feet, 15f, .7f + k);
                            Fx.RockDust(feet, 165f, .7f + k);
                            if (k > .6f) Fx.Shake(.06f * k, .12f);
                        }
                        else
                        {
                            ArtFx.Spawn("fx_block_break", feet, 9, .45f + .3f * k);
                            Fx.LandDust(feet, k);
                        }
                    }
                    Landed?.Invoke(speed);
                }
                lastFallSpeed = 0f;
            }

            // Bắt đầu bay: nhún khi lấy đà, kéo dãn khi lửa bắt đầu đẩy
            if (player.ThrustActive && !wasThrusting)
            {
                Kick(new Vector2(-0.14f, 0.2f));
                if (wasGrounded || player.Body.linearVelocity.y > 0f) Fx.JetBurst(transform.position + Vector3.up * 0.05f);
            }
            // Bụi chân khi chạy nhanh trên đất
            if (player.IsGrounded && Mathf.Abs(player.Body.linearVelocity.x) > 2.5f && Time.time >= nextFootDust)
            {
                nextFootDust = Time.time + 0.16f;
                var feet = transform.position + Vector3.up * .04f;
                if (drill && drill.FacetedDebris && player.Depth > 0)
                    Fx.RockDust(feet, player.Facing > 0 ? 160f : 20f, .55f);
                else Fx.FootDust(feet, player.Facing);
            }
            wasGrounded = player.IsGrounded;
            wasThrusting = player.ThrustActive;

            // Lò xo đưa scale về (1,1)
            Vector2 force = (Vector2.one - scale) * springStiffness - scaleVel * springDamping;
            scaleVel += force * Time.deltaTime;
            scale += scaleVel * Time.deltaTime;
        }

        private void LateUpdate()
        {
            if (!visualRoot) return;
            ResetVisual();
            // Hai clip khoan đứng đã có nhịp rung ở thân, giữ chân bám sàn.
            if (animator && animator.isInitialized)
            {
                var pose = animator.GetCurrentAnimatorStateInfo(0);
                if (pose.IsName("Dig") || pose.IsName("DigDown")) return;
            }
            UpdateFallPose();
            if (drill != null && drill.IsDrilling && TryAlignUpwardDrill()) return;
            visualRoot.localScale = new Vector3(player.Facing * scale.x, scale.y, 1f);
            if (drill != null && drill.IsDrilling)
            {
                visualRoot.localPosition = UnityEngine.Random.insideUnitCircle * drillJitter;
                // Lùi hình sau khi đã áp dụng rung để mũi khoan không xuyên qua mặt tile.
                float retreat = drill.HorizontalVisualRetreat();
                visualRoot.position += Vector3.right * retreat;
            }
            if (player.IsFlying && visual.sprite)
                visualRoot.position -= Vector3.up * player.FlightCeilingOverlap(visual.bounds.max.y);
        }

        private void UpdateFallPose()
        {
            // Jump bao g?m c? hai chi?u; ch? thay h?nh ? nh?nh r?i t? do.
            if (!player.isActiveAndEnabled || player.IsGrounded || player.IsFlying || player.Body.linearVelocity.y >= 0f ||
                !animator.GetCurrentAnimatorStateInfo(0).IsName("Jump") || fallArt?.frames == null || fallArt.frames.Length == 0)
            {
                fallTime = 0f;
                return;
            }

            int frame = Mathf.FloorToInt(fallTime * fallArt.fps) % fallArt.frames.Length;
            visual.sprite = fallArt.frames[frame];
            // B? fall d?ng pivot ? ch?n v? ?? ???c import theo k?ch th??c th? gi?i.
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localScale = Vector3.one;
            fallTime += Time.deltaTime;
        }

        private void ResetVisual()
        {
            visualRoot.localPosition = Vector3.zero;
            visualRoot.localScale = new Vector3(player.Facing, 1f, 1f);
        }

        private bool TryAlignUpwardDrill()
        {
            if (!visual.sprite || !drill.TryGetCeilingFace(out var bottomLeft, out float right)) return false;
            if (!animator.GetCurrentAnimatorStateInfo(0).IsName("DrillUp")) return false;

            var bounds = visual.sprite.bounds;
            // Đầu mũi khoan ở gần 42% chiều rộng của frame DrillUp.
            float x = Mathf.Lerp(bounds.min.x, bounds.max.x, .42f);
            var tip = visual.transform.TransformPoint(new Vector3(visual.flipX ? -x : x, bounds.max.y));
            float feet = visual.transform.TransformPoint(new Vector3(0f, bounds.min.y + bounds.size.y * .08f)).y;
            var offset = CeilingOffset(tip, feet, bottomLeft, right, out float fit);
            visualRoot.localScale = new Vector3(player.Facing, fit, 1f);
            visualRoot.localPosition = offset;
            return true;
        }

        internal Vector3 AlignBakedVisualPoint(Vector3 localPoint) => visualRoot
            ? visualRoot.localPosition + Vector3.Scale(localPoint, visualRoot.localScale) : localPoint;

        private Vector3 CeilingOffset(Vector3 tip, float feet, Vector3 bottomLeft, float right, out float fit)
        {
            // Hầm cao một ô có thể thấp hơn pose khoan; thu chiều cao hiển thị vừa đủ để chân không xuyên sàn.
            float height = tip.y - feet;
            float floor = drill.FindFloorBelow(height);
            fit = height > 0f ? Mathf.Clamp((bottomLeft.y - floor) / height, 0.01f, 1f) : 1f;

            const float edgeInset = 1f / 128f;
            var contact = new Vector3(Mathf.Clamp(tip.x, bottomLeft.x + edgeInset, right - edgeInset),
                bottomLeft.y, tip.z);
            var scaledTip = transform.InverseTransformPoint(tip);
            scaledTip.y *= fit;
            drill.CeilingContact = contact;
            return transform.InverseTransformPoint(contact) - scaledTip;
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
