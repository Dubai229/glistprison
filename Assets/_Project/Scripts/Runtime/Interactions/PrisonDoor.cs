using GlistPrison.Player;
using Unity.Netcode;
using UnityEngine;

namespace GlistPrison.Interactions
{
    public sealed class PrisonDoor : NetworkBehaviour, IPrisonInteractable
    {
        [SerializeField] private float openAngle = -100;
        private readonly NetworkVariable<bool> open = new(false);
        private bool offlineOpen;
        private float angle;
        public bool IsOpen => IsSpawned ? open.Value : offlineOpen;
        public string Prompt => IsOpen ? "Закрыть дверь" : "Открыть дверь";

        public void Interact(FirstPersonController actor)
        {
            if (actor == null || Vector3.Distance(actor.transform.position, transform.position) > 3.5f) return;
            if (IsSpawned) ToggleRpc();
            else offlineOpen = !offlineOpen;
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void ToggleRpc(RpcParams rpc = default)
        {
            if (!NetworkManager.ConnectedClients.TryGetValue(rpc.Receive.SenderClientId, out var client) ||
                client.PlayerObject == null || Vector3.Distance(client.PlayerObject.transform.position, transform.position) > 3.5f)
                return;
            open.Value = !open.Value;
        }

        private void Update()
        {
            angle = Mathf.MoveTowards(angle, IsOpen ? openAngle : 0, Time.deltaTime * 150);
            transform.localRotation = Quaternion.Euler(0, angle, 0);
        }
    }
}
