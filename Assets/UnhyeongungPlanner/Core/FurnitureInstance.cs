using UnityEngine;

namespace Unhyeongung.Placement
{
    [DisallowMultipleComponent]
    public sealed class FurnitureInstance : MonoBehaviour
    {
        public FurnitureDefinition Definition;
        [HideInInspector] public bool IsPreview;
    }
}
