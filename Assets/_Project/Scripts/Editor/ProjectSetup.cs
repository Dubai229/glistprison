using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlistPrison.Networking;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GlistPrison.Editor
{
    public static class ProjectSetup
    {
        public const string BootstrapScene = "Assets/_Project/Scenes/Bootstrap.unity";

        [MenuItem("Glist Prison/Configure Project")]
        public static void Configure()
        {
            SaveInteractiveSceneChanges();
            PlayerSettings.companyName = "Glist Prison Team";
            PlayerSettings.productName = "Glist Prison";
            PlayerSettings.bundleVersion = File.Exists(FirstPersonPrototypeBuilder.ScenePath) ? "0.2.0" : "0.1.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.glistprison.game");
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            EditorSettings.serializationMode = SerializationMode.ForceText;
            EditorSettings.projectGenerationRootNamespace = "GlistPrison";
            GraphicsSettings.defaultRenderPipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(
                "Assets/Settings/PC_RPAsset.asset") ?? throw new BuildFailedException("PC URP asset is missing.");

            Directory.CreateDirectory("Assets/_Project/Scenes");
            AssetDatabase.Refresh();
            if (!File.Exists(BootstrapScene))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                var camera = Camera.main;
                camera.transform.SetPositionAndRotation(new Vector3(0, 5, -8), Quaternion.Euler(25, 0, 0));
                camera.gameObject.AddComponent<UniversalAdditionalCameraData>();

                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.name = "Prototype Floor";
                floor.transform.localScale = new Vector3(2, 1, 2);

                var network = new GameObject("Network Session");
                var transport = network.AddComponent<UnityTransport>();
                var manager = network.AddComponent<NetworkManager>();
                manager.NetworkConfig.NetworkTransport = transport;
                manager.NetworkConfig.ConnectionApproval = true;
                manager.NetworkConfig.TickRate = 30;
                network.AddComponent<NetworkSession>();

                EditorSceneManager.SaveScene(scene, BootstrapScene);
            }

            SetBuildScenes();
            AssetDatabase.SaveAssets();
            Validate();
        }

        public static void SetBuildScenes()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            if (File.Exists(PrisonLayoutBuilder.ScenePath)) scenes.Add(new EditorBuildSettingsScene(PrisonLayoutBuilder.ScenePath, true));
            if (File.Exists(FirstPersonPrototypeBuilder.ScenePath)) scenes.Add(new EditorBuildSettingsScene(FirstPersonPrototypeBuilder.ScenePath, true));
            scenes.Add(new EditorBuildSettingsScene(BootstrapScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        [MenuItem("Glist Prison/Validate Project")]
        public static void Validate()
        {
            SaveInteractiveSceneChanges();
            if (GraphicsSettings.defaultRenderPipeline is not UniversalRenderPipelineAsset)
                throw new BuildFailedException("URP is not configured.");
            if (!EditorBuildSettings.scenes.Any(s => s.enabled && s.path == BootstrapScene))
                throw new BuildFailedException("Bootstrap scene is missing from the build.");

            var scene = EditorSceneManager.OpenScene(BootstrapScene, OpenSceneMode.Single);
            var session = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<NetworkSession>(true)).Single();
            var manager = session.GetComponent<NetworkManager>();
            if (!manager.NetworkConfig.ConnectionApproval || manager.GetComponent<UnityTransport>() == null)
                throw new BuildFailedException("Network session is not configured.");
            Debug.Log("GLIST_PROJECT_VALIDATION_OK: URP, bootstrap scene, transport and connection approval.");
            if (File.Exists(FirstPersonPrototypeBuilder.ScenePath)) FirstPersonPrototypeBuilder.Validate();
            if (File.Exists(PrisonLayoutBuilder.ScenePath)) PrisonLayoutBuilder.Validate();
        }

        private static void SaveInteractiveSceneChanges()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                throw new OperationCanceledException("Operation cancelled to preserve unsaved scene changes.");
        }

        [MenuItem("Glist Prison/Build Windows Development")]
        public static void BuildWindows()
        {
            Validate();
            Directory.CreateDirectory("Builds/Windows");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = "Builds/Windows/GlistPrison.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Windows build failed: {report.summary.result}");
            Debug.Log($"GLIST_WINDOWS_BUILD_OK: {report.summary.totalSize} bytes");
        }
    }
}
