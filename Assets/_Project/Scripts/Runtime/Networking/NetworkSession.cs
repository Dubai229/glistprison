using System.Collections.Generic;
using GlistPrison.Interactions;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GlistPrison.Networking
{
    [RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
    public sealed class NetworkSession : MonoBehaviour
    {
        public const int MaxPlayers = 5;
        public const ushort DefaultPort = 7777;

        private readonly HashSet<ulong> admittedClients = new();
        private readonly Dictionary<ulong, int> spawnSlots = new();
        [SerializeField] private Transform[] spawnPoints;
        private bool menuVisible;
        private NetworkManager manager;
        private UnityTransport transport;
        private PrisonRoomDoors roomDoors;
        private string address = "127.0.0.1";
        private string status = "Ready";

        private void Awake()
        {
            manager = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
            manager.NetworkConfig ??= new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.ConnectionApprovalCallback = ApproveConnection;
            manager.OnClientConnectedCallback += OnConnected;
            manager.OnClientDisconnectCallback += OnDisconnected;
        }

        public bool StartHost()
        {
            if (manager.IsListening || manager.ShutdownInProgress)
                return false;

            admittedClients.Clear();
            spawnSlots.Clear();
            transport.SetConnectionData("127.0.0.1", DefaultPort, "0.0.0.0");
            roomDoors?.RemoveOfflineDoors();
            bool started = manager.StartHost();
            if (!started) roomDoors?.RestoreOfflineDoors();
            status = started ? "Hosting" : "Could not start host";
            return started;
        }

        public bool StartClient(string hostAddress)
        {
            if (manager.IsListening || manager.ShutdownInProgress || string.IsNullOrWhiteSpace(hostAddress))
                return false;

            transport.SetConnectionData(hostAddress.Trim(), DefaultPort);
            roomDoors?.RemoveOfflineDoors();
            bool started = manager.StartClient();
            if (!started) roomDoors?.RestoreOfflineDoors();
            status = started ? "Connecting..." : "Could not start client";
            return started;
        }

        internal void InstallRoomDoors(PrisonRoomDoors installation)
        {
            roomDoors = installation;
            roomDoors.Initialize(manager);
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            // Reserve slots during approval as well as after synchronization completes.
            // This prevents simultaneous join requests from exceeding the session limit.
            bool approved = admittedClients.Contains(request.ClientNetworkId) || admittedClients.Count < MaxPlayers;
            if (approved)
            {
                admittedClients.Add(request.ClientNetworkId);
                if (!spawnSlots.ContainsKey(request.ClientNetworkId))
                {
                    int slot = 0;
                    while (spawnSlots.ContainsValue(slot)) slot++;
                    spawnSlots.Add(request.ClientNetworkId, slot);
                }
            }

            response.Approved = approved;
            response.CreatePlayerObject = approved && manager.NetworkConfig.PlayerPrefab != null;
            response.Position = new Vector3(((int)(request.ClientNetworkId % 5) % 3 - 1) * 1.6f,
                0.1f, -5 + ((int)(request.ClientNetworkId % 5) / 3) * 2);
            response.Rotation = Quaternion.identity;
            if (approved && spawnPoints != null && spawnSlots.TryGetValue(request.ClientNetworkId, out int index) &&
                index < spawnPoints.Length && spawnPoints[index] != null)
            {
                response.Position = spawnPoints[index].position;
                response.Rotation = spawnPoints[index].rotation;
            }
            response.Pending = false;
            response.Reason = approved ? string.Empty : "Session is full (5 players maximum).";
        }

        private void OnConnected(ulong clientId)
        {
            if (clientId == manager.LocalClientId)
                status = manager.IsHost ? "Hosting" : "Connected";
        }

        private void OnDisconnected(ulong clientId)
        {
            admittedClients.Remove(clientId);
            spawnSlots.Remove(clientId);
            if (clientId == manager.LocalClientId)
                status = string.IsNullOrEmpty(manager.DisconnectReason) ? "Disconnected" : manager.DisconnectReason;
        }

        private void OnDestroy()
        {
            if (manager == null)
                return;

            manager.OnClientConnectedCallback -= OnConnected;
            manager.OnClientDisconnectCallback -= OnDisconnected;
            if (manager.ConnectionApprovalCallback == ApproveConnection)
                manager.ConnectionApprovalCallback = null;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f1Key.wasPressedThisFrame)
            {
                menuVisible = !menuVisible;
                Cursor.lockState = menuVisible ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = menuVisible;
            }
            if (keyboard.escapeKey.wasPressedThisFrame) menuVisible = true;
            if (keyboard.tabKey.wasPressedThisFrame) menuVisible = false;
        }

        private void OnGUI()
        {
            if (!Debug.isDebugBuild || !menuVisible || Cursor.lockState == CursorLockMode.Locked)
                return;

            GUILayout.BeginArea(new Rect(20, 20, 360, 240), "Glist Prison — Development Session", GUI.skin.window);
            GUILayout.Label(status);
            if (!manager.IsListening)
            {
                address = GUILayout.TextField(address);
                GUI.enabled = !manager.ShutdownInProgress;
                if (GUILayout.Button("Host (up to 5 players)"))
                    StartHost();
                if (GUILayout.Button("Connect"))
                    StartClient(address);
                GUI.enabled = true;
            }
            else
            {
                if (manager.IsServer)
                    GUILayout.Label($"Players: {manager.ConnectedClients.Count}/{MaxPlayers}");
                if (GUILayout.Button("Disconnect"))
                {
                    manager.Shutdown();
                    status = "Disconnected";
                }
            }
            GUILayout.EndArea();
        }
    }
}
