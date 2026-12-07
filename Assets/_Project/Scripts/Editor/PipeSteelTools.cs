using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    public static class PipeSteelTools
    {
        public const string Art="Assets/_Project/Art/PipeSteel";
        [MenuItem("Glist Prison/Apply Worn Steel to Pipes")]
        public static void Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Stop Play mode first.");
            var scene=Application.isBatchMode?EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath):SceneManager.GetActiveScene();
            if(scene.path!=PrisonLayoutBuilder.ScenePath)throw new InvalidOperationException("Open PrisonLayout.");
            bool dirty=scene.isDirty;ApplyGeometry(scene);EditorSceneManager.MarkSceneDirty(scene);
            if(!dirty)EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        }
        public static void ApplyGeometry(Scene scene)
        {
            PrepareMaps();
            var material=AssetDatabase.LoadAssetAtPath<Material>(Art+"/PipeSteel_v1.mat");
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/PipeSteel.shader");
            if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Pipe steel shader is missing or failed to compile.");
            if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,Art+"/PipeSteel_v1.mat");}
            // Rebind existing materials too: copied materials may reference a shader GUID
            // from a validation checkout. The main project's existing shader GUID wins.
            material.shader=shader;
            material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/PipeSteel_BaseColor_v1.png"));
            material.SetTexture("_NormalMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/PipeSteel_Normal_v1.png"));
            material.SetTexture("_MetallicSmoothnessMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/PipeSteel_MetallicSmoothness_v1.png"));
            material.SetColor("_BaseColor",new Color(1.35f,1.4f,1.45f));material.SetFloat("_MetersPerRepeat",.6f);material.SetFloat("_NormalStrength",.45f);material.SetFloat("_SmoothnessScale",1);material.enableInstancing=true;EditorUtility.SetDirty(material);
            var level=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only").transform;
            var pipes=level.Find(PrisonDetailTools.GroupName+"/Routed Ceiling Utilities v4");
            if(!pipes)throw new InvalidOperationException("Current routed pipes are missing.");
            int count=0;
            foreach(var r in pipes.GetComponentsInChildren<MeshRenderer>())
            {
                if(r.name!="Utility Pipe"&&r.name!="Rounded Pipe Elbow"&&r.name!="Pipe Coupling")continue;
                Undo.RecordObject(r,"Apply worn steel to pipes");r.sharedMaterial=material;count++;
            }
            if(count==0)throw new InvalidOperationException("No pipe surfaces found.");
            RepairSupports(pipes);
            Validate(pipes,material);
            Debug.Log("GLIST_PIPE_STEEL_READY: "+count+" pipe surfaces bound to the local shader; shared trapeze supports clear both pipe runs.");
        }
        static bool PipeSurface(MeshRenderer r)=>r.name=="Utility Pipe"||r.name=="Rounded Pipe Elbow"||r.name=="Pipe Coupling";
        static void RepairSupports(Transform pipes)
        {
            const string marker="Pipe Trapeze Supports v1";
            if(pipes.Find(marker))return;
            var old=pipes.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Pipe Support Rail"||r.name=="Pipe Hanger Rod"||r.name=="Main Pipe Bracket"||r.name=="Main Hanger Rod").ToArray();
            var cellAnchors=old.Where(r=>r.name=="Pipe Support Rail").Select(r=>(x:Mathf.Round(r.bounds.center.x*100)/100,side:r.bounds.center.z<10?0:1)).Distinct().ToArray();
            var mainAnchors=old.Where(r=>r.name=="Main Pipe Bracket").Select(r=>Mathf.Round(r.bounds.center.z*100)/100).Distinct().ToArray();
            if(cellAnchors.Length!=14||mainAnchors.Length!=12)throw new InvalidOperationException("Unexpected pipe support layout; leave existing supports intact.");
            var surfaces=pipes.GetComponentsInChildren<MeshRenderer>().Where(PipeSurface).ToArray();
            var root=new GameObject(marker).transform;root.SetParent(pipes,false);Undo.RegisterCreatedObjectUndo(root.gameObject,"Build pipe trapeze supports");
            var iron=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/GuardWing/Iron.mat");
            foreach(var anchor in cellAnchors)
            {
                var bank=surfaces.Where(r=>Mathf.Abs(Vector3.Dot(r.transform.up,Vector3.right))>.9f&&r.bounds.min.x<=anchor.x&&r.bounds.max.x>=anchor.x&&(r.bounds.center.z<10?0:1)==anchor.side).ToArray();
                if(bank.Length<2)throw new InvalidOperationException("Cell support does not cover both pipe runs.");
                float min=bank.Min(r=>r.bounds.min.z),max=bank.Max(r=>r.bounds.max.z),y=bank.Min(r=>r.bounds.min.y)-.05f;
                Box(root,new Vector3(anchor.x,y,(min+max)/2),new Vector3(.05f,.05f,max-min+.28f),iron);
                Rod(root,new Vector3(anchor.x,y,min-.10f),iron);Rod(root,new Vector3(anchor.x,y,max+.10f),iron);
            }
            foreach(float z in mainAnchors)
            {
                var bank=surfaces.Where(r=>Mathf.Abs(Vector3.Dot(r.transform.up,Vector3.forward))>.9f&&r.bounds.min.z<=z&&r.bounds.max.z>=z&&r.bounds.center.x>3&&r.bounds.center.x<4.4f).ToArray();
                if(bank.Length<3)throw new InvalidOperationException("Main support does not cover all pipe runs.");
                float min=bank.Min(r=>r.bounds.min.x),max=bank.Max(r=>r.bounds.max.x),y=bank.Min(r=>r.bounds.min.y)-.05f,left=Mathf.Max(3.18f,min-.14f);
                Box(root,new Vector3((left+max+.14f)/2,y,z),new Vector3(max+.14f-left,.05f,.05f),iron);
                Rod(root,new Vector3(Mathf.Max(3.2f,min-.10f),y,z),iron);Rod(root,new Vector3(max+.10f,y,z),iron);
            }
            foreach(var r in old)Undo.DestroyObjectImmediate(r.gameObject);
        }
        static void Box(Transform root,Vector3 p,Vector3 size,Material mat)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name="Trapeze Support Rail";obj.transform.SetParent(root,false);obj.transform.position=p;obj.transform.localScale=size;obj.GetComponent<Renderer>().sharedMaterial=mat;UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
        }
        static void Rod(Transform root,Vector3 a,Material mat)
        {
            var b=new Vector3(a.x,PrisonHeightTools.Height-.03f,a.z);var obj=GameObject.CreatePrimitive(PrimitiveType.Cylinder);obj.name="Trapeze Hanger Rod";obj.transform.SetParent(root,false);obj.transform.position=(a+b)/2;obj.transform.localScale=new Vector3(.018f,Vector3.Distance(a,b)/2,.018f);obj.GetComponent<Renderer>().sharedMaterial=mat;UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
        }
        static void Validate(Transform pipes,Material material)
        {
            if(AssetDatabase.GetAssetPath(material.shader)!="Assets/_Project/Shaders/PipeSteel.shader")throw new InvalidOperationException("Pipe material does not reference the local shader.");
            var surfaces=pipes.GetComponentsInChildren<MeshRenderer>().Where(PipeSurface).ToArray();
            foreach(var support in pipes.Find("Pipe Trapeze Supports v1").GetComponentsInChildren<MeshRenderer>())
                if(surfaces.Any(p=>p.bounds.Intersects(support.bounds)))throw new InvalidOperationException("Pipe support intersects a pipe: "+support.transform.position);
            CorridorBeamTools.Validate(pipes.gameObject.scene);
        }
        static void PrepareMaps()
        {
            string source=Art+"/PipeSteel_BaseColor_v1.png";
            AssetDatabase.ImportAsset(source,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(source);importer.isReadable=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.npotScale=TextureImporterNPOTScale.None;importer.SaveAndReimport();
            var image=AssetDatabase.LoadAssetAtPath<Texture2D>(source);int w=image.width,h=image.height;
            string normalPath=Art+"/PipeSteel_Normal_v1.png",packedPath=Art+"/PipeSteel_MetallicSmoothness_v1.png";
            if(!File.Exists(normalPath)||!File.Exists(packedPath))
            {
                var pixels=image.GetPixels();var normals=new Color[pixels.Length];var packed=new Color[pixels.Length];
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                {
                    int i=y*w+x;var c=pixels[i];
                    float dx=pixels[y*w+(x+1)%w].grayscale-pixels[y*w+(x+w-1)%w].grayscale;
                    float dy=pixels[((y+1)%h)*w+x].grayscale-pixels[((y+h-1)%h)*w+x].grayscale;
                    var n=new Vector3(-dx*2.5f,-dy*2.5f,1).normalized;normals[i]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
                    float rust=Mathf.Clamp01((c.r-c.b-.05f)*10),wear=Mathf.Clamp01((c.grayscale-.25f)*2.5f);
                    float metallic=Mathf.Lerp(.91f,.35f,rust),smoothness=Mathf.Lerp(Mathf.Lerp(.48f,.7f,wear),.32f,rust);
                    packed[i]=new Color(metallic,metallic,metallic,smoothness);
                }
                void Save(string path,Color[] data){var tex=new Texture2D(w,h,TextureFormat.RGBA32,false,true);tex.SetPixels(data);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);AssetDatabase.ImportAsset(path);}
                Save(normalPath,normals);Save(packedPath,packed);
            }
            foreach(string path in new[]{source,normalPath,packedPath})
            {
                var settings=(TextureImporter)AssetImporter.GetAtPath(path);settings.textureType=path==normalPath?TextureImporterType.NormalMap:TextureImporterType.Default;
                settings.sRGBTexture=path==source;settings.isReadable=false;settings.convertToNormalmap=false;settings.npotScale=TextureImporterNPOTScale.None;
                settings.maxTextureSize=2048;settings.mipmapEnabled=true;settings.wrapMode=TextureWrapMode.Repeat;settings.anisoLevel=8;settings.textureCompression=TextureImporterCompression.CompressedHQ;settings.SaveAndReimport();
            }
            Debug.Log("PIPE_STEEL_NATIVE_SIZE="+w+"x"+h);
        }
    }
}
