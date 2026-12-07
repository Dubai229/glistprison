using GlistPrison.Player;
using Unity.Netcode;
using UnityEngine;

namespace GlistPrison.Interactions
{
    public sealed class PrisonDoor : NetworkBehaviour, IPrisonInteractable
    {
        [SerializeField] private float openAngle = -100;
        private readonly NetworkVariable<bool> open = new(false);
        private readonly NetworkVariable<Quaternion> networkClosedRotation = new(Quaternion.identity);
        private bool offlineOpen;
        private float angle;
        private Quaternion closedRotation;
        public bool IsOpen => IsSpawned ? open.Value : offlineOpen;
        public string Prompt => IsOpen ? "Закрыть дверь" : "Открыть дверь";

        private void Awake()
        {
            closedRotation = transform.localRotation;
            if (gameObject.scene.name != "PrisonLayout") return;

            openAngle = name switch
            {
                "Checkpoint Gate 1" or "Checkpoint Gate 2" => 85f,
                "Cell Gate 1" or "Cell Gate 2" or "Cell Gate 3" or
                "Guard Room Door" or "Washroom Door" => 95f,
                "Cell Gate 4" or "Cell Gate 5" or "Cell Gate 6" or "Solitary Gate" => -95f,
                _ => openAngle
            };
        }

        public override void OnNetworkSpawn()
        {
            if (NetworkObject.IsSceneObject == false)
            {
                if (IsServer) networkClosedRotation.Value = closedRotation;
                else closedRotation = networkClosedRotation.Value;
            }
            angle = open.Value ? openAngle : 0f;
            transform.localRotation = closedRotation * Quaternion.Euler(0, angle, 0);
        }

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
            transform.localRotation = closedRotation * Quaternion.Euler(0, angle, 0);
        }
    }
}
