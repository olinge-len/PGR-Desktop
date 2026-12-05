using UnityEngine;

namespace PGRDesktop.Characters
{
    // Marks the Shimmer prefab so the lobby post effect preserves its authored bloom.
    [DisallowMultipleComponent]
    public sealed class ShimmerLobbyEffects : MonoBehaviour
    {
        public const string SkinId = "shimmer";
    }
}
