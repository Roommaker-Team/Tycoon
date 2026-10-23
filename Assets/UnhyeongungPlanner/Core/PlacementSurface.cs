using UnityEngine;

namespace Unhyeongung.Placement
{
    [DisallowMultipleComponent]
    public sealed class PlacementSurface : MonoBehaviour
    {
        [Tooltip("Only colliders on this object or its children are eligible placement surfaces.")]
        public bool AcceptPlacement = true;
    }
}
