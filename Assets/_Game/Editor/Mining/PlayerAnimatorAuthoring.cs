using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Underlab.Art;
using Underlab.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Underlab.EditorTools.Mining
{
    public static class PlayerAnimatorAuthoring
    {
        public const string Folder = "Assets/_Game/Art/char/Phi hanh gia/Animations";
        public const string ControllerPath = Folder + "/Player_Animator.controller";
        private const string SpritePath = "PlayerVisual/Sprite";
        private const float AstronautScale = .33f;
        private static readonly (string name, string sheet, int frames, int fps, bool loop, float centerX, float foot)[] Sheets =
        {
            ("Idle", "idle", 6, 8, true, .52f, 0f),
            ("Walk", "run 12fr", 12, 15, true, .5f, 0f),
            ("Jump", "Jump 11fr", 11, 15, false, .52f, 0f),
            ("StartFly", "idletofly 4fr", 4, 20, false, .53f, 0f),
            ("FlyIdle", "idlefly 12fr", 12, 12, true, .58f, .05f),
            ("Fly", "fly 12fr", 12, 12, true, .58f, 0f),
            ("FlyUp", "flyup 12fr", 12, 12, true, .52f, .08f),
            ("FlyDown", "flydown 12fr", 12, 12, true, .58f, 0f),
            ("Dig", "Drill 8fr", 8, 14, true, .27f, 0f),
            ("DigFly", "DrillFly 8fr", 8, 14, true, .37f, 0f),
            ("DigDown", "Drilldown 8fr", 8, 14, true, .53f, 0f),
            ("DrillUp", "DrillUp 8fr", 8, 14, true, .50f, .08f),
        };

        [MenuItem("Underlab/Art/Build Player Animator")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Dừng Play Mode trước khi tạo Animator.");
            string artFolder = Path.GetDirectoryName(Folder).Replace('\\', '/');
            var sheets = Sheets.ToDictionary(sheet => sheet.name, sheet =>
            {
                var sprites = AssetDatabase.LoadAllAssetsAtPath($"{artFolder}/{sheet.sheet}.png").OfType<Sprite>()
                    .OrderBy(sprite => int.Parse(sprite.name.Substring(sprite.name.LastIndexOf('_') + 1))).ToArray();
                if (sprites.Length != sheet.frames)
                    throw new InvalidOperationException($"{sheet.sheet}: có {sprites.Length}/{sheet.frames} frame.");
                return sprites;
            });
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(artFolder, "Animations");
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var sheet in Sheets)
                clips[sheet.name] = CreateClip(sheet.name, sheets[sheet.name], sheet.fps, sheet.loop,
                    AstronautScale, sheet.centerX, sheet.foot);

            // Bộ mới chưa có ba pose này. Dùng lại art qua Animator để giữ phản hồi gameplay.
            foreach (var (name, id, fps, loop) in new[]
            {
                ("Carry", "char_player_carry", 10, true),
                ("Choke", "char_player_choke", 8, true),
                ("Faint", "char_player_death", 10, false),
            })
            {
                var frames = ArtDatabase.Get(id)?.frames;
                if (frames == null || frames.Length == 0) throw new InvalidOperationException($"Thiếu art {id}.");
                clips[name] = CreateClip(name, frames, fps, loop, 1f, .5f, 0f, true);
            }

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
                ?? AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var machine = controller.layers[0].stateMachine;
            foreach (var transition in machine.anyStateTransitions) machine.RemoveAnyStateTransition(transition);
            foreach (var state in machine.states) machine.RemoveState(state.state);
            foreach (var parameter in controller.parameters) controller.RemoveParameter(parameter);
            BuildStates(controller, machine, clips);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }

        private static AnimationClip CreateClip(string name, Sprite[] sprites, int fps, bool loop,
            float scale, float center, float foot, bool usePivot = false)
        {
            string path = $"{Folder}/{name}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (!clip)
            {
                clip = new AnimationClip { name = name };
                AssetDatabase.CreateAsset(clip, path);
            }

            clip.frameRate = fps;
            var keys = new ObjectReferenceKeyframe[sprites.Length + 1];
            var x = new AnimationCurve();
            var y = new AnimationCurve();
            for (int i = 0; i < keys.Length; i++)
            {
                var sprite = sprites[Mathf.Min(i, sprites.Length - 1)];
                float time = (float)i / fps;
                var bounds = sprite.bounds;
                keys[i] = new ObjectReferenceKeyframe { time = time, value = sprite };
                x.AddKey(time, usePivot ? 0f : -Mathf.Lerp(bounds.min.x, bounds.max.x, center) * scale);
                y.AddKey(time, usePivot ? 0f : -Mathf.Lerp(bounds.min.y, bounds.max.y, foot) * scale);
                AnimationUtility.SetKeyRightTangentMode(x, i, AnimationUtility.TangentMode.Constant);
                AnimationUtility.SetKeyRightTangentMode(y, i, AnimationUtility.TangentMode.Constant);
                if (name == "DigDown") AnimationUtility.SetKeyLeftTangentMode(y, i, AnimationUtility.TangentMode.Constant);
            }

            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve(SpritePath,
                typeof(SpriteRenderer), "m_Sprite"), keys);
            clip.SetCurve(SpritePath, typeof(Transform), "localPosition.x", x);
            clip.SetCurve(SpritePath, typeof(Transform), "localPosition.y", y);
            clip.SetCurve(SpritePath, typeof(Transform), "localScale.x", AnimationCurve.Constant(0f, clip.length, scale));
            clip.SetCurve(SpritePath, typeof(Transform), "localScale.y", AnimationCurve.Constant(0f, clip.length, scale));
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void BuildStates(AnimatorController controller, AnimatorStateMachine machine,
            Dictionary<string, AnimationClip> clips)
        {
            foreach (string name in new[] { "IsGrounded", "IsFlying", "IsDigging", "IsSuffocating", "IsFainted", "IsCarrying" })
                controller.AddParameter(name, AnimatorControllerParameterType.Bool);
            foreach (string name in new[] { "Jump", "StartFly" })
                controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
            foreach (string name in new[] { "DigDirection", "FlyDirection" })
                controller.AddParameter(name, AnimatorControllerParameterType.Int);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

            var states = new Dictionary<string, AnimatorState>();
            int index = 0;
            foreach (var entry in clips)
            {
                var state = machine.AddState(entry.Key, new Vector3(270f + index % 3 * 230f, index / 3 * 85f));
                state.motion = entry.Value;
                states[entry.Key] = state;
                index++;
            }
            machine.defaultState = states["Idle"];

            var healthy = Off("IsFainted");
            var free = Off("IsDigging");
            var flight = On("IsFlying");
            var walking = Off("IsFlying");
            var ground = On("IsGrounded");
            Any("Faint", On("IsFainted"));
            Any("DrillUp", healthy, On("IsDigging"), Equal("DigDirection", 1));
            Any("DigDown", healthy, On("IsDigging"), Equal("DigDirection", -1));
            Any("DigFly", healthy, flight, On("IsDigging"), Equal("DigDirection", 0));
            Any("Dig", healthy, walking, On("IsDigging"), Equal("DigDirection", 0));
            Any("StartFly", healthy, free, flight, On("StartFly"));
            Any("Jump", healthy, free, walking, On("Jump"));

            foreach (var pair in states)
            {
                Link(pair.Value, "Idle", false, healthy, free, walking, ground, Off("IsSuffocating"), Less("Speed", .1f));
                Link(pair.Value, "Choke", false, healthy, free, walking, ground, On("IsSuffocating"), Less("Speed", .1f));
                Link(pair.Value, "Walk", false, healthy, free, walking, ground, Off("IsCarrying"), Greater("Speed", .1f));
                Link(pair.Value, "Carry", false, healthy, free, walking, ground, On("IsCarrying"), Greater("Speed", .1f));
                Link(pair.Value, "Jump", false, healthy, free, walking, Off("IsGrounded"));
                bool finishTakeoff = pair.Key == "StartFly";
                Link(pair.Value, "FlyIdle", finishTakeoff, healthy, free, flight, Equal("FlyDirection", 0));
                Link(pair.Value, "FlyUp", finishTakeoff, healthy, free, flight, Equal("FlyDirection", 1));
                Link(pair.Value, "FlyDown", finishTakeoff, healthy, free, flight, Equal("FlyDirection", -1));
                Link(pair.Value, "Fly", finishTakeoff, healthy, free, flight, Equal("FlyDirection", 2));
            }

            void Any(string target, params AnimatorCondition[] conditions)
            {
                var transition = machine.AddAnyStateTransition(states[target]);
                transition.canTransitionToSelf = false;
                Configure(transition, false, conditions);
            }

            void Link(AnimatorState from, string target, bool wait, params AnimatorCondition[] conditions)
            {
                if (from != states[target]) Configure(from.AddTransition(states[target]), wait, conditions);
            }
        }

        private static AnimatorCondition On(string name) => Condition(AnimatorConditionMode.If, name);
        private static AnimatorCondition Off(string name) => Condition(AnimatorConditionMode.IfNot, name);
        private static AnimatorCondition Equal(string name, int value) => Condition(AnimatorConditionMode.Equals, name, value);
        private static AnimatorCondition Less(string name, float value) => Condition(AnimatorConditionMode.Less, name, value);
        private static AnimatorCondition Greater(string name, float value) => Condition(AnimatorConditionMode.Greater, name, value);
        private static AnimatorCondition Condition(AnimatorConditionMode mode, string name, float threshold = 0f) =>
            new AnimatorCondition { mode = mode, parameter = name, threshold = threshold };

        private static void Configure(AnimatorStateTransition transition, bool exitTime, AnimatorCondition[] conditions)
        {
            transition.hasExitTime = exitTime;
            transition.exitTime = 1f;
            transition.duration = 0f;
            transition.conditions = conditions;
        }

        public static void Install(GameObject player)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (!controller)
            {
                Build();
                controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            }
            var animator = player.GetComponent<Animator>();
            if (!animator) animator = player.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var mainRenderer = player.GetComponent<SpriteRenderer>();
            var visual = player.transform.Find("PlayerVisual");
            if (!visual)
            {
                visual = new GameObject("PlayerVisual").transform;
                visual.SetParent(player.transform, false);
            }
            var sprite = visual.Find("Sprite");
            if (!sprite)
            {
                sprite = new GameObject("Sprite").transform;
                sprite.SetParent(visual, false);
            }
            var renderer = sprite.GetComponent<SpriteRenderer>();
            if (!renderer) renderer = sprite.gameObject.AddComponent<SpriteRenderer>();
            if (mainRenderer)
            {
                renderer.sortingLayerID = mainRenderer.sortingLayerID;
                renderer.sortingOrder = mainRenderer.sortingOrder;
                renderer.sharedMaterial = mainRenderer.sharedMaterial;
                mainRenderer.enabled = false;
            }
            else renderer.sortingOrder = 10;

            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Folder}/Idle.anim");
            idle.SampleAnimation(player, 0f);
            var legacyArt = player.GetComponent<ArtSprite>();
            if (legacyArt) legacyArt.enabled = false;
            var legacyJetpack = player.GetComponent<JetpackFlame>();
            if (legacyJetpack) legacyJetpack.enabled = false;
            foreach (var legacy in player.GetComponents<MonoBehaviour>())
                if (legacy is SkeletonAnimator || legacy is SkeletonRenderer || legacy is ProceduralRig) legacy.enabled = false;
        }
    }
}
