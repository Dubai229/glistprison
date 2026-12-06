using GlistPrison.Player;
using Unity.Netcode;
using UnityEngine;

namespace GlistPrison.Interactions
{
    public sealed class EmergencyDuck : NetworkBehaviour, IPrisonInteractable
    {
        [SerializeField] private Transform duck;
        private readonly NetworkVariable<int> squeaks = new(0);
        private AudioSource speaker;
        private AudioClip squeak;
        private float reaction;
        private float lastPressed = -10;
        public string Prompt => "Вызвать серьёзную охрану";

        private void Awake()
        {
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.spatialBlend = 1;
            speaker.maxDistance = 16;
            speaker.rolloffMode = AudioRolloffMode.Linear;
            const int rate = 22050;
            float[] data = new float[(int)(rate * 0.22f)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float envelope = Mathf.Sin(Mathf.PI * i / data.Length);
                data[i] = Mathf.Sin(2 * Mathf.PI * (620 * t - 700 * t * t)) * envelope * 0.18f;
            }
            squeak = AudioClip.Create("Emergency duck", data.Length, 1, rate, false);
            squeak.SetData(data, 0);
        }

        public override void OnNetworkSpawn() => squeaks.OnValueChanged += OnSqueak;
        public override void OnNetworkDespawn() => squeaks.OnValueChanged -= OnSqueak;
        private void OnSqueak(int before, int after) => React();

        public void Interact(FirstPersonController actor)
        {
            if (actor == null || Vector3.Distance(actor.transform.position, transform.position) > 3.5f) return;
            if (IsSpawned) SqueakRpc();
            else if (Time.unscaledTime - lastPressed > 0.3f) React();
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void SqueakRpc(RpcParams rpc = default)
        {
            if (Time.unscaledTime - lastPressed < 0.3f ||
                !NetworkManager.ConnectedClients.TryGetValue(rpc.Receive.SenderClientId, out var client) ||
                client.PlayerObject == null || Vector3.Distance(client.PlayerObject.transform.position, transform.position) > 3.5f)
                return;
            lastPressed = Time.unscaledTime;
            squeaks.Value++;
        }

        private void React()
        {
            lastPressed = Time.unscaledTime;
            reaction = 1;
            if (speaker != null && squeak != null) speaker.PlayOneShot(squeak);
        }

        private void Update()
        {
            reaction = Mathf.MoveTowards(reaction, 0, Time.deltaTime * 2.5f);
            if (duck != null)
            {
                duck.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(reaction * 25) * reaction * 18);
                duck.localScale = new Vector3(1 + reaction * 0.18f, 1 - reaction * 0.22f, 1 + reaction * 0.18f);
            }
        }

        public override void OnDestroy()
        {
            if (squeak != null) Destroy(squeak);
            base.OnDestroy();
        }
    }
}
