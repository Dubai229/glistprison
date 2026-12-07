using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlistPrison.Interactions;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    public static class CellCheckpointTools
    {
        [MenuItem("Glist Prison/Add Narrow Double Checkpoint")]
        public static void Apply()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            var scene = Application.isBatchMode ? EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath) : SceneManager.GetActiveScene();
            if (scene.path != PrisonLayoutBuilder.ScenePath) throw new InvalidOperationException("Open PrisonLayout first.");
            bool wasDirty = scene.isDirty;
            if (!Application.isBatchMode)
            {
                const string backup="Assets/_Project/Scenes/Archive/PrisonLayout_BeforeDoubleCheckpoint.unity";
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                if (!File.Exists(backup)) EditorSceneManager.SaveScene(scene,backup,true);
            }
            ApplyGeometry(scene);
            PrisonLayoutBuilder.RefreshReflections(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) EditorSceneManager.SaveScene(scene);
            PrisonLayoutBuilder.ValidateNetworkObjects(scene);
            if (!wasDirty) EditorSceneManager.SaveScene(scene);
            Debug.Log("GLIST_DOUBLE_CHECKPOINT_READY: continuous curved transition, 2m corridor, two barred gates 1.6m apart.");
        }

        public static void ApplyGeometry(Scene scene)
        {
            var level=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only").transform;
            if(level.Find("Cell Block Checkpoint")!=null) return;
            if(level.Find("Compact Guard Revision")==null) throw new InvalidOperationException("Compact the guard wing first.");
            var obsolete=level.Find("Walls — Cell Block Exit");
            if(obsolete!=null) Undo.DestroyObjectImmediate(obsolete.gameObject);
            var root=Group("Cell Block Checkpoint",level);
            var concrete=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat");
            var metal=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/GuardWing/Iron.mat");
            for(int side=0;side<2;side++)
            {
                var points=new List<Vector3>();
                for(int i=0;i<=28;i++)
                {
                    float t=i/28f, blend=t*t*(3-2*t);
                    points.Add(new Vector3(-4.5f+3.5f*t,0,side==0 ? 6+3.5f*blend : 15-3.5f*blend));
                }
                CurvedWall(root,points,concrete,side==0 ? "Lower" : "Upper");
                Box("Bare Wall",root,new Vector3(1,1.6f,side==0 ? 9.5f : 11.5f),new Vector3(4,3.2f,0.28f),concrete);
            }
            // Seal the obsolete side pockets against the main corridor. The only exit
            // is now the narrow connector, with walls joined directly to the cell fronts.
            Box("Bare Wall",root,new Vector3(3,1.6f,5.25f),new Vector3(0.28f,3.2f,8.5f),concrete);
            Box("Bare Wall",root,new Vector3(3,1.6f,13.75f),new Vector3(0.28f,3.2f,4.5f),concrete);
            Gate(root,0,1,metal,concrete);
            Gate(root,1.6f,2,metal,concrete);
            var lampMaterial=AssetDatabase.LoadAssetAtPath<Material>(ConcreteFloorTools.DirectoryPath+"/ReflectionLamp_Emissive.mat");
            Box("Checkpoint Ceiling Lamp",root,new Vector3(0.8f,3.05f,10.5f),new Vector3(0.65f,0.06f,0.18f),lampMaterial,false);
            var light=Group("Checkpoint Ceiling Light",root).gameObject.AddComponent<Light>();
            light.transform.localPosition=new Vector3(0.8f,2.9f,10.5f);
            light.type=LightType.Point; light.range=5; light.intensity=2.5f; light.color=new Color(1,0.83f,0.62f);
        }

        private static void Gate(Transform parent,float x,int number,Material metal,Material concrete)
        {
            var frame=Group("Checkpoint Frame "+number,parent);
            foreach(float z in new[]{9.5f,9.75f,11.25f,11.5f})
                Box("Fixed Iron Post",frame,new Vector3(x,1.325f,z),new Vector3(0.09f,2.65f,0.05f),metal);
            foreach(float z in new[]{9.625f,11.375f})
                Box("Fixed Iron Bar",frame,new Vector3(x,1.325f,z),new Vector3(0.04f,2.65f,0.026f),metal);
            Box("Checkpoint Header",frame,new Vector3(x,2.925f,10.5f),new Vector3(0.28f,0.55f,2),concrete);
            foreach(float y in new[]{0.1f,2.62f})
                Box("Checkpoint Frame Rail",frame,new Vector3(x,y,10.5f),new Vector3(0.1f,0.06f,2),metal,false);
            foreach(float z in new[]{9.625f,11.375f})
            {
                var collider=Group("Fixed Checkpoint Collision",frame).gameObject.AddComponent<BoxCollider>();
                collider.transform.localPosition=new Vector3(x,1.325f,z);
                collider.size=new Vector3(0.1f,2.65f,0.25f);
            }
            var gate=Group("Checkpoint Gate "+number,parent);
            gate.localPosition=new Vector3(x,0,9.8f);
            gate.gameObject.AddComponent<NetworkObject>();
            var door=gate.gameObject.AddComponent<PrisonDoor>();
            var settings = new SerializedObject(door);
            // The first leaf swings into the checkpoint. Stop short of 90° to clear the second leaf.
            settings.FindProperty("openAngle").floatValue = number == 1 ? 85f : -95f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var body=gate.gameObject.AddComponent<BoxCollider>();
            body.center=new Vector3(0,1.3f,0.7f); body.size=new Vector3(0.12f,2.6f,1.4f);
            for(int i=0;i<=10;i++)
                Box("Checkpoint Moving Bar",gate,new Vector3(0,1.3f,i*0.14f),new Vector3(0.04f,2.6f,0.026f),metal,false);
            foreach(float y in new[]{0.1f,1.3f,2.55f})
                Box("Checkpoint Moving Rail",gate,new Vector3(0,y,0.7f),new Vector3(0.06f,0.065f,1.4f),metal,false);
            Box("Checkpoint Gate Handle",gate,new Vector3(-0.1f,1.15f,1.2f),new Vector3(0.12f,0.07f,0.16f),metal,false);
        }

        private static void CurvedWall(Transform parent,List<Vector3> points,Material material,string side)
        {
            string path="Assets/_Project/Art/LayoutBlockout/CellExit"+side+"Curve.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh==null)
            {
                var vertices=new List<Vector3>(); var normals=new List<Vector3>(); var uv=new List<Vector2>(); var indices=new List<int>();
                float distance=0;
                for(int i=0;i<points.Count;i++)
                {
                    if(i>0) distance+=Vector3.Distance(points[i-1],points[i]);
                    Vector3 tangent=(points[Mathf.Min(i+1,points.Count-1)]-points[Mathf.Max(i-1,0)]).normalized;
                    var n=new Vector3(tangent.z,0,-tangent.x);
                    var a=points[i]+n*0.14f; var b=points[i]-n*0.14f;
                    vertices.AddRange(new[]{a,a+Vector3.up*3.2f,b,b+Vector3.up*3.2f,a+Vector3.up*3.2f,b+Vector3.up*3.2f,b,a});
                    normals.AddRange(new[]{n,n,-n,-n,Vector3.up,Vector3.up,Vector3.down,Vector3.down});
                    for(int j=0;j<8;j++) uv.Add(new Vector2(distance,(j%2)*3.2f));
                }
                for(int i=0;i<points.Count-1;i++)
                for(int face=0;face<4;face++)
                {
                    int a=i*8+face*2,b=a+1,c=a+9,d=a+8;
                    if(Vector3.Dot(Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]),normals[a])<0)
                        indices.AddRange(new[]{a,d,c,a,c,b});
                    else indices.AddRange(new[]{a,b,c,a,c,d});
                }
                mesh=new Mesh { name="Smooth Cell Exit "+side };
                mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0,uv); mesh.SetTriangles(indices,0); mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh,path);
            }
            var wall=Group("Continuous "+side+" Transition Wall",parent).gameObject;
            wall.AddComponent<MeshFilter>().sharedMesh=mesh;
            wall.AddComponent<MeshRenderer>().sharedMaterial=material;
            wall.isStatic=true;
            for(int i=0;i<points.Count-1;i++)
            {
                var collider=Group("Transition Wall Collision",wall.transform).gameObject.AddComponent<BoxCollider>();
                collider.transform.localPosition=(points[i]+points[i+1])/2+Vector3.up*1.6f;
                collider.transform.localRotation=Quaternion.LookRotation(points[i+1]-points[i]);
                collider.size=new Vector3(0.28f,3.2f,Vector3.Distance(points[i],points[i+1])+0.025f);
            }
        }

        private static Transform Group(string name,Transform parent)
        {
            var obj=new GameObject(name); obj.transform.SetParent(parent,false);
            Undo.RegisterCreatedObjectUndo(obj,"Build cell checkpoint"); return obj.transform;
        }

        private static void Box(string name,Transform parent,Vector3 position,Vector3 size,Material material,bool collision=true)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name=name; obj.transform.SetParent(parent,false);
            obj.transform.localPosition=position; obj.transform.localScale=size; obj.GetComponent<MeshRenderer>().sharedMaterial=material;
            if(!collision) UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.isStatic=collision;
        }
    }
}
