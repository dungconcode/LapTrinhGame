using System;
using UnityEngine;

namespace Underlab.Art
{
    /// <summary>
    /// Bộ phát animation xương cho nhân vật Player — cùng API với ArtSprite (Play, Speed, SetFlipX, OnFinished):
    ///  - Hỗ trợ song song Rig 3/4 (chính) và Rig 1/2 nhìn ngang (dùng cho chạy run_strong).
    ///  - Khi đổi anim trong cùng 1 rig: trộn tư thế xương (pose blending, LerpAngle).
    ///  - Khi đổi giữa Rig 3/4 và Rig 1/2: đồng bộ pha bước chân + vừa trộn xương dẫn hướng vừa cross-fade mượt.
    ///  - Gọi ProceduralRig cộng chuyển động lò xo sau blend và trước khi giải IK.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(10)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SkeletonRenderer))]
    public class SkeletonAnimator : MonoBehaviour
    {
        [SerializeField] private SkeletonConfig config;
        [SerializeField] private string animationId = "char_player_idle";
        [SerializeField] private bool loop = true;
        [SerializeField] private bool playOnEnable = true;
        [SerializeField, Min(0f)] private float speed = 1f;

        [Header("Xem thử trong Editor")]
        [SerializeField, Range(0f, 1f)] private float normalizedPreviewTime;

        /// <summary>Bắn ra khi animation không-loop chạy hết thời lượng (tham số = CurrentId).</summary>
        public event Action<string> OnFinished;

        private sealed class RigTrack
        {
            public SkeletonRenderer renderer;
            public SpineAnimationData anim;
            public string spineName;
            public float time;
            public float baseSpeedMul = 1f;
            public bool loop = true;
            public bool playing;
            public BoneLocalPose[] fromPose;
            public BoneLocalPose[] lastPose;
            public bool hasLastPose;
            public bool blending;
            public float blendTimer;
            public float blendDuration;

            public float Duration => anim?.duration ?? 0f;

            public void EnsureBuffers()
            {
                var data = renderer != null ? renderer.SkeletonData : null;
                if (data == null) return;
                int n = data.bones.Length;
                if (fromPose == null || fromPose.Length != n) fromPose = new BoneLocalPose[n];
                if (lastPose == null || lastPose.Length != n) lastPose = new BoneLocalPose[n];
            }
        }

        public SkeletonConfig Config { get => config; set => config = value; }
        public string CurrentId => animationId;
        public string CurrentSpineAnim => ActiveTrack.spineName;
        public bool IsUsingSideRig => activeIsSide;
        public bool IsPlaying => ActiveTrack.playing;
        public bool Loop => loop;
        public float Speed { get => speed; set => speed = Mathf.Max(0f, value); }
        public float CurrentTime => ActiveTrack.time;
        public float Duration => ActiveTrack.Duration;
        public SkeletonRenderer Renderer => mainTrack.renderer != null ? mainTrack.renderer : (mainTrack.renderer = GetComponent<SkeletonRenderer>());
        public SkeletonRenderer ActiveRenderer => activeIsSide && sideTrack.renderer != null ? sideTrack.renderer : Renderer;

        private readonly RigTrack mainTrack = new RigTrack();
        private readonly RigTrack sideTrack = new RigTrack();
        private ProceduralRig proceduralRig;
        private int baseSortingOrder = 10;
        private bool activeIsSide;
        private bool rigFading;
        private float rigFadeTimer;
        private float rigFadeDuration;

        private RigTrack ActiveTrack => activeIsSide && sideTrack.renderer != null ? sideTrack : mainTrack;

        private void Awake()
        {
            mainTrack.renderer = GetComponent<SkeletonRenderer>();
            proceduralRig = GetComponent<ProceduralRig>();
        }

        private void OnEnable()
        {
            mainTrack.renderer = GetComponent<SkeletonRenderer>();
            proceduralRig = GetComponent<ProceduralRig>();

            if (mainTrack.renderer != null)
            {
                if (mainTrack.renderer.SkeletonData == null) mainTrack.renderer.Rebuild();
                baseSortingOrder = mainTrack.renderer.SortingOrder;
            }

            EnsureSideRig();
            mainTrack.EnsureBuffers();
            sideTrack.EnsureBuffers();
            mainTrack.hasLastPose = false;
            sideTrack.hasLastPose = false;
            mainTrack.blending = false;
            sideTrack.blending = false;
            rigFading = false;

            ApplyImmediate(animationId, useConfigLoopDefault: false);
        }

        private void OnDestroy()
        {
            if (sideTrack.renderer != null)
            {
                var go = sideTrack.renderer.gameObject;
                sideTrack.renderer = null;
                if (go != null)
                {
                    if (Application.isPlaying) Destroy(go);
                    else DestroyImmediate(go);
                }
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this == null || !isActiveAndEnabled) return;
                EnsureSideRig();
                rigFading = false;
                ApplyImmediate(animationId, useConfigLoopDefault: false);
            };
        }
#endif

        public void Configure(SkeletonConfig cfg, string initialId = "char_player_idle")
        {
            config = cfg;
            animationId = initialId;
            if (mainTrack.renderer == null) mainTrack.renderer = GetComponent<SkeletonRenderer>();
            if (mainTrack.renderer != null) baseSortingOrder = mainTrack.renderer.SortingOrder;

            EnsureSideRig();
            rigFading = false;
            ApplyImmediate(animationId, useConfigLoopDefault: true);
        }

        public void Play(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (ActiveTrack.playing && string.Equals(id, animationId, StringComparison.OrdinalIgnoreCase)) return;

            ResolveConfig(id, out string nextSpine, out bool nextSide, out bool nextLoop, out float speedMul);
            TransitionTo(id, nextSpine, nextSide, nextLoop, speedMul, customFade: -1f, restart: true);
        }

        public void Play(string id, bool loop, bool restart = false)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (!restart && ActiveTrack.playing && string.Equals(id, animationId, StringComparison.OrdinalIgnoreCase))
            {
                this.loop = loop;
                ActiveTrack.loop = loop;
                return;
            }

            ResolveConfig(id, out string nextSpine, out bool nextSide, out _, out float speedMul);
            float customFade = (restart && string.Equals(id, animationId, StringComparison.OrdinalIgnoreCase)) ? 0f : -1f;
            TransitionTo(id, nextSpine, nextSide, loop, speedMul, customFade, restart: true);
        }

        public void CrossFade(string id, float duration, bool? overrideLoop = null, bool restart = false)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (!restart && ActiveTrack.playing && string.Equals(id, animationId, StringComparison.OrdinalIgnoreCase))
            {
                if (overrideLoop.HasValue)
                {
                    loop = overrideLoop.Value;
                    ActiveTrack.loop = overrideLoop.Value;
                }
                return;
            }

            ResolveConfig(id, out string nextSpine, out bool nextSide, out bool defLoop, out float speedMul);
            TransitionTo(id, nextSpine, nextSide, overrideLoop ?? defLoop, speedMul, Mathf.Max(0f, duration), restart: true);
        }

        public void Stop() => ActiveTrack.playing = false;

        public void SetFlipX(bool flip)
        {
            if (mainTrack.renderer != null) mainTrack.renderer.SetFlipX(flip);
            if (sideTrack.renderer != null) sideTrack.renderer.SetFlipX(flip);
        }

        public void SetRootScaleAndOffset(Vector2 scale, Vector3 localOffset)
        {
            if (mainTrack.renderer != null) mainTrack.renderer.SetRootScaleAndOffset(scale, localOffset);
            if (sideTrack.renderer != null) sideTrack.renderer.SetRootScaleAndOffset(scale, localOffset);
        }

        public Vector3 GetBoneWorldPosition(string primaryBone, string sideFallbackBone = "bone2")
        {
            var r = ActiveRenderer;
            if (r == null || r.Pose == null) return transform.position;

            if (r.Pose.FindBone(primaryBone) != null)
                return r.GetBoneWorldPosition(primaryBone);
            if (!string.IsNullOrEmpty(sideFallbackBone) && r.Pose.FindBone(sideFallbackBone) != null)
                return r.GetBoneWorldPosition(sideFallbackBone);
            return transform.position;
        }

        public void SetNormalizedTime(float t01)
        {
            normalizedPreviewTime = Mathf.Clamp01(t01);
            ApplyImmediate(animationId, useConfigLoopDefault: false);
        }

        private void TransitionTo(
            string id, string nextSpine, bool nextSide, bool nextLoop, float speedMul, float customFade, bool restart)
        {
            EnsureSideRig();
            if (nextSide && sideTrack.renderer == null) nextSide = false;

            animationId = id;
            loop = nextLoop;

            if (!Application.isPlaying)
            {
                activeIsSide = nextSide;
                rigFading = false;
                BindTrackAnim(ActiveTrack, nextSpine, nextLoop, speedMul);
                ActiveTrack.time = 0f;
                UpdateVisibilityAndAlpha(1f);
                EvaluateTrack(ActiveTrack, 0f);
                return;
            }

            // Trường hợp 1: Chuyển anim trên CÙNG 1 rig -> trộn tư thế xương (pose blend)
            if (nextSide == activeIsSide)
            {
                var trk = ActiveTrack;
                float fade = customFade >= 0f ? customFade : GetAutoFadeDuration(trk.spineName, nextSpine);
                StartTrackBlend(trk, nextSpine, nextLoop, speedMul, fade, restart ? 0f : trk.time);
                return;
            }

            // Trường hợp 2: Xoay người chuyển giữa Rig 3/4 và Rig 1/2 -> đồng bộ pha bước chân + cross-fade 2 rig
            float switchFade = customFade >= 0f ? customFade : (config != null ? config.rigSwitchFadeDuration : 0.08f);

            if (nextSide)
            {
                // Rig 3/4 -> Rig 1/2 (bắt đầu chạy):
                // Rig 3/4 nghiêng người sang "walk" khi mờ đi; Rig 1/2 trộn từ "idle" vào "run_strong" khi hiện lên.
                if (HasAnim(mainTrack, "walk"))
                    StartTrackBlend(mainTrack, "walk", true, 1f, switchFade, 0f);

                SeedPoseFromAnim(sideTrack, "idle", 0f);
                StartTrackBlend(sideTrack, nextSpine, nextLoop, speedMul, Mathf.Max(switchFade, 0.10f), 0f);
            }
            else
            {
                // Rig 1/2 -> Rig 3/4 (dừng lại / nhảy bay / khoan):
                // Lấy đúng pha bước chân đang chạy trên Rig 1/2 gán sang "walk" của Rig 3/4 rồi trộn vào anim đích!
                float stridePhase = sideTrack.Duration > 1e-4f ? (sideTrack.time / sideTrack.Duration) % 1f : 0f;
                string sideExit = PickSideCompanionAnim(nextSpine);
                if (HasAnim(sideTrack, sideExit))
                    StartTrackBlend(sideTrack, sideExit, false, 1f, switchFade, 0f);

                if (HasAnim(mainTrack, "walk", out var walk34))
                    SeedPoseFromAnim(mainTrack, "walk", stridePhase * walk34.duration);

                float boneFade = Mathf.Max(switchFade, GetAutoFadeDuration("walk", nextSpine));
                StartTrackBlend(mainTrack, nextSpine, nextLoop, speedMul, boneFade, 0f);
            }

            activeIsSide = nextSide;
            if (switchFade > 0.001f && sideTrack.renderer != null)
            {
                rigFading = true;
                rigFadeTimer = 0f;
                rigFadeDuration = switchFade;
                mainTrack.renderer.SetVisible(true);
                sideTrack.renderer.SetVisible(true);
            }
            else
            {
                rigFading = false;
                UpdateVisibilityAndAlpha(1f);
            }
        }

        private static string PickSideCompanionAnim(string target34Spine)
        {
            if (string.IsNullOrEmpty(target34Spine)) return "idle";
            if (target34Spine == "stop") return "stop";
            if (target34Spine == "land") return "land";
            if (target34Spine == "takeoff" || target34Spine == "jetpack") return "uptofly";
            if (target34Spine == "fall") return "fall";
            if (target34Spine.StartsWith("drill", StringComparison.Ordinal)) return "drill";
            if (target34Spine == "hurt") return "hurt";
            if (target34Spine == "death") return "death";
            return "idle";
        }

        private static bool HasAnim(RigTrack trk, string name) => HasAnim(trk, name, out _);

        private static bool HasAnim(RigTrack trk, string name, out SpineAnimationData anim)
        {
            var data = trk.renderer != null ? trk.renderer.SkeletonData : null;
            if (data != null && !string.IsNullOrEmpty(name) && data.animations.TryGetValue(name, out anim))
                return true;
            anim = null;
            return false;
        }

        private static void SeedPoseFromAnim(RigTrack trk, string animName, float time)
        {
            trk.EnsureBuffers();
            var pose = trk.renderer != null ? trk.renderer.Pose : null;
            if (pose == null || trk.lastPose == null || !HasAnim(trk, animName, out var seedAnim)) return;

            pose.ApplyAnimationLocal(seedAnim, time);
            pose.CopyLocalPoseTo(trk.lastPose);
            trk.hasLastPose = true;
        }

        private static void StartTrackBlend(
            RigTrack trk, string spineName, bool nextLoop, float speedMul, float fadeDuration, float startTime)
        {
            trk.EnsureBuffers();
            if (fadeDuration > 0.001f && trk.hasLastPose && trk.fromPose != null)
            {
                Array.Copy(trk.lastPose, trk.fromPose, trk.fromPose.Length);
                trk.blendTimer = 0f;
                trk.blendDuration = fadeDuration;
                trk.blending = true;
            }
            else
            {
                trk.blending = false;
            }

            BindTrackAnim(trk, spineName, nextLoop, speedMul);
            trk.time = startTime;
            trk.playing = trk.anim != null;
        }

        private static void BindTrackAnim(RigTrack trk, string spineName, bool nextLoop, float speedMul)
        {
            trk.spineName = spineName;
            trk.loop = nextLoop;
            trk.baseSpeedMul = speedMul > 0.001f ? speedMul : 1f;

            var data = trk.renderer != null ? trk.renderer.SkeletonData : null;
            if (data == null || string.IsNullOrEmpty(spineName))
            {
                trk.anim = null;
                return;
            }
            data.animations.TryGetValue(spineName, out trk.anim);
        }

        private void ApplyImmediate(string id, bool useConfigLoopDefault)
        {
            ResolveConfig(id, out string spineName, out bool useSide, out bool defLoop, out float speedMul);
            if (useSide && sideTrack.renderer == null) useSide = false;

            activeIsSide = useSide;
            if (useConfigLoopDefault) loop = defLoop;

            var trk = ActiveTrack;
            BindTrackAnim(trk, spineName, loop, speedMul);
            trk.blending = false;
            trk.time = Application.isPlaying ? 0f : normalizedPreviewTime * trk.Duration;
            trk.playing = Application.isPlaying && playOnEnable && trk.anim != null;

            UpdateVisibilityAndAlpha(1f);
            EvaluateTrack(trk, 0f);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;

            float dt = Time.deltaTime;
            var active = ActiveTrack;
            if (active.anim == null)
            {
                ApplyImmediate(animationId, useConfigLoopDefault: false);
                if (active.anim == null) return;
            }

            bool finishedThisFrame = StepTrackTime(active, dt);

            if (rigFading)
            {
                var outgoing = activeIsSide ? mainTrack : sideTrack;
                StepTrackTime(outgoing, dt);

                rigFadeTimer += dt;
                if (rigFadeTimer >= rigFadeDuration)
                {
                    rigFading = false;
                    UpdateVisibilityAndAlpha(1f);
                }
                else
                {
                    float p = Mathf.Clamp01(rigFadeTimer / rigFadeDuration);
                    UpdateVisibilityAndAlpha(p);
                    EvaluateTrack(outgoing, dt);
                }
            }

            EvaluateTrack(active, dt);

            if (finishedThisFrame)
                OnFinished?.Invoke(animationId);
        }

        private bool StepTrackTime(RigTrack trk, float dt)
        {
            bool finished = false;
            if (trk.playing && trk.anim != null)
            {
                float dur = trk.anim.duration;
                if (dur > 1e-5f)
                {
                    trk.time += dt * speed * trk.baseSpeedMul;
                    if (trk.time >= dur)
                    {
                        if (trk.loop) trk.time %= dur;
                        else
                        {
                            trk.time = dur;
                            trk.playing = false;
                            finished = true;
                        }
                    }
                }
            }

            if (trk.blending)
            {
                trk.blendTimer += dt;
                if (trk.blendTimer >= trk.blendDuration)
                    trk.blending = false;
            }

            return finished;
        }

        private void EvaluateTrack(RigTrack trk, float dt)
        {
            var r = trk.renderer;
            if (r == null || r.Pose == null) return;
            var pose = r.Pose;

            if (trk.anim != null) pose.ApplyAnimationLocal(trk.anim, trk.time);
            else pose.ResetToSetupPose();

            if (trk.blending && trk.blendDuration > 1e-5f && trk.fromPose != null)
            {
                float t = Mathf.Clamp01(trk.blendTimer / trk.blendDuration);
                float smoothAlpha = t * t * (3f - 2f * t);
                pose.BlendFromLocalPose(trk.fromPose, smoothAlpha);
            }

            if (proceduralRig == null) proceduralRig = GetComponent<ProceduralRig>();
            if (proceduralRig != null)
                proceduralRig.ApplyToPose(pose, trk.spineName, dt);

            trk.EnsureBuffers();
            if (trk.lastPose != null)
            {
                pose.CopyLocalPoseTo(trk.lastPose);
                trk.hasLastPose = true;
            }

            pose.UpdateWorldAndConstraints();
            r.RenderPose(pose);
        }

        private void UpdateVisibilityAndAlpha(float fadeProgress01)
        {
            var incoming = activeIsSide ? sideTrack.renderer : mainTrack.renderer;
            var outgoing = activeIsSide ? mainTrack.renderer : sideTrack.renderer;

            if (fadeProgress01 >= 0.999f || outgoing == null)
            {
                if (incoming != null)
                {
                    incoming.SetVisible(true);
                    incoming.Tint = Color.white;
                    incoming.SortingOrder = baseSortingOrder;
                }
                if (outgoing != null)
                {
                    outgoing.Tint = Color.white;
                    outgoing.SetVisible(false);
                }
                return;
            }

            // Đường cong sin/cos giữ tổng độ đục vùng thân luôn >= 91%, không bị mờ xuyên thấu khi xoay người
            float rad = fadeProgress01 * Mathf.PI * 0.5f;
            float alphaIn = Mathf.Sin(rad);
            float alphaOut = Mathf.Cos(rad);

            if (outgoing != null)
            {
                outgoing.SetVisible(true);
                outgoing.SortingOrder = baseSortingOrder;
                outgoing.Tint = new Color(1f, 1f, 1f, alphaOut);
            }
            if (incoming != null)
            {
                incoming.SetVisible(true);
                incoming.SortingOrder = baseSortingOrder + 1;
                incoming.Tint = new Color(1f, 1f, 1f, alphaIn);
            }
        }

        private void EnsureSideRig()
        {
            if (config == null || !config.CanUseSideRig)
            {
                if (sideTrack.renderer != null) sideTrack.renderer.SetVisible(false);
                return;
            }

            if (sideTrack.renderer != null && sideTrack.renderer.SkeletonData != null) return;

            Transform existing = transform.Find("_SideRig");
            GameObject sideGo;
            if (existing != null)
            {
                sideGo = existing.gameObject;
            }
            else
            {
                sideGo = new GameObject("_SideRig") { hideFlags = HideFlags.DontSave };
                sideGo.transform.SetParent(transform, false);
            }

            int layerId = mainTrack.renderer != null ? mainTrack.renderer.SortingLayerID : 0;
            baseSortingOrder = mainTrack.renderer != null ? mainTrack.renderer.SortingOrder : 10;

            var sr = sideGo.GetComponent<SkeletonRenderer>();
            if (sr == null) sr = sideGo.AddComponent<SkeletonRenderer>();
            sr.Configure(config.sideSkeletonJson, config.sidePartSprites, null, baseSortingOrder, layerId);
            if (mainTrack.renderer != null) sr.SetFlipX(mainTrack.renderer.FlipX);

            sideTrack.renderer = sr;
            sideTrack.EnsureBuffers();
            sr.SetVisible(activeIsSide);
        }

        private void ResolveConfig(
            string id, out string spineAnim, out bool useSide, out bool defaultLoop, out float speedMul)
        {
            if (config != null && config.ResolveAnimation(id, out spineAnim, out useSide, out defaultLoop, out speedMul))
                return;

            spineAnim = id;
            useSide = false;
            defaultLoop = true;
            speedMul = 1f;
        }

        private float GetAutoFadeDuration(string fromSpine, string toSpine)
        {
            if (!Application.isPlaying || string.IsNullOrEmpty(fromSpine)) return 0f;
            return config != null ? config.GetFadeDuration(fromSpine, toSpine) : 0.14f;
        }
    }
}
