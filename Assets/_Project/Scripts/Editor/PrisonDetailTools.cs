using System;
using System.IO;
using System.Linq;
using GlistPrison.Interactions;
using GlistPrison.Networking;
using GlistPrison.Player;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    public static class PrisonDetailTools
    {
        public const string GroupName = "Corridor Detail Revision";

        [MenuItem("Glist Prison/Add Washroom Door and Corridor Details")]
        public static void Apply()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            var scene = Application.isBatchMode ? EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath) : SceneManager.GetActiveScene();
            if (scene.path != PrisonLayoutBuilder.ScenePath) throw new InvalidOperationException("Open PrisonLayout first.");
            bool dirty = scene.isDirty;
            var lights = IndustrialPendantTools.SnapshotLights(scene);
            const string backup = "Assets/_Project/Scenes/Archive/PrisonLayout_BeforeCorridorDetails.unity";
            if (!Application.isBatchMode && !File.Exists(backup))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                EditorSceneManager.SaveScene(scene, backup, true);
            }
            ApplyGeometry(scene);
            if (!lights.SequenceEqual(IndustrialPendantTools.SnapshotLights(scene))) throw new InvalidOperationException("Lights changed.");
            PrisonLayoutBuilder.ValidateNetworkObjects(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!dirty) EditorSceneManager.SaveScene(scene);
            Debug.Log("GLIST_CORRIDOR_DETAILS_READY: washroom door, stepped plinths, right-hand mice, first-cell spawns and routed pipes. LIGHT_SETTINGS_PRESERVED=" + lights.Length);
        }

        public static void ApplyGeometry(Scene scene)
        {
            var level = scene.GetRootGameObjects().Single(r => r.name == "Prison Layout — Walls Only").transform;
            var oldCeilingBeams=level.Find(CellArchitectureTools.GroupName+"/Recessed Corridor Ceiling");
            if(oldCeilingBeams!=null) Undo.DestroyObjectImmediate(oldCeilingBeams.gameObject);
            if (level.Find(GroupName) != null)
            {
                var existing=level.Find(GroupName);
                if(existing.Find("Routed Ceiling Utilities v4")==null)
                {
                    foreach(var name in new[]{"Routed Ceiling Utilities","Routed Ceiling Utilities v2","Routed Ceiling Utilities v3"})
                    {
                        var old=existing.Find(name);
                        if(old!=null) Undo.DestroyObjectImmediate(old.gameObject);
                    }
                    Pipes(existing,AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/GuardWing/UtilityPipe.mat"),AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/GuardWing/Iron.mat"));
                }
                return;
            }
            if (level.Find(CellArchitectureTools.GroupName) == null) throw new InvalidOperationException("Add cell architecture first.");
            var root = Group(GroupName, level);
            var concrete = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat");
            var iron = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/GuardWing/Iron.mat");
            var paint = NewMaterial("WashroomPaint", new Color(.16f,.24f,.23f), .45f, .34f);
            var pipe = NewMaterial("UtilityPipe", new Color(.17f,.19f,.18f), .7f, .38f);
            foreach (var pier in level.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "Cell Concrete Pier").ToArray())
            {
                var b = pier.bounds;
                // Stepped projecting foot, recessed middle course, then a smaller cap.
                Box("Pier Plinth Foot",root,new Vector3(b.center.x,.055f,b.center.z),new Vector3(b.size.x+.12f,.11f,.62f),concrete);
                Box("Pier Plinth Recess",root,new Vector3(b.center.x,.22f,b.center.z),new Vector3(b.size.x+.035f,.22f,.50f),concrete);
                Box("Pier Plinth Cap",root,new Vector3(b.center.x,.365f,b.center.z),new Vector3(b.size.x+.09f,.07f,.57f),concrete);
            }
            Washroom(root,concrete,paint,iron);
            foreach (var computer in level.GetComponentsInChildren<Transform>().Where(t => t.name == "Office Computer"))
            {
                var mouse = computer.Find("Mouse"); var keyboard = computer.Find("Keyboard");
                Undo.RecordObject(mouse,"Move mouse to user's right");
                mouse.position = new Vector3(keyboard.position.x-.34f,mouse.position.y,keyboard.position.z+.01f);
            }
            var session = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<NetworkSession>()).Single();
            var points = session.transform.Find("Player Spawn Points");
            Vector3[] positions = { new(-18.3f,.1f,13.3f),new(-16.9f,.1f,13.3f),new(-15.5f,.1f,13.3f),new(-18.3f,.1f,11.8f),new(-16.9f,.1f,11.8f) };
            for(int i=0;i<points.childCount;i++) SetSpawn(points.GetChild(i),positions[i]);
            foreach(var player in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<FirstPersonController>())) SetSpawn(player.transform,positions[0]);
            Pipes(root,pipe,iron);
            AssetDatabase.SaveAssets();
        }

        private static void SetSpawn(Transform point,Vector3 position)
        {
            Undo.RecordObject(point,"Spawn beside first cell");
            point.SetPositionAndRotation(position,Quaternion.LookRotation(new Vector3(-24.25f,position.y,15)-position));
            PrefabUtility.RecordPrefabInstancePropertyModifications(point);
        }

        private static void Washroom(Transform root,Material concrete,Material paint,Material iron)
        {
            // Existing two-metre opening: x=4.2..6.2, z=16. Keep 1.3m clear.
            foreach(float x in new[]{4.375f,6.025f}) Box("Washroom Concrete Jamb",root,new Vector3(x,1.9f,16),new Vector3(.35f,3.8f,.28f),concrete);
            Box("Washroom Lintel",root,new Vector3(5.2f,3.15f,16),new Vector3(1.3f,1.3f,.28f),concrete);
            foreach(float x in new[]{4.57f,5.83f}) Box("Washroom Steel Frame",root,new Vector3(x,1.23f,16),new Vector3(.055f,2.46f,.19f),iron);
            Box("Washroom Steel Header",root,new Vector3(5.2f,2.46f,16),new Vector3(1.3f,.06f,.19f),iron);
            var door = Group("Washroom Door",root); door.position=new Vector3(4.6f,0,16);
            door.gameObject.AddComponent<NetworkObject>();
            var component=door.gameObject.AddComponent<PrisonDoor>();
            var so=new SerializedObject(component); so.FindProperty("openAngle").floatValue=-95; so.ApplyModifiedPropertiesWithoutUndo();
            var collider=door.gameObject.AddComponent<BoxCollider>(); collider.center=new Vector3(.6f,1.21f,0); collider.size=new Vector3(1.2f,2.42f,.09f);
            Box("Washroom Solid Steel Leaf",door,new Vector3(.6f,1.21f,0),new Vector3(1.2f,2.42f,.065f),paint,false);
            foreach(float z in new[]{-.047f,.047f})
            {
                Box("Washroom Kick Plate",door,new Vector3(.6f,.2f,z),new Vector3(1.08f,.30f,.012f),iron,false);
                Box("Washroom Vent Back",door,new Vector3(.6f,.66f,z),new Vector3(.78f,.43f,.014f),iron,false);
                for(int i=0;i<7;i++)
                {
                    var slat=Box("Washroom Privacy Louver",door,new Vector3(.6f,.48f+i*.055f,z*1.25f),new Vector3(.75f,.045f,.025f),paint,false);
                    slat.transform.localRotation=Quaternion.Euler(z<0?25:-25,0,0);
                }
                Box("Washroom Handle Plate",door,new Vector3(1.04f,1.15f,z),new Vector3(.09f,.24f,.02f),iron,false);
                Box("Washroom Pull Handle",door,new Vector3(1.04f,1.15f,z*2),new Vector3(.035f,.16f,.035f),iron,false);
            }
            foreach(float y in new[]{.25f,1.2f,2.15f}) Box("Washroom Hinge",door,new Vector3(0,y,0),new Vector3(.08f,.13f,.13f),iron,false);
        }

        private static void Pipes(Transform root,Material pipe,Material iron)
        {
            var group=Group("Routed Ceiling Utilities v4",root);
            // Deliberate routes rather than random noise: paired mains, staggered branches,
            // offsets around service junctions, separate room feeds and regular supports.
            for(int side=0;side<2;side++)
            for(int run=0;run<2;run++)
            {
                float z=side==0?6.62f+run*.27f:14.38f-run*.27f;
                float y=3.55f+run*.12f;
                Route(group,new[]{new Vector3(-28.15f,y,z),new Vector3(-14.8f,y,z),new Vector3(-14.5f,y,z+.18f),new Vector3(-8.1f,y,z+.18f),new Vector3(-7.8f,y,z),new Vector3(-4.65f,y,z),new Vector3(-4.65f,3.83f,z)},run==0?.055f:.035f,pipe,iron);
                foreach(float x in new[]{-26.5f,-23f,-19.5f,-16f,-12.5f,-9f,-5.5f})
                {
                    Box("Pipe Support Rail",group,new Vector3(x,y-.14f,z+.05f),new Vector3(.045f,.045f,.7f),iron,false);
                    Segment("Pipe Hanger Rod",group,new Vector3(x,y-.14f,z+.27f),new Vector3(x,3.8f,z+.27f),.012f,iron);
                }
                float branchX=side==0?(run==0?-17.6f:-7.1f):(run==0?-11.6f:-18.5f);
                Route(group,new[]{new Vector3(branchX,y,z),new Vector3(branchX,y,side==0?5.7f:15.3f),new Vector3(branchX,3.83f,side==0?5.7f:15.3f)},.027f,pipe,iron);
            }
            for(int run=0;run<3;run++)
            {
                float x=3.34f+run*.22f,y=3.48f+run*.10f;
                Route(group,new[]{new Vector3(x,y,-29.15f),new Vector3(x,y,-9.6f),new Vector3(x+.18f,y,-9.3f),new Vector3(x+.18f,y,7.6f),new Vector3(x,y,7.9f),new Vector3(x,y,16.15f)},run==0?.06f:.028f,pipe,iron);
                foreach(float z in new[]{-26f,-22.5f,-19f,-15.5f,-12f,-8.5f,-5f,-1.5f,2f,5.5f,9f,12.5f})
                {
                    Box("Main Pipe Bracket",group,new Vector3(3.48f,y-.14f,z),new Vector3(.85f,.04f,.04f),iron,false);
                    if(run==0) Segment("Main Hanger Rod",group,new Vector3(3.85f,y-.14f,z),new Vector3(3.85f,3.8f,z),.012f,iron);
                }
            }
            Route(group,new[]{new Vector3(3.34f,3.48f,14.7f),new Vector3(5.6f,3.48f,14.7f),new Vector3(5.6f,3.48f,16.3f),new Vector3(5.6f,3.83f,16.3f)},.04f,pipe,iron);
        }

        private static void Route(Transform parent,Vector3[] points,float radius,Material pipe,Material iron)
        {
            radius *= 1.8f; // Enlarge elbows and couplings with the pipe.
            var incoming=new Vector3[points.Length]; var outgoing=new Vector3[points.Length];
            incoming[0]=outgoing[0]=points[0]; incoming[^1]=outgoing[^1]=points[^1];
            for(int i=1;i<points.Length-1;i++)
            {
                float bend=Mathf.Min(.22f,Vector3.Distance(points[i-1],points[i])*.28f,Vector3.Distance(points[i+1],points[i])*.28f);
                incoming[i]=points[i]+(points[i-1]-points[i]).normalized*bend;
                outgoing[i]=points[i]+(points[i+1]-points[i]).normalized*bend;
                Vector3 previous=incoming[i];
                for(int step=1;step<=8;step++)
                {
                    float t=step/8f;
                    var next=(1-t)*(1-t)*incoming[i]+2*(1-t)*t*points[i]+t*t*outgoing[i];
                    Segment("Rounded Pipe Elbow",parent,previous,next,radius,pipe);previous=next;
                }
            }
            for(int i=1;i<points.Length;i++)
            {
                Segment("Utility Pipe",parent,outgoing[i-1],incoming[i],radius,pipe);
                Vector3 direction=(points[i]-points[i-1]).normalized;
                for(float d=.45f;d<Vector3.Distance(points[i-1],points[i])-.15f;d+=2.8f)
                {
                    Vector3 p=points[i-1]+direction*d;
                    Segment("Pipe Coupling",parent,p-direction*.035f,p+direction*.035f,radius*1.24f,iron);
                }
            }
        }

        private static void Segment(string name,Transform parent,Vector3 a,Vector3 b,float radius,Material material)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cylinder); obj.name=name; obj.transform.SetParent(parent,false); obj.transform.localPosition=(a+b)/2; obj.transform.localRotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized); obj.transform.localScale=new Vector3(radius*2,Vector3.Distance(a,b)/2,radius*2); obj.GetComponent<Renderer>().sharedMaterial=material; UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
        }

        private static Material NewMaterial(string name,Color color,float metallic,float smoothness)
        {
            string path="Assets/_Project/Art/GuardWing/"+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat!=null)return mat;
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit")); mat.name=name; mat.SetColor("_BaseColor",color); mat.SetFloat("_Metallic",metallic); mat.SetFloat("_Smoothness",smoothness); AssetDatabase.CreateAsset(mat,path); return mat;
        }

        private static Transform Group(string name,Transform parent)
        {
            var obj=new GameObject(name); obj.transform.SetParent(parent,false); Undo.RegisterCreatedObjectUndo(obj,"Detail prison corridors"); return obj.transform;
        }

        private static GameObject Box(string name,Transform parent,Vector3 position,Vector3 size,Material mat,bool collision=true)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.transform.SetParent(parent,false);obj.transform.localPosition=position;obj.transform.localScale=size;obj.GetComponent<Renderer>().sharedMaterial=mat;if(!collision)UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());return obj;
        }
    }
}
