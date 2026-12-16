using System;
using System.Linq;
using Underlab.Art;
using Underlab.Core;
using Underlab.Defense;
using Underlab.Game;
using UnityEditor;
using UnityEngine;

namespace Underlab.EditorTools.Art
{
    public class MonsterAnimationPreview : EditorWindow
    {
        private const string ConfigPath = "Assets/_Game/Data/Defense/DefenseConfig.asset";

        [SerializeField] private EnemyKind selectedKind;
        [SerializeField] private bool flip;
        [SerializeField] private float speed = 1f;

        private string prefix;
        private string[] clips = Array.Empty<string>();
        private int clipIndex, frame;
        private bool playing;
        private double frameStarted;

        private ArtDatabase.Entry Clip => clips.Length > 0 ? ArtDatabase.Get(clips[clipIndex]) : null;

        [MenuItem("Underlab/Art/Preview Monster Animations", priority = 31)]
        private static void Open()
        {
            var window = GetWindow<MonsterAnimationPreview>("Animation quái");
            window.minSize = new Vector2(360, 310);
        }

        private void OnEnable()
        {
            EditorApplication.projectChanged += Refresh;
            PreviewSelection();
        }

        private void OnDisable() => EditorApplication.projectChanged -= Refresh;

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                selectedKind = (EnemyKind)EditorGUILayout.EnumPopup("Loại quái", selectedKind);
                bool changed = EditorGUI.EndChangeCheck();
                if (GUILayout.Button("Xem lại", GUILayout.Width(72)) || changed)
                    PreviewSelection();
            }

            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                if (GUILayout.Button("Triệu hồi trong wave"))
                    SpawnInWave();

            if (clips.Length == 0)
            {
                EditorGUILayout.HelpBox($"Chưa có art riêng cho {selectedKind} trong Art Database ({prefix}).",
                    MessageType.Info);
                return;
            }

            int nextClip = EditorGUILayout.Popup("Animation", clipIndex, clips);
            if (nextClip != clipIndex)
            {
                clipIndex = nextClip;
                Restart();
            }

            var clip = Clip;
            int frameCount = clip?.frames?.Length ?? 0;
            if (frameCount == 0)
            {
                EditorGUILayout.HelpBox("Animation này chưa có frame trong Art Database.", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField($"{frameCount} frame • {clip.fps:g} FPS • {clip.status}", EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(frameCount < 2 || clip.fps <= 0f))
                {
                    if (GUILayout.Button(playing ? "Tạm dừng" : "Phát", GUILayout.Width(80)))
                    {
                        playing = !playing;
                        frameStarted = EditorApplication.timeSinceStartup;
                    }
                }
                flip = GUILayout.Toggle(flip, "Lật hướng", GUILayout.Width(80));
                speed = GUILayout.HorizontalSlider(speed, 0.25f, 2f);
                GUILayout.Label($"{speed:0.##}×", GUILayout.Width(35));
            }

            frame = Mathf.Clamp(frame, 0, frameCount - 1);
            EditorGUI.BeginChangeCheck();
            frame = EditorGUILayout.IntSlider("Frame", frame + 1, 1, frameCount) - 1;
            if (EditorGUI.EndChangeCheck()) playing = false;

            var area = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (Event.current.type == EventType.Repaint)
                DrawFrame(area, ArtDatabase.GetSprite(clip.id, frame));
        }

        private void Update()
        {
            if (!playing) return;
            var clip = Clip;
            if (clip?.frames == null || clip.frames.Length < 2 || clip.fps <= 0f) return;

            double interval = 1.0 / (clip.fps * speed);
            int elapsedFrames = (int)((EditorApplication.timeSinceStartup - frameStarted) / interval);
            if (elapsedFrames < 1) return;

            frame = (frame + elapsedFrames) % clip.frames.Length;
            frameStarted += elapsedFrames * interval;
            Repaint();
        }

        private void SpawnInWave()
        {
            var game = FindFirstObjectByType<GameManager>();
            if (!game || game.Phase != GamePhase.Defense || !game.spawner || !game.spawner.pool ||
                !game.spawner.pool.target || !game.spawner.pool.config || !game.spawner.config)
            {
                ShowNotification(new GUIContent("Hãy vào màn chơi và bắt đầu một wave."));
                return;
            }

            game.spawner.SpawnForAnimationPreview(selectedKind, game.Wave, Camera.main);
            ShowNotification(new GUIContent($"Đã triệu hồi {selectedKind} trong Game View."));
        }

        private void PreviewSelection()
        {
            LoadClips();
            clipIndex = 0;
            Restart();
        }

        private void Refresh()
        {
            string previousClip = Clip?.id;
            LoadClips();
            int index = Array.IndexOf(clips, previousClip);
            if (index < 0)
            {
                clipIndex = 0;
                Restart();
                return;
            }

            clipIndex = index;
            Repaint();
        }

        private void LoadClips()
        {
            var config = AssetDatabase.LoadAssetAtPath<DefenseConfig>(ConfigPath);
            var stats = config ? config.Stats(selectedKind) : DefenseConfig.Defaults(selectedKind);
            prefix = selectedKind == EnemyKind.Boss ? "boss" :
                string.IsNullOrEmpty(stats.art) ? $"enemy_{selectedKind.ToString().ToLowerInvariant()}" : stats.art;

            var database = ArtDatabase.Instance;
            clips = database ? database.Entries
                .Where(entry => entry != null && !string.IsNullOrEmpty(entry.id) &&
                    (entry.id == prefix || entry.id.StartsWith(prefix + "_", StringComparison.Ordinal)))
                .OrderByDescending(entry => entry.id == prefix + "_walk" || entry.id == prefix + "_fly" || entry.id == "boss_move")
                .Select(entry => entry.id).ToArray() : Array.Empty<string>();
        }

        private void Restart()
        {
            frame = 0;
            playing = true;
            frameStarted = EditorApplication.timeSinceStartup;
            Repaint();
        }

        private void DrawFrame(Rect area, Sprite sprite)
        {
            EditorGUI.DrawRect(area, new Color(0.13f, 0.14f, 0.16f));
            if (!sprite)
            {
                GUI.Label(area, "Thiếu sprite ở frame này", EditorStyles.centeredGreyMiniLabel);
                return;
            }

            Rect source = sprite.textureRect;
            var texture = sprite.texture;
            float scale = Mathf.Min(area.width / sprite.rect.width, area.height / sprite.rect.height) * 0.85f;
            Vector2 size = sprite.rect.size * scale;
            var destination = new Rect(area.center - size * 0.5f + new Vector2(sprite.textureRectOffset.x,
                sprite.rect.height - sprite.textureRectOffset.y - source.height) * scale, source.size * scale);
            var uv = new Rect(source.x / texture.width, source.y / texture.height,
                source.width / texture.width, source.height / texture.height);
            if (flip)
            {
                destination.x = 2f * area.center.x - destination.xMax;
                uv.x += uv.width;
                uv.width = -uv.width;
            }
            GUI.DrawTextureWithTexCoords(destination, texture, uv);
        }
    }
}
