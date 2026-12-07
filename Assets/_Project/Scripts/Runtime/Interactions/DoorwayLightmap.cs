using UnityEngine;
using UnityEngine.Rendering;

namespace GlistPrison.Interactions
{
    internal static class DoorwayLightmap
    {
        internal static Mesh MatchWall(GameObject piece, MeshRenderer wall)
        {
            if (wall == null || wall.lightmapIndex < 0 || wall.lightmapIndex >= LightmapSettings.lightmaps.Length)
                return null;

            var source = wall.GetComponent<MeshFilter>().sharedMesh;
            Vector2[] sourceUv = source.uv2;
            if (sourceUv.Length != source.vertexCount) return null;

            var target = piece.GetComponent<MeshFilter>();
            var mesh = Object.Instantiate(target.sharedMesh);
            mesh.name = "Doorway with adjoining wall lightmap";
            Vector3[] sourceVertices = source.vertices;
            Vector3[] sourceNormals = source.normals;
            int[] triangles = source.triangles;
            Vector3[] targetVertices = mesh.vertices;
            Vector3[] targetNormals = mesh.normals;
            var mapped = new Vector2[mesh.vertexCount];
            Matrix4x4 toWall = wall.transform.worldToLocalMatrix * piece.transform.localToWorldMatrix;
            Quaternion faceRotation = Quaternion.Inverse(wall.transform.rotation) * piece.transform.rotation;
            Bounds bounds = source.bounds;
            for (int i = 0; i < mapped.Length; i++)
            {
                Vector3 point = bounds.ClosestPoint(toWall.MultiplyPoint3x4(targetVertices[i]));
                Vector3 normal = faceRotation * targetNormals[i];
                for (int triangle = 0; triangle < triangles.Length; triangle += 3)
                {
                    int a = triangles[triangle], b = triangles[triangle + 1], c = triangles[triangle + 2];
                    if (Vector3.Dot(sourceNormals[a], normal) < .99f) continue;
                    mapped[i] = ProjectUv(point - sourceVertices[a], sourceVertices[b] - sourceVertices[a],
                        sourceVertices[c] - sourceVertices[a], sourceUv[a], sourceUv[b], sourceUv[c]);
                    break;
                }
            }

            mesh.uv2 = mapped;
            target.sharedMesh = mesh;
            var renderer = piece.GetComponent<MeshRenderer>();
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.lightmapIndex = wall.lightmapIndex;
            renderer.lightmapScaleOffset = wall.lightmapScaleOffset;
            return mesh;
        }

        private static Vector2 ProjectUv(Vector3 offset, Vector3 u, Vector3 v, Vector2 a, Vector2 b, Vector2 c)
        {
            float uu = Vector3.Dot(u, u);
            float vv = Vector3.Dot(v, v);
            float uv = Vector3.Dot(u, v);
            float ou = Vector3.Dot(offset, u);
            float ov = Vector3.Dot(offset, v);
            float determinant = uu * vv - uv * uv;
            return a + (b - a) * ((ou * vv - ov * uv) / determinant)
                + (c - a) * ((ov * uu - ou * uv) / determinant);
        }
    }
}
