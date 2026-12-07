using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlistPrison.Interactions
{
    internal sealed class PrisonRoomDoors : MonoBehaviour
    {
        private enum OpeningKind { Room, Stall, Yard }

        private readonly struct Opening
        {
            public readonly string Name;
            public readonly Vector3 Center;
            public readonly float Yaw;
            public readonly OpeningKind Kind;

            public Opening(string name, float x, float z, float yaw, OpeningKind kind = OpeningKind.Room)
            {
                Name = name;
                Center = new Vector3(x, 0, z);
                Yaw = yaw;
                Kind = kind;
            }
        }

        private static readonly Opening[] Openings =
        {
            new("Library Door", 3, -5.8f, -90),
            new("Lounge Door", 3, -20.2f, -90),
            new("Dining Door", 7, 4.5f, 90),
            new("Workshop Door", 7, -5.5f, 90),
            new("Washroom Stall Door 1", 8.5f, 17, 90, OpeningKind.Stall),
            new("Washroom Stall Door 2", 8.5f, 19, 90, OpeningKind.Stall),
            new("Washroom Stall Door 3", 8.5f, 21, 90, OpeningKind.Stall),
            new("Washroom Stall Door 4", 8.5f, 23, 90, OpeningKind.Stall),
            new("Yard Gate", 5, -29, 0, OpeningKind.Yard)
        };

        private readonly List<GameObject> offlineDoors = new();
        private readonly List<Mesh> frameMeshes = new();
        private NetworkManager manager;
        private GameObject prefab;
        private GameObject yardGate;

        internal void Initialize(NetworkManager network)
        {
            manager = network;
            prefab = Resources.Load<GameObject>("SteelRoomDoor");
            yardGate = Resources.Load<GameObject>("YardBarredGate");
            if (!manager.NetworkConfig.Prefabs.Contains(prefab)) manager.AddNetworkPrefab(prefab);
            if (!manager.NetworkConfig.Prefabs.Contains(yardGate)) manager.AddNetworkPrefab(yardGate);
            manager.OnServerStarted += SpawnNetworkDoors;
            manager.OnClientStopped += HandleDisconnect;
            AddFrames();
            RestoreOfflineDoors();
        }

        internal void RemoveOfflineDoors()
        {
            foreach (var door in offlineDoors)
            {
                door.SetActive(false);
                Destroy(door);
            }
            offlineDoors.Clear();
        }

        internal void RestoreOfflineDoors()
        {
            if (offlineDoors.Count != 0 || !gameObject.scene.isLoaded) return;
            foreach (var opening in Openings) offlineDoors.Add(CreateDoor(opening));
        }

        private void HandleDisconnect(bool wasHost) => RestoreOfflineDoors();

        private void SpawnNetworkDoors()
        {
            foreach (var opening in Openings)
                CreateDoor(opening).GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
        }

        private GameObject CreateDoor(Opening opening)
        {
            Quaternion rotation = Quaternion.Euler(0, opening.Yaw, 0);
            bool isYard = opening.Kind == OpeningKind.Yard;
            var door = Instantiate(isYard ? yardGate : prefab,
                opening.Center - rotation * (Vector3.right * (isYard ? .94f : .6f)), rotation);
            SceneManager.MoveGameObjectToScene(door, gameObject.scene);
            door.name = opening.Name;
            if (opening.Kind == OpeningKind.Stall) door.transform.localScale = new Vector3(1, .84f, 1);
            return door;
        }

        private void AddFrames()
        {
            var wall = GameObject.Find("Walls — Kitchen and Dining").GetComponentInChildren<MeshRenderer>().sharedMaterial;
            var steel = prefab.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            foreach (var opening in Openings)
            {
                var frame = new GameObject(opening.Name + " Frame").transform;
                frame.SetParent(transform, false);
                frame.SetPositionAndRotation(opening.Center, Quaternion.Euler(0, opening.Yaw, 0));
                if (opening.Kind == OpeningKind.Stall)
                {
                    foreach (float side in new[] { -.617f, .617f })
                        FramePiece(frame, steel, new Vector3(side, 1.03f, 0), new Vector3(.034f, 2.06f, .18f));
                    continue;
                }
                if (opening.Kind == OpeningKind.Yard)
                {
                    var shellWall = GameObject.Find("Walls — Outer Shell").GetComponentsInChildren<MeshRenderer>()
                        .First(renderer => Mathf.Abs(renderer.bounds.center.z + 29f) < .02f && renderer.bounds.size.x > 20f);
                    var header = FramePiece(frame, shellWall.sharedMaterial, new Vector3(0, 3.81f, 0),
                        new Vector3(2f, 1.52f, .28f));
                    MatchWall(header, shellWall);
                    var gateSteel = yardGate.GetComponentInChildren<MeshRenderer>().sharedMaterial;
                    foreach (float side in new[] { -.977f, .977f })
                        FramePiece(frame, gateSteel, new Vector3(side, 1.52f, 0), new Vector3(.055f, 3.04f, .17f));
                    continue;
                }

                foreach (int side in new[] { -1, 1 })
                {
                    var adjoining = FindAdjoiningWall(frame, side);
                    var concrete = adjoining != null ? adjoining.sharedMaterial : wall;
                    var jamb = FramePiece(frame, concrete, new Vector3(side * .81f, 2.28f, 0),
                        new Vector3(.42f, 4.56f, .28f));
                    var header = FramePiece(frame, concrete, new Vector3(side * .30f, 3.51f, 0),
                        new Vector3(.60f, 2.10f, .28f));
                    MatchWall(jamb, adjoining);
                    MatchWall(header, adjoining);
                }
                foreach (float side in new[] { -.617f, .617f })
                    FramePiece(frame, steel, new Vector3(side, 1.23f, 0), new Vector3(.034f, 2.46f, .19f));
            }
        }

        private static MeshRenderer FindAdjoiningWall(Transform frame, int side)
        {
            Vector3 point = frame.TransformPoint(new Vector3(side * 1.15f, 1.5f, -.55f));
            return Physics.Raycast(point, frame.forward, out var hit, 1.1f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) ? hit.collider.GetComponent<MeshRenderer>() : null;
        }

        private void MatchWall(GameObject piece, MeshRenderer adjoining)
        {
            Mesh mesh = DoorwayLightmap.MatchWall(piece, adjoining);
            if (mesh != null) frameMeshes.Add(mesh);
        }

        private static GameObject FramePiece(Transform parent, Material material, Vector3 position, Vector3 size)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = "Door frame";
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = size;
            piece.GetComponent<MeshRenderer>().sharedMaterial = material;
            return piece;
        }

        private void OnDestroy()
        {
            foreach (var mesh in frameMeshes) Destroy(mesh);
            if (manager == null) return;
            manager.OnServerStarted -= SpawnNetworkDoors;
            manager.OnClientStopped -= HandleDisconnect;
        }
    }
}
