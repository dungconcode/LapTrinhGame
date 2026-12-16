using System;
using UnityEngine;

namespace Underlab.Art
{
    /// <summary>
    /// Cấu hình tập trung cho rig xương nhân vật Player:
    ///  - Asset JSON + bộ Sprite cho Rig 3/4 (chính) và Rig 1/2 nhìn ngang (chạy)
    ///  - Bảng ánh xạ game anim id (char_player_*) -> tên anim Spine + cờ loop + hệ số tốc độ
    ///  - Thời gian trộn tư thế (cross-fade) mặc định, riêng từng cặp anim và khi xoay đổi rig
    ///  - Tham số lò xo bậc 2 (procedural) cho tay, balo, thân, đầu và chân khi bay
    /// </summary>
    [CreateAssetMenu(menuName = "Underlab/Player/Skeleton Config", fileName = "SkeletonConfig")]
    public class SkeletonConfig : ScriptableObject
    {
        [Serializable]
        public struct AnimMapping
        {
            public string gameId;
            [Tooltip("Tên anim trên Rig 3/4")]
            public string spineAnim;
            [Tooltip("Nếu điền và bật useSideRigForWalk, anim này sẽ phát trên Rig 1/2 nhìn ngang")]
            public string sideSpineAnim;
            public bool defaultLoop;
            [Tooltip("Hệ số tốc độ gốc trên Rig 3/4 (0 = mặc định 1x)")]
            public float speedMultiplier;
            [Tooltip("Hệ số tốc độ gốc trên Rig 1/2 (vd run_strong dài 1s cần ~1.83x để khớp 12 frame @ 22fps)")]
            public float sideSpeedMultiplier;
        }

        [Serializable]
        public struct FadePair
        {
            [Tooltip("Tên anim Spine nguồn (hoặc '*' cho mọi anim)")]
            public string fromAnim;
            [Tooltip("Tên anim Spine đích (hoặc '*' cho mọi anim)")]
            public string toAnim;
            [Min(0f)]
            public float duration;
        }

        [Header("Tài nguyên Rig 3/4 (Chính)")]
        public TextAsset skeletonJson;
        public Sprite[] partSprites;

        [Header("Tài nguyên Rig 1/2 nhìn ngang (Khi chạy)")]
        [Tooltip("Bật để tự chuyển sang Rig 1/2 góc ngang (run_strong) khi chạy")]
        public bool useSideRigForWalk = true;
        public TextAsset sideSkeletonJson;
        public Sprite[] sidePartSprites;
        [Tooltip("Thời gian xoay người / cross-fade khi chuyển giữa Rig 3/4 và Rig 1/2 (giây)")]
        [Range(0f, 0.35f)] public float rigSwitchFadeDuration = 0.08f;

        [Header("Ánh xạ Animation (Game ID -> Spine)")]
        public AnimMapping[] animations = DefaultMappings();

        [Header("Trộn tư thế (Pose Blending)")]
        [Tooltip("Thời gian trộn mặc định khi đổi anim cùng rig (giây)")]
        [Range(0f, 0.5f)] public float defaultFadeDuration = 0.14f;
        public FadePair[] fadeOverrides = DefaultFadePairs();

        [Header("Procedural — Lò xo bậc 2")]
        [Min(1f)] public float armStiffness = 175f;
        [Min(1f)] public float armDamping = 16f;
        [Min(1f)] public float bodyStiffness = 135f;
        [Min(1f)] public float bodyDamping = 15f;
        [Min(1f)] public float backpackStiffness = 150f;
        [Min(1f)] public float backpackDamping = 14f;
        [Min(1f)] public float headStiffness = 115f;
        [Min(1f)] public float headDamping = 12f;
        [Min(1f)] public float legStiffness = 120f;
        [Min(1f)] public float legDamping = 12f;
        [Tooltip("Tốc độ làm mượt gia tốc đọc từ Rigidbody2D")]
        [Min(1f)] public float accelSmoothing = 18f;
        [Min(5f)] public float maxSampledAccel = 45f;

        [Header("Procedural — Biên độ Tay (độ)")]
        [Tooltip("Bay lên (vy > 0) -> âm (tay văng xuống/ra sau); rơi (vy < 0) -> dương (tay vung ra trước)")]
        public float armVelYAngle = -3.8f;
        [Tooltip("Gia tốc dọc (ay > 0 khi bứt tốc bay lên -> tay văng ra sau; giảm tốc -> vung ra trước)")]
        public float armAccelYAngle = -0.55f;
        [Tooltip("Quán tính ngang theo hướng mặt")]
        public float armAccelXAngle = -0.32f;
        [Tooltip("Cẳng tay vung thêm theo cánh tay trên")]
        [Range(0f, 1.5f)] public float forearmFollowMul = 0.55f;
        [Tooltip("Hệ số lệch biên độ tay sau để 2 tay tách bóng tự nhiên")]
        [Range(0.4f, 1.4f)] public float backArmMul = 0.86f;
        [Tooltip("Giảm biên độ procedural của tay khi đang ghì máy khoan")]
        [Range(0f, 1f)] public float drillArmWeight = 0.15f;
        [Range(0f, 60f)] public float maxArmAngle = 30f;

        [Header("Procedural — Thân, Balo & Đầu (độ)")]
        [Tooltip("Nghiêng thân theo vận tốc ngang khi đang bay (âm = nghiêng tới hướng bay)")]
        public float airTiltPerVx = -2.4f;
        [Tooltip("Nghiêng thân nhẹ theo gia tốc ngang")]
        public float tiltPerAx = -0.16f;
        [Range(0f, 30f)] public float maxTrunkTiltAngle = 14f;
        public float backpackVelYAngle = -1.5f;
        public float backpackAccelYAngle = -0.32f;
        [Range(0f, 25f)] public float maxBackpackAngle = 14f;
        [Tooltip("Đầu trễ pha theo tốc độ xoay thân + quán tính dọc")]
        public float headLagFactor = -0.045f;
        public float headVelYAngle = -0.9f;
        public float headAccelYAngle = -0.18f;
        [Range(0f, 25f)] public float maxHeadAngle = 12f;

        [Header("Procedural — Chân đung đưa khi bay (đơn vị Spine)")]
        [Tooltip("Kéo chân ra sau khi bay ngang")]
        public float airLegVelXOffset = -6.2f;
        public float airLegAccelXOffset = -0.75f;
        [Tooltip("Duỗi/co chân theo vận tốc & gia tốc dọc khi bay")]
        public float airLegVelYOffset = -3.2f;
        public float airLegAccelYOffset = -0.45f;
        [Range(0f, 70f)] public float maxAirLegOffsetX = 38f;
        [Range(0f, 50f)] public float maxAirLegOffsetY = 26f;
        [Tooltip("Độ nghiêng bàn chân theo độ kéo chân (độ / đơn vị Spine)")]
        public float airFootAnglePerOffsetX = 0.35f;

        public bool CanUseSideRig =>
            useSideRigForWalk && sideSkeletonJson != null && sidePartSprites != null && sidePartSprites.Length > 0;

        /// <summary>Tra cứu tên anim Spine, rig sử dụng (3/4 hay 1/2), cờ loop và hệ số tốc độ từ game id.</summary>
        public bool ResolveAnimation(
            string id, out string spineAnim, out bool useSide, out bool defaultLoop, out float animSpeedMul)
        {
            if (string.IsNullOrEmpty(id))
            {
                spineAnim = null;
                useSide = false;
                defaultLoop = true;
                animSpeedMul = 1f;
                return false;
            }

            if (animations != null)
            {
                for (int i = 0; i < animations.Length; i++)
                {
                    ref readonly var m = ref animations[i];
                    if (string.Equals(m.gameId, id, StringComparison.OrdinalIgnoreCase))
                    {
                        bool side = CanUseSideRig && !string.IsNullOrEmpty(m.sideSpineAnim);
                        spineAnim = side ? m.sideSpineAnim : m.spineAnim;
                        useSide = side;
                        defaultLoop = m.defaultLoop;
                        float mul = side ? m.sideSpeedMultiplier : m.speedMultiplier;
                        animSpeedMul = mul > 0.001f ? mul : 1f;
                        return true;
                    }
                }
                for (int i = 0; i < animations.Length; i++)
                {
                    ref readonly var m = ref animations[i];
                    if (string.Equals(m.spineAnim, id, StringComparison.Ordinal))
                    {
                        spineAnim = m.spineAnim;
                        useSide = false;
                        defaultLoop = m.defaultLoop;
                        animSpeedMul = m.speedMultiplier > 0.001f ? m.speedMultiplier : 1f;
                        return true;
                    }
                    if (!string.IsNullOrEmpty(m.sideSpineAnim) &&
                        string.Equals(m.sideSpineAnim, id, StringComparison.Ordinal) && CanUseSideRig)
                    {
                        spineAnim = m.sideSpineAnim;
                        useSide = true;
                        defaultLoop = m.defaultLoop;
                        animSpeedMul = m.sideSpeedMultiplier > 0.001f ? m.sideSpeedMultiplier : 1f;
                        return true;
                    }
                }
            }

            spineAnim = id;
            useSide = false;
            defaultLoop = true;
            animSpeedMul = 1f;
            return true;
        }

        public bool ResolveAnimation(string id, out string spineAnim, out bool defaultLoop) =>
            ResolveAnimation(id, out spineAnim, out _, out defaultLoop, out _);

        public float GetFadeDuration(string fromSpineAnim, string toSpineAnim)
        {
            if (string.IsNullOrEmpty(fromSpineAnim) || string.IsNullOrEmpty(toSpineAnim))
                return defaultFadeDuration;

            float wildcardMatch = -1f;
            if (fadeOverrides != null)
            {
                for (int i = 0; i < fadeOverrides.Length; i++)
                {
                    var p = fadeOverrides[i];
                    bool fromExact = string.Equals(p.fromAnim, fromSpineAnim, StringComparison.Ordinal);
                    bool toExact = string.Equals(p.toAnim, toSpineAnim, StringComparison.Ordinal);
                    if (fromExact && toExact) return p.duration;

                    bool fromWild = p.fromAnim == "*";
                    bool toWild = p.toAnim == "*";
                    if (wildcardMatch < 0f && ((fromWild && toExact) || (fromExact && toWild)))
                        wildcardMatch = p.duration;
                }
            }

            return wildcardMatch >= 0f ? wildcardMatch : defaultFadeDuration;
        }

        public static AnimMapping[] DefaultMappings() => new[]
        {
            new AnimMapping { gameId = "char_player_idle",       spineAnim = "idle",       defaultLoop = true,  speedMultiplier = 1f },
            new AnimMapping { gameId = "char_player_walk",       spineAnim = "walk",       sideSpineAnim = "run_strong", defaultLoop = true, speedMultiplier = 1f, sideSpeedMultiplier = 1.83f },
            new AnimMapping { gameId = "char_player_carry",      spineAnim = "carry",      defaultLoop = true,  speedMultiplier = 1f },
            new AnimMapping { gameId = "char_player_jetpack",    spineAnim = "jetpack",    defaultLoop = true,  speedMultiplier = 1f },
            new AnimMapping { gameId = "char_player_fall",       spineAnim = "fall",       defaultLoop = true,  speedMultiplier = 1f },
            new AnimMapping { gameId = "char_player_takeoff",    spineAnim = "takeoff",    defaultLoop = false, speedMultiplier = 1f },
            new AnimMapping { gameId = "char_player_land",       spineAnim = "land",       defaultLoop = false, speedMultiplier = 1f },
            new AnimMapping { gameId = "char_player_stop",       spineAnim = "stop",       defaultLoop = false, speedMultiplier = 1f },
            new AnimMapping { gameId = "char_player_drill",      spineAnim = "drill",      defaultLoop = true,  speedMultiplier = 1f },
            new AnimMapping { gameId = "char_player_drill_down", spineAnim = "drill_down", defaultLoop = true,  speedMultiplier = 1f },
            new AnimMapping { gameId = "char_player_drill_up",   spineAnim = "drill_up",   defaultLoop = true,  speedMultiplier = 1f },
            new AnimMapping { gameId = "char_player_hurt",       spineAnim = "hurt",       defaultLoop = false, speedMultiplier = 1f },
            new AnimMapping { gameId = "char_player_choke",      spineAnim = "choke",      defaultLoop = true,  speedMultiplier = 1f },
            new AnimMapping { gameId = "char_player_death",      spineAnim = "death",      defaultLoop = false, speedMultiplier = 1f },
        };

        public static FadePair[] DefaultFadePairs() => new[]
        {
            new FadePair { fromAnim = "*",       toAnim = "takeoff",    duration = 0.06f },
            new FadePair { fromAnim = "takeoff", toAnim = "jetpack",    duration = 0.10f },
            new FadePair { fromAnim = "idle",    toAnim = "walk",       duration = 0.12f },
            new FadePair { fromAnim = "walk",    toAnim = "idle",       duration = 0.15f },
            new FadePair { fromAnim = "walk",    toAnim = "stop",       duration = 0.09f },
            new FadePair { fromAnim = "stop",    toAnim = "idle",       duration = 0.16f },
            new FadePair { fromAnim = "jetpack", toAnim = "fall",       duration = 0.18f },
            new FadePair { fromAnim = "fall",    toAnim = "land",       duration = 0.06f },
            new FadePair { fromAnim = "land",    toAnim = "idle",       duration = 0.16f },
            new FadePair { fromAnim = "*",       toAnim = "drill",      duration = 0.09f },
            new FadePair { fromAnim = "*",       toAnim = "drill_down", duration = 0.09f },
            new FadePair { fromAnim = "*",       toAnim = "drill_up",   duration = 0.09f },
            new FadePair { fromAnim = "*",       toAnim = "hurt",       duration = 0.05f },
        };
    }
}
