using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    public static class PrisonFloorTools
    {
        public const string MaterialPath = "Assets/_Project/Art/PrisonFloor/PrisonFloorTiles_Large_v1.mat";
        public const float TileSizeMeters = 0.6f;

        [MenuItem("Glist Prison/Legacy/Apply Floor Material (60 cm tiles)")]
        public static void ApplyCurrentScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Stop Play mode before applying the floor, so the change persists.");
                return;
            }
            var scene = SceneManager.GetActiveScene();
            var floors = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true))
                .Where(r => r.name == "Floor").ToArray();
            if (floors.Length != 1)
                throw new InvalidOperationException("Open PrisonPrototype: exactly one object named Floor is required.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null) throw new InvalidOperationException("Prison floor material is missing.");
            Undo.RecordObject(material, "Fit floor tile scale");
            material.name = System.IO.Path.GetFileNameWithoutExtension(MaterialPath);
            FitTileScale(material, floors[0], TileSizeMeters);
            Undo.RecordObject(floors[0], "Apply prison floor material");
            floors[0].sharedMaterial = material;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = floors[0].gameObject;
            Debug.Log("Floor material applied with 0.6 m tiles. Save the scene to keep the assignment.");
        }

        public static Vector2 FitTileScale(Material material, MeshRenderer floor, float tileSize)
        {
            if (tileSize <= 0) throw new ArgumentOutOfRangeException(nameof(tileSize));
            var mesh = floor.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] positions = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector2[] uv = mesh.uv;
            float metersU = 0, metersV = 0;
            for (int i = 0; i < positions.Length; i++)
            {
                if (Vector3.Dot(floor.transform.TransformDirection(normals[i]).normalized, Vector3.up) < 0.99f) continue;
                for (int j = i + 1; j < positions.Length; j++)
                {
                    if (Vector3.Dot(floor.transform.TransformDirection(normals[j]).normalized, Vector3.up) < 0.99f) continue;
                    Vector2 delta = uv[j] - uv[i];
                    float distance = Vector3.Distance(floor.transform.TransformPoint(positions[i]), floor.transform.TransformPoint(positions[j]));
                    if (Mathf.Abs(delta.y) < 0.001f && Mathf.Abs(delta.x) > 0.01f)
                        metersU = Mathf.Max(metersU, distance / Mathf.Abs(delta.x));
                    if (Mathf.Abs(delta.x) < 0.001f && Mathf.Abs(delta.y) > 0.01f)
                        metersV = Mathf.Max(metersV, distance / Mathf.Abs(delta.y));
                }
            }
            if (metersU <= 0 || metersV <= 0)
                throw new InvalidOperationException("Floor UV scale could not be determined.");
            // The texture contains two slabs along each texture axis.
            Vector2 tiling = new(metersU / (2 * tileSize), metersV / (2 * tileSize));
            material.SetTextureScale("_BaseMap", tiling);
            if (material.HasProperty("_MainTex")) material.SetTextureScale("_MainTex", tiling);
            return tiling;
        }
    }
}
