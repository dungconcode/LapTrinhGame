using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Underlab.Art;

namespace Underlab.EditorTools.Art
{
    /// <summary>Dựng scene Test_MonsterShowcase: xem mọi anim quái/boss cùng lúc, không phải chờ wave.</summary>
    public static class ShowcaseSceneMenu
    {
        public const string ScenePath = "Assets/_Game/Scenes/Test_MonsterShowcase.unity";

        [MenuItem("Underlab/Art/Open Monster Showcase Scene", priority = 30)]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (System.IO.File.Exists(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); return; }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.transform.position = new Vector3(0, 0, -10);
            new GameObject("Showcase").AddComponent<ArtShowcase>();
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
    }
}
