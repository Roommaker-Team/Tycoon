using UnityEngine;

namespace Unhyeongung.Placement
{
    [DisallowMultipleComponent]
    public sealed class PlacementSurface : MonoBehaviour
    {
        [Tooltip("Only colliders on this object or its children are eligible placement surfaces.")]
        public bool AcceptPlacement = true;
        [Tooltip("Exposed soil that can support outdoor ground equipment.")]
        public bool IsSoil;
    }
}
