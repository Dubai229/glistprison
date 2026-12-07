using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GlistPrison.Interactions
{
    internal sealed class CorridorDaylightWindow : MonoBehaviour
    {
        private readonly List<Mesh> wallMeshes = new();
        private Material originalSky;
        private Material outdoorSky;
        private Material yardMaterial;
        private Mesh yardMesh;

        internal void Install()
        {
            var shell = GameObject.Find("Walls — Outer Shell").transform;
            var walls = shell.GetComponentsInChildren<MeshRenderer>();
            var metal = GameObject.Find("Checkpoint Gate 1").GetComponentInChildren<MeshRenderer>().sharedMaterial;
            InstallWindows(walls, false, 24f, 0, metal, new Vector2(5.2f, 24f));
            InstallWindows(walls, true, 22f, 90, metal, new Vector2(22, -9), new Vector2(22, 4),
                new Vector2(22, 10.5f), new Vector2(22, 16.4f));
            InstallWindows(walls, true, -22f, -90, metal, new Vector2(-22, -24.5f),
                new Vector2(-22, -18.3f), new Vector2(-22, -11), new Vector2(-22, -4.8f));
            AddSky();
            AddYard();
            AddDaylight("Yard gate daylight", new Vector3(5, 0, -29), Quaternion.Euler(0, 180, 0), 30f);
        }

        private void InstallWindows(MeshRenderer[] walls, bool sideWall, float coordinate, float yaw,
            Material metal, params Vector2[] positions)
        {
            var wall = walls.FirstOrDefault(renderer =>
            {
                var b = renderer.bounds;
                float fixedCoordinate = sideWall ? b.center.x : b.center.z;
                float alongMin = sideWall ? b.min.z : b.min.x;
                float alongMax = sideWall ? b.max.z : b.max.x;
                return Mathf.Abs(fixedCoordinate - coordinate) < .02f && positions.All(p =>
                {
                    float along = sideWall ? p.y : p.x;
                    return along > alongMin + 1f && along < alongMax - 1f;
                });
            });
            if (wall == null) return;

            var segment = new GameObject("Exterior wall with windows").transform;
            segment.SetParent(transform, false);
            var bounds = wall.bounds;
            segment.SetPositionAndRotation(new Vector3(bounds.center.x, 0, bounds.center.z), Quaternion.Euler(0, yaw, 0));
            float span = sideWall ? bounds.size.z : bounds.size.x;
            float depth = sideWall ? bounds.size.x : bounds.size.z;
            float cursor = -.5f * span;
            const float halfWidth = .89f, sill = .72f, head = 3.25f;
            var centers = positions.Select(p => segment.InverseTransformPoint(new Vector3(p.x, 0, p.y)).x).OrderBy(x => x);
            foreach (float center in centers)
            {
                float left = center - halfWidth;
                float right = center + halfWidth;
                WallPart(wall, segment, depth, cursor, left, bounds.min.y, bounds.max.y);
                WallPart(wall, segment, depth, left, right, bounds.min.y, sill);
                WallPart(wall, segment, depth, left, right, head, bounds.max.y);
                AddGrille(segment, metal, center, halfWidth * 2f, sill, head);
                bool corridor = !sideWall;
                AddDaylight(corridor ? "Daylight through window bars" : "Room window daylight",
                    segment.TransformPoint(new Vector3(center, 0, 0)), segment.rotation, corridor ? 36f : 20f);
                cursor = right;
            }
            WallPart(wall, segment, depth, cursor, span * .5f, bounds.min.y, bounds.max.y);
            wall.gameObject.SetActive(false);
        }

        private static void AddGrille(Transform segment, Material metal, float center, float width, float sill, float head)
        {
            var grille = new GameObject("Daylight window grille").transform;
            grille.SetParent(segment, false);
            grille.localPosition = new Vector3(center, (sill + head) / 2f, .03f);
            float height = head - sill;
            for (int i = 0; i < 10; i++)
                Box("Window iron bar", grille, metal, new Vector3((i - 4.5f) * .17f, 0, 0),
                    new Vector3(.026f, height, .036f), false);
            foreach (float y in new[] { -.5f * height, -.18f, .5f * height })
                Box("Window crossbar", grille, metal, new Vector3(0, y, 0),
                    new Vector3(width + .05f, .044f, .052f), false);
            foreach (float side in new[] { -.5f, .5f })
                Box("Window frame stile", grille, metal, new Vector3(side * width, 0, 0),
                    new Vector3(.044f, height, .075f), false);
            var barrier = new GameObject("Window grille collision");
            barrier.layer = LayerMask.NameToLayer("Ignore Raycast");
            barrier.transform.SetParent(grille, false);
            barrier.AddComponent<BoxCollider>().size = new Vector3(width, height, .08f);
        }

        private void WallPart(MeshRenderer wall, Transform parent, float depth,
            float xMin, float xMax, float yMin, float yMax)
        {
            var piece = Box("Window reveal concrete", parent, wall.sharedMaterial,
                new Vector3((xMin + xMax) / 2f, (yMin + yMax) / 2f, 0),
                new Vector3(xMax - xMin, yMax - yMin, depth));
            Mesh mesh = DoorwayLightmap.MatchWall(piece, wall);
            if (mesh != null) wallMeshes.Add(mesh);
        }

        private void AddSky()
        {
            outdoorSky = Resources.Load<Material>("CorridorDaySky");
            if (outdoorSky == null) return;
            originalSky = RenderSettings.skybox;
            RenderSettings.skybox = outdoorSky;
        }

        private void AddYard()
        {
            yardMaterial = Resources.Load<Material>("PrisonYardGround");
            if (yardMaterial == null) return;
            const int columns = 49;
            const float spacing = 4;
            var vertices = new Vector3[columns * columns];
            var triangles = new int[(columns - 1) * (columns - 1) * 6];
            int triangle = 0;
            for (int z = 0; z < columns; z++)
            for (int x = 0; x < columns; x++)
            {
                int index = z * columns + x;
                float px = (x - columns / 2) * spacing;
                float pz = (z - columns / 2) * spacing;
                float distance = Mathf.Max(Mathf.Abs(px) - 30f, Mathf.Abs(pz) - 32f);
                float hill = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(6, 40, distance));
                float y = -.07f + hill * (Mathf.PerlinNoise(px * .035f + 50, pz * .035f + 50) - .22f) * 2.8f;
                vertices[index] = new Vector3(px, y, pz);
                if (x + 1 == columns || z + 1 == columns) continue;
                triangles[triangle++] = index;
                triangles[triangle++] = index + columns;
                triangles[triangle++] = index + 1;
                triangles[triangle++] = index + 1;
                triangles[triangle++] = index + columns;
                triangles[triangle++] = index + columns + 1;
            }
            yardMesh = new Mesh { name = "Yard ground and low hills", vertices = vertices, triangles = triangles };
            yardMesh.RecalculateNormals();
            var yard = new GameObject("Exterior prison yard");
            yard.transform.SetParent(transform, false);
            yard.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            yard.AddComponent<MeshFilter>().sharedMesh = yardMesh;
            yard.AddComponent<MeshRenderer>().sharedMaterial = yardMaterial;
            yard.AddComponent<MeshCollider>().sharedMesh = yardMesh;
        }

        private void AddDaylight(string sourceName, Vector3 origin, Quaternion outward, float intensity)
        {
            var shaft = new GameObject(sourceName).AddComponent<Light>();
            shaft.transform.SetParent(transform, false);
            shaft.transform.position = origin + outward * new Vector3(1.3f, 4.55f, 4.5f);
            shaft.transform.LookAt(origin + outward * new Vector3(-.70f, .05f, -4.3f));
            shaft.type = LightType.Spot;
            shaft.range = 17f;
            shaft.spotAngle = 39f;
            shaft.innerSpotAngle = 22f;
            shaft.intensity = intensity;
            shaft.useColorTemperature = true;
            shaft.colorTemperature = 5900f;
            shaft.shadows = LightShadows.Soft;
            shaft.shadowStrength = .92f;
            shaft.shadowBias = .025f;
            shaft.shadowNormalBias = .035f;
            shaft.shadowCustomResolution = intensity >= 30f ? 512 : 256;

            var bounce = new GameObject("Cool sky bounce inside window").AddComponent<Light>();
            bounce.transform.SetParent(transform, false);
            bounce.transform.position = origin + outward * new Vector3(0, 2.45f, -.55f);
            bounce.type = LightType.Point;
            bounce.range = 5.2f;
            bounce.intensity = 1.7f;
            bounce.useColorTemperature = true;
            bounce.colorTemperature = 7800f;
            bounce.shadows = LightShadows.None;
        }

        private static GameObject Box(string name, Transform parent, Material material, Vector3 position,
            Vector3 scale, bool collision = true)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = name;
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = scale;
            piece.GetComponent<MeshRenderer>().sharedMaterial = material;
            piece.GetComponent<Collider>().enabled = collision;
            return piece;
        }

        private void OnDestroy()
        {
            foreach (var mesh in wallMeshes) Destroy(mesh);
            if (yardMesh != null) Destroy(yardMesh);
            if (outdoorSky == null) return;
            if (RenderSettings.skybox == outdoorSky) RenderSettings.skybox = originalSky;
        }
    }
}
