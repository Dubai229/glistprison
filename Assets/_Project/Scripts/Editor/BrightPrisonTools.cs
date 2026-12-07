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
    public static class BrightPrisonTools
    {
        public const string Marker = "Bright Cell Hall Revision";
        const string Art = "Assets/_Project/Art/WornConcrete";
        [MenuItem("Glist Prison/Apply Bright Cell Hall")]
        public static void Apply()
        {
            if(Application.isPlaying) throw new InvalidOperationException("Stop Play first.");
            var scene = Application.isBatchMode ? EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath) : SceneManager.GetActiveScene();
            if(scene.path != PrisonLayoutBuilder.ScenePath) throw new InvalidOperationException("Open PrisonLayout.");
            bool dirty = scene.isDirty;
            const string backup="Assets/_Project/Scenes/Archive/PrisonLayout_BeforeBrightHall.unity";
            if(!Application.isBatchMode && !File.Exists(backup)) EditorSceneManager.SaveScene(scene,backup,true);
            ApplyGeometry(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!dirty) EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("GLIST_BRIGHT_HALL_READY");
        }

        public static void ApplyGeometry(Scene scene)
        {
            var level=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only").transform;
            if(level.Find(Marker)!=null) return;
            var root=Group(Marker,level);
            NarrowHall(level,root);
            Concrete(level);
            // Old warm lightmaps cannot remain when lamps are switched off for daytime.
            Lightmapping.Clear();
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.40f,.43f,.47f);
            RenderSettings.ambientIntensity=1;
            RenderSettings.fogColor=new Color(.28f,.25f,.21f);RenderSettings.fogDensity=.003f;
            var old=level.Find(PrisonLightingTools.GroupName);
            foreach(var light in level.GetComponentsInChildren<Light>(true).Where(l=>l.enabled))
            {
                Undo.RecordObject(light,"Rebalance prison lighting");
                light.lightmapBakeType=LightmapBakeType.Realtime;
                light.bounceIntensity=1;
                if(light.name.StartsWith("Pendant Warm"))
                {
                    light.name=light.name.Replace("Point","Spot");light.type=LightType.Spot;
                    light.transform.rotation=Quaternion.Euler(90,0,0);
                    light.spotAngle=115;light.innerSpotAngle=75;light.range=11;light.intensity=11;
                    light.colorTemperature=3350;
                }
                else if(light.name=="Wall Warm Point") { light.intensity=3.6f;light.range=7;light.colorTemperature=3400; }
                else {light.intensity=4;light.range=10;}
            }
            foreach(Transform fixture in old.Cast<Transform>().Where(t=>t.name=="Warm Cell Wall Fixture"))
                fixture.position+=Vector3.forward*(fixture.GetComponentsInChildren<Light>()[0].transform.position.z<10?.5f:-.5f);
            foreach(float x in new[]{-17.8333f,-12.5f,-7.1667f})
            foreach(float z in new[]{3.5f,17.5f})
            {
                var cell=Source("Cell Interior Diffuse",root,new Vector3(x,2.7f,z),LightmapBakeType.Realtime,3.8f,7,3450);
                cell.shadows=LightShadows.Soft;
            }
            var warm=level.GetComponentsInChildren<Light>(true).Where(l=>l.enabled).ToArray();
            var day=Group("Independent Daylight Fill",root);
            foreach(float x in new[]{-24f,-17.8f,-12.5f,-7.2f})
                Source("Day Hall Fill",day,new Vector3(x,3.2f,10.5f),LightmapBakeType.Realtime,1.15f,9,5800);
            foreach(float x in new[]{-17.8333f,-12.5f,-7.1667f}) foreach(float z in new[]{3.5f,17.5f})
                Source("Day Cell Fill",day,new Vector3(x,2.9f,z),LightmapBakeType.Realtime,1.15f,6.5f,5800);
            for(float z=-26;z<16;z+=7) Source("Day Main Corridor Fill",day,new Vector3(5,3.1f,z),LightmapBakeType.Realtime,1.15f,10,5800);
            foreach(var p in new[]{new Vector3(-24,3,18),new Vector3(-10,3,-7),new Vector3(-10,3,-22),new Vector3(14,3,6),new Vector3(14,3,-8),new Vector3(6,3,20)})
                Source("Day Room Fill",day,p,LightmapBakeType.Realtime,1.15f,14,5800);
            // A neutral indirect base only; artificial lighting remains fully switchable.
            var bounce=Group("Neutral Baked Bounce",root);
            foreach(var light in day.GetComponentsInChildren<Light>())
                Source("Neutral GI",bounce,light.transform.position,LightmapBakeType.Baked,.65f,light.range,5000);
            foreach(var light in level.GetComponentsInChildren<Light>(true).Where(l=>l.shadows!=LightShadows.None))
            {
                var data=new SerializedObject(light.GetUniversalAdditionalLightData());
                data.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue=light.type==LightType.Spot?1:0;data.ApplyModifiedPropertiesWithoutUndo();
            }
            var mode=Undo.AddComponent<PrisonLightingMode>(root.gameObject);
            mode.lamps=warm;mode.daylight=day.GetComponentsInChildren<Light>();
            mode.haze=old.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Local Lamp Haze").Cast<Renderer>().ToArray();
            mode.glowingGlass=level.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.Contains("FrostedBulb")||r.name=="Wall Fixture Glowing Strip").Cast<Renderer>().ToArray();
            var glow=AssetDatabase.LoadAssetAtPath<Material>(PrisonLightingTools.Art+"/WarmLampGlass.mat");
            glow.SetColor("_EmissionColor",new Color(1,.52f,.2f)*3.5f);EditorUtility.SetDirty(glow);
            var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(PrisonLightingTools.Art+"/PrisonWarmVolume.asset");
            if(profile.TryGet<ColorAdjustments>(out var color)) {color.postExposure.Override(.75f);color.contrast.Override(5);}
            EditorUtility.SetDirty(profile);
            var floor=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/ConcreteFloor/PolishedConcrete_v1.mat");
            floor.SetFloat("_RoughnessMin",.3f);floor.SetFloat("_RoughnessMax",.45f);floor.SetFloat("_NormalStrength",.5f);floor.SetFloat("_Wetness",.32f);EditorUtility.SetDirty(floor);
            mode.SetDayMode(false);EditorUtility.SetDirty(mode);
            for(int i=0;i<3;i++)
            {
                var probe=Group("Cell Hall Local Reflection "+i,root).gameObject.AddComponent<ReflectionProbe>();
                probe.transform.position=new Vector3(-23+i*8,2,10.5f);probe.size=new Vector3(12,5,8);
                probe.boxProjection=true;probe.blendDistance=2;probe.importance=10;probe.resolution=128;probe.mode=ReflectionProbeMode.Custom;
            }
            mode.reflections=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ReflectionProbe>()).ToArray();
            DynamicGI.UpdateEnvironment();
        }

        [MenuItem("Glist Prison/Capture Day and Evening Reflections")]
        public static void CaptureReflections()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Stop Play first.");
            if(Application.isBatchMode)EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath);
            var mode=UnityEngine.Object.FindFirstObjectByType<PrisonLightingMode>();
            mode.reflections=mode.gameObject.scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ReflectionProbe>()).ToArray();
            foreach(var renderer in mode.transform.root.GetComponentsInChildren<MeshRenderer>(true))
                if(renderer.GetComponentInParent<GlistPrison.Interactions.PrisonDoor>()==null && renderer.name!="Local Lamp Haze")
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,GameObjectUtility.GetStaticEditorFlags(renderer.gameObject)|StaticEditorFlags.ReflectionProbeStatic);
            var previews=UnityEngine.Object.FindObjectsByType<GlistPrison.Player.FirstPersonController>().Select(p=>p.gameObject).ToArray();
            var active=previews.Select(p=>p.activeSelf).ToArray();foreach(var p in previews)p.SetActive(false);
            try
            {
                for(int state=0;state<2;state++)
                {
                    mode.SetDayMode(state==1);var maps=new Cubemap[mode.reflections.Length];
                    for(int i=0;i<maps.Length;i++)
                    {
                        var probe=mode.reflections[i];string path=PrisonLightingTools.Art+"/"+(state==1?"Day":"Evening")+"Reflection"+i+".exr";
                        probe.mode=ReflectionProbeMode.Baked;
                        if(!Lightmapping.BakeReflectionProbe(probe,path))throw new InvalidOperationException("Reflection capture failed.");
                        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);maps[i]=AssetDatabase.LoadAssetAtPath<Cubemap>(path);probe.mode=ReflectionProbeMode.Custom;
                    }
                    if(state==1)mode.dayReflections=maps;else mode.eveningReflections=maps;
                }
            }
            finally {for(int i=0;i<previews.Length;i++)previews[i].SetActive(active[i]);mode.SetDayMode(false);}
            EditorUtility.SetDirty(mode);EditorSceneManager.SaveScene(mode.gameObject.scene);AssetDatabase.SaveAssets();Debug.Log("GLIST_DAY_EVENING_REFLECTIONS_READY");
        }

        static void NarrowHall(Transform level,Transform root)
        {
            foreach(Transform facade in level.Find(CellArchitectureTools.GroupName))
                if(facade.name.StartsWith("Cell Facade")) {Undo.RecordObject(facade,"Narrow cell hall");facade.position+=Vector3.forward*(int.Parse(facade.name.Split(' ').Last())<=3?-.5f:.5f);}
            foreach(var wall in level.Find("Walls — Cell Block").GetComponentsInChildren<MeshRenderer>())
                if(Mathf.Abs(wall.transform.localScale.z-5)<.05f) {var t=wall.transform;Undo.RecordObject(t,"Extend cell side walls");var s=t.localScale;s.z=5.5f;t.localScale=s;var p=t.position;p.z+=p.z<10?.25f:-.25f;t.position=p;}
            var details=level.Find(PrisonDetailTools.GroupName);
            foreach(Transform child in details)
                if(child.name.Contains("Plinth")) {Undo.RecordObject(child,"Move column base");child.position+=Vector3.forward*(child.position.z<10?.5f:-.5f);}
            foreach(Transform part in details.Find("Routed Ceiling Utilities v4"))
                if(part.position.x < -4.5f) {Undo.RecordObject(part,"Move utility run with wall");part.position+=Vector3.forward*(part.position.z<9?.5f:part.position.z>12?-.5f:0);}
            foreach(Transform beam in level.Find(CorridorBeamTools.GroupName))
            {
                if(Mathf.Abs(beam.position.z-10.5f)>.1f) continue;
                var collider=beam.GetComponent<BoxCollider>();Undo.RecordObject(collider,"Shorten beam");var size=collider.size;size.z=8;collider.size=size;
                foreach(Transform part in beam)
                {
                    Undo.RecordObject(part,"Shorten beam");
                    if(part.name=="Beam Lower Flange"||part.name=="Beam Upper Flange"||part.name=="Beam Web") {var s=part.localScale;s.z=8;part.localScale=s;}
                    else {var p=part.localPosition;p.z-=Mathf.Sign(p.z)*.5f;part.localPosition=p;}
                }
            }
            var checkpoint=level.Find("Cell Block Checkpoint");
            foreach(Transform wall in checkpoint.Cast<Transform>().ToArray())
            {
                if(wall.name.Contains("Transition Wall")) Undo.DestroyObjectImmediate(wall.gameObject);
                else if(wall.name=="Bare Wall"&&Mathf.Abs(wall.localScale.x-4)<.05f&&wall.position.x<2)
                {Undo.RecordObject(wall,"Straight checkpoint walls");var s=wall.localScale;s.x=7.5f;wall.localScale=s;var p=wall.position;p.x=-.75f;wall.position=p;}
            }
            var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat");
            Box("Straight Cell Exit Lower",root,new Vector3(-4.5f,2.28f,8),new Vector3(.28f,4.56f,3),mat);
            Box("Straight Cell Exit Upper",root,new Vector3(-4.5f,2.28f,13),new Vector3(.28f,4.56f,3),mat);
        }

        static void Concrete(Transform level)
        {
            string path=Art+"/WornConcrete_BaseColor_v1.png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.isReadable=true;importer.maxTextureSize=2048;importer.wrapMode=TextureWrapMode.Repeat;importer.anisoLevel=8;importer.SaveAndReimport();
            var color=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            string normalPath=Art+"/WornConcrete_Normal_v1.png";
            if(!File.Exists(normalPath))
            {
                int n=color.width;var src=color.GetPixels();var pixels=new Color[n*n];var normal=new Texture2D(n,n,TextureFormat.RGB24,false);
                for(int y=0;y<n;y++) for(int x=0;x<n;x++)
                {
                    float dx=src[y*n+(x+1)%n].grayscale-src[y*n+(x+n-1)%n].grayscale;
                    float dy=src[((y+1)%n)*n+x].grayscale-src[((y+n-1)%n)*n+x].grayscale;
                    var v=new Vector3(-dx*3,-dy*3,1).normalized;pixels[y*n+x]=new Color(v.x*.5f+.5f,v.y*.5f+.5f,v.z*.5f+.5f);
                }
                normal.SetPixels(pixels);normal.Apply();File.WriteAllBytes(normalPath,normal.EncodeToPNG());UnityEngine.Object.DestroyImmediate(normal);AssetDatabase.ImportAsset(normalPath);
                var ni=(TextureImporter)AssetImporter.GetAtPath(normalPath);ni.textureType=TextureImporterType.NormalMap;ni.wrapMode=TextureWrapMode.Repeat;ni.anisoLevel=8;ni.SaveAndReimport();
            }
            importer.isReadable=false;importer.SaveAndReimport();
            var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat");
            material.shader=Shader.Find("GlistPrison/Worn Wall Concrete");material.SetTexture("_BaseMap",color);material.SetTexture("_NormalMap",AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            material.SetColor("_BaseColor",new Color(.85f,.85f,.82f));material.SetFloat("_NormalStrength",.55f);material.SetFloat("_MetersPerRepeat",2);
            material.SetFloat("_ParallaxDepth",0);material.SetFloat("_Wetness",0);material.SetFloat("_RoughnessMin",.72f);material.SetFloat("_RoughnessMax",.88f);EditorUtility.SetDirty(material);
        }
        [MenuItem("Glist Prison/Lighting Preview/Day — Lamps Off")]
        public static void Day()=>Preset(true);
        [MenuItem("Glist Prison/Lighting Preview/Evening — Warm Lamps")]
        public static void Evening()=>Preset(false);
        static void Preset(bool day) {var mode=UnityEngine.Object.FindFirstObjectByType<PrisonLightingMode>();if(!mode)throw new InvalidOperationException("Apply Bright Cell Hall first.");Undo.RecordObject(mode,"Preview lighting mode");mode.SetDayMode(day);EditorUtility.SetDirty(mode);EditorSceneManager.MarkSceneDirty(mode.gameObject.scene);}
        static Light Source(string name,Transform parent,Vector3 position,LightmapBakeType bake,float intensity,float range,float kelvin)
        {var l=Group(name,parent).gameObject.AddComponent<Light>();l.transform.position=position;l.type=LightType.Point;l.intensity=intensity;l.range=range;l.colorTemperature=kelvin;l.useColorTemperature=true;l.lightmapBakeType=bake;l.shadows=bake==LightmapBakeType.Baked?LightShadows.Soft:LightShadows.None;l.shadowStrength=.8f;return l;}
        static Transform Group(string name,Transform parent){var o=new GameObject(name);o.transform.SetParent(parent,false);Undo.RegisterCreatedObjectUndo(o,"Bright cell hall");return o.transform;}
        static void Box(string name,Transform root,Vector3 position,Vector3 size,Material mat){var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=name;o.transform.SetParent(root,false);o.transform.position=position;o.transform.localScale=size;o.GetComponent<Renderer>().sharedMaterial=mat;Undo.RegisterCreatedObjectUndo(o,"Straight cell exit");}
    }
}
