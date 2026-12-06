using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    public static class ConcreteFloorTools
    {
        public const string DirectoryPath = "Assets/_Project/Art/ConcreteFloor";
        public const string MaterialPath = DirectoryPath + "/PolishedConcrete_v1.mat";
        public const string ReflectionPath = DirectoryPath + "/PrisonBlock_Reflection.exr";
        private const string LampMaterialPath = DirectoryPath + "/ReflectionLamp_Emissive.mat";

        public static void PrepareAssets()
        {
            foreach (string name in new[] { "BaseColor", "Normal", "Roughness", "Height" })
            {
                string path = DirectoryPath + "/Concrete_" + name + "_v1.png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = name == "Normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.textureShape = TextureImporterShape.Texture2D;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.convertToNormalmap = false;
                importer.sRGBTexture = name == "BaseColor";
                importer.mipmapEnabled = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 16;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            var shader = Shader.Find("GlistPrison/Polished Concrete");
            if (shader == null) throw new InvalidOperationException("Concrete shader not found.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.shader = shader;
            material.name = "PolishedConcrete_v1";
            foreach (var binding in new[] { ("_BaseMap", "BaseColor"), ("_NormalMap", "Normal"),
                ("_RoughnessMap", "Roughness"), ("_HeightMap", "Height") })
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(DirectoryPath + "/Concrete_" + binding.Item2 + "_v1.png");
                if (texture == null) throw new InvalidOperationException("Concrete map did not import as Texture2D: " + binding.Item2);
                material.SetTexture(binding.Item1, texture);
            }
            material.SetColor("_BaseColor", new Color(0.8f, 0.8f, 0.8f, 1));
            material.SetFloat("_MetersPerRepeat", 2);
            material.SetFloat("_NormalStrength", 0.65f);
            material.SetFloat("_DetailStrength", 0.12f);
            material.SetFloat("_ParallaxDepth", 0.005f);
            material.SetFloat("_RoughnessMin", 0.08f);
            material.SetFloat("_RoughnessMax", 0.65f);
            material.SetFloat("_Wetness", 0.35f);
            material.SetFloat("_JointSpacing", 0);
            EditorUtility.SetDirty(material);
            var lamp = AssetDatabase.LoadAssetAtPath<Material>(LampMaterialPath);
            if (lamp == null)
            {
                lamp = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(lamp, LampMaterialPath);
            }
            lamp.name = "ReflectionLamp_Emissive";
            lamp.SetColor("_BaseColor", new Color(1, 0.82f, 0.6f));
            lamp.SetColor("_EmissionColor", new Color(10, 5.5f, 2.5f));
            lamp.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(lamp);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Glist Prison/Apply Polished Concrete and Reflections")]
        public static void ApplyCurrentScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Stop Play mode to apply the concrete material persistently.");
                return;
            }
            var scene = SceneManager.GetActiveScene();
            var renderers = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
            var floor = renderers.SingleOrDefault(r => r.name == "Floor");
            if (floor == null) throw new InvalidOperationException("Open PrisonPrototype first.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null) { PrepareAssets(); material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath); }
            Undo.RecordObject(floor, "Apply polished concrete");
            floor.sharedMaterial = material;
            foreach (var lamp in renderers.Where(r => r.name == "Ceiling Lamp"))
            {
                Undo.RecordObject(lamp, "Enable reflective light fixture");
                lamp.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(LampMaterialPath);
            }
            var probe = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ReflectionProbe>())
                .FirstOrDefault(p => p.name == "Concrete Floor Reflection Probe");
            if (probe == null)
            {
                var obj = new GameObject("Concrete Floor Reflection Probe");
                SceneManager.MoveGameObjectToScene(obj, scene);
                Undo.RegisterCreatedObjectUndo(obj, "Add concrete reflections");
                probe = obj.AddComponent<ReflectionProbe>();
            }
            Undo.RecordObject(probe, "Configure concrete reflections");
            Bounds floorBounds = floor.bounds;
            foreach (var extension in renderers.Where(r => r.name.StartsWith("Floor "))) floorBounds.Encapsulate(extension.bounds);
            probe.transform.position = new Vector3(floorBounds.center.x, 1.8f, floorBounds.center.z);
            probe.size = new Vector3(floorBounds.size.x, 7, floorBounds.size.z);
            probe.boxProjection = true;
            probe.resolution = 256;
            probe.hdr = true;
            probe.intensity = 1;
            probe.blendDistance = 1;
            var baked = AssetDatabase.LoadAssetAtPath<Cubemap>(scene.path == PrisonLayoutBuilder.ScenePath
                ? PrisonLayoutBuilder.ReflectionPath : ReflectionPath);
            if (baked != null)
            {
                probe.mode = ReflectionProbeMode.Custom;
                probe.customBakedTexture = baked;
            }
            else
            {
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
                probe.RenderProbe();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeObject = material;
            Debug.Log("Polished concrete applied: color, normal, roughness, parallax height and light reflections. Save the scene.");
        }

        // Called in a disposable validation copy, never against an unsaved user scene.
        public static void PreparePreviewScene()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Preview preparation is batch-only.");
            EditorSceneManager.OpenScene(FirstPersonPrototypeBuilder.ScenePath);
            PrepareAssets();
            ApplyCurrentScene();
            var probe = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None)
                .Single(p => p.name == "Concrete Floor Reflection Probe");
            probe.mode = ReflectionProbeMode.Baked;
            var previews = UnityEngine.Object.FindObjectsByType<GlistPrison.Player.FirstPersonController>(FindObjectsSortMode.None);
            var signs = UnityEngine.Object.FindObjectsByType<GlistPrison.Interactions.WorldSign>(FindObjectsSortMode.None)
                .Select(s => s.GetComponent<Renderer>()).ToArray();
            foreach (var preview in previews) preview.gameObject.SetActive(false);
            bool[] signEnabled = signs.Select(s => s.enabled).ToArray();
            foreach (var sign in signs) sign.enabled = false;
            try
            {
                if (!Lightmapping.BakeReflectionProbe(probe, ReflectionPath))
                    throw new InvalidOperationException("Reflection probe baking failed.");
            }
            finally
            {
                foreach (var preview in previews) preview.gameObject.SetActive(true);
                for (int i = 0; i < signs.Length; i++) signs[i].enabled = signEnabled[i];
            }
            AssetDatabase.ImportAsset(ReflectionPath, ImportAssetOptions.ForceSynchronousImport);
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionPath);
            if (cube == null) throw new InvalidOperationException("Baked reflection cubemap was not imported.");
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = cube;
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("GLIST_CONCRETE_PREVIEW_READY");
        }
    }
}
