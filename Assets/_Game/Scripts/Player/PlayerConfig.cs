using UnityEngine;
using UnityEngine.Serialization;

namespace Underlab.Player
{
    [CreateAssetMenu(menuName = "Underlab/Player/Player Config", fileName = "PlayerConfig")]
    public class PlayerConfig : ScriptableObject
    {
        [Header("Đi bộ và nhảy")]
        [FormerlySerializedAs("moveSpeed"), Min(0f)] public float walkSpeed = 5f;
        [Tooltip("Phần tốc độ đi bộ giảm thêm khi túi đầy, tăng tuyến tính theo tải.")]
        [Range(0f, 1f)] public float extraGroundLoadPenalty;
        [Min(0f)] public float jumpForce = 9f;
        [Tooltip("Phần vận tốc nhảy giữ lại khi túi đầy. Chỉ áp dụng cho nhảy, tách khỏi lực jetpack.")]
        [Range(0f, 1f)] public float fullLoadJumpMultiplier = 0.92f;
        public float groundAccel = 60f;
        public float airAccel = 30f;
        public float maxFallSpeed = 14f;
        public float gravityScale = 2.5f;

        [Header("Bay")]
        [Min(0f)] public float doubleTapWindow = 0.3f;
        [Min(0f)] public float flyLockDuration = 0.15f;
        [FormerlySerializedAs("maxRiseSpeed"), Min(0f)] public float flySpeed = 5f;
        public float thrustAccel = 35f;
        [Tooltip("Dùng cùng hệ số tải jetpack cho cả bay ngang và bay dọc.")]
        public bool useJetpackLoadForHorizontalFlight;

        [Header("Chạm đất")]
        [Tooltip("Khoảng dò xuống từ đáy capsule."), FormerlySerializedAs("groundCheckDistance"), Min(0f)]
        public float groundCheckRadius = 0.06f;
        public LayerMask groundLayer = ~0;
    }
}
