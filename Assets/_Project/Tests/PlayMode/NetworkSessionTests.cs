using System.Collections;
using System.Collections.Generic;
using GlistPrison.Networking;
using GlistPrison.Player;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace GlistPrison.Tests
{
    public sealed class NetworkSessionTests
    {
        private readonly List<NetworkManager> managers = new();

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator PrisonerOwnershipAndMovementReplicateToHost()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/NetworkPrisoner.prefab");
            Assert.That(prefab, Is.Not.Null);
            var host = CreateManager("Player Test Host");
            host.NetworkConfig.PlayerPrefab = prefab;
            host.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = prefab });
            var session = host.gameObject.AddComponent<NetworkSession>();
            Assert.That(session.StartHost(), Is.True);
            var client = CreateManager("Player Test Client");
            client.NetworkConfig.PlayerPrefab = prefab;
            client.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = prefab });
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor(() => client.IsConnectedClient && client.LocalClient?.PlayerObject != null &&
                host.ConnectedClients.ContainsKey(client.LocalClientId));
            yield return WaitFor(() => host.ConnectedClients[client.LocalClientId].PlayerObject != null);
            var local = client.LocalClient.PlayerObject.GetComponent<FirstPersonController>();
            var observed = host.ConnectedClients[client.LocalClientId].PlayerObject.GetComponent<FirstPersonController>();
            Assert.That(local.HasControl && local.ViewCamera.enabled, Is.True);
            Assert.That(observed.HasControl || observed.ViewCamera.enabled, Is.False,
                "A remote avatar must never capture input or activate its camera.");
            float initialZ = observed.transform.position.z;
            for (int i = 0; i < 30; i++)
            {
                local.Move(Vector2.up, false, false, false, Time.fixedDeltaTime);
                yield return new WaitForFixedUpdate();
            }
            yield return WaitFor(() => observed.transform.position.z > initialZ + 1);
        }
#endif

        [UnityTest]
        public IEnumerator HostAcceptsFourFriendsAndRejectsSixthPlayer()
        {
            var host = CreateManager("Test Host");
            var session = host.gameObject.AddComponent<NetworkSession>();
            Assert.That(session.StartHost(), Is.True, "Host must start.");
            yield return WaitFor(() => host.IsHost && host.ConnectedClients.Count == 1);

            // Start the four clients together to exercise slot reservations.
            for (int i = 0; i < 4; i++)
            {
                var client = CreateManager($"Test Client {i}");
                Assert.That(client.StartClient(), Is.True, $"Client {i} must start.");
            }
            yield return WaitFor(() => host.ConnectedClients.Count == 5);
            yield return WaitFor(() => managers.TrueForAll(manager => manager.IsConnectedClient));
            foreach (var manager in managers)
                Assert.That(manager.IsConnectedClient, Is.True);

            var excessClient = CreateManager("Sixth Player");
            bool disconnected = false;
            excessClient.OnClientDisconnectCallback += _ => disconnected = true;
            Assert.That(excessClient.StartClient(), Is.True);
            yield return WaitFor(() => disconnected);
            Assert.That(excessClient.IsConnectedClient, Is.False);
            Assert.That(excessClient.DisconnectReason, Does.Contain("Session is full"));
            Assert.That(host.ConnectedClients.Count, Is.EqualTo(5));

            // A departing friend must release their slot for a replacement.
            managers[1].Shutdown();
            yield return WaitFor(() => host.ConnectedClients.Count == 4);
            var replacement = CreateManager("Replacement Player");
            Assert.That(replacement.StartClient(), Is.True);
            yield return WaitFor(() => replacement.IsConnectedClient && host.ConnectedClients.Count == 5);
        }

        private NetworkManager CreateManager(string name)
        {
            var obj = new GameObject(name);
            var transport = obj.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", NetworkSession.DefaultPort);
            var manager = obj.AddComponent<NetworkManager>();
            managers.Add(manager);
            manager.NetworkConfig = new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.EnableSceneManagement = false;
            manager.NetworkConfig.TickRate = 30;
            return manager;
        }

        private static IEnumerator WaitFor(System.Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 15;
            while (!condition() && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(condition(), Is.True, "Network operation timed out.");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            foreach (var manager in managers)
                if (manager != null)
                    manager.Shutdown();
            yield return WaitFor(() => managers.TrueForAll(manager => manager == null ||
                (!manager.IsListening && !manager.ShutdownInProgress)));
            foreach (var manager in managers)
                if (manager != null)
                    Object.Destroy(manager.gameObject);
            managers.Clear();
            yield return null;
        }
    }
}
