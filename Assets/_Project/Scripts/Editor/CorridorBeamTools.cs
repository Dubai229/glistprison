using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    public static class CorridorBeamTools
    {
        public const string GroupName = "Cross Corridor Steel Beams";

        [MenuItem("Glist Prison/Add Cross Corridor Beams")]
        public static void Apply()
        {
            if(Application.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            var scene=Application.isBatchMode?EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath):SceneManager.GetActiveScene();
            if(scene.path!=PrisonLayoutBuilder.ScenePath) throw new InvalidOperationException("Open PrisonLayout first.");
            bool dirty=scene.isDirty;
            var lights=IndustrialPendantTools.SnapshotLights(scene);
            const string backup="Assets/_Project/Scenes/Archive/PrisonLayout_BeforeSteelBeams.unity";
            if(!Application.isBatchMode && !File.Exists(backup))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                EditorSceneManager.SaveScene(scene,backup,true);
            }
            ApplyGeometry(scene);
            Validate(scene);
            if(!lights.SequenceEqual(IndustrialPendantTools.SnapshotLights(scene))) throw new InvalidOperationException("Existing lights changed.");
            EditorSceneManager.MarkSceneDirty(scene);
            if(!dirty) EditorSceneManager.SaveScene(scene);
            Debug.Log("GLIST_CROSS_BEAMS_READY: 12 steel crossbeams, wall corbels, ceiling anchors and utility clearance. LIGHT_SETTINGS_PRESERVED="+lights.Length);
        }

        public static void ApplyGeometry(Scene scene)
        {
            var level=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only").transform;
            if(level.Find(GroupName)!=null)return;
            if(level.Find(PrisonDetailTools.GroupName+"/Routed Ceiling Utilities v4")==null) throw new InvalidOperationException("Apply current corridor details first.");
            var root=Group(GroupName,level);
            var concrete=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat");
            var metal=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/GuardWing/Iron.mat");
            foreach(float x in new[]{-20.32f,-15.1667f,-9.8333f,-4.68f}) Beam(root,new Vector3(x,0,10.5f),0,9,metal,concrete);
            foreach(float z in new[]{-27.8f,-22.8f,-16.8f,-10.8f,-4.8f,1.2f,7.2f,12f}) Beam(root,new Vector3(5,0,z),90,4,metal,concrete);
        }

        private static void Beam(Transform root,Vector3 position,float yaw,float span,Material metal,Material concrete)
        {
            var beam=Group("Corridor Crossbeam",root);beam.localPosition=position;beam.localRotation=Quaternion.Euler(0,yaw,0);
            // Thin I-section below the utility runs; the upper gap carries pipes over
            // the beam without cutting through its web. Pendants sit between frames.
            Box("Beam Lower Flange",beam,new Vector3(0,3.105f,0),new Vector3(.26f,.03f,span),metal);
            Box("Beam Web",beam,new Vector3(0,3.195f,0),new Vector3(.065f,.15f,span),metal);
            Box("Beam Upper Flange",beam,new Vector3(0,3.285f,0),new Vector3(.26f,.03f,span),metal);
            var collision=beam.gameObject.AddComponent<BoxCollider>();collision.center=new Vector3(0,3.195f,0);collision.size=new Vector3(.26f,.21f,span);
            foreach(float side in new[]{-1f,1f})
            {
                float end=side*(span/2-.14f);
                Box("Beam End Plate",beam,new Vector3(0,3.19f,end),new Vector3(.35f,.31f,.035f),metal);
                Box("Beam Concrete Corbel",beam,new Vector3(0,2.985f,side*(span/2-.15f)),new Vector3(.39f,.21f,.36f),concrete);
                Box("Beam Corbel Seat",beam,new Vector3(0,3.105f,side*(span/2-.15f)),new Vector3(.43f,.03f,.42f),metal);
                Box("Beam Ceiling Tie",beam,new Vector3(0,3.55f,end),new Vector3(.06f,.5f,.06f),metal);
                Box("Beam Ceiling Anchor",beam,new Vector3(0,3.785f,end),new Vector3(.22f,.03f,.22f),metal);
                foreach(float x in new[]{-.115f,.115f})
                foreach(float y in new[]{3.11f,3.27f})
                    Box("Beam Anchor Bolt",beam,new Vector3(x,y,end-side*.026f),new Vector3(.027f,.027f,.025f),metal);
            }
        }

        public static void Validate(Scene scene)
        {
            Physics.SyncTransforms();
            var level=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only");
            var root=level.transform.Find(GroupName);
            if(root==null || root.childCount!=12) throw new InvalidOperationException("Expected 12 crossbeams.");
            var utilities=level.transform.Find(PrisonDetailTools.GroupName+"/Routed Ceiling Utilities v4");
            var pipes=utilities.GetComponentsInChildren<MeshRenderer>();
            var pendants=level.transform.Find("Corridor Pendant Fixtures").GetComponentsInChildren<MeshRenderer>();
            foreach(Transform beam in root)
            {
                var b=beam.GetComponent<BoxCollider>().bounds;
                if(pipes.Any(p=>p.bounds.Intersects(b))) throw new InvalidOperationException("Beam intersects utility: "+beam.position);
                if(pendants.Any(p=>p.bounds.Intersects(b))) throw new InvalidOperationException("Beam intersects pendant: "+beam.position);
            }
        }

        private static Transform Group(string name,Transform parent)
        {
            var obj=new GameObject(name);obj.transform.SetParent(parent,false);Undo.RegisterCreatedObjectUndo(obj,"Build corridor crossbeams");return obj.transform;
        }

        private static void Box(string name,Transform parent,Vector3 position,Vector3 size,Material material)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.transform.SetParent(parent,false);obj.transform.localPosition=position;obj.transform.localScale=size;obj.GetComponent<Renderer>().sharedMaterial=material;UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
        }
    }
}
