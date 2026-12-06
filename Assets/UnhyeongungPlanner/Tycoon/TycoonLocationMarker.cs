using UnityEngine;
using UnityEngine.UI;

namespace Unhyeongung.Tycoon
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class TycoonLocationMarker : MaskableGraphic
    {
        private static readonly Vector2[] Corners = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * .5f;
            AddBorder(mesh, radius, radius * .48f, new Color32(44, 33, 24, 235));
            AddBorder(mesh, radius * .87f, radius * .62f, color);
        }

        private static void AddBorder(VertexHelper mesh, float outer, float inner, Color32 tint)
        {
            // Leave the center open so even a small piece of litter stays visible.
            int start = mesh.currentVertCount;
            foreach (var corner in Corners)
            {
                mesh.AddVert(corner * outer, tint, Vector2.zero);
                mesh.AddVert(corner * inner, tint, Vector2.zero);
            }
            for (int i = 0; i < Corners.Length; i++)
            {
                int current = start + 2 * i;
                int next = start + 2 * ((i + 1) % Corners.Length);
                mesh.AddTriangle(current, next, next + 1);
                mesh.AddTriangle(current, next + 1, current + 1);
            }
        }
    }
}
