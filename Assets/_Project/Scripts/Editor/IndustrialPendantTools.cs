using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    public static class IndustrialPendantTools
    {
        public const string Art="Assets/_Project/Art/IndustrialPendant";
        public const string PrefabPath=Art+"/IndustrialPendant_v1.prefab";
        public static readonly Vector3[] Positions=MakePositions();
        private static Material steel,liner,bulb;

        [MenuItem("Glist Prison/Prepare Industrial Pendant Asset")]
        public static void PrepareAssets()
        {
            Directory.CreateDirectory(Art);
            AssetDatabase.Refresh();
            PrepareTextures();
            steel=GetMaterial("Pendant_Steel",Color.white,0.65f,0.65f);
            steel.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/Pendant_BaseColor_v1.png"));
            steel.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/Pendant_Normal_v1.png"));
            steel.SetFloat("_BumpScale",0.55f);
            steel.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/Pendant_MetallicSmoothness_v1.png"));
            steel.SetFloat("_Smoothness",1);
            steel.EnableKeyword("_NORMALMAP"); steel.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(steel);
            liner=GetMaterial("Pendant_InnerSteel",new Color(0.58f,0.55f,0.49f),0.6f,0.42f);
            bulb=GetMaterial("Pendant_UnlitBulb",new Color(0.72f,0.69f,0.62f),0,0.6f);
            var root=new GameObject("Industrial Pendant v1");
            var lods=new LOD[3];
            int[] radial={48,28,16},rings={12,8,5},wireSides={6,5,4};
            for(int lod=0;lod<3;lod++)
            {
                var body=new Geometry(); var inner=new Geometry(); var glass=new Geometry();
                Build(body,inner,glass,radial[lod],rings[lod],wireSides[lod],lod);
                var group=new GameObject("LOD"+lod); group.transform.SetParent(root.transform,false);
                var renderers=new List<Renderer>();
                foreach(var part in new[]{("SteelBody",body,steel),("InnerReflector",inner,liner),("FrostedBulb",glass,bulb)})
                {
                    string path=Art+"/Pendant_LOD"+lod+"_"+part.Item1+".asset";
                    var mesh=part.Item2.Save(path);
                    var obj=new GameObject(part.Item1); obj.transform.SetParent(group.transform,false);
                    obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var renderer=obj.AddComponent<MeshRenderer>(); renderer.sharedMaterial=part.Item3;
                    renderer.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;
                    renderers.Add(renderer);
                }
                lods[lod]=new LOD(new[]{0.12f,0.045f,0.008f}[lod],renderers.ToArray());
                Debug.Log("PENDANT_LOD"+lod+"_TRIANGLES="+(body.TriangleCount+inner.TriangleCount+glass.TriangleCount));
                if(lod==0) ExportObj(body,inner,glass);
            }
            var lodGroup=root.AddComponent<LODGroup>(); lodGroup.SetLODs(lods); lodGroup.RecalculateBounds();
            PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            ValidatePrefab();
            Debug.Log("GLIST_PENDANT_ASSET_READY: three LODs, UVs and PBR textures; no Light component or emission.");
        }

        [MenuItem("Glist Prison/Place Corridor Pendants (Visuals Only)")]
        public static void Apply()
        {
            if(Application.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            var scene=Application.isBatchMode ? EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath) : SceneManager.GetActiveScene();
            if(scene.path!=PrisonLayoutBuilder.ScenePath) throw new InvalidOperationException("Open PrisonLayout first.");
            bool wasDirty=scene.isDirty;
            var lights=SnapshotLights(scene);
            if(!Application.isBatchMode)
            {
                const string backup="Assets/_Project/Scenes/Archive/PrisonLayout_BeforePendantFixtures.unity";
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                if(!File.Exists(backup)) EditorSceneManager.SaveScene(scene,backup,true);
            }
            if(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)==null) PrepareAssets();
            ApplyGeometry(scene);
            if(!lights.SequenceEqual(SnapshotLights(scene))) throw new InvalidOperationException("Existing scene light settings changed.");
            EditorSceneManager.MarkSceneDirty(scene);
            if(!wasDirty) EditorSceneManager.SaveScene(scene);
            ValidateScene(scene);
            Debug.Log("GLIST_PENDANTS_PLACED: 13 corridor-centre fixtures. LIGHT_SETTINGS_PRESERVED="+lights.Length);
        }

        public static void ApplyGeometry(Scene scene)
        {
            var level=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only").transform;
            if(level.Find("Corridor Pendant Fixtures")!=null) return;
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if(prefab==null) throw new InvalidOperationException("Prepare the industrial pendant asset first.");
            var group=new GameObject("Corridor Pendant Fixtures"); group.transform.SetParent(level,false);
            Undo.RegisterCreatedObjectUndo(group,"Place corridor pendants");
            for(int i=0;i<Positions.Length;i++)
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
                instance.name="Corridor Pendant "+(i+1).ToString("00");
                instance.transform.SetParent(group.transform,false);
                var p=Positions[i]; p.y=CeilingHeight(scene); instance.transform.localPosition=p;
            }
            // Replace only corridor placeholder meshes. Keep every existing Light untouched,
            // including its transform, intensity, colour, shadows and enabled state.
            foreach(var renderer in level.GetComponentsInChildren<MeshRenderer>())
            {
                if((renderer.name=="Ceiling Lamp" || renderer.name=="Checkpoint Ceiling Lamp") && IsCorridor(renderer.transform.position))
                { Undo.RecordObject(renderer,"Hide corridor placeholder fixture"); renderer.enabled=false; }
            }
        }

        private static Vector3[] MakePositions()
        {
            var positions=new List<Vector3>();
            foreach(float z in new[]{-26f,-20f,-14f,-8f,-2f,4f,10f,14f}) positions.Add(new Vector3(5,3.2f,z));
            foreach(float x in new[]{-25f,-19f,-13f,-7f}) positions.Add(new Vector3(x,3.2f,10.5f));
            positions.Add(new Vector3(0.8f,3.2f,10.5f));
            return positions.ToArray();
        }

        public static bool IsCorridor(Vector3 p)=>
            (Mathf.Abs(p.x-5)<0.05f && p.z>-29 && p.z<16) ||
            (Mathf.Abs(p.z-10.5f)<0.05f && p.x>=-28 && p.x<=3);

        private static float CeilingHeight(Scene scene)=>scene.GetRootGameObjects().Any(r=>r.transform.Find(PrisonHeightTools.Marker)!=null) ? PrisonHeightTools.Height : scene.GetRootGameObjects()
            .Single(r=>r.name=="Prison Layout — Walls Only").transform.Find(CellArchitectureTools.GroupName)!=null
                ? CellArchitectureTools.CeilingHeight : 3.2f;

        public static string[] SnapshotLights(Scene scene)=>scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Light>(true))
            .OrderBy(l=>l.GetEntityId().ToString(),StringComparer.Ordinal).Select(l=>l.GetEntityId()+":"+EditorJsonUtility.ToJson(l)+":"+l.transform.position.ToString("R")+":"+l.transform.rotation.ToString("R")).ToArray();

        public static void ValidateScene(Scene scene)
        {
            ValidatePrefab();
            var level=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only").transform;
            var group=level.Find("Corridor Pendant Fixtures");
            if(group==null || group.childCount!=Positions.Length) throw new InvalidOperationException("Expected 13 corridor pendants.");
            foreach(Transform fixture in group)
                if(!IsCorridor(fixture.position) || Mathf.Abs(fixture.position.y-CeilingHeight(scene))>0.01f)
                    throw new InvalidOperationException("Pendant is outside a corridor centreline.");
            if(group.GetComponentsInChildren<Light>(true).Length!=0) throw new InvalidOperationException("Pendant visuals must contain no Light.");
            Debug.Log("GLIST_PENDANTS_VALIDATED: corridor-only placement and unlit asset.");
        }

        private static void ValidatePrefab()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if(prefab==null || prefab.GetComponent<LODGroup>().GetLODs().Length!=3) throw new InvalidOperationException("Pendant LODs missing.");
            if(prefab.GetComponentsInChildren<Light>(true).Any() || prefab.GetComponentsInChildren<Collider>(true).Any())
                throw new InvalidOperationException("Pendant is a visual asset only.");
            foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh=filter.sharedMesh;
                if(mesh==null || mesh.vertexCount!=mesh.normals.Length || mesh.vertexCount!=mesh.uv.Length || mesh.vertexCount!=mesh.tangents.Length || mesh.triangles.Length==0)
                    throw new InvalidOperationException("Invalid pendant mesh data.");
                if(mesh.vertices.Any(v=>!float.IsFinite(v.x)||!float.IsFinite(v.y)||!float.IsFinite(v.z)))
                    throw new InvalidOperationException("Non-finite pendant vertex.");
                var material=filter.GetComponent<Renderer>().sharedMaterial;
                if(material.IsKeywordEnabled("_EMISSION")) throw new InvalidOperationException("Emission must wait for lighting approval.");
            }
        }

        private static Material GetMaterial(string name,Color color,float metallic,float smoothness)
        {
            string path=Art+"/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null) { material=new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material,path); }
            material.name=name; material.SetColor("_BaseColor",color); material.SetFloat("_Metallic",metallic); material.SetFloat("_Smoothness",smoothness);
            material.DisableKeyword("_EMISSION"); material.SetColor("_EmissionColor",Color.black); material.enableInstancing=true; EditorUtility.SetDirty(material);
            return material;
        }

        private static void PrepareTextures()
        {
            string source=Art+"/Pendant_BaseColor_v1.png";
            AssetDatabase.ImportAsset(source,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(source);
            importer.isReadable=true; importer.textureCompression=TextureImporterCompression.Uncompressed; importer.npotScale=TextureImporterNPOTScale.None; importer.SaveAndReimport();
            var albedo=AssetDatabase.LoadAssetAtPath<Texture2D>(source); var pixels=albedo.GetPixels(); int w=albedo.width,h=albedo.height;
            var normal=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
            var packed=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
            var normals=new Color[pixels.Length]; var metal=new Color[pixels.Length]; var height=new float[pixels.Length];
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                int i=y*w+x; var c=pixels[i];
                height[i]=c.grayscale*0.25f+Mathf.PerlinNoise(x*0.19f,y*0.19f)*0.035f;
                float rust=Mathf.Clamp01((c.r-c.b-0.008f)*18);
                float wear=Mathf.Clamp01((c.grayscale-0.14f)*5);
                float metallic=Mathf.Lerp(0.45f+wear*0.3f,0.05f,rust);
                float smoothness=Mathf.Lerp(0.58f,0.28f,rust);
                metal[i]=new Color(metallic,metallic,metallic,smoothness);
            }
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                float dx=height[y*w+(x+1)%w]-height[y*w+(x+w-1)%w];
                float dy=height[((y+1)%h)*w+x]-height[((y+h-1)%h)*w+x];
                var n=new Vector3(-dx*1.4f,-dy*1.4f,1).normalized;
                normals[y*w+x]=new Color(n.x*0.5f+0.5f,n.y*0.5f+0.5f,n.z*0.5f+0.5f,1);
            }
            normal.SetPixels(normals); normal.Apply(); packed.SetPixels(metal); packed.Apply();
            File.WriteAllBytes(Art+"/Pendant_Normal_v1.png",normal.EncodeToPNG());
            File.WriteAllBytes(Art+"/Pendant_MetallicSmoothness_v1.png",packed.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(normal); UnityEngine.Object.DestroyImmediate(packed);
            foreach(string name in new[]{"BaseColor","Normal","MetallicSmoothness"})
            {
                string path=Art+"/Pendant_"+name+"_v1.png";
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var settings=(TextureImporter)AssetImporter.GetAtPath(path);
                settings.textureType=name=="Normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
                settings.sRGBTexture=name=="BaseColor"; settings.convertToNormalmap=false; settings.isReadable=false;
                settings.npotScale=TextureImporterNPOTScale.None; settings.maxTextureSize=2048; settings.mipmapEnabled=true;
                settings.wrapMode=TextureWrapMode.Repeat; settings.anisoLevel=8; settings.textureCompression=TextureImporterCompression.CompressedHQ; settings.SaveAndReimport();
            }
            Debug.Log("PENDANT_TEXTURE_NATIVE_SIZE="+w+"x"+h);
        }

        private static void Build(Geometry body,Geometry inner,Geometry bulb,int segments,int rings,int sides,int lod)
        {
            Vector2[] P(params float[] values) { var result=new Vector2[values.Length/2]; for(int i=0;i<result.Length;i++) result[i]=new Vector2(values[i*2],values[i*2+1]); return result; }
            body.Lathe(P(0,0,0.068f,0,0.075f,-0.006f,0.075f,-0.028f,0.068f,-0.034f,0.018f,-0.034f,0.018f,-0.045f),segments);
            body.Lathe(P(0.014f,-0.04f,0.014f,-0.275f),Mathf.Max(8,segments/2));
            body.Lathe(P(0.023f,-0.27f,0.045f,-0.28f,0.052f,-0.292f,0.052f,-0.35f,0.06f,-0.36f,0.06f,-0.375f,0.045f,-0.383f),segments);
            var profile=new List<Vector2>{new Vector2(0.04f,-0.372f)};
            for(int i=1;i<=rings;i++) { float a=i*Mathf.PI/(rings*2); profile.Add(new Vector2(0.32f*Mathf.Sin(a),-0.37f-0.24f*(1-Mathf.Cos(a)))); }
            body.Lathe(profile.ToArray(),segments);
            inner.Lathe(profile.Select(p=>new Vector2(Mathf.Max(0,p.x-0.007f),p.y+0.005f)).ToArray(),segments,true);
            body.Ring(0.316f,-0.611f,0.0095f,segments,sides);
            body.Ring(0.317f,-0.596f,0.0045f,segments,sides);
            body.Lathe(P(0.024f,-0.56f,0.024f,-0.63f),Mathf.Max(8,segments/2));
            int ribs=lod==2 ? 6 : 8, steps=lod==0 ? 8 : lod==1 ? 6 : 4;
            for(int i=0;i<ribs;i++)
            {
                float a=i*2*Mathf.PI/ribs; var path=new List<Vector3>();
                for(int j=0;j<=steps;j++)
                {
                    float t=j/(float)steps,q=1-t;
                    float r=q*q*q*0.31f+3*q*q*t*0.30f+3*q*t*t*0.15f+t*t*t*0.025f;
                    float y=q*q*q*(-0.61f)+3*q*q*t*(-0.79f)+3*q*t*t*(-0.845f)+t*t*t*(-0.85f);
                    path.Add(new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r));
                }
                body.Tube(path,0.0045f,sides);
            }
            body.Ring(0.272f,-0.71f,0.0045f,segments,sides);
            body.Ring(0.169f,-0.795f,0.0045f,segments,sides);
            body.Ring(0.03f,-0.847f,0.0045f,Mathf.Max(12,segments/2),sides);
            for(int i=0;i<4;i++)
            {
                float a=i*Mathf.PI/2+Mathf.PI/4;
                body.Lathe(P(0.008f,0,0.008f,-0.01f,0,-0.012f),6,false,new Vector3(Mathf.Cos(a)*0.052f,-0.035f,Mathf.Sin(a)*0.052f));
            }
            if(lod<2) for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI/4; var direction=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                body.Lathe(P(0.0045f,0,0.0045f,0.006f,0,0.007f),6,false,direction*0.32f+Vector3.down*0.596f,Quaternion.FromToRotation(Vector3.up,direction));
            }
            bulb.Lathe(P(0,-0.61f,0.016f,-0.612f,0.018f,-0.628f,0.033f,-0.64f,0.056f,-0.662f,0.063f,-0.69f,0.06f,-0.73f,0.045f,-0.762f,0.02f,-0.785f,0,-0.79f),segments);
        }

        private sealed class Geometry
        {
            public readonly List<Vector3> V=new(); public readonly List<Vector3> N=new(); public readonly List<Vector2> UV=new(); public readonly List<int> T=new();
            public int TriangleCount=>T.Count/3;
            private void Quad(int a,int b,int c,int d)
            {
                if(Vector3.Dot(Vector3.Cross(V[b]-V[a],V[c]-V[a]),N[a]+N[b]+N[c])<0) T.AddRange(new[]{a,d,c,a,c,b});
                else T.AddRange(new[]{a,b,c,a,c,d});
            }
            public void Lathe(Vector2[] profile,int segments,bool reverse=false,Vector3 origin=default,Quaternion rotation=default)
            {
                if(rotation.x==0 && rotation.y==0 && rotation.z==0 && rotation.w==0) rotation=Quaternion.identity;
                int start=V.Count;
                for(int i=0;i<profile.Length;i++)
                {
                    var tangent=profile[Mathf.Min(i+1,profile.Length-1)]-profile[Mathf.Max(i-1,0)];
                    for(int j=0;j<=segments;j++)
                    {
                        float a=j*2*Mathf.PI/segments; var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                        V.Add(origin+rotation*(radial*profile[i].x+Vector3.up*profile[i].y));
                        var n=(radial*(-tangent.y)+Vector3.up*tangent.x).normalized;
                        N.Add(rotation*(reverse ? -n : n)); UV.Add(new Vector2(j/(float)segments,i/(float)(profile.Length-1)));
                    }
                }
                for(int i=0;i<profile.Length-1;i++) for(int j=0;j<segments;j++)
                { int a=start+i*(segments+1)+j; Quad(a,a+1,a+segments+2,a+segments+1); }
            }
            public void Ring(float radius,float y,float tube,int segments,int sides)
            {
                var path=new List<Vector3>();
                for(int i=0;i<=segments;i++) { float a=i*2*Mathf.PI/segments; path.Add(new Vector3(Mathf.Cos(a)*radius,y,Mathf.Sin(a)*radius)); }
                Tube(path,tube,sides,true);
            }
            public void Tube(List<Vector3> path,float radius,int sides,bool closed=false)
            {
                int start=V.Count;
                for(int i=0;i<path.Count;i++)
                {
                    Vector3 tangent=closed ? path[(i+1)%(path.Count-1)]-path[(i+path.Count-2)%(path.Count-1)] : path[Mathf.Min(i+1,path.Count-1)]-path[Mathf.Max(i-1,0)];
                    tangent.Normalize(); var axis=Vector3.Cross(tangent,Mathf.Abs(tangent.y)<0.9f ? Vector3.up : Vector3.right).normalized; var other=Vector3.Cross(tangent,axis).normalized;
                    for(int j=0;j<=sides;j++)
                    {
                        float a=j*2*Mathf.PI/sides; var n=axis*Mathf.Cos(a)+other*Mathf.Sin(a);
                        V.Add(path[i]+n*radius); N.Add(n); UV.Add(new Vector2(i/(float)(path.Count-1),j/(float)sides));
                    }
                }
                for(int i=0;i<path.Count-1;i++) for(int j=0;j<sides;j++)
                { int a=start+i*(sides+1)+j; Quad(a,a+1,a+sides+2,a+sides+1); }
            }
            public Mesh Save(string path)
            {
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(mesh==null) { mesh=new Mesh(); AssetDatabase.CreateAsset(mesh,path); } else mesh.Clear();
                mesh.name=Path.GetFileNameWithoutExtension(path); mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0,UV); mesh.SetTriangles(T,0); mesh.RecalculateTangents(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); return mesh;
            }
        }

        private static void ExportObj(params Geometry[] parts)
        {
            var output=new StringBuilder("# Glist Prison authored industrial pendant, metres, UVs and normals\nmtllib IndustrialPendant_LOD0.mtl\n");
            string F(float v)=>v.ToString("R",CultureInfo.InvariantCulture);
            int offset=1; string[] names={"Pendant_Steel","Pendant_InnerSteel","Pendant_UnlitBulb"};
            for(int p=0;p<parts.Length;p++)
            {
                var g=parts[p]; output.AppendLine("o "+names[p]); output.AppendLine("usemtl "+names[p]);
                foreach(var v in g.V) output.AppendLine("v "+F(-v.x)+" "+F(v.y)+" "+F(v.z));
                foreach(var uv in g.UV) output.AppendLine("vt "+F(uv.x)+" "+F(uv.y));
                foreach(var n in g.N) output.AppendLine("vn "+F(-n.x)+" "+F(n.y)+" "+F(n.z));
                for(int i=0;i<g.T.Count;i+=3) { int a=g.T[i]+offset,b=g.T[i+2]+offset,c=g.T[i+1]+offset; output.AppendLine($"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}"); }
                offset+=g.V.Count;
            }
            File.WriteAllText(Art+"/IndustrialPendant_LOD0.obj",output.ToString());
            File.WriteAllText(Art+"/IndustrialPendant_LOD0.mtl","newmtl Pendant_Steel\nKd 1 1 1\nmap_Kd Pendant_BaseColor_v1.png\nnewmtl Pendant_InnerSteel\nKd 0.58 0.55 0.49\nnewmtl Pendant_UnlitBulb\nKd 0.72 0.69 0.62\n");
        }
    }
}
