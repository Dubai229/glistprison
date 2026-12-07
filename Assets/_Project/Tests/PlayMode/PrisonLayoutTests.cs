using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GlistPrison.Interactions;
using GlistPrison.Networking;
using GlistPrison.Player;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.Rendering.Universal;

namespace GlistPrison.Tests
{
    public sealed class PrisonLayoutTests
    {
        private Scene layout;

        [UnityTest]
        public IEnumerator RoomsAreReachableAndHostSpawnsInsideFirstCell()
        {
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/PrisonLayout.unity", LoadSceneMode.Single);
            layout = SceneManager.GetActiveScene();
            yield return null;
            var lighting=Object.FindFirstObjectByType<PrisonLightingMode>();
            Assert.That(lighting,Is.Not.Null);
            Assert.That(Object.FindObjectsByType<Transform>().Count(t => t.name == "Daylight window grille"), Is.EqualTo(9));
            Assert.That(GameObject.Find("Daylight window grille").transform.childCount, Is.EqualTo(16));
            Assert.That(RenderSettings.skybox.shader.name, Is.EqualTo("GlistPrison/Corridor Day Sky"));
            var windowLight = GameObject.Find("Daylight through window bars").GetComponent<Light>();
            Assert.That(windowLight.enabled && windowLight.shadows == LightShadows.Soft, Is.True);
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(new Vector3(5.2f, 2.2f, 23.45f), Vector3.forward, 2), Is.False);
            Assert.That(Physics.Raycast(new Vector3(5.2f, .4f, 23.45f), Vector3.forward, 2), Is.True);
            Assert.That(Physics.Raycast(new Vector3(5, 1, -32), Vector3.down, out var yard, 2), Is.True);
            Assert.That(yard.collider.name, Is.EqualTo("Exterior prison yard"));
            Assert.That(Physics.Raycast(new Vector3(5, 1.3f, -28), Vector3.back, out var gateHit, 2), Is.True);
            Assert.That(gateHit.collider.GetComponent<PrisonDoor>().name, Is.EqualTo("Yard Gate"));
            Assert.That(lighting.lamps.Count(l=>l.name=="Cell Interior Diffuse"),Is.EqualTo(6));
            Assert.That(lighting.lamps.Count(l=>l.type==LightType.Spot),Is.EqualTo(13));
            Assert.That(lighting.lamps.Where(l=>l.type==LightType.Spot).All(l=>Vector3.Dot(l.transform.forward,Vector3.down)>.999f),Is.True);
            Assert.That(lighting.reflections.Length,Is.EqualTo(4));
            Assert.That(lighting.dayReflections.All(c=>c!=null),Is.True);
            Assert.That(lighting.eveningReflections.All(c=>c!=null),Is.True);
            var diningLamps = GameObject.Find("Dining Ceiling Lights").GetComponentsInChildren<Light>(true);
            Assert.That(diningLamps.Length, Is.EqualTo(8));
            var libraryLamps = GameObject.Find("Library Ceiling Lights").GetComponentsInChildren<Light>(true);
            Assert.That(libraryLamps.Length, Is.EqualTo(4));
            Assert.That(diningLamps.All(light => light.enabled && light.intensity >= 5), Is.True);
            Assert.That(libraryLamps.All(light => light.enabled && light.intensity >= 5), Is.True);
            lighting.SetDayMode(true);
            Assert.That(lighting.lamps.All(l=>!l.enabled),Is.True,"Daytime must switch off artificial lights.");
            Assert.That(diningLamps.All(light => !light.enabled), Is.True);
            Assert.That(libraryLamps.All(light => !light.enabled), Is.True);
            Assert.That(lighting.daylight.All(l=>l.enabled&&l.intensity>3),Is.True,"Daylight must remain independent of lamps.");
            lighting.SetDayMode(false);
            Assert.That(lighting.lamps.All(l=>l.enabled),Is.True);
            Assert.That(GameObject.Find("Continuous Lower Transition Wall"),Is.Null);
            var doors = Object.FindObjectsByType<PrisonDoor>();
            Assert.That(doors.Length, Is.EqualTo(20));
            var addedDoors = new[] { "Library Door", "Lounge Door", "Dining Door", "Workshop Door",
                "Washroom Stall Door 1", "Washroom Stall Door 2", "Washroom Stall Door 3", "Washroom Stall Door 4" };
            foreach (string doorName in addedDoors)
            {
                var roomDoor = doors.Single(door => door.name == doorName);
                var center = roomDoor.transform.TransformPoint(new Vector3(.6f, 1.3f, 0));
                Assert.That(Physics.Raycast(center + Vector3.left * .35f, Vector3.right, out var leaf, .7f), Is.True, doorName);
                Assert.That(leaf.collider.GetComponent<PrisonDoor>(), Is.SameAs(roomDoor));
            }
            foreach (string room in addedDoors.Take(4))
            {
                var concrete = GameObject.Find(room + " Frame").GetComponentsInChildren<MeshRenderer>()
                    .Where(renderer => renderer.sharedMaterial.shader.name == "GlistPrison/Worn Wall Concrete").ToArray();
                Assert.That(concrete.Length, Is.EqualTo(4), room);
                Assert.That(concrete.All(renderer => renderer.lightmapIndex >= 0 &&
                    renderer.lightmapIndex < LightmapSettings.lightmaps.Length), Is.True,
                    room + " concrete must share the adjoining baked lighting.");
            }
            var cellGates=doors.Where(d=>d.name.StartsWith("Cell Gate ")).ToArray();
            Assert.That(cellGates.Length,Is.EqualTo(6));
            foreach(var gate in cellGates)
            {
                Assert.That(gate.GetComponent<BoxCollider>().size.x,Is.EqualTo(1.1f).Within(0.01f));
                Assert.That(Physics.CheckCapsule(new Vector3(gate.transform.position.x+0.55f,0.35f,gate.transform.position.z),
                    new Vector3(gate.transform.position.x+0.55f,1.5f,gate.transform.position.z),0.3f),Is.True,"Closed cell gate must block entry.");
            }
            var checkpoint=doors.Where(d=>d.name.StartsWith("Checkpoint Gate ")).OrderBy(d=>d.name).ToArray();
            Assert.That(checkpoint.Length,Is.EqualTo(2));
            Assert.That(Vector3.Distance(checkpoint[0].transform.position,checkpoint[1].transform.position),Is.EqualTo(1.6f).Within(0.01f));
            foreach(var gate in checkpoint)
            {
                Assert.That(Physics.Raycast(new Vector3(gate.transform.position.x-0.35f,1.3f,10.5f),Vector3.right,out var closedGate,0.7f),Is.True);
                Assert.That(closedGate.collider.GetComponent<PrisonDoor>(),Is.EqualTo(gate),"Each closed checkpoint must block the corridor.");
            }
            var washroom=doors.Single(d=>d.name=="Washroom Door");
            Assert.That(Physics.Raycast(new Vector3(5.2f,1.3f,15.2f),Vector3.forward,out var washroomHit,1.2f),Is.True);
            Assert.That(washroomHit.collider.GetComponent<PrisonDoor>(),Is.EqualTo(washroom),"Closed washroom door must block entry.");
            foreach(var computer in GameObject.FindObjectsByType<Transform>().Where(t=>t.name=="Office Computer"))
                Assert.That(computer.Find("Mouse").position.x,Is.LessThan(computer.Find("Keyboard").position.x),"Seated user faces -Z: right is -X.");
            Assert.That(GameObject.Find("Routed Ceiling Utilities v4"),Is.Not.Null);
            var utilities=GameObject.Find("Routed Ceiling Utilities v4");
            foreach(var pipe in utilities.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Utility Pipe"||r.name=="Rounded Pipe Elbow"||r.name=="Pipe Coupling"))
            {
                Assert.That(pipe.sharedMaterial.shader.name,Is.EqualTo("GlistPrison/Worn Pipe Steel"),"Pipe material must resolve its shader in the actual project.");
                Assert.That(pipe.sharedMaterial.GetTexture("_BaseMap"),Is.Not.Null);
                Assert.That(pipe.sharedMaterial.GetTexture("_NormalMap"),Is.Not.Null);
                Assert.That(pipe.sharedMaterial.GetTexture("_MetallicSmoothnessMap"),Is.Not.Null);
            }
            Assert.That(GameObject.FindObjectsByType<Transform>().Count(t=>t.name=="Pier Plinth Foot"),Is.EqualTo(12));
            Assert.That(Object.FindObjectsByType<EmergencyDuck>().Length, Is.Zero);
            Assert.That(Object.FindObjectsByType<TextMesh>().Length, Is.Zero);
            var offline = Object.FindFirstObjectByType<FirstPersonController>();
            Assert.That(offline.HasControl, Is.True);
            var aa=offline.GetComponentInChildren<UniversalAdditionalCameraData>(true);
            Assert.That(aa.antialiasing,Is.EqualTo(AntialiasingMode.TemporalAntiAliasing));
            Assert.That(aa.renderPostProcessing,Is.True);
            Assert.That(offline.transform.position.x, Is.InRange(-19,-15));
            Assert.That(offline.transform.position.z, Is.InRange(15.5f,19.5f));
            offline.SetControl(false); // Keep the walkability scan independent of the player's capsule.
            Physics.SyncTransforms();
            var spawnPoints=GameObject.Find("Player Spawn Points").transform.Cast<Transform>().ToArray();
            Assert.That(spawnPoints.Length,Is.EqualTo(5));
            foreach(var point in spawnPoints)
            {
                Assert.That(point.position.x,Is.InRange(-19.8f,-15.8f));
                Assert.That(point.position.z,Is.InRange(15.5f,19.5f));
                Assert.That(Physics.CheckCapsule(point.position+Vector3.up*.35f,point.position+Vector3.up*1.5f,.3f),Is.False,"Spawn must be clear of cell walls and the closed gate.");
                foreach(var other in spawnPoints.Where(p=>p!=point))Assert.That(Vector3.Distance(point.position,other.position),Is.GreaterThan(1.2f));
            }
            Vector3 spawnPosition = offline.transform.position;
            foreach (var door in doors)
            {
                Assert.That(door.IsOpen, Is.False);
                offline.transform.position = door.transform.position + new Vector3(0.55f,0,1.2f);
                door.Interact(offline);
                Assert.That(door.IsOpen, Is.True, "All requested doors must open in offline mode.");
            }
            yield return new WaitForSeconds(0.8f);
            Assert.That(checkpoint[0].transform.forward.x, Is.GreaterThan(.99f),
                "The first checkpoint gate must swing away from the cell hall.");
            Assert.That(checkpoint[1].transform.forward.x, Is.GreaterThan(.99f),
                "The second checkpoint gate must swing away from the cell hall.");
            foreach (var gate in cellGates)
            {
                float towardHall = Mathf.Sign(10.5f - gate.transform.position.z);
                Assert.That(gate.transform.right.z * towardHall, Is.GreaterThan(.99f), gate.name);
            }
            Assert.That(washroom.transform.right.z, Is.LessThan(-.99f));
            Assert.That(doors.Single(d => d.name == "Guard Room Door").transform.right.z, Is.LessThan(-.99f));
            Assert.That(doors.Single(d => d.name == "Solitary Gate").transform.right.z, Is.GreaterThan(.99f));
            foreach (string doorName in addedDoors)
            {
                var roomDoor = doors.Single(door => door.name == doorName);
                Vector3 outward = doorName is "Library Door" or "Lounge Door" ? Vector3.right : Vector3.left;
                Assert.That(Vector3.Dot(roomDoor.transform.right, outward), Is.GreaterThan(.99f),
                    doorName + " must swing from the room into the corridor, like a cell gate.");
            }
            offline.transform.position = spawnPosition;
            Physics.SyncTransforms();
            var glass = GameObject.Find("Observation Glass");
            Assert.That(glass.GetComponent<Renderer>().sharedMaterial.renderQueue, Is.GreaterThanOrEqualTo(3000));
            Assert.That(Physics.Raycast(new Vector3(-23.7f,1.6f,14),Vector3.forward,out var glassHit,2), Is.True);
            Assert.That(glassHit.collider.name, Is.EqualTo("Observation Glass"), "Player cannot walk through the window.");
            Assert.That(GameObject.Find("Child Stool"), Is.Not.Null);
            Assert.That(Physics.Raycast(new Vector3(-26.5f,1.6f,2.7f),Vector3.right,out var cage,2), Is.True);
            Assert.That(cage.collider.name, Is.EqualTo("Bar Collision"));
            Assert.That(Physics.Raycast(new Vector3(-26.5f,1.6f,2.7f),new Vector3(1,0,1).normalized,out var rounded,3), Is.True);
            Assert.That(rounded.collider.name, Is.EqualTo("Curved Bar Collision"), "The exposed corner must be curved and block movement.");
            Assert.That(Object.FindObjectsByType<MeshRenderer>().Count(r=>r.name=="Monitor Display"), Is.EqualTo(3));
            Assert.That(GameObject.Find("Guard Office Desk"), Is.Not.Null);
            var pendants=GameObject.Find("Corridor Pendant Fixtures").transform;
            Assert.That(pendants.childCount,Is.EqualTo(13));
            Assert.That(pendants.GetComponentsInChildren<Light>(true).Length,Is.Zero,"Pendant lighting is intentionally unconfigured.");
            foreach(Transform fixture in pendants)
            {
                Assert.That(fixture.position.y,Is.EqualTo(4.56f).Within(0.01f));
                Assert.That(fixture.GetComponent<LODGroup>().GetLODs().Length,Is.EqualTo(3));
                foreach(var renderer in fixture.GetComponentsInChildren<MeshRenderer>(true))
                    Assert.That(renderer.sharedMaterial.IsKeywordEnabled("_EMISSION"),Is.EqualTo(
                        (GameObject.Find("Warm Prison Lighting")!=null && renderer.name.Contains("FrostedBulb")) ||
                        (GameObject.Find("Concrete Slabs and Lamp Glow")!=null && renderer.name.Contains("InnerReflector"))),fixture.name+"/"+renderer.transform.parent.name+"/"+renderer.name+": "+renderer.sharedMaterial.name);
            }
            Assert.That(Object.FindObjectsByType<MeshRenderer>().Count(r=>r.name=="Upper Grille Cross Brace"),Is.EqualTo(36));
            Assert.That(GameObject.Find("Recessed Corridor Ceiling"),Is.Null);
            var openingCenter=new Vector3(-17.833333f,1.3f,14.45f);
            float leftJamb = WallDistance(openingCenter, Vector3.left, 1);
            float rightJamb = WallDistance(openingCenter, Vector3.right, 1);
            Assert.That(leftJamb + rightJamb, Is.EqualTo(1.145f).Within(.05f), "Cell doorway must retain its jamb spacing.");
            Assert.That(Physics.Raycast(new Vector3(-18,1.9f,10.5f),Vector3.up,out var ceilingHeight,3),Is.True);
            Assert.That(ceilingHeight.point.y,Is.EqualTo(4.56f).Within(0.02f),"Central ceiling must be raised to 4.56m.");

            // The six-metre insertion keeps the cell interiors intact and expands the walkable hall.
            for (float x = -20; x <= -5; x += 2)
            for (float z = 8.2f; z <= 12.8f; z += 1.5f)
                Assert.That(Physics.CheckCapsule(new Vector3(x,0.35f,z), new Vector3(x,1.5f,z), 0.3f),
                    Is.False, "The central aisle must remain clear with the cell gates open.");

            Assert.That(Physics.Raycast(new Vector3(2,1.4f,7), Vector3.right, 2), Is.True,
                "The exit wall must close the end beside the lower cells.");
            Assert.That(Physics.Raycast(new Vector3(2,1.4f,14), Vector3.right, 2), Is.True,
                "The exit wall must close the end beside the upper cells.");
            for (float x = -4; x <= 3; x += 0.25f)
                Assert.That(Physics.CheckCapsule(new Vector3(x,0.35f,10.5f), new Vector3(x,1.5f,10.5f), 0.3f),
                    Is.False, "The curved transition and both opened gates must allow passage.");
            var checkpointCenter = new Vector3(2.6f, 1.4f, 10.5f);
            Assert.That(WallDistance(checkpointCenter, Vector3.forward, 2) + WallDistance(checkpointCenter, Vector3.back, 2),
                Is.EqualTo(1.72f).Within(.05f));
            Assert.That(Physics.Raycast(new Vector3(3.5f,1.4f,10.5f), Vector3.right, 5), Is.True,
                "The wall beyond the exit must form a T-junction, not a straight passage.");

            foreach (var room in new[] { ("Library", -7f, 15.72f), ("Lounge", -22f, 13.72f) })
            {
                var center = new Vector3(-10,1.4f,room.Item2);
                Assert.That(Physics.Raycast(center,Vector3.forward,out var northWall,20), Is.True);
                Assert.That(Physics.Raycast(center,Vector3.back,out var southWall,20), Is.True);
                Assert.That(northWall.distance + southWall.distance, Is.EqualTo(room.Item3).Within(0.05f),
                    room.Item1 + " short side must be doubled.");
            }
            var guardCenter=new Vector3(-24.25f,1.4f,18.5f);
            Assert.That(Physics.Raycast(guardCenter,Vector3.left,out var guardWest,10),Is.True);
            Assert.That(Physics.Raycast(guardCenter,Vector3.right,out var guardEast,10),Is.True);
            Assert.That(guardWest.distance+guardEast.distance,Is.EqualTo(7.22f).Within(0.05f),"Guard room must be half as long.");

            const int width = 99, depth = 105;
            var passable = new bool[width,depth];
            var reached = new bool[width,depth];
            for (int x = 0; x < width; x++)
            for (int z = 0; z < depth; z++)
            {
                Vector3 point = World(x,z);
                bool inside = (point.x > -22 && point.x < 22 && point.z > -14 && point.z < 20) ||
                    (point.x > 3 && point.x < 11 && point.z >= 20 && point.z < 24) ||
                    (point.x > -22 && point.x < 7 && point.z > -29 && point.z <= -14) ||
                    (point.x > -28 && point.x <= -22 && point.z > 1 && point.z < 22) ||
                    (point.x > -22 && point.x < -20.5f && point.z >= 20 && point.z < 22);
                passable[x,z] = inside && !Physics.CheckCapsule(point + Vector3.up * 0.35f,
                    point + Vector3.up * 1.5f, 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }
            var queue = new Queue<Vector2Int>();
            var start = Index(new Vector2(-24.5f,18.3f));
            Assert.That(passable[start.x,start.y], Is.True);
            queue.Enqueue(start);
            reached[start.x,start.y] = true;
            var directions = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                foreach (var direction in directions)
                {
                    var next = cell + direction;
                    if (next.x < 0 || next.y < 0 || next.x >= width || next.y >= depth ||
                        !passable[next.x,next.y] || reached[next.x,next.y]) continue;
                    reached[next.x,next.y] = true;
                    queue.Enqueue(next);
                }
            }
            var destinations = new Dictionary<string,Vector2>
            {
                ["Lounge"] = new(-10,-22), ["Library"] = new(-10,-7),
                ["Guard Room"] = new(-24.5f,18.3f), ["Holding Cell"] = new(-26.4f,2.6f),
                ["Guard West Side"] = new(-26.5f,19.5f), ["Side Wing Corridor"] = new(-26,10.5f),
                ["Cell 1"] = new(-18,17.5f), ["Cell 2"] = new(-12.5f,17.5f), ["Cell 3"] = new(-7,17.5f),
                ["Cell 4"] = new(-18,3.5f), ["Cell 5"] = new(-12.5f,3.5f), ["Cell 6"] = new(-7,3.5f),
                ["Workshop"] = new(14,-7), ["Dining"] = new(14,3), ["Kitchen"] = new(16,17.5f),
                ["Bathroom"] = new(5.5f,20), ["Stall 1"] = new(10,17), ["Stall 2"] = new(10,19),
                ["Stall 3"] = new(10,21), ["Stall 4"] = new(10,23),
                ["Cell Exit"] = new(2,10.5f), ["Exit Junction"] = new(5,10.5f),
                ["Left Turn To Bathroom"] = new(5,15), ["Right Turn To Main Corridor"] = new(5,6.5f)
            };
            foreach(var pocket in new[]{new Vector2(1,7),new Vector2(1,14)})
            {
                var cell=Index(pocket);
                Assert.That(reached[cell.x,cell.y],Is.False,"Old empty side pockets must be sealed off.");
            }
            foreach (var destination in destinations)
            {
                var cell = Index(destination.Value);
                Assert.That(reached[cell.x,cell.y], Is.True, destination.Key + " must be reachable through open passages.");
                Assert.That(Physics.Raycast(new Vector3(destination.Value.x,2,destination.Value.y), Vector3.up,
                    out var ceiling, 3f), Is.True, destination.Key + " must have a ceiling.");
                Assert.That(ceiling.collider.name.StartsWith("Ceiling ") || ceiling.collider.name.Contains("Beam"),Is.True);
                Assert.That(ceiling.point.y,Is.InRange(4.2f,4.57f));
            }
            offline.SetControl(true);
            var session = Object.FindFirstObjectByType<NetworkSession>();
            var manager = session.GetComponent<NetworkManager>();
            Assert.That(session.StartHost(), Is.True);
            float deadline = Time.realtimeSinceStartup + 10;
            while (manager.LocalClient?.PlayerObject == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(manager.LocalClient.PlayerObject, Is.Not.Null);
            Assert.That(manager.LocalClient.PlayerObject.transform.position.x, Is.InRange(-19,-15));
            Assert.That(manager.LocalClient.PlayerObject.transform.position.z, Is.InRange(15.5f,19.5f));
            Assert.That(manager.LocalClient.PlayerObject.GetComponentInChildren<UniversalAdditionalCameraData>(true).antialiasing,Is.EqualTo(AntialiasingMode.TemporalAntiAliasing));
            var hostedDoors = Object.FindObjectsByType<PrisonDoor>();
            Assert.That(hostedDoors.Length, Is.EqualTo(20));
            foreach (var door in hostedDoors) Assert.That(door.IsSpawned, Is.True, "All doors must participate in the host session.");
            Assert.That(hostedDoors.Single(d => d.name == "Yard Gate").NetworkObject.PrefabIdHash, Is.Not.Zero);
            var hostPlayer = manager.LocalClient.PlayerObject.GetComponent<FirstPersonController>();
            var diningDoor = hostedDoors.Single(d => d.name == "Dining Door");
            hostPlayer.transform.position = diningDoor.transform.position + Vector3.left;
            diningDoor.Interact(hostPlayer);
            Assert.That(diningDoor.IsOpen, Is.True);
        }

        private static float WallDistance(Vector3 origin, Vector3 direction, float distance)
        {
            var hits = Physics.RaycastAll(origin, direction, distance)
                .Where(hit => hit.collider.GetComponentInParent<PrisonDoor>() == null).ToArray();
            Assert.That(hits, Is.Not.Empty);
            return hits.Min(hit => hit.distance);
        }

        private static Vector3 World(int x, int z) => new(-27.5f + x * 0.5f,0,-28.5f + z * 0.5f);
        private static Vector2Int Index(Vector2 point) => new(Mathf.RoundToInt((point.x + 27.5f) * 2),
            Mathf.RoundToInt((point.y + 28.5f) * 2));

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            var managers = Object.FindObjectsByType<NetworkManager>();
            foreach (var manager in managers) manager.Shutdown();
            float deadline = Time.realtimeSinceStartup + 10;
            foreach (var manager in managers)
            {
                while (manager != null && manager.ShutdownInProgress && Time.realtimeSinceStartup < deadline) yield return null;
                if (manager != null) Object.Destroy(manager.gameObject);
            }
            yield return null;
            if (layout.IsValid() && layout.isLoaded)
            {
                var empty = SceneManager.CreateScene("After Layout Test");
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(layout);
            }
        }
    }
}
