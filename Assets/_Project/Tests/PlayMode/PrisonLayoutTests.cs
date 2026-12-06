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

namespace GlistPrison.Tests
{
    public sealed class PrisonLayoutTests
    {
        private Scene layout;

        [UnityTest]
        public IEnumerator BareRoomsAreReachableAndHostSpawnsInCorridor()
        {
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/PrisonLayout.unity", LoadSceneMode.Single);
            layout = SceneManager.GetActiveScene();
            yield return null;
            Assert.That(Object.FindObjectsByType<PrisonDoor>().Length, Is.Zero);
            Assert.That(Object.FindObjectsByType<EmergencyDuck>().Length, Is.Zero);
            Assert.That(Object.FindObjectsByType<TextMesh>().Length, Is.Zero);
            var offline = Object.FindFirstObjectByType<FirstPersonController>();
            Assert.That(offline.HasControl, Is.True);
            Assert.That(offline.transform.position.x, Is.InRange(3.5f,6.5f));
            offline.SetControl(false); // Keep the walkability scan independent of the player's capsule.
            Physics.SyncTransforms();

            // The six-metre insertion keeps the cell interiors intact and expands the walkable hall.
            for (float x = -12; x <= 2; x += 2)
            for (float z = 6.5f; z <= 14.5f; z += 1)
                Assert.That(Physics.CheckCapsule(new Vector3(x,0.35f,z), new Vector3(x,1.5f,z), 0.3f),
                    Is.False, "The entire nine-metre cell corridor must remain clear.");

            Assert.That(Physics.Raycast(new Vector3(2,1.4f,7), Vector3.right, 2), Is.True,
                "The exit wall must close the end beside the lower cells.");
            Assert.That(Physics.Raycast(new Vector3(2,1.4f,14), Vector3.right, 2), Is.True,
                "The exit wall must close the end beside the upper cells.");
            for (float z = 9; z <= 12; z += 0.5f)
                Assert.That(Physics.CheckCapsule(new Vector3(3,0.35f,z), new Vector3(3,1.5f,z), 0.3f),
                    Is.False, "The four-metre future gate opening must remain free.");
            Assert.That(Physics.Raycast(new Vector3(3.5f,1.4f,10.5f), Vector3.right, 5), Is.True,
                "The wall beyond the exit must form a T-junction, not a straight passage.");

            const int width = 87, depth = 75;
            var passable = new bool[width,depth];
            var reached = new bool[width,depth];
            for (int x = 0; x < width; x++)
            for (int z = 0; z < depth; z++)
            {
                Vector3 point = World(x,z);
                bool inside = (point.x > -22 && point.x < 22 && point.z > -14 && point.z < 20) ||
                    (point.x > 3 && point.x < 11 && point.z >= 20 && point.z < 24);
                passable[x,z] = inside && !Physics.CheckCapsule(point + Vector3.up * 0.35f,
                    point + Vector3.up * 1.5f, 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }
            var queue = new Queue<Vector2Int>();
            var start = Index(new Vector2(5,-12));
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
                ["Lounge"] = new(-10,-10.5f), ["Library"] = new(-10,-3),
                ["Guard Room"] = new(-17.5f,17.5f), ["Holding Cell"] = new(-20,5),
                ["Cell 1"] = new(-10.5f,17.5f), ["Cell 2"] = new(-5,17.5f), ["Cell 3"] = new(0.5f,17.5f),
                ["Cell 4"] = new(-10.5f,3.5f), ["Cell 5"] = new(-5,3.5f), ["Cell 6"] = new(0.5f,3.5f),
                ["Workshop"] = new(14,-7), ["Dining"] = new(14,3), ["Kitchen"] = new(16,17.5f),
                ["Bathroom"] = new(5.5f,20), ["Stall 1"] = new(10,17), ["Stall 2"] = new(10,19),
                ["Stall 3"] = new(10,21), ["Stall 4"] = new(10,23),
                ["Cell Exit"] = new(2,10.5f), ["Exit Junction"] = new(5,10.5f),
                ["Left Turn To Bathroom"] = new(5,15), ["Right Turn To Main Corridor"] = new(5,6.5f)
            };
            foreach (var destination in destinations)
            {
                var cell = Index(destination.Value);
                Assert.That(reached[cell.x,cell.y], Is.True, destination.Key + " must be reachable through open passages.");
                Assert.That(Physics.Raycast(new Vector3(destination.Value.x,2,destination.Value.y), Vector3.up,
                    out var ceiling, 1.5f), Is.True, destination.Key + " must have a ceiling.");
                Assert.That(ceiling.collider.name, Does.StartWith("Ceiling "));
            }
            offline.SetControl(true);
            var session = Object.FindFirstObjectByType<NetworkSession>();
            var manager = session.GetComponent<NetworkManager>();
            Assert.That(session.StartHost(), Is.True);
            float deadline = Time.realtimeSinceStartup + 10;
            while (manager.LocalClient?.PlayerObject == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(manager.LocalClient.PlayerObject, Is.Not.Null);
            Assert.That(manager.LocalClient.PlayerObject.transform.position.x, Is.InRange(3.5f,6.5f));
            Assert.That(manager.LocalClient.PlayerObject.transform.position.z, Is.InRange(-13,-8));
        }

        private static Vector3 World(int x, int z) => new(-21.5f + x * 0.5f,0,-13.5f + z * 0.5f);
        private static Vector2Int Index(Vector2 point) => new(Mathf.RoundToInt((point.x + 21.5f) * 2),
            Mathf.RoundToInt((point.y + 13.5f) * 2));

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
