using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastLight.EditorTools
{
    public static class ProjectSetup
    {
        private const string ScenePath = "Assets/LastLight/Scenes/Main.unity";

        [MenuItem("Last Light/Setup Main Scene and Settings")]
        public static void Run()
        {
            Directory.CreateDirectory("Assets/LastLight/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject camera = new GameObject("Main Camera") { tag = "MainCamera" };
            Camera cam = camera.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
            camera.transform.position = new Vector3(8, -3.4f, -10);
            camera.AddComponent<AudioListener>();
            new GameObject("GameRoot").AddComponent<GameRoot>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.companyName = "Last Light Studio";
            PlayerSettings.productName = "The Last Light";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Standalone, "com.lastlight.slice");
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, "com.lastlight.slice");
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.lastlight.slice");
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            AssetDatabase.SaveAssets();
            Debug.Log("Last Light: scene and settings created at " + ScenePath);
        }

        [MenuItem("Last Light/Delete Save And Telemetry")]
        public static void DeleteSave()
        {
            GameState.DeleteSave();
            Debug.Log("Last Light: save deleted.");
        }
    }
}
