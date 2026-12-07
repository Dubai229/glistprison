using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    public static class PrisonHeightTools
    {
        public const string Marker="Raised Layout 20 Percent";
        public const float Height=4.56f;

        [MenuItem("Glist Prison/Raise Layout 20 Percent and Lift Beams")]
        public static void Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Stop Play mode first.");
            var scene=Application.isBatchMode?EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath):SceneManager.GetActiveScene();
            if(scene.path!=PrisonLayoutBuilder.ScenePath)throw new InvalidOperationException("Open PrisonLayout first.");
            bool dirty=scene.isDirty;var lights=IndustrialPendantTools.SnapshotLights(scene);
            const string backup="Assets/_Project/Scenes/Archive/PrisonLayout_BeforeHeight20.unity";
            if(!Application.isBatchMode&&!File.Exists(backup))
            {Directory.CreateDirectory(Path.GetDirectoryName(backup));EditorSceneManager.SaveScene(scene,backup,true);}
            ApplyGeometry(scene);
            CorridorBeamTools.Validate(scene);
            IndustrialPendantTools.ValidateScene(scene);
            if(!lights.SequenceEqual(IndustrialPendantTools.SnapshotLights(scene)))throw new InvalidOperationException("Lights changed.");
            EditorSceneManager.MarkSceneDirty(scene);if(!dirty)EditorSceneManager.SaveScene(scene);
            Debug.Log("GLIST_HEIGHT_READY: 4.56m ceiling and walls, beams above pipes, raised pendant meshes. LIGHT_SETTINGS_PRESERVED="+lights.Length);
        }

        public static void ApplyGeometry(Scene scene)
        {
            var level=scene.GetRootGameObjects().Single(r=>r.name=="Prison Layout — Walls Only").transform;
            if(level.Find(Marker)!=null)return;
            var beams=level.Find(CorridorBeamTools.GroupName);
            if(beams==null)throw new InvalidOperationException("Add crossbeams first.");
            var concrete=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat");
            foreach(var renderer in level.GetComponentsInChildren<MeshRenderer>(true).Where(r=>
                r.sharedMaterial==concrete && !r.transform.IsChildOf(beams) &&
                !r.transform.IsChildOf(level.Find("Ceilings")) && Mathf.Abs(r.bounds.max.y-3.8f)<.025f).ToArray())
                ExtendUp(renderer.transform,.76f);
            foreach(Transform slab in level.Find("Ceilings"))Move(slab,.76f);
            foreach(Transform fixture in level.Find("Corridor Pendant Fixtures"))
            {Move(fixture,.76f);PrefabUtility.RecordPrefabInstancePropertyModifications(fixture);}
            foreach(var fixture in level.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Ceiling Lamp"||r.name=="Checkpoint Ceiling Lamp"||r.name=="Solitary Ceiling Lamp"))Move(fixture.transform,.76f);
            var utilities=level.Find(PrisonDetailTools.GroupName+"/Routed Ceiling Utilities v4");
            Move(utilities,.4f);
            foreach(var renderer in utilities.GetComponentsInChildren<MeshRenderer>())
            {
                bool rod=renderer.name=="Pipe Hanger Rod"||renderer.name=="Main Hanger Rod";
                bool feed=renderer.name=="Utility Pipe"&&Vector3.Dot(renderer.transform.up,Vector3.up)>.99f&&Mathf.Abs(renderer.bounds.max.y-4.23f)<.02f;
                if(rod||feed)ExtendUp(renderer.transform,.36f);
            }
            foreach(Transform beam in beams)
            {
                Move(beam,1.14f);
                // Offset the last frame from the vertical service risers at x=-4.65.
                if(Mathf.Abs(beam.position.x+4.68f)<.02f)
                {Undo.RecordObject(beam,"Clear vertical pipe feeds");beam.position+=Vector3.left*.65f;}
                foreach(Transform part in beam)
                {
                    if(part.name=="Beam Ceiling Anchor")SetY(part,4.545f);
                    if(part.name=="Beam Ceiling Tie")
                    {
                        SetY(part,4.5f);Undo.RecordObject(part,"Shorten beam anchor");
                        var size=part.localScale;size.y=.12f;part.localScale=size;
                    }
                }
            }
            var marker=new GameObject(Marker);marker.transform.SetParent(level,false);Undo.RegisterCreatedObjectUndo(marker,"Raise prison height");
        }

        private static void ExtendUp(Transform target,float delta)
        {
            var mesh=target.GetComponent<MeshFilter>().sharedMesh;
            Undo.RecordObject(target,"Extend wall or ceiling feed");
            var size=target.localScale;float added=delta/mesh.bounds.size.y;size.y+=added;
            var position=target.localPosition;position.y-=mesh.bounds.min.y*added;
            target.localScale=size;target.localPosition=position;
        }
        private static void Move(Transform target,float delta){Undo.RecordObject(target,"Raise architecture");target.position+=Vector3.up*delta;}
        private static void SetY(Transform target,float y){Undo.RecordObject(target,"Attach to raised ceiling");target.position=new Vector3(target.position.x,y,target.position.z);}
    }
}
