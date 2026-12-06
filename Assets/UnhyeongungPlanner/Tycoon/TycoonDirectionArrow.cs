using UnityEngine;
using UnityEngine.UI;

namespace Unhyeongung.Tycoon
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class TycoonDirectionArrow : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            float halfWidth = rect.width * .45f;
            mesh.AddVert(new Vector3(0f, rect.yMax), color, Vector2.zero);
            mesh.AddVert(new Vector3(halfWidth, rect.yMin), color, Vector2.zero);
            mesh.AddVert(new Vector3(0f, rect.yMin + rect.height * .30f), color, Vector2.zero);
            mesh.AddVert(new Vector3(-halfWidth, rect.yMin), color, Vector2.zero);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(0, 2, 3);
        }
    }
}
