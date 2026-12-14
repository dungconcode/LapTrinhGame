using System;
using UnityEngine;

namespace Underlab.Art
{
    /// <summary>
    /// Lò xo bậc 2 (spring-damper) cộng thêm chuyển động vật lý sống động lên local pose của skeleton
    /// theo vận tốc & gia tốc của Rigidbody2D:
    ///  - Bay vọt lên -> tay và balo văng xuống/ra sau; giảm tốc/rơi -> tay vung ra trước.
    ///  - Bay ngang -> thân nghiêng theo hướng bay.
    ///  - Đầu trễ pha nhẹ so với thân; chân đung đưa theo quán tính khi ở trên không.
    /// Chạy SAU khi trộn tư thế (pose blend) và TRƯỚC khi giải IK.
    /// </summary>
    [DisallowMultipleComponent]
    public class ProceduralRig : MonoBehaviour
    {
        [SerializeField] private SkeletonConfig config;
        [SerializeField] private Rigidbody2D targetBody;

        /// <summary>Cập nhật từ PlayerController mỗi frame để tắt đung đưa chân khi chạm đất.</summary>
        public bool IsGrounded { get; set; } = true;

        private struct Spring1D
        {
            public float value;
            public float velocity;

            public float Step(float target, float stiffness, float damping, float dt)
            {
                float h = Mathf.Min(dt, 0.033f);
                float force = (target - value) * stiffness - velocity * damping;
                velocity += force * h;
                value += velocity * h;
                return value;
            }

            public void Reset()
            {
                value = 0f;
                velocity = 0f;
            }
        }

        private struct BoneMap
        {
            public SpineSkeletonData data;
            public int spine1, spine2, chest, head, balo;
            public int frontUpperArm, frontForearm, backUpperArm, backForearm;
            public int ikL, ikR;
        }

        private SkeletonRenderer skelRenderer;
        private BoneMap primaryMap;
        private BoneMap secondaryMap;

        private Vector2 prevFixedVel;
        private Vector2 currentVel;
        private Vector2 smoothedAccel;
        private bool hasFixedSample;

        private Spring1D trunkSpring;
        private Spring1D frontArmSpring;
        private Spring1D backArmSpring;
        private Spring1D backpackSpring;
        private Spring1D headSpring;
        private Spring1D legLXSpring, legLYSpring;
        private Spring1D legRXSpring, legRYSpring;

        public void Configure(SkeletonConfig cfg, Rigidbody2D body)
        {
            config = cfg;
            targetBody = body;
            primaryMap = default;
            secondaryMap = default;
        }

        private void Awake()
        {
            skelRenderer = GetComponent<SkeletonRenderer>();
            if (targetBody == null) targetBody = GetComponentInParent<Rigidbody2D>();
        }

        private void OnEnable()
        {
            hasFixedSample = false;
            smoothedAccel = Vector2.zero;
            trunkSpring.Reset();
            frontArmSpring.Reset();
            backArmSpring.Reset();
            backpackSpring.Reset();
            headSpring.Reset();
            legLXSpring.Reset();
            legLYSpring.Reset();
            legRXSpring.Reset();
            legRYSpring.Reset();
        }

        private void FixedUpdate()
        {
            if (targetBody == null || config == null) return;

            Vector2 vel = targetBody.linearVelocity;
            float fdt = Time.fixedDeltaTime;
            if (!hasFixedSample || fdt <= 1e-5f)
            {
                prevFixedVel = vel;
                currentVel = vel;
                hasFixedSample = true;
                return;
            }

            Vector2 rawAccel = (vel - prevFixedVel) / fdt;
            rawAccel = Vector2.ClampMagnitude(rawAccel, config.maxSampledAccel);
            float blend = 1f - Mathf.Exp(-config.accelSmoothing * fdt);
            smoothedAccel = Vector2.Lerp(smoothedAccel, rawAccel, blend);

            prevFixedVel = vel;
            currentVel = vel;
        }

        /// <summary>Cộng độ lệch lò xo vào pose local (gọi sau blend, trước UpdateWorldAndConstraints).</summary>
        public void ApplyToPose(SkeletonPose pose, string activeSpineAnim, float dt)
        {
            if (!Application.isPlaying || config == null || pose == null || dt <= 0f) return;
            if (skelRenderer == null) skelRenderer = GetComponent<SkeletonRenderer>();
            if (targetBody == null) targetBody = GetComponentInParent<Rigidbody2D>();

            var map = GetBoneMap(pose.Data);

            // Chuyển vận tốc & gia tốc ngang sang hệ quy chiếu hướng mặt nhân vật (+X = phía trước mặt)
            int facing = (skelRenderer != null && skelRenderer.FlipX) ? -1 : 1;
            Vector2 vel = targetBody != null ? targetBody.linearVelocity : currentVel;
            float fwdVx = vel.x * facing;
            float fwdAx = smoothedAccel.x * facing;
            float vy = vel.y;
            float ay = smoothedAccel.y;

            bool airborne = !IsGrounded;
            bool isDrilling = !string.IsNullOrEmpty(activeSpineAnim) &&
                              activeSpineAnim.StartsWith("drill", StringComparison.Ordinal);
            bool isDead = string.Equals(activeSpineAnim, "death", StringComparison.Ordinal);
            if (isDead) return;

            var bones = pose.Bones;

            // 1. Nghiêng thân (spine 1, spine 2, chest / hip2..hip4) theo hướng bay ngang & gia tốc
            float trunkTarget = (airborne ? fwdVx * config.airTiltPerVx : 0f) + fwdAx * config.tiltPerAx;
            trunkTarget = Mathf.Clamp(trunkTarget, -config.maxTrunkTiltAngle, config.maxTrunkTiltAngle);
            float trunkAngle = trunkSpring.Step(trunkTarget, config.bodyStiffness, config.bodyDamping, dt);

            if (map.spine1 >= 0) bones[map.spine1].rotation += trunkAngle * 0.35f;
            if (map.spine2 >= 0) bones[map.spine2].rotation += trunkAngle * 0.35f;
            if (map.chest >= 0)  bones[map.chest].rotation  += trunkAngle * 0.30f;

            // 2. Tay trước / tay sau văng theo vy & ay (giảm biên độ khi đang ghì máy khoan)
            float armWeight = isDrilling ? config.drillArmWeight : 1f;
            float armTarget = (vy * config.armVelYAngle + ay * config.armAccelYAngle + fwdAx * config.armAccelXAngle) * armWeight;
            armTarget = Mathf.Clamp(armTarget, -config.maxArmAngle, config.maxArmAngle);

            float frontArm = frontArmSpring.Step(armTarget, config.armStiffness, config.armDamping, dt);
            float backArm = backArmSpring.Step(
                armTarget * config.backArmMul, config.armStiffness * 0.82f, config.armDamping * 0.9f, dt);

            if (map.frontUpperArm >= 0) bones[map.frontUpperArm].rotation += frontArm;
            if (map.frontForearm >= 0)  bones[map.frontForearm].rotation  += frontArm * config.forearmFollowMul;
            if (map.backUpperArm >= 0)  bones[map.backUpperArm].rotation  += backArm;
            if (map.backForearm >= 0)   bones[map.backForearm].rotation   += backArm * config.forearmFollowMul;

            // 3. Balo trễ nặng phía sau lưng
            float baloTarget = vy * config.backpackVelYAngle + ay * config.backpackAccelYAngle - trunkSpring.velocity * 0.03f;
            baloTarget = Mathf.Clamp(baloTarget, -config.maxBackpackAngle, config.maxBackpackAngle);
            float baloAngle = backpackSpring.Step(baloTarget, config.backpackStiffness, config.backpackDamping, dt);
            if (map.balo >= 0) bones[map.balo].rotation += baloAngle;

            // 4. Đầu trễ pha nhẹ so với thân + quán tính dọc
            float headTarget = trunkSpring.velocity * config.headLagFactor +
                               vy * config.headVelYAngle + ay * config.headAccelYAngle;
            headTarget = Mathf.Clamp(headTarget, -config.maxHeadAngle, config.maxHeadAngle);
            float headAngle = headSpring.Step(headTarget, config.headStiffness, config.headDamping, dt);
            if (map.head >= 0) bones[map.head].rotation += headAngle;

            // 5. Chân đung đưa theo quán tính khi đang ở trên không (tác động lên IK target trước khi giải IK)
            float legTargetX = 0f;
            float legTargetY = 0f;
            if (airborne)
            {
                legTargetX = Mathf.Clamp(
                    fwdVx * config.airLegVelXOffset + fwdAx * config.airLegAccelXOffset,
                    -config.maxAirLegOffsetX, config.maxAirLegOffsetX);
                legTargetY = Mathf.Clamp(
                    vy * config.airLegVelYOffset + ay * config.airLegAccelYOffset,
                    -config.maxAirLegOffsetY, config.maxAirLegOffsetY);
            }

            float lx = legLXSpring.Step(legTargetX, config.legStiffness, config.legDamping, dt);
            float ly = legLYSpring.Step(legTargetY, config.legStiffness, config.legDamping, dt);
            float rx = legRXSpring.Step(legTargetX * 0.88f, config.legStiffness * 0.82f, config.legDamping * 0.9f, dt);
            float ry = legRYSpring.Step(legTargetY * 0.92f, config.legStiffness * 0.82f, config.legDamping * 0.9f, dt);

            if (map.ikL >= 0)
            {
                bones[map.ikL].x += lx;
                bones[map.ikL].y += ly;
                bones[map.ikL].rotation += lx * config.airFootAnglePerOffsetX;
            }
            if (map.ikR >= 0)
            {
                bones[map.ikR].x += rx;
                bones[map.ikR].y += ry;
                bones[map.ikR].rotation += rx * config.airFootAnglePerOffsetX;
            }
        }

        private BoneMap GetBoneMap(SpineSkeletonData data)
        {
            if (ReferenceEquals(primaryMap.data, data)) return primaryMap;
            if (ReferenceEquals(secondaryMap.data, data)) return secondaryMap;

            var built = BuildBoneMap(data);
            if (primaryMap.data == null) primaryMap = built;
            else secondaryMap = built;
            return built;
        }

        private static BoneMap BuildBoneMap(SpineSkeletonData data) => new BoneMap
        {
            data = data,
            // Hỗ trợ cả tên xương Rig 3/4 lẫn Rig 1/2 nhìn ngang
            spine1 = FindFirst(data, "spine 1", "hip2"),
            spine2 = FindFirst(data, "spine 2", "hip3"),
            chest  = FindFirst(data, "chest",   "hip4"),
            head   = data.FindBoneIndex("head"),
            balo   = data.FindBoneIndex("balo"),

            frontUpperArm = FindFirst(data, "canh tay L Copy 2", "canh tay truoc"),
            frontForearm  = FindFirst(data, "cang tay R",        "cang tay truoc"),
            backUpperArm  = FindFirst(data, "canh tayR",         "canh tay sau"),
            backForearm   = FindFirst(data, "cang tay R Copy",   "cang tay sau"),

            ikL = FindFirst(data, "IK-L", "IK-Sau"),
            ikR = FindFirst(data, "IK-R", "IK-Truoc")
        };

        private static int FindFirst(SpineSkeletonData data, string a, string b)
        {
            int idx = data.FindBoneIndex(a);
            return idx >= 0 ? idx : data.FindBoneIndex(b);
        }
    }
}
