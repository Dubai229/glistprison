using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using GlistPrison.Interactions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    [InitializeOnLoad]
    public static class PrisonLightingTools
    {
        public const string GroupName="Warm Prison Lighting";
        public const string Art="Assets/_Project/Art/Lighting";
        static PrisonLightingTools(){Lightmapping.bakeCompleted+=BakeCompleted;}

        [MenuItem("Glist Prison/Apply Warm Prison Lighting")]
        public static void Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Stop Play mode first.");
            var scene=Application.isBatchMode?EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath):SceneManager.GetActiveScene();
            if(scene.path!=PrisonLayoutBuilder.ScenePath)throw new InvalidOperationException("Open PrisonLayout first.");
            bool dirty=scene.isDirty;
            const string backup="Assets/_Project/Scenes/Archive/PrisonLayout_BeforeWarmLighting.unity";
            if(!Application.isBatchMode&&!File.Exists(backup)){Directory.CreateDirectory(Path.GetDirectoryName(backup));EditorSceneManager.SaveScene(scene,backup,true);}
            ApplyGeometry(scene);ConfigurePipeline();Refine(scene);Validate(scene);
            EditorSceneManager.MarkSceneDirty(scene);if(!dirty)EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("GLIST_WARM_LIGHTING_READY: 13 pendant point lights, six wall fixtures, mixed GI, warm bulbs, volume and local raymarched haze. Bake lighting to calculate indirect light.");
        }

        public static void ApplyGeometry(Scene scene)
        {
            if(!AssetDatabase.IsValidFolder(Art))AssetDatabase.CreateFolder("Assets/_Project/Art","Lighting");
            var level=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only").transform;
            if(level.Find(GroupName)!=null)return;
            if(level.Find(PrisonHeightTools.Marker)==null)throw new InvalidOperationException("Raise the layout first.");
            var root=Group(GroupName,level);
            foreach(var light in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Light>(true)))
            {
                Undo.RecordObject(light,"Replace test corridor lighting");
                if(light.type==LightType.Directional || IndustrialPendantTools.IsCorridor(light.transform.position))light.enabled=false;
                else if(light.type==LightType.Point)
                {ConfigureLight(light,7.5f,2.7f,3300);}
            }
            RenderSettings.sun=null;RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.025f,.022f,.018f);RenderSettings.ambientIntensity=.15f;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Exponential;RenderSettings.fogColor=new Color(.065f,.045f,.025f);RenderSettings.fogDensity=.009f;
            var glow=Material("WarmLampGlass",new Color(1,.70f,.32f),0,.45f);
            glow.EnableKeyword("_EMISSION");glow.SetColor("_EmissionColor",new Color(1,.48f,.13f)*7);glow.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;EditorUtility.SetDirty(glow);
            var iron=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/GuardWing/Iron.mat");
            int index=0;
            foreach(Transform fixture in level.Find("Corridor Pendant Fixtures"))
            {
                float variation=(index%3-1)*.25f;
                var source=Group("Pendant Warm Point "+(++index),root).gameObject.AddComponent<Light>();
                source.transform.position=fixture.position+Vector3.down*.94f;
                ConfigureLight(source,8+variation,3.3f+variation,3150+index%3*100);
                foreach(var renderer in fixture.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.Contains("FrostedBulb")))
                {Undo.RecordObject(renderer,"Light pendant bulb");renderer.sharedMaterial=glow;PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);}
                Haze(root,source.transform.position);
            }
            foreach(float x in new[]{-17.8333f,-12.5f,-7.1667f})
            foreach(float z in new[]{6.32f,14.68f})
            {
                var fixture=Group("Warm Cell Wall Fixture",root);
                Box("Wall Fixture Backplate",fixture,new Vector3(x,2.83f,z),new Vector3(.8f,.17f,.09f),iron);
                Box("Wall Fixture Glowing Strip",fixture,new Vector3(x,2.80f,z+(z<10?.065f:-.065f)),new Vector3(.69f,.08f,.055f),glow);
                var source=Group("Wall Warm Point",fixture).gameObject.AddComponent<Light>();
                source.transform.position=new Vector3(x,2.69f,z+(z<10?.22f:-.22f));ConfigureLight(source,6.2f,2.6f,3100);
            }
            CreateVolume(root);ConfigureBaking(scene,level,root);
        }

        private static void ConfigureLight(Light light,float range,float intensity,float temperature)
        {
            light.type=LightType.Point;light.range=range;light.intensity=intensity;
            light.color=Color.white;light.useColorTemperature=true;light.colorTemperature=temperature;
            light.shadows=LightShadows.Soft;light.shadowStrength=.8f;light.bounceIntensity=1.2f;light.lightmapBakeType=LightmapBakeType.Mixed;
            light.shadowBias=.035f;light.shadowNormalBias=.15f;
            var data=light.GetUniversalAdditionalLightData();data.usePipelineSettings=false;
        }

        private static void CreateVolume(Transform root)
        {
            var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(Art+"/PrisonWarmVolume.asset");
            if(profile==null){profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,Art+"/PrisonWarmVolume.asset");}
            T Effect<T>()where T:VolumeComponent=>profile.TryGet<T>(out var existing)?existing:profile.Add<T>(true);
            var bloom=Effect<Bloom>();bloom.intensity.Override(.4f);bloom.threshold.Override(1.1f);bloom.scatter.Override(.7f);
            Effect<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var color=Effect<ColorAdjustments>();color.contrast.Override(10);color.saturation.Override(-10);color.postExposure.Override(1.3f);
            Effect<Vignette>().intensity.Override(.12f);
            foreach(var effect in profile.components)if(!AssetDatabase.Contains(effect))AssetDatabase.AddObjectToAsset(effect,profile);
            EditorUtility.SetDirty(profile);
            var volume=Group("Prison Global Volume",root).gameObject.AddComponent<Volume>();volume.isGlobal=true;volume.priority=10;volume.sharedProfile=profile;
        }

        private static void ConfigureBaking(Scene scene,Transform level,Transform root)
        {
            var settings=AssetDatabase.LoadAssetAtPath<LightingSettings>(Art+"/PrisonLightingSettings.asset");
            if(settings==null){settings=new LightingSettings();AssetDatabase.CreateAsset(settings,Art+"/PrisonLightingSettings.asset");}
            settings.bakedGI=true;settings.realtimeGI=false;settings.lightmapper=LightingSettings.Lightmapper.ProgressiveGPU;
            settings.mixedBakeMode=MixedLightingMode.IndirectOnly;settings.indirectScale=1.2f;
            settings.lightmapResolution=32;settings.lightmapMaxSize=2048;settings.lightmapPadding=4;
            settings.directSampleCount=32;settings.indirectSampleCount=128;settings.environmentSampleCount=64;settings.lightmapCompression=LightmapCompression.NormalQuality;
            Lightmapping.lightingSettings=settings;EditorUtility.SetDirty(settings);
            foreach(var renderer in level.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool geometry=renderer.transform.IsChildOf(level.Find("Floors")) || renderer.transform.IsChildOf(level.Find("Ceilings")) ||
                    renderer.name.Contains("Wall") || renderer.name.Contains("Concrete") || renderer.transform.IsChildOf(level.Find(CorridorBeamTools.GroupName));
                if(!geometry || renderer.GetComponentInParent<PrisonDoor>()!=null || renderer.transform.IsChildOf(root))continue;
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,GameObjectUtility.GetStaticEditorFlags(renderer.gameObject)|StaticEditorFlags.ContributeGI);
                renderer.receiveGI=ReceiveGI.Lightmaps;renderer.scaleInLightmap=1;
                var filter=renderer.GetComponent<MeshFilter>();var mesh=filter.sharedMesh;
                if(mesh.uv2.Length==0 && AssetDatabase.GetAssetPath(mesh).StartsWith("Assets/"))
                {
                    string path=Art+"/"+mesh.name+"_GI.asset";
                    var copy=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(copy==null){copy=UnityEngine.Object.Instantiate(mesh);copy.name=mesh.name+"_GI";Unwrapping.GenerateSecondaryUVSet(copy);AssetDatabase.CreateAsset(copy,path);}
                    filter.sharedMesh=copy;var collider=renderer.GetComponent<MeshCollider>();if(collider!=null)collider.sharedMesh=copy;
                }
            }
            var probes=Group("Prison Light Probes",root).gameObject.AddComponent<LightProbeGroup>();var points=new List<Vector3>();
            foreach(float y in new[]{.7f,2f,3.2f})
            {
                for(float x=-26;x<=-5;x+=3)foreach(float z in new[]{8f,10.5f,13f})points.Add(new Vector3(x,y,z));
                for(float z=-27;z<16;z+=3)points.Add(new Vector3(5,y,z));
                foreach(var p in new[]{new Vector3(-24,y,18),new Vector3(-10,y,-7),new Vector3(-10,y,-22),new Vector3(14,y,6),new Vector3(14,y,-8),new Vector3(6,y,20)})points.Add(p);
            }
            probes.probePositions=points.ToArray();
        }

        private static void ConfigurePipeline()
        {
            var asset=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            var serialized=new SerializedObject(asset);
            serialized.FindProperty("m_SoftShadowsSupported").boolValue=true;
            serialized.FindProperty("m_AdditionalLightsRenderingMode").intValue=1;
            serialized.FindProperty("m_AdditionalLightShadowsSupported").boolValue=true;
            serialized.FindProperty("m_SoftShadowQuality").intValue=3;
            serialized.FindProperty("m_MainLightShadowmapResolution").intValue=2048;
            serialized.FindProperty("m_AdditionalLightsShadowmapResolution").intValue=4096;
            serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(asset);
            var renderer=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            var ao=renderer.rendererFeatures.Single(f=>f.name=="ScreenSpaceAmbientOcclusion");
            var aoSettings=new SerializedObject(ao);aoSettings.FindProperty("m_Settings.Intensity").floatValue=.6f;aoSettings.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(ao);
        }

        private static void Haze(Transform root,Vector3 position)
        {
            string meshPath=Art+"/LampHazeCone.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(mesh==null)
            {
                var vertices=new List<Vector3>();var triangles=new List<int>();const int count=32;
                for(int i=0;i<count;i++){float angle=i*Mathf.PI*2/count;vertices.Add(new Vector3(Mathf.Cos(angle)*.12f,0,Mathf.Sin(angle)*.12f));vertices.Add(new Vector3(Mathf.Cos(angle)*1.8f,-3.5f,Mathf.Sin(angle)*1.8f));}
                vertices.Add(Vector3.zero);vertices.Add(new Vector3(0,-3.5f,0));
                for(int i=0;i<count;i++){int a=i*2,b=((i+1)%count)*2;triangles.AddRange(new[]{a,b,a+1,b,b+1,a+1,64,b,a,65,a+1,b+1});}
                mesh=new Mesh{name="Lamp Haze Cone"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,meshPath);
            }
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Art+"/LampHaze.mat");
            if(mat==null){mat=new Material(Shader.Find("Glist Prison/Lamp Haze"));AssetDatabase.CreateAsset(mat,Art+"/LampHaze.mat");}
            mat.SetColor("_Tint",new Color(1,.50f,.17f));mat.SetFloat("_Density",.12f);EditorUtility.SetDirty(mat);
            var obj=Group("Local Lamp Haze",root);obj.position=position;obj.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        }

        [MenuItem("Glist Prison/Bake Warm Prison Lighting")]
        public static void Bake()
        {
            if(Application.isPlaying || SceneManager.GetActiveScene().path!=PrisonLayoutBuilder.ScenePath)throw new InvalidOperationException("Stop Play and open PrisonLayout.");
            Validate(SceneManager.GetActiveScene());SessionState.SetBool("GlistLightingBake",true);
            if(!Lightmapping.BakeAsync())throw new InvalidOperationException("Unity could not start the light bake.");
            Debug.Log("GLIST_LIGHT_BAKE_STARTED");
        }

        private static void BakeCompleted()
        {
            if(!SessionState.GetBool("GlistLightingBake",false))return;
            SessionState.SetBool("GlistLightingBake",false);
            var scene=SceneManager.GetActiveScene();if(scene.path!=PrisonLayoutBuilder.ScenePath)return;
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log("GLIST_LIGHT_BAKE_COMPLETED: lightmaps="+LightmapSettings.lightmaps.Length);
        }

        public static void Validate(Scene scene)
        {
            var root=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only").transform.Find(GroupName);
            if(root==null || root.GetComponentsInChildren<Light>().Length!=19)throw new InvalidOperationException("Expected 13 pendant and six wall lights.");
            if(root.GetComponentsInChildren<Volume>().Single().sharedProfile==null)throw new InvalidOperationException("Volume profile missing.");
        }

        private static void Refine(Scene scene)
        {
            var level=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only").transform;
            foreach(var renderer in level.Find("Corridor Pendant Fixtures").GetComponentsInChildren<MeshRenderer>(true))
            {
                Undo.RecordObject(renderer,"Remove lamp self-shadow rings");renderer.shadowCastingMode=ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(Art+"/PrisonWarmVolume.asset");
            if(profile.TryGet<ColorAdjustments>(out var color))color.postExposure.Override(1.3f);
            EditorUtility.SetDirty(profile);
            var haze=AssetDatabase.LoadAssetAtPath<Material>(Art+"/LampHaze.mat");haze.SetFloat("_Density",.12f);EditorUtility.SetDirty(haze);
            // Reserve enough atlas space for the six faces of each visible point light.
            foreach(var light in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Light>(true)).Where(l=>l.type==LightType.Point&&l.enabled))
            {
                var data=new SerializedObject(light.GetUniversalAdditionalLightData());
                data.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue=0;data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static Material Material(string name,Color color,float metallic,float smoothness)
        {
            string path=Art+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            mat.SetColor("_BaseColor",color);mat.SetFloat("_Metallic",metallic);mat.SetFloat("_Smoothness",smoothness);return mat;
        }
        private static Transform Group(string name,Transform parent){var obj=new GameObject(name);obj.transform.SetParent(parent,false);Undo.RegisterCreatedObjectUndo(obj,"Configure warm prison lighting");return obj.transform;}
        private static void Box(string name,Transform parent,Vector3 position,Vector3 size,Material mat){var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.transform.SetParent(parent,false);obj.transform.localPosition=position;obj.transform.localScale=size;obj.GetComponent<Renderer>().sharedMaterial=mat;UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());}
    }
}
