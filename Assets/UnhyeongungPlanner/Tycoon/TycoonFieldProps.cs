using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal static class TycoonFieldProps
    {
        public static Transform AddPiece(Transform parent, PrimitiveType shape, Material material, Vector3 position, Vector3 scale)
        {
            var piece = GameObject.CreatePrimitive(shape);
            piece.GetComponent<Collider>().enabled = false;
            piece.GetComponent<Renderer>().sharedMaterial = material;
            var transform = piece.transform;
            transform.SetParent(parent, false);
            transform.localPosition = position;
            transform.localScale = scale;
            return transform;
        }
    }
}
