using System;
using System.IO;
using System.Linq;
using GlistPrison.Interactions;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    public static class GuardWingTools
    {
        private const string Art = "Assets/_Project/Art/GuardWing";
        private static Material concrete, metal, glass, doorPaint, seatPaint, legPaint;

        [MenuItem("Glist Prison/Compact Guard Room and Round Solitary")]
        public static void Apply()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            var scene = Application.isBatchMode ? EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath) : SceneManager.GetActiveScene();
            if (scene.path != PrisonLayoutBuilder.ScenePath) throw new InvalidOperationException("Open PrisonLayout first.");
            bool wasDirty = scene.isDirty;
            if (!Application.isBatchMode)
            {
                const string backup = "Assets/_Project/Scenes/Archive/PrisonLayout_BeforeCompactGuard.unity";
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                if (!File.Exists(backup)) EditorSceneManager.SaveScene(scene,backup,true);
            }
            PrepareMaterials();
            ApplyGeometry(scene);
            PrisonLayoutBuilder.RefreshReflections(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) EditorSceneManager.SaveScene(scene);
            PrisonLayoutBuilder.ValidateNetworkObjects(scene);
            if (!wasDirty) EditorSceneManager.SaveScene(scene);
            Debug.Log("GLIST_GUARD_DETAILS_READY: compact guard room, closer cells, rounded corner solitary, office desk and guard spawns.");
        }

        public static void ApplyGeometry(Scene scene)
        {
            var level = scene.GetRootGameObjects().Single(r => r.name == "Prison Layout — Walls Only").transform;
            if (level.Find("Compact Guard Revision") != null) return;
            if (level.Find("Side Room Layout Revision 2") == null) throw new InvalidOperationException("Expand the side rooms first.");
            PrepareMaterials();
            var oldDetails = level.Find("Guard Wing Details");
            if (oldDetails != null) Undo.DestroyObjectImmediate(oldDetails.gameObject);
            foreach (string name in new[] { "Walls — Guard Room", "Walls — Holding Cell" })
                if (level.Find(name) != null) Undo.DestroyObjectImmediate(level.Find(name).gameObject);
            CompactLayout(scene,level);
            var details = Group("Guard Wing Details",level);
            var guard = Group("Guard Observation Wall",details);
            // The guard room is now 7.5 x 7 metres. Glass remains centred on its front.
            Solid(guard,-28,-27.7f,15,0,3.2f);
            Solid(guard,-26.5f,-26.25f,15,0,3.2f);
            Solid(guard,-22.25f,-20.5f,15,0,3.2f);
            Solid(guard,-27.7f,-26.5f,15,2.35f,3.2f);
            Solid(guard,-26.25f,-22.25f,15,0,0.85f);
            Solid(guard,-26.25f,-22.25f,15,2.65f,3.2f);
            Box("Observation Glass",guard,new Vector3(-24.25f,1.75f,15),new Vector3(4,1.8f,0.025f),glass);
            foreach (float x in new[] { -26.25f,-22.25f })
                Box("Window Frame",guard,new Vector3(x,1.75f,15),new Vector3(0.07f,1.87f,0.1f),metal);
            foreach (float y in new[] { 0.85f,2.65f })
                Box("Window Frame",guard,new Vector3(-24.25f,y,15),new Vector3(4.07f,0.07f,0.1f),metal);
            Box("Window Mullion",guard,new Vector3(-24.25f,1.75f,15),new Vector3(0.035f,1.8f,0.07f),metal);
            var guardDoor = Door("Guard Room Door",details,new Vector3(-27.65f,0,15),1.1f);
            Box("Guard Door Leaf",guardDoor,new Vector3(0.55f,1.175f,0),new Vector3(1.1f,2.35f,0.08f),doorPaint,false);
            Box("Guard Door Handle",guardDoor,new Vector3(0.9f,1.05f,-0.09f),new Vector3(0.18f,0.045f,0.1f),metal,false);
            Box("Guard Door Handle Inside",guardDoor,new Vector3(0.9f,1.05f,0.09f),new Vector3(0.18f,0.045f,0.1f),metal,false);
            Frame(details,-27.7f,-26.5f,15);
            BuildOffice(details);

            // The existing west and south building walls form the rear corner. The two
            // exposed faces join through a rounded quarter-circle, rather than a square corner.
            var solitary = Group("Tiny Solitary",details);
            Side(solitary,new Vector3(-24.8f,0,2.2f),2.4f,true);
            Side(solitary,new Vector3(-27.725f,0,4.2f),0.55f,false);
            Side(solitary,new Vector3(-25.925f,0,4.2f),0.65f,false);
            RoundedCorner(solitary);
            // North face leaves a full-height doorway; the gate repeats the solid lower band.
            Solid(solitary,-27.45f,-26.25f,4.2f,2.35f,3.2f);
            var gate = Door("Solitary Gate",details,new Vector3(-27.4f,0,4.2f),1.1f);
            Box("Gate Concrete Base",gate,new Vector3(0.55f,0.425f,0),new Vector3(1.1f,0.85f,0.1f),concrete,false);
            for (float x = 0.06f; x < 1.1f; x += 0.14f)
                Box("Gate Iron Bar",gate,new Vector3(x,1.6f,0),new Vector3(0.026f,1.5f,0.04f),metal,false);
            Box("Gate Top Rail",gate,new Vector3(0.55f,2.32f,0),new Vector3(1.1f,0.06f,0.06f),metal,false);
            Box("Gate Handle",gate,new Vector3(0.95f,1.05f,0.09f),new Vector3(0.12f,0.06f,0.1f),metal,false);
            Frame(details,-27.45f,-26.25f,4.2f);
            var stool = Group("Child Stool",solitary);
            stool.localPosition = new Vector3(-27.35f,0,1.65f);
            Box("Tiny Yellow Seat",stool,new Vector3(0,0.31f,0),new Vector3(0.32f,0.055f,0.32f),seatPaint);
            foreach (float x in new[] { -0.105f,0.105f })
            foreach (float z in new[] { -0.105f,0.105f })
                Box("Tiny Blue Leg",stool,new Vector3(x,0.145f,z),new Vector3(0.04f,0.29f,0.04f),legPaint);
            var lampMaterial = AssetDatabase.LoadAssetAtPath<Material>(ConcreteFloorTools.DirectoryPath + "/ReflectionLamp_Emissive.mat");
            Box("Solitary Ceiling Lamp",solitary,new Vector3(-26.4f,3.05f,2.6f),new Vector3(0.4f,0.05f,0.12f),lampMaterial,false).isStatic = true;
            var light = Group("Solitary Ceiling Light",solitary).gameObject.AddComponent<Light>();
            light.transform.localPosition = new Vector3(-26.4f,2.9f,2.6f);
            light.type = LightType.Point;
            light.color = new Color(1,0.83f,0.62f);
            light.range = 3;
            light.intensity = 1.5f;
            Group("Compact Guard Revision",level);
        }

        private static void CompactLayout(Scene scene, Transform level)
        {
            var oldCells = level.Find("Walls — Cell Block");
            Undo.DestroyObjectImmediate(oldCells.gameObject);
            var cells = Group("Walls — Cell Block",level);
            for (int i = 0; i < 3; i++)
            {
                float min = -20.5f + i * (16f/3), max = min + 16f/3, center = (min+max)/2;
                for (int row = 0; row < 2; row++)
                {
                    float front = row == 0 ? 15 : 6;
                    var room = Group("Cell " + (i + 1 + row * 3),cells);
                    Solid(room,min,center-0.8f,front,0,3.2f);
                    Solid(room,center+0.8f,max,front,0,3.2f);
                    if (i > 0) Box("Bare Wall",room,new Vector3(min,1.6f,row==0 ? 17.5f : 3.5f),new Vector3(0.28f,3.2f,5),concrete);
                }
            }
            foreach (float x in new[] { -20.5f,-4.5f })
            foreach (float z in new[] { 3.5f,17.5f })
                Box("Bare Wall",cells,new Vector3(x,1.6f,z),new Vector3(0.28f,3.2f,5),concrete);
            foreach (var wall in level.Find("Walls — Outer Shell").GetComponentsInChildren<MeshRenderer>())
            {
                var target = wall.transform;
                var p = target.localPosition;
                var size = target.localScale;
                if (Mathf.Abs(p.z-22)<0.01f && size.x>10) { p.x=-24.25f; size.x=7.5f; }
                else if (Mathf.Abs(p.x+13)<0.01f && Mathf.Abs(size.z-2)<0.01f) p.x=-20.5f;
                else if (Mathf.Abs(p.z-20)<0.01f && Mathf.Abs(size.x-16)<0.01f) { p.x=-8.75f; size.x=23.5f; }
                else continue;
                Undo.RecordObject(target,"Shorten guard room shell");
                target.localPosition=p;
                target.localScale=size;
            }
            foreach (string path in new[] { "Floors/Floor Guard North Extension", "Ceilings/Ceiling Guard North Extension" })
            {
                var target = level.Find(path);
                Undo.RecordObject(target,"Shorten guard room slab");
                var p=target.localPosition; p.x=-21.25f; target.localPosition=p;
                var size=target.localScale; size.x=path.StartsWith("Floors") ? 1.5f : 1.78f; target.localScale=size;
            }
            foreach (var light in level.Find("Lighting").GetComponentsInChildren<Transform>())
            {
                var p=light.localPosition;
                if ((light.name=="Ceiling Lamp" || light.name=="Warm Ceiling Light") && Mathf.Abs(p.x+17.5f)<0.1f && p.z>15)
                { Undo.RecordObject(light,"Move guard light"); p.x=-24.25f; p.z=18.5f; light.localPosition=p; }
                else if ((light.name=="Ceiling Lamp" || light.name=="Warm Ceiling Light") && Mathf.Abs(p.x+5)<0.1f && Mathf.Abs(p.z-10.5f)<0.1f)
                { Undo.RecordObject(light,"Move cell hall light"); p.x=-16; light.localPosition=p; }
            }
            var manager = scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<GlistPrison.Networking.NetworkSession>()).Single();
            var points = manager.transform.Find("Player Spawn Points");
            Vector3[] positions = { new(-26,0.1f,18.3f),new(-24.5f,0.1f,18.3f),new(-23,0.1f,18.3f),new(-25.25f,0.1f,20),new(-23.75f,0.1f,20) };
            for (int i=0;i<points.childCount;i++)
            {
                var point=points.GetChild(i);
                Undo.RecordObject(point,"Spawn inside guard room");
                point.SetPositionAndRotation(positions[i],Quaternion.Euler(0,180,0));
            }
            foreach (var player in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<GlistPrison.Player.FirstPersonController>()))
            {
                Undo.RecordObject(player.transform,"Spawn inside guard room");
                player.transform.SetPositionAndRotation(new Vector3(-24.5f,0.1f,18.3f),Quaternion.Euler(0,180,0));
            }
        }

        private static void BuildOffice(Transform details)
        {
            var wood=Material("OfficeDesktop",new Color(0.36f,0.25f,0.16f),0,0.3f);
            var plastic=Material("ComputerHousing",new Color(0.045f,0.055f,0.065f),0.05f,0.35f);
            var screen=Material("MonitorScreen",new Color(0.06f,0.18f,0.24f),0,0.5f);
            screen.EnableKeyword("_EMISSION"); screen.SetColor("_EmissionColor",new Color(0.07f,0.25f,0.32f)); EditorUtility.SetDirty(screen);
            var ui=Material("MonitorInterface",new Color(0.23f,0.62f,0.7f),0,0.3f);
            var desk=Group("Guard Office Desk",details);
            Box("Long Office Desktop",desk,new Vector3(-24,0.77f,16),new Vector3(4.6f,0.09f,0.9f),wood);
            foreach(float x in new[] { -26.15f,-21.85f })
            foreach(float z in new[] { 15.68f,16.32f })
                Box("Desk Leg",desk,new Vector3(x,0.36f,z),new Vector3(0.065f,0.72f,0.065f),metal);
            Box("Desk Rear Rail",desk,new Vector3(-24,0.45f,15.7f),new Vector3(4.4f,0.1f,0.05f),metal);
            foreach(float x in new[] { -25.5f,-24,-22.5f })
            {
                var computer=Group("Office Computer",desk);
                Box("Monitor Base",computer,new Vector3(x,0.84f,15.9f),new Vector3(0.3f,0.035f,0.2f),plastic);
                Box("Monitor Stand",computer,new Vector3(x,0.97f,15.88f),new Vector3(0.055f,0.25f,0.05f),metal);
                Box("Monitor Housing",computer,new Vector3(x,1.22f,15.9f),new Vector3(0.75f,0.45f,0.05f),plastic);
                Box("Monitor Display",computer,new Vector3(x,1.22f,15.93f),new Vector3(0.68f,0.38f,0.008f),screen,false);
                for(int row=0;row<5;row++)
                    Box("Screen Interface Line",computer,new Vector3(x-0.06f,1.34f-row*0.055f,15.936f),new Vector3(0.42f-row*0.04f,0.012f,0.002f),ui,false);
                Box("Keyboard",computer,new Vector3(x,0.835f,16.26f),new Vector3(0.44f,0.035f,0.15f),plastic);
                Box("Mouse",computer,new Vector3(x+0.34f,0.84f,16.27f),new Vector3(0.06f,0.045f,0.09f),plastic);
                Box("Computer Tower",computer,new Vector3(x+0.4f,0.29f,15.95f),new Vector3(0.21f,0.58f,0.4f),plastic);
            }
            AssetDatabase.SaveAssets();
        }

        private static void RoundedCorner(Transform parent)
        {
            const string meshPath=Art+"/SolitaryRoundedBand.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(mesh==null)
            {
                var vertices=new System.Collections.Generic.List<Vector3>();
                var triangles=new System.Collections.Generic.List<int>();
                void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
                { int n=vertices.Count; vertices.AddRange(new[]{a,b,c,d}); triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3}); }
                for(int i=0;i<16;i++)
                {
                    float a=i*Mathf.PI/32,b=(i+1)*Mathf.PI/32;
                    Vector3 Point(float angle,float radius,float y)=>new(Mathf.Cos(angle)*radius,y,Mathf.Sin(angle)*radius);
                    var ao=Point(a,0.87f,0); var bo=Point(b,0.87f,0); var ai=Point(a,0.73f,0); var bi=Point(b,0.73f,0);
                    Quad(ao,ao+Vector3.up,bo+Vector3.up,bo);
                    Quad(bi,bi+Vector3.up,ai+Vector3.up,ai);
                    Quad(ao+Vector3.up,ai+Vector3.up,bi+Vector3.up,bo+Vector3.up);
                    Quad(bo,bi,ai,ao);
                }
                mesh=new Mesh { name="Solitary Rounded Concrete Band" };
                mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh,meshPath);
            }
            foreach(var band in new[]{ (0f,0.85f),(2.3f,0.9f) })
            {
                var obj=Group("Rounded Concrete Band",parent).gameObject;
                obj.transform.localPosition=new Vector3(-25.6f,band.Item1,3.4f);
                obj.transform.localScale=new Vector3(1,band.Item2,1);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial=concrete;
                obj.isStatic=true;
            }
            for(int i=0;i<=10;i++)
            {
                float angle=i*Mathf.PI/20;
                var position=new Vector3(-25.6f+Mathf.Cos(angle)*0.8f,1.575f,3.4f+Mathf.Sin(angle)*0.8f);
                Box("Curved Solitary Iron Bar",parent,position,new Vector3(0.026f,1.45f,0.026f),metal,false).isStatic=true;
                if(i==10) continue;
                float next=(i+1)*Mathf.PI/20;
                var a=new Vector3(-25.6f+Mathf.Cos(angle)*0.8f,1.6f,3.4f+Mathf.Sin(angle)*0.8f);
                var b=new Vector3(-25.6f+Mathf.Cos(next)*0.8f,1.6f,3.4f+Mathf.Sin(next)*0.8f);
                var collision=Group("Curved Bar Collision",parent).gameObject.AddComponent<BoxCollider>();
                collision.transform.localPosition=(a+b)/2;
                collision.transform.localRotation=Quaternion.LookRotation(b-a);
                collision.size=new Vector3(0.14f,3.2f,Vector3.Distance(a,b)+0.01f);
            }
        }

        private static void PrepareMaterials()
        {
            Directory.CreateDirectory(Art);
            AssetDatabase.Refresh();
            concrete = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat");
            metal = Material("Iron",new Color(0.13f,0.16f,0.18f),0.7f,0.4f);
            doorPaint = Material("GuardDoorPaint",new Color(0.19f,0.28f,0.3f),0.1f,0.3f);
            seatPaint = Material("ChildSeat",new Color(0.95f,0.66f,0.16f),0,0.25f);
            legPaint = Material("ChildLegs",new Color(0.18f,0.43f,0.58f),0,0.25f);
            glass = Material("ObservationGlass",new Color(0.55f,0.76f,0.8f,0.12f),0,0.9f);
            glass.SetFloat("_Surface",1);
            glass.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
            glass.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite",0);
            glass.SetFloat("_Cull",(float)CullMode.Off);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.SetFloat("_EnvironmentReflections",0);
            glass.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            glass.SetFloat("_BlendModePreserveSpecular",0);
            glass.SetOverrideTag("RenderType","Transparent");
            glass.renderQueue = (int)RenderQueue.Transparent;
            glass.SetShaderPassEnabled("ShadowCaster",false);
            EditorUtility.SetDirty(glass);
            AssetDatabase.SaveAssets();
        }

        private static Material Material(string name, Color color, float metallic, float smoothness)
        {
            string path = Art + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.SetColor("_BaseColor",color);
            material.SetFloat("_Metallic",metallic);
            material.SetFloat("_Smoothness",smoothness);
            AssetDatabase.CreateAsset(material,path);
            return material;
        }

        private static void Side(Transform parent, Vector3 center, float length, bool alongZ)
        {
            Vector3 Size(float height, float thickness) => alongZ ? new Vector3(thickness,height,length) : new Vector3(length,height,thickness);
            Box("Solitary Concrete Base",parent,center + Vector3.up * 0.425f,Size(0.85f,0.14f),concrete);
            Box("Solitary Concrete Cap",parent,center + Vector3.up * 2.75f,Size(0.9f,0.14f),concrete);
            // Continuous collision prevents slipping between bars, while the mesh stays see-through.
            var barrier = Group("Bar Collision",parent).gameObject.AddComponent<BoxCollider>();
            barrier.transform.localPosition = center + Vector3.up * 1.575f;
            barrier.size = Size(1.45f,0.06f);
            int count = Mathf.CeilToInt(length / 0.14f);
            for (int i = 0; i <= count; i++)
            {
                float offset = -length / 2 + i * length / count;
                Box("Solitary Iron Bar",parent,center + Vector3.up * 1.575f + (alongZ ? Vector3.forward : Vector3.right) * offset,
                    new Vector3(0.026f,1.45f,0.026f),metal,false).isStatic = true;
            }
        }

        private static Transform Door(string name, Transform parent, Vector3 hinge, float width)
        {
            var root = Group(name,parent);
            root.localPosition = hinge;
            root.gameObject.AddComponent<NetworkObject>();
            var door = root.gameObject.AddComponent<PrisonDoor>();
            var settings = new SerializedObject(door);
            settings.FindProperty("openAngle").floatValue = -95;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var collider = root.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(width / 2,1.175f,0);
            collider.size = new Vector3(width,2.35f,0.12f);
            return root;
        }

        private static void Frame(Transform parent, float min, float max, float z)
        {
            foreach (float x in new[] { min,max })
                Box("Entry Frame",parent,new Vector3(x,1.175f,z),new Vector3(0.06f,2.35f,0.16f),metal);
            Box("Entry Frame",parent,new Vector3((min+max)/2,2.35f,z),new Vector3(max-min,0.06f,0.16f),metal);
        }

        private static void Solid(Transform parent,float min,float max,float z,float bottom,float top) =>
            Box("Bare Wall",parent,new Vector3((min+max)/2,(bottom+top)/2,z),new Vector3(max-min,top-bottom,0.28f),concrete);

        private static Transform Group(string name, Transform parent)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent,false);
            Undo.RegisterCreatedObjectUndo(obj,"Detail guard wing");
            return obj.transform;
        }

        private static GameObject Box(string name,Transform parent,Vector3 position,Vector3 size,Material material,bool collision = true)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition = position;
            obj.transform.localScale = size;
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!collision) UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.isStatic = collision;
            return obj;
        }
    }
}
