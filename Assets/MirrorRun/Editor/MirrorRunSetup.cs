using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MirrorRun.EditorTools
{
    public static class MirrorRunSetup
    {
        [MenuItem("Mirror Run/Build Scene + Settings")]
        public static void Setup()
        {
            if (!AssetDatabase.IsValidFolder("Assets/MirrorRun/Resources")) AssetDatabase.CreateFolder("Assets/MirrorRun", "Resources");
            if (!AssetDatabase.IsValidFolder("Assets/MirrorRun/Scenes")) AssetDatabase.CreateFolder("Assets/MirrorRun", "Scenes");

            // Materials live in Resources so their shaders are guaranteed to ship in builds.
            MakeMat("Assets/MirrorRun/Resources/MR_Sprite.mat", "Sprites/Default");
            MakeMat("Assets/MirrorRun/Resources/MR_Additive.mat", "Legacy Shaders/Particles/Additive");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 9.7f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            camGo.transform.position = new Vector3(0, 0, -10);
            camGo.AddComponent<AudioListener>();
            new GameObject("MirrorRun").AddComponent<Game>();
            const string path = "Assets/MirrorRun/Scenes/MirrorRun.unity";
            EditorSceneManager.SaveScene(scene, path);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };

            PlayerSettings.productName = "Mirror Run";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
            Debug.Log("Mirror Run: scene built at " + path + ". Press Play.");
        }

        static void MakeMat(string path, string shader)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
        }
    }
}
