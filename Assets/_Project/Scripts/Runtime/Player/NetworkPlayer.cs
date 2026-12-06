using Unity.Netcode;
using UnityEngine;

namespace GlistPrison.Player
{
    [RequireComponent(typeof(FirstPersonController))]
    public sealed class NetworkPlayer : NetworkBehaviour
    {
        private readonly NetworkVariable<float> viewPitch = new(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> crouching = new(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private FirstPersonController controller;
        private ComicalPrisoner avatar;

        public override void OnNetworkSpawn()
        {
            controller = GetComponent<FirstPersonController>();
            avatar = GetComponentInChildren<ComicalPrisoner>(true);
            controller.SetControl(IsOwner);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner)
            {
                if (Mathf.Abs(viewPitch.Value - controller.Pitch) > 1) viewPitch.Value = controller.Pitch;
                if (crouching.Value != controller.IsCrouching) crouching.Value = controller.IsCrouching;
            }
            else if (avatar != null)
                avatar.SetPose(viewPitch.Value, crouching.Value);
        }

        public override void OnNetworkDespawn()
        {
            if (controller != null) controller.SetControl(false);
        }
    }
}
