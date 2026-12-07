using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    public static class ConcreteLightPolishTools
    {
        public const string Marker="Concrete Slabs and Lamp Glow";
        [MenuItem("Glist Prison/Polish Concrete Slabs and Lamp Glow")]
        public static void Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Stop Play mode first.");
            var scene=Application.isBatchMode?EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath):SceneManager.GetActiveScene();
            if(scene.path!=PrisonLayoutBuilder.ScenePath)throw new InvalidOperationException("Open PrisonLayout.");
            bool dirty=scene.isDirty;
            const string backup="Assets/_Project/Scenes/Archive/PrisonLayout_BeforeSlabPolish.unity";
            if(!Application.isBatchMode&&!File.Exists(backup))EditorSceneManager.SaveScene(scene,backup,true);
            ApplyGeometry(scene);EditorSceneManager.MarkSceneDirty(scene);
            if(!dirty)EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log("GLIST_SLABS_GLOW_READY: 2m concrete slabs, neutral grey walls, 13 interior lamp lights. Layout and monitors preserved.");
        }

        public static void ApplyGeometry(Scene scene)
        {
            var level=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only").transform;
            var mode=level.GetComponentInChildren<PrisonLightingMode>();
            if(!mode)throw new InvalidOperationException("Apply Bright Cell Hall first.");
            Undo.RecordObject(mode,"Polish lighting presets");
            var root=level.Find(Marker);
            if(!root)
            {
                root=new GameObject(Marker).transform;root.SetParent(level,false);Undo.RegisterCreatedObjectUndo(root.gameObject,"Add interior lamp glow");
                foreach(Transform fixture in level.Find("Corridor Pendant Fixtures"))
                {
                    var obj=new GameObject("Pendant Interior Light");obj.transform.SetParent(root,false);
                    obj.transform.position=fixture.position+Vector3.down*.69f;
                    var light=obj.AddComponent<Light>();light.type=LightType.Point;light.range=.60f;light.intensity=.06f;
                    light.useColorTemperature=true;light.colorTemperature=3500;light.shadows=LightShadows.None;light.lightmapBakeType=LightmapBakeType.Realtime;
                }
            }
            foreach(var light in root.GetComponentsInChildren<Light>())light.intensity=.06f;
            foreach(var light in mode.lamps)
            {
                Undo.RecordObject(light,"Balance warm lighting");
                if(light.type==LightType.Spot)light.colorTemperature=3500;
                else if(light.name=="Wall Warm Point")light.colorTemperature=4000;
                else if(light.name=="Cell Interior Diffuse")light.colorTemperature=3800;
            }
            mode.lamps=mode.lamps.Concat(root.GetComponentsInChildren<Light>()).Distinct().ToArray();
            var liner=AssetDatabase.LoadAssetAtPath<Material>(PrisonLightingTools.Art+"/LitPendantReflector.mat");
            if(!liner)
            {
                liner=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/IndustrialPendant/Pendant_InnerSteel.mat"));
                AssetDatabase.CreateAsset(liner,PrisonLightingTools.Art+"/LitPendantReflector.mat");
            }
            liner.SetColor("_BaseColor",new Color(.72f,.7f,.65f));liner.SetFloat("_Metallic",.15f);liner.SetFloat("_Smoothness",.6f);
            liner.EnableKeyword("_EMISSION");liner.SetColor("_EmissionColor",new Color(1,.72f,.44f)*.15f);liner.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;EditorUtility.SetDirty(liner);
            mode.glowingReflectors=level.Find("Corridor Pendant Fixtures").GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.Contains("InnerReflector")).Cast<Renderer>().ToArray();
            foreach(var r in mode.glowingReflectors){Undo.RecordObject(r,"Illuminate reflector");r.sharedMaterial=liner;PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
            var glass=AssetDatabase.LoadAssetAtPath<Material>(PrisonLightingTools.Art+"/WarmLampGlass.mat");
            glass.SetColor("_EmissionColor",new Color(1,.72f,.44f)*4);EditorUtility.SetDirty(glass);
            var haze=AssetDatabase.LoadAssetAtPath<Material>(PrisonLightingTools.Art+"/LampHaze.mat");
            haze.SetColor("_Tint",new Color(1,.78f,.51f));haze.SetFloat("_Density",.38f);haze.SetFloat("_Length",2.1f);haze.SetFloat("_Radius",1.05f);EditorUtility.SetDirty(haze);
            foreach(var r in mode.haze){Undo.RecordObject(r.transform,"Align haze with bulb");r.transform.position+=Vector3.up*(3.74f-r.transform.position.y);}
            RenderSettings.fogColor=new Color(.32f,.34f,.36f);RenderSettings.fogDensity=.0015f;
            var floor=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/ConcreteFloor/PolishedConcrete_v1.mat");
            floor.SetFloat("_JointSpacing",2);floor.SetFloat("_JointWidth",.007f);floor.SetFloat("_RoughnessMin",.25f);floor.SetFloat("_RoughnessMax",.35f);
            floor.SetFloat("_NormalStrength",.45f);floor.SetFloat("_DetailStrength",.05f);floor.SetFloat("_Wetness",.55f);EditorUtility.SetDirty(floor);
            var wall=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat");
            wall.SetColor("_BaseColor",new Color(.82f,.85f,.88f));wall.SetFloat("_RoughnessMin",.75f);wall.SetFloat("_RoughnessMax",.85f);wall.SetFloat("_NormalStrength",.4f);EditorUtility.SetDirty(wall);
            var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(PrisonLightingTools.Art+"/PrisonWarmVolume.asset");
            if(profile.TryGet<ColorAdjustments>(out var color)){color.postExposure.Override(.3f);color.contrast.Override(5);color.saturation.Override(-10);}
            if(profile.TryGet<Bloom>(out var bloom)){bloom.intensity.Override(.4f);bloom.threshold.Override(1);bloom.scatter.Override(.7f);}EditorUtility.SetDirty(profile);
            var renderer=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            var ao=renderer.rendererFeatures.Single(f=>f.name=="ScreenSpaceAmbientOcclusion");
            var serialized=new SerializedObject(ao);serialized.FindProperty("m_Settings.Intensity").floatValue=.8f;serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(ao);
            mode.SetDayMode(false);EditorUtility.SetDirty(mode);
        }
    }
}
