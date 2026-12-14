using Underlab.Lab;
using Underlab.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlab.EditorTools.Lab
{
    [InitializeOnLoad]
    internal static class CraftingTutorialPreview
    {
        private const string Menu = "Underlab/Lab/Play Crafting Tutorial";
        private const string Preview = "Underlab.Lab.TutorialPreview";
        private const string PreviousScene = Preview + ".StartScene";

        static CraftingTutorialPreview()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem(Menu, false, 500)]
        private static void Launch()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPaused = false;
                if (SceneManager.GetActiveScene().path == SaveManager.GameplayScene)
                {
                    WaitForRun();
                    return;
                }
                SessionState.SetBool(Preview, true);
                SessionState.SetBool(Preview + ".Replay", true);
                EditorApplication.ExitPlaymode();
                return;
            }

            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SaveManager.GameplayScene);
            if (!scene) { Debug.LogError("[Lab] Kh?ng t?m th?y Main_Scene."); return; }
            SessionState.SetString(PreviousScene, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(Preview, true);
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Preview, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                RestoreStartScene();
                WaitForRun();
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                RestoreStartScene();
                EditorApplication.update -= SeedIngredients;
                SessionState.EraseBool(Preview);
                if (SessionState.GetBool(Preview + ".Replay", false))
                {
                    SessionState.EraseBool(Preview + ".Replay");
                    EditorApplication.delayCall += Launch;
                }
            }
        }

        private static void RestoreStartScene()
        {
            string path = SessionState.GetString(PreviousScene, null);
            if (path == null) return;
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            SessionState.EraseString(PreviousScene);
        }

        private static void WaitForRun()
        {
            EditorApplication.update -= SeedIngredients;
            EditorApplication.update += SeedIngredients;
        }

        private static void SeedIngredients()
        {
            if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().path != SaveManager.GameplayScene) return;
            var game = Object.FindFirstObjectByType<GameManager>();
            if (!game || !game.Started) return;
            EditorApplication.update -= SeedIngredients;
            var station = Object.FindFirstObjectByType<LabStation>();
            if (!station) { Debug.LogError("[Lab] Main_Scene thi?u LabStation."); return; }
            if (game.Paused) game.TogglePause();
            if (!station.StartTutorialFromEditor())
                Debug.LogError("[Lab] Kh?ng th? m? tutorial. Ki?m tra recipe ??n Axit v? kho c?a LabStation.");
        }
    }
}
