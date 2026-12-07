using System;
using System.Linq;
using GlistPrison.Networking;
using GlistPrison.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    public static class FirstCellSpawnTools
    {
        [MenuItem("Glist Prison/Move Spawns Inside First Cell")]
        public static void Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Stop Play mode first.");
            var scene=Application.isBatchMode?EditorSceneManager.OpenScene(PrisonLayoutBuilder.ScenePath):SceneManager.GetActiveScene();
            if(scene.path!=PrisonLayoutBuilder.ScenePath)throw new InvalidOperationException("Open PrisonLayout.");
            bool dirty=scene.isDirty;
            ApplyGeometry(scene);EditorSceneManager.MarkSceneDirty(scene);
            if(!dirty)EditorSceneManager.SaveScene(scene);
            Debug.Log("GLIST_FIRST_CELL_SPAWNS_READY: offline player and all five network slots inside Cell 1.");
        }

        public static void ApplyGeometry(Scene scene)
        {
            var session=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<NetworkSession>(true)).Single();
            var points=session.transform.Find("Player Spawn Points");
            if(!points || points.childCount!=5)throw new InvalidOperationException("Expected five player spawn points.");
            // Cell 1: x=-20.5..-15.1667, z=14.5..20. Face the cell doorway.
            Vector3[] positions={new(-18.3f,.1f,17),new(-16.8f,.1f,17),new(-19.1f,.1f,18.6f),new(-17.6f,.1f,18.6f),new(-16.1f,.1f,18.6f)};
            for(int i=0;i<positions.Length;i++)Move(points.GetChild(i),positions[i]);
            foreach(var player in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<FirstPersonController>(true)))Move(player.transform,positions[0]);
        }
        static void Move(Transform target,Vector3 position)
        {
            Undo.RecordObject(target,"Spawn inside first cell");
            target.SetPositionAndRotation(position,Quaternion.LookRotation(new Vector3(-17.8333f,position.y,14.5f)-position));
            if(PrefabUtility.IsPartOfPrefabInstance(target))PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }
    }
}
