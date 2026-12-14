using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Underlab.Art;
using Underlab.Player;

namespace Underlab.EditorTools.Art
{
    /// <summary>
    /// Công cụ Editor cho rig xương Spine của Player (Rig 3/4 + Rig 1/2 nhìn ngang):
    ///  - Tự động tạo, cập nhật và liên kết Assets/_Game/Data/Player/SkeletonConfig.asset vào PlayerConfig.asset.
    ///  - Dựng scene kiểm thử đối chiếu rig runtime với ảnh bake gốc.
    /// </summary>
    [InitializeOnLoad]
    public static class SkeletonRigMenu
    {
        public const string RigJsonPath = RigPartPostprocessor.RigPlayerFolder + "player_rig_34.json";
        public const string SideRigJsonPath = RigPartPostprocessor.RigSideFolder + "player_rig_side.json";
        public const string SkeletonConfigFolder = "Assets/_Game/Data/Player";
        public const string SkeletonConfigPath = SkeletonConfigFolder + "/SkeletonConfig.asset";
        public const string PlayerConfigPath = "Assets/_Game/Data/Mining/PlayerConfig.asset";
        public const string TestScenePath = "Assets/_Game/Scenes/Test_SkeletonRig.unity";

        static SkeletonRigMenu()
        {
            EditorApplication.delayCall += () => EnsureSkeletonConfig(verbose: false);
        }

        [MenuItem("Underlab/Art/Ensure Player SkeletonConfig Asset", priority = 19)]
        public static void EnsureSkeletonConfigMenu()
        {
            var cfg = EnsureSkeletonConfig(verbose: true);
            if (cfg != null) Selection.activeObject = cfg;
        }

        [MenuItem("Underlab/Art/Create Skeleton Setup Test Scene", priority = 20)]
        public static void CreateSetupTestScene() => BuildTestScene(withAnimators: false);

        [MenuItem("Underlab/Art/Create Skeleton Anim Test Scene (Idle + Walk)", priority = 21)]
        public static void CreateAnimTestScene() => BuildTestScene(withAnimators: true);

        public static SkeletonConfig EnsureSkeletonConfig(bool verbose)
        {
            EnsureRigPartsImported();

            var json34 = AssetDatabase.LoadAssetAtPath<TextAsset>(RigJsonPath);
            var sprites34 = LoadSpritesInFolder(RigPartPostprocessor.RigPlayerFolder);
            var jsonSide = AssetDatabase.LoadAssetAtPath<TextAsset>(SideRigJsonPath);
            var spritesSide = LoadSpritesInFolder(RigPartPostprocessor.RigSideFolder);

            if (json34 == null || sprites34.Length == 0) return null;

            ArtDatabaseBuilder.EnsureFolder(SkeletonConfigFolder);
            var cfg = AssetDatabase.LoadAssetAtPath<SkeletonConfig>(SkeletonConfigPath);
            bool dirty = false;

            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<SkeletonConfig>();
                cfg.skeletonJson = json34;
                cfg.partSprites = sprites34;
                cfg.sideSkeletonJson = jsonSide;
                cfg.sidePartSprites = spritesSide;
                cfg.useSideRigForWalk = true;
                cfg.animations = SkeletonConfig.DefaultMappings();
                cfg.fadeOverrides = SkeletonConfig.DefaultFadePairs();
                AssetDatabase.CreateAsset(cfg, SkeletonConfigPath);
                dirty = true;
            }
            else
            {
                if (cfg.skeletonJson != json34) { cfg.skeletonJson = json34; dirty = true; }
                if (cfg.partSprites == null || cfg.partSprites.Length != sprites34.Length)
                {
                    cfg.partSprites = sprites34;
                    dirty = true;
                }
                if (jsonSide != null && cfg.sideSkeletonJson != jsonSide)
                {
                    cfg.sideSkeletonJson = jsonSide;
                    dirty = true;
                }
                if (spritesSide.Length > 0 && (cfg.sidePartSprites == null || cfg.sidePartSprites.Length != spritesSide.Length))
                {
                    cfg.sidePartSprites = spritesSide;
                    dirty = true;
                }

                // Nâng cấp tự động dòng char_player_walk sang sideSpineAnim = "run_strong" nếu asset cũ chưa có
                if (cfg.animations == null || cfg.animations.Length == 0)
                {
                    cfg.animations = SkeletonConfig.DefaultMappings();
                    dirty = true;
                }
                else
                {
                    for (int i = 0; i < cfg.animations.Length; i++)
                    {
                        if (string.Equals(cfg.animations[i].gameId, "char_player_walk", StringComparison.OrdinalIgnoreCase) &&
                            string.IsNullOrEmpty(cfg.animations[i].sideSpineAnim))
                        {
                            var m = cfg.animations[i];
                            m.sideSpineAnim = "run_strong";
                            m.sideSpeedMultiplier = 1.83f;
                            if (m.speedMultiplier <= 0f) m.speedMultiplier = 1f;
                            cfg.animations[i] = m;
                            dirty = true;
                        }
                    }
                }

                if (cfg.fadeOverrides == null || cfg.fadeOverrides.Length == 0)
                {
                    cfg.fadeOverrides = SkeletonConfig.DefaultFadePairs();
                    dirty = true;
                }
                if (dirty) EditorUtility.SetDirty(cfg);
            }

            var playerCfg = AssetDatabase.LoadAssetAtPath<PlayerConfig>(PlayerConfigPath);
            if (playerCfg != null && playerCfg.skeletonConfig != cfg)
            {
                playerCfg.skeletonConfig = cfg;
                EditorUtility.SetDirty(playerCfg);
                dirty = true;
            }

            if (dirty) AssetDatabase.SaveAssets();
            if (verbose)
            {
                Debug.Log($"[SkeletonRig] SkeletonConfig sẵn sàng: Rig 3/4 ({sprites34.Length} sprites), " +
                          $"Rig 1/2 ({spritesSide.Length} sprites, useSideRigForWalk={cfg.useSideRigForWalk}).");
            }

            return cfg;
        }

        private static void BuildTestScene(bool withAnimators)
        {
            var cfg = EnsureSkeletonConfig(verbose: false);
            var sprites = LoadSpritesInFolder(RigPartPostprocessor.RigPlayerFolder);
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(RigJsonPath);
            if (json == null || sprites.Length == 0)
            {
                Debug.LogError("[SkeletonRig] Thiếu JSON hoặc Sprite bộ phận trong rig_player.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var unlitMat = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 1.35f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.24f, 0.27f, 0.33f, 1f);
            camGo.transform.position = new Vector3(0f, 0.6f, -10f);

            var idleGo = new GameObject(withAnimators ? "PlayerRig_Idle" : "PlayerRig_SetupPose");
            idleGo.transform.position = new Vector3(-1.35f, 0f, 0f);
            var idleRenderer = idleGo.AddComponent<SkeletonRenderer>();
            idleRenderer.Configure(json, sprites, unlitMat, 10);
            if (withAnimators)
            {
                var idleAnim = idleGo.AddComponent<SkeletonAnimator>();
                idleAnim.Configure(cfg, "char_player_idle");
            }

            var refGo = new GameObject("BakedRef_Idle");
            refGo.transform.position = new Vector3(0f, 0f, 0f);
            var refSr = refGo.AddComponent<SpriteRenderer>();
            if (unlitMat != null) refSr.sharedMaterial = unlitMat;
            refSr.sortingOrder = 10;
            var refArt = refGo.AddComponent<ArtSprite>();
            refArt.Play("char_player_idle", loop: withAnimators, restart: true);
            if (!withAnimators) refArt.SetFrame(0);

            GameObject focusGo = idleGo;
            if (withAnimators)
            {
                var walkGo = new GameObject("PlayerRig_Walk");
                walkGo.transform.position = new Vector3(1.35f, 0f, 0f);
                var walkRenderer = walkGo.AddComponent<SkeletonRenderer>();
                walkRenderer.Configure(json, sprites, unlitMat, 10);
                var walkAnim = walkGo.AddComponent<SkeletonAnimator>();
                walkAnim.Configure(cfg, "char_player_walk");
                focusGo = walkGo;
            }

            var lineGo = new GameObject("GroundLine_Y0");
            var lr = lineGo.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, new Vector3(-2.6f, 0f, 0f));
            lr.SetPosition(1, new Vector3(2.6f, 0f, 0f));
            lr.startWidth = 0.012f;
            lr.endWidth = 0.012f;
            lr.useWorldSpace = true;
            lr.sortingOrder = 20;
            if (unlitMat != null) lr.sharedMaterial = unlitMat;
            lr.startColor = new Color(0.35f, 0.95f, 0.55f, 0.9f);
            lr.endColor = new Color(0.35f, 0.95f, 0.55f, 0.9f);

            EditorSceneManager.SaveScene(scene, TestScenePath);
            Selection.activeGameObject = focusGo;

            Debug.Log($"[SkeletonRig] Đã tạo {TestScenePath}.");
        }

        public static void EnsureRigPartsImported()
        {
            var folders = new List<string> { RigPartPostprocessor.RigPlayerFolder.TrimEnd('/') };
            var sideFolder = RigPartPostprocessor.RigSideFolder.TrimEnd('/');
            if (AssetDatabase.IsValidFolder(sideFolder)) folders.Add(sideFolder);

            var guids = AssetDatabase.FindAssets("t:Texture2D", folders.ToArray());
            var toReimport = new List<string>();
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                if (ti.textureType != TextureImporterType.Sprite ||
                    !ti.mipmapEnabled ||
                    ti.filterMode != FilterMode.Trilinear ||
                    ti.textureCompression != TextureImporterCompression.Uncompressed ||
                    Mathf.Abs(ti.spritePixelsPerUnit - RigPartPostprocessor.RigPixelsPerUnit) > 0.1f)
                {
                    toReimport.Add(path);
                }
            }

            if (toReimport.Count == 0) return;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var path in toReimport)
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        public static Sprite[] LoadSpritesInFolder(string folderWithSlash)
        {
            var folder = folderWithSlash.TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(folder)) return Array.Empty<Sprite>();
            var guids = AssetDatabase.FindAssets("t:Sprite", new[] { folder });
            var list = new List<Sprite>(guids.Length);
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sp != null) list.Add(sp);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return list.ToArray();
        }
    }

    [CustomEditor(typeof(SkeletonAnimator))]
    public class SkeletonAnimatorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var anim = (SkeletonAnimator)target;
            var activeR = anim.ActiveRenderer;
            var data = activeR != null ? activeR.SkeletonData : null;

            if (data != null && data.animations != null && data.animations.Count > 0)
            {
                var names = data.animations.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
                int curIdx = Array.IndexOf(names, anim.CurrentSpineAnim);
                int nextIdx = EditorGUILayout.Popup(
                    anim.IsUsingSideRig ? "Anim (Rig 1/2)" : "Anim (Rig 3/4)",
                    Mathf.Max(0, curIdx), names);
                if (nextIdx != curIdx && nextIdx >= 0 && nextIdx < names.Length)
                {
                    anim.Play(names[nextIdx]);
                    EditorUtility.SetDirty(anim);
                }
            }

            DrawDefaultInspector();

            if (anim.Renderer != null)
            {
                EditorGUILayout.Space(4);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Idle (3/4)")) anim.Play("char_player_idle");
                    if (GUILayout.Button("Walk (1/2)")) anim.Play("char_player_walk");
                    if (GUILayout.Button("Takeoff")) anim.Play("char_player_takeoff");
                    if (GUILayout.Button("Jetpack")) anim.Play("char_player_jetpack");
                    if (GUILayout.Button("Drill")) anim.Play("char_player_drill");
                    if (GUILayout.Button(anim.Renderer.FlipX ? "Flip: Trái" : "Flip: Phải"))
                        anim.SetFlipX(!anim.Renderer.FlipX);
                }
            }
        }
    }
}
