using Unity.Netcode.Components;

namespace GlistPrison.Player
{
    // Casual co-op prototype: each player drives their own movement.
    public sealed class OwnerNetworkTransform : NetworkTransform
    {
        protected override bool OnIsServerAuthoritative() => false;
    }
}
