using GlistPrison.Interactions;
using GlistPrison.Networking;
using Unity.Netcode;
using UnityEngine;

namespace GlistPrison.Player
{
    public sealed class PrototypeEntry : MonoBehaviour
    {
        [SerializeField] private FirstPersonController offlinePlayer;
        private bool offlineActive;

        private void Start()
        {
            if (gameObject.scene.name == "PrisonLayout")
            {
                var session = FindAnyObjectByType<NetworkSession>();
                session.InstallRoomDoors(gameObject.AddComponent<PrisonRoomDoors>());
            }
            UpdateOfflinePlayer();
        }
        private void Update() => UpdateOfflinePlayer();

        private void UpdateOfflinePlayer()
        {
            if (offlinePlayer == null) return;
            var manager = NetworkManager.Singleton;
            bool onlinePlayerExists = manager != null && manager.IsConnectedClient &&
                manager.LocalClient?.PlayerObject != null;
            bool showOffline = !onlinePlayerExists;
            if (offlineActive == showOffline && offlinePlayer.gameObject.activeSelf == showOffline) return;
            offlineActive = showOffline;
            offlinePlayer.gameObject.SetActive(showOffline);
            offlinePlayer.SetControl(showOffline);
        }
    }
}
