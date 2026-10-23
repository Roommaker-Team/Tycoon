using UnityEngine;

namespace Unhyeongung.Placement
{
    [CreateAssetMenu(menuName = "Unhyeongung/Furniture Definition")]
    public sealed class FurnitureDefinition : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        public string Category;
        [TextArea] public string Provenance;
        public GameObject Prefab;
        [Tooltip("Local-space footprint width (X), height (Y), and depth (Z), in metres.")]
        public Vector3 Footprint = Vector3.one;
        [Tooltip("Local-space vector from the prefab pivot to the bottom contact point.")]
        public Vector3 PivotToBase;
        public Sprite Icon;
    }
}
