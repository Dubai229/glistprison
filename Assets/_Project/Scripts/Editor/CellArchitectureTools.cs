using System;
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
    public static class CellArchitectureTools
    {
        public const float CeilingHeight=3.8f;
        public const string GroupName="Cell Architecture Revision";

        [MenuItem("Glist Prison/Add Cell Arches and Raised Ceiling")]
        public static void Apply()
        {
            if(Application.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            var scene=Application.isBatchMode ? EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath) : SceneManager.GetActiveScene();
            if(scene.path!=PrisonLayoutBuilder.ScenePath) throw new InvalidOperationException("Open PrisonLayout first.");
            bool wasDirty=scene.isDirty;
            var lights=IndustrialPendantTools.SnapshotLights(scene);
            if(!Application.isBatchMode)
            {
                const string backup="Assets/_Project/Scenes/Archive/PrisonLayout_BeforeCellArches.unity";
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                if(!File.Exists(backup)) EditorSceneManager.SaveScene(scene,backup,true);
            }
            ApplyGeometry(scene);
            if(!lights.SequenceEqual(IndustrialPendantTools.SnapshotLights(scene))) throw new InvalidOperationException("Existing lights must remain unchanged.");
            EditorSceneManager.MarkSceneDirty(scene);
            if(!wasDirty) EditorSceneManager.SaveScene(scene);
            PrisonLayoutBuilder.ValidateNetworkObjects(scene);
            if(!wasDirty) EditorSceneManager.SaveScene(scene);
            Debug.Log("GLIST_CELL_ARCHITECTURE_READY: 3.8m ceiling, six 1.2m cell entries, barred gates, cross grilles and recessed side bays. LIGHT_SETTINGS_PRESERVED="+lights.Length);
        }

        public static void ApplyGeometry(Scene scene)
        {
            var level=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only").transform;
            if(level.Find(GroupName)!=null) return;
            if(level.Find("Compact Guard Revision")==null) throw new InvalidOperationException("Compact the cell block first.");
            RaiseCeiling(level);
            var cells=level.Find("Walls — Cell Block");
            // Replace front wall fragments only. Room partitions, back walls and the
            // smooth checkpoint connector keep their existing footprints.
            foreach(var wall in cells.GetComponentsInChildren<MeshRenderer>().Where(r=>
                r.name=="Bare Wall" && r.transform.localScale.x>0.5f &&
                (Mathf.Abs(r.transform.position.z-6)<0.01f || Mathf.Abs(r.transform.position.z-15)<0.01f)).ToArray())
                Undo.DestroyObjectImmediate(wall.gameObject);
            var root=Group(GroupName,level);
            var concrete=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat");
            var metal=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/GuardWing/Iron.mat");
            for(int i=0;i<3;i++)
            {
                float min=-20.5f+i*16f/3, max=min+16f/3, center=(min+max)/2;
                Facade(root,min,max,center,15,i+1,-95,concrete,metal);
                Facade(root,min,max,center,6,i+4,95,concrete,metal);
            }
            var ceiling=Group("Recessed Corridor Ceiling",root);
            // Longitudinal edge beams and transverse ribs form actual recessed bays,
            // open below the raised ceiling, along both sides of the cell corridor.
            foreach(float z in new[]{7.15f,13.85f})
                Box("Cell Corridor Side Beam",ceiling,new Vector3(-12.5f,3.625f,z),new Vector3(16,0.35f,0.24f),concrete);
            for(int i=0;i<=3;i++)
            {
                float x=-20.5f+i*16f/3;
                Box("Cell Corridor Cross Beam",ceiling,new Vector3(x,3.675f,10.5f),new Vector3(0.24f,0.25f,9),concrete);
                foreach(float z in new[]{6.575f,14.425f})
                    Box("Cell Ceiling Recess Rib",ceiling,new Vector3(x,3.625f,z),new Vector3(0.32f,0.35f,1.15f),concrete);
            }
            foreach(float x in new[]{3.65f,6.35f})
                Box("Main Corridor Side Beam",ceiling,new Vector3(x,3.625f,-6.5f),new Vector3(0.2f,0.35f,45),concrete);
            foreach(float z in new[]{-28f,-22f,-16f,-10f,-4f,2f,8f,15f})
            {
                foreach(float x in new[]{3.325f,6.675f})
                    Box("Main Ceiling Recess Rib",ceiling,new Vector3(x,3.625f,z),new Vector3(0.65f,0.35f,0.24f),concrete);
                Box("Main Corridor Cross Beam",ceiling,new Vector3(5,3.675f,z),new Vector3(4,0.25f,0.18f),concrete);
            }
        }

        private static void RaiseCeiling(Transform level)
        {
            var ceilings=level.Find("Ceilings");
            foreach(Transform slab in ceilings)
            {
                Undo.RecordObject(slab,"Raise ceiling 60cm");
                slab.localPosition+=Vector3.up*0.6f;
            }
            foreach(var renderer in level.GetComponentsInChildren<MeshRenderer>(true))
            {
                string name=renderer.name;
                bool wall=name=="Bare Wall" || name.Contains("Transition Wall") || name=="Rounded Concrete Band" ||
                    name=="Solitary Concrete Cap" || name=="Checkpoint Header";
                if(!wall || Mathf.Abs(renderer.bounds.max.y-3.2f)>0.015f) continue;
                var target=renderer.transform; var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                Undo.RecordObject(target,"Extend wall up to raised ceiling");
                var size=target.localScale; float delta=0.6f/mesh.bounds.size.y; size.y+=delta;
                var position=target.localPosition; position.y-=mesh.bounds.min.y*delta;
                target.localScale=size; target.localPosition=position;
            }
            var pendants=level.Find("Corridor Pendant Fixtures");
            if(pendants!=null) foreach(Transform fixture in pendants)
            {
                Undo.RecordObject(fixture,"Attach pendant to raised ceiling");
                fixture.position=new Vector3(fixture.position.x,CeilingHeight,fixture.position.z);
                PrefabUtility.RecordPrefabInstancePropertyModifications(fixture);
            }
            // These are visual meshes only. Point-light positions and all light
            // settings intentionally remain untouched until the owner's lighting task.
            foreach(var fixture in level.GetComponentsInChildren<MeshRenderer>(true).Where(r=>
                r.name=="Ceiling Lamp" || r.name=="Checkpoint Ceiling Lamp" || r.name=="Solitary Ceiling Lamp"))
            {
                Undo.RecordObject(fixture.transform,"Raise placeholder fixture mesh");
                fixture.transform.position+=Vector3.up*0.6f;
            }
        }

        private static void Facade(Transform parent,float min,float max,float center,float z,int number,float angle,Material concrete,Material metal)
        {
            var bay=Group("Cell Facade "+number,parent);
            const float opening=4.4f,doorWidth=1.2f;
            float left=center-opening/2,right=center+opening/2;
            Box("Cell Concrete Pier",bay,new Vector3((min+left)/2,1.9f,z),new Vector3(left-min,3.8f,0.46f),concrete);
            Box("Cell Concrete Pier",bay,new Vector3((max+right)/2,1.9f,z),new Vector3(max-right,3.8f,0.46f),concrete);
            Box("Cell Concrete Lintel",bay,new Vector3(center,2.725f,z),new Vector3(opening,0.35f,0.46f),concrete);
            Box("Cell Upper Concrete Beam",bay,new Vector3(center,3.675f,z),new Vector3(opening,0.25f,0.46f),concrete);
            Panel(bay,left,center-doorWidth/2,z,0.08f,2.55f,metal);
            Panel(bay,center+doorWidth/2,right,z,0.08f,2.55f,metal);
            foreach(float x in new[]{center-doorWidth/2,center+doorWidth/2})
                Box("Cell Entry Steel Post",bay,new Vector3(x,1.275f,z),new Vector3(0.055f,2.55f,0.12f),metal);
            var gate=Group("Cell Gate "+number,bay);
            gate.localPosition=new Vector3(center-0.55f,0,z);
            gate.gameObject.AddComponent<NetworkObject>();
            var door=gate.gameObject.AddComponent<PrisonDoor>();
            var serialized=new SerializedObject(door); serialized.FindProperty("openAngle").floatValue=angle; serialized.ApplyModifiedPropertiesWithoutUndo();
            var body=gate.gameObject.AddComponent<BoxCollider>(); body.center=new Vector3(0.55f,1.275f,0); body.size=new Vector3(1.1f,2.55f,0.12f);
            for(int i=0;i<=8;i++) Box("Cell Gate Moving Bar",gate,new Vector3(i*1.1f/8,1.275f,0),new Vector3(0.026f,2.55f,0.035f),metal,false);
            foreach(float y in new[]{0.1f,1.25f,2.5f})
                Box("Cell Gate Rail",gate,new Vector3(0.55f,y,0),new Vector3(1.1f,0.065f,0.07f),metal,false);
            Box("Cell Gate Handle",gate,new Vector3(0.93f,1.1f,z==15 ? -0.1f : 0.1f),new Vector3(0.12f,0.07f,0.12f),metal,false);
            var upper=Group("Upper Cross Grille",bay);
            var barrier=upper.gameObject.AddComponent<BoxCollider>(); barrier.center=new Vector3(center,3.225f,z); barrier.size=new Vector3(opening,0.65f,0.12f);
            foreach(float y in new[]{2.93f,3.52f}) Box("Upper Grille Frame",upper,new Vector3(center,y,z),new Vector3(opening,0.055f,0.12f),metal,false);
            for(int i=0;i<=3;i++)
            {
                float x=left+opening*i/3;
                Box("Upper Grille Divider",upper,new Vector3(x,3.225f,z),new Vector3(0.045f,0.59f,0.12f),metal,false);
                if(i==3) continue;
                float next=left+opening*(i+1)/3;
                BarBetween(upper,new Vector3(x,2.96f,z),new Vector3(next,3.49f,z),metal);
                BarBetween(upper,new Vector3(x,3.49f,z),new Vector3(next,2.96f,z),metal);
            }
        }

        private static void Panel(Transform parent,float min,float max,float z,float bottom,float top,Material metal)
        {
            var panel=Group("Fixed Cell Grille",parent);
            var collider=panel.gameObject.AddComponent<BoxCollider>(); collider.center=new Vector3((min+max)/2,(bottom+top)/2,z); collider.size=new Vector3(max-min,top-bottom,0.1f);
            int count=Mathf.CeilToInt((max-min)/0.16f);
            for(int i=0;i<=count;i++) Box("Cell Fixed Vertical Bar",panel,new Vector3(Mathf.Lerp(min,max,i/(float)count),(bottom+top)/2,z),new Vector3(0.027f,top-bottom,0.035f),metal,false);
            foreach(float y in new[]{bottom,1.25f,top}) Box("Cell Fixed Rail",panel,new Vector3((min+max)/2,y,z),new Vector3(max-min,0.06f,0.07f),metal,false);
        }

        private static void BarBetween(Transform parent,Vector3 start,Vector3 end,Material material)
        {
            var bar=Box("Upper Grille Cross Brace",parent,(start+end)/2,new Vector3(0.025f,Vector3.Distance(start,end),0.035f),material,false);
            bar.transform.localRotation=Quaternion.FromToRotation(Vector3.up,(end-start).normalized);
        }

        private static Transform Group(string name,Transform parent)
        {
            var obj=new GameObject(name); obj.transform.SetParent(parent,false); Undo.RegisterCreatedObjectUndo(obj,"Build cell architecture"); return obj.transform;
        }

        private static GameObject Box(string name,Transform parent,Vector3 position,Vector3 size,Material material,bool collision=true)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name=name; obj.transform.SetParent(parent,false); obj.transform.localPosition=position; obj.transform.localScale=size;
            obj.GetComponent<MeshRenderer>().sharedMaterial=material; if(!collision) UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>()); obj.isStatic=collision; return obj;
        }
    }
}
