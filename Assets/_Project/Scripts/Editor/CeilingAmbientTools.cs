using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    public static class CeilingAmbientTools
    {
        public const string Marker="Satin Ceiling and Soft Fill";
        public static void ApplyAndCapture()
        {
            Apply();
            BrightPrisonTools.CaptureReflections();
        }
        [MenuItem("Glist Prison/Apply Satin Ceiling and Soft Fill")]
        public static void Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Stop Play mode first.");
            var scene=Application.isBatchMode?EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath):SceneManager.GetActiveScene();
            if(scene.path!=PrisonLayoutBuilder.ScenePath)throw new InvalidOperationException("Open PrisonLayout.");
            bool dirty=scene.isDirty;
            const string backup="Assets/_Project/Scenes/Archive/PrisonLayout_BeforeSatinCeiling.unity";
            if(!Application.isBatchMode&&!File.Exists(backup))EditorSceneManager.SaveScene(scene,backup,true);
            ApplyGeometry(scene);EditorSceneManager.MarkSceneDirty(scene);
            if(!dirty)EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log("GLIST_SATIN_CEILING_READY: separate ceiling material, 13 shadowed fill points, broad soft haze. Rebuild neutral GI and reflections.");
        }

        public static void ApplyGeometry(Scene scene)
        {
            var level=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only").transform;
            var mode=level.GetComponentInChildren<PrisonLightingMode>();
            if(!mode)throw new InvalidOperationException("Apply Bright Cell Hall first.");
            var ceiling=AssetDatabase.LoadAssetAtPath<Material>(PrisonLightingTools.Art+"/Ceiling_SatinConcrete.mat");
            if(!ceiling)
            {
                ceiling=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat"));
                AssetDatabase.CreateAsset(ceiling,PrisonLightingTools.Art+"/Ceiling_SatinConcrete.mat");
            }
            ceiling.SetColor("_BaseColor",new Color(.82f,.83f,.84f));ceiling.SetFloat("_TextureContrast",.3f);ceiling.SetFloat("_WearStrength",.2f);
            ceiling.SetFloat("_NormalStrength",.12f);ceiling.SetFloat("_RoughnessMin",.45f);ceiling.SetFloat("_RoughnessMax",.6f);
            ceiling.SetFloat("_MetersPerRepeat",1.25f);ceiling.SetFloat("_Wetness",0);EditorUtility.SetDirty(ceiling);
            foreach(var r in level.Find("Ceilings").GetComponentsInChildren<MeshRenderer>())
            {
                Undo.RecordObject(r,"Give ceiling its own finish");r.sharedMaterial=ceiling;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject,GameObjectUtility.GetStaticEditorFlags(r.gameObject)|StaticEditorFlags.ContributeGI);
                r.receiveGI=ReceiveGI.Lightmaps;
            }
            var root=level.Find(Marker);
            if(!root)
            {
                root=new GameObject(Marker).transform;root.SetParent(level,false);Undo.RegisterCreatedObjectUndo(root.gameObject,"Add soft pendant fill");
                foreach(Transform fixture in level.Find("Corridor Pendant Fixtures"))
                {
                    var obj=new GameObject("Pendant Soft Fill");obj.transform.SetParent(root,false);obj.transform.position=fixture.position+Vector3.down*1.03f;
                    var light=obj.AddComponent<Light>();light.type=LightType.Point;light.range=6.5f;light.intensity=1.2f;
                    light.useColorTemperature=true;light.colorTemperature=4000;light.lightmapBakeType=LightmapBakeType.Realtime;
                    Shadow(light);
                }
            }
            foreach(var light in root.GetComponentsInChildren<Light>()){light.intensity=1.2f;Shadow(light);}
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            var pipelineData=new SerializedObject(pipeline);pipelineData.FindProperty("m_AdditionalLightsShadowResolutionTierLow").intValue=128;pipelineData.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(pipeline);
            foreach(var light in mode.lamps.Where(l=>l.type==LightType.Spot))
            {Undo.RecordObject(light,"Broaden main lamp light");light.intensity=8;light.range=10;light.spotAngle=120;light.innerSpotAngle=65;light.colorTemperature=3200;}
            // These neutral artist fill lights must also respect room boundaries.
            foreach(var light in mode.daylight) {Undo.RecordObject(light,"Prevent fill through walls");Shadow(light);}
            Undo.RecordObject(mode,"Register switchable fill");mode.lamps=mode.lamps.Concat(root.GetComponentsInChildren<Light>()).Distinct().ToArray();
            ColorUtility.TryParseHtmlString("#77736D",out var ambient);RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=ambient;RenderSettings.ambientIntensity=1;
            RenderSettings.reflectionIntensity=1;
            foreach(var probe in mode.reflections){Undo.RecordObject(probe,"Set environment reflections");probe.intensity=1;}
            var settings=AssetDatabase.LoadAssetAtPath<LightingSettings>(PrisonLightingTools.Art+"/PrisonLightingSettings.asset");
            settings.bakedGI=true;settings.lightmapper=LightingSettings.Lightmapper.ProgressiveGPU;settings.indirectScale=1.3f;settings.lightmapResolution=32;EditorUtility.SetDirty(settings);
            foreach(var light in level.GetComponentsInChildren<Light>(true).Where(l=>l.name=="Neutral GI"))
            {Undo.RecordObject(light,"Lift neutral bounced base");light.intensity=.95f;}
            foreach(var r in level.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.StartsWith("Straight Cell Exit")))
            {GameObjectUtility.SetStaticEditorFlags(r.gameObject,GameObjectUtility.GetStaticEditorFlags(r.gameObject)|StaticEditorFlags.ContributeGI);r.receiveGI=ReceiveGI.Lightmaps;}
            var haze=AssetDatabase.LoadAssetAtPath<Material>(PrisonLightingTools.Art+"/LampHaze.mat");
            haze.SetFloat("_Length",2.4f);haze.SetFloat("_Radius",2.2f);haze.SetFloat("_TopRadius",.26f);haze.SetFloat("_Density",.085f);
            haze.SetColor("_Tint",new Color(1,.83f,.63f));EditorUtility.SetDirty(haze);
            var mesh=WideHazeMesh();
            foreach(var renderer in mode.haze){Undo.RecordObject(renderer.GetComponent<MeshFilter>(),"Broaden soft haze volume");renderer.GetComponent<MeshFilter>().sharedMesh=mesh;}
            mode.SetDayMode(false);EditorUtility.SetDirty(mode);DynamicGI.UpdateEnvironment();
        }

        static void Shadow(Light light)
        {
            light.shadows=LightShadows.Soft;light.shadowStrength=1;light.shadowBias=.025f;light.shadowNormalBias=.08f;
            light.shadowCustomResolution=128;
            light.GetUniversalAdditionalLightData().usePipelineSettings=false;
            var data=new SerializedObject(light.GetUniversalAdditionalLightData());data.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue=0;data.ApplyModifiedPropertiesWithoutUndo();
        }
        static Mesh WideHazeMesh()
        {
            string path=PrisonLightingTools.Art+"/WideSoftHaze.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(mesh)return mesh;
            var v=new List<Vector3>();var triangles=new List<int>();const int n=48;
            for(int i=0;i<n;i++){float a=i*Mathf.PI*2/n;v.Add(new Vector3(Mathf.Cos(a)*.26f,0,Mathf.Sin(a)*.26f));v.Add(new Vector3(Mathf.Cos(a)*2.2f,-2.4f,Mathf.Sin(a)*2.2f));}
            v.Add(Vector3.zero);v.Add(new Vector3(0,-2.4f,0));
            for(int i=0;i<n;i++){int a=i*2,b=((i+1)%n)*2;triangles.AddRange(new[]{a,b,a+1,b,b+1,a+1,n*2,b,a,n*2+1,a+1,b+1});}
            mesh=new Mesh{name="Wide Soft Lamp Haze"};mesh.SetVertices(v);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
    }
}
