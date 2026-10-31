using UnityEngine;

namespace Unhyeongung.Placement
{
    [DisallowMultipleComponent]
    public sealed class PlacementTarget : MonoBehaviour
    {
        public string Id;
        public FurnitureDefinition Furniture;
        [Min(0.001f)] public float PositionTolerance = 0.15f;
        [Range(0.1f, 180f)] public float AngleTolerance = 8f;
        [Min(0.001f), Tooltip("Relative completion weight. Author only after the furniture's importance is decided.")]
        public float Weight = 1f;
        [Tooltip("Enable only after the source and target pose have been reviewed.")]
        public bool Approved;
        [TextArea] public string Evidence;

        // These tolerances and the equal-weight default are editable game settings, not historical claims.
        public bool IsScorable => Approved && Furniture != null &&
            !string.IsNullOrWhiteSpace(Evidence) && PositionTolerance > 0 &&
            !float.IsInfinity(PositionTolerance) && AngleTolerance > 0 && AngleTolerance <= 180f &&
            Weight > 0 && !float.IsInfinity(Weight);

        public bool Matches(FurnitureInstance instance)
        {
            if (!IsScorable || instance == null || instance.IsPreview ||
                instance.Definition != Furniture) return false;
            return MatchesPose(instance.Definition, instance.transform);
        }

        public bool MatchesPose(FurnitureDefinition definition, Transform pose)
        {
            return IsScorable && definition == Furniture && pose != null &&
                   Vector3.Distance(transform.position, pose.position) <= PositionTolerance &&
                   Quaternion.Angle(transform.rotation, pose.rotation) <= AngleTolerance;
        }
    }
}
