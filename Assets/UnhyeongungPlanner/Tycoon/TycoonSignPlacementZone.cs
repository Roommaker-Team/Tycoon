using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unhyeongung.Placement;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonSignPlacementZone
    {
        private const int Cells = 28;
        private const int Row = Cells + 1;
        private readonly PlacementController placement;
        private readonly Vector3 center;
        private readonly MeshRenderer renderer;
        private readonly Mesh mesh;
        private readonly Material fill;
        private readonly List<Vector3> vertices = new List<Vector3>(Row * Row + 200);
        private readonly bool[] valid = new bool[Row * Row];
        private readonly List<int> triangles = new List<int>(Cells * Cells * 6);
        private readonly Dictionary<int, int> edgeVertices = new Dictionary<int, int>();
        private readonly int[] polygon = new int[4];
        private FurnitureInstance lastPreview;
        private Quaternion lastRotation;

        public TycoonSignPlacementZone(Transform parent, PlacementController placement, Vector3 center)
        {
            this.placement = placement;
            this.center = center;
            var zone = new GameObject("노안당 해설판 설치 구역", typeof(MeshFilter), typeof(MeshRenderer));
            zone.transform.SetParent(parent, false);
            zone.transform.position = center;
            mesh = new Mesh { name = "해설판 배치 가능 바닥" };
            zone.GetComponent<MeshFilter>().sharedMesh = mesh;
            renderer = zone.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            fill = new Material(placement.PreviewMaterial) { color = new Color(.14f, .88f, .65f, .48f) };
            renderer.sharedMaterial = fill;
            renderer.enabled = false;
        }

        public void Show(FurnitureInstance preview)
        {
            var rotation = preview.transform.rotation;
            if (lastPreview == preview && lastRotation == rotation) return;
            lastPreview = preview;
            lastRotation = rotation;
            Physics.SyncTransforms();
            triangles.Clear();
            vertices.Clear();
            edgeVertices.Clear();
            for (int i = 0; i < valid.Length; i++)
            {
                valid[i] = Sample(GridOffset(i), out var vertex);
                vertices.Add(vertex);
            }
            for (int z = 0; z < Cells; z++)
            for (int x = 0; x < Cells; x++)
            {
                int i = z * Row + x;
                AddTriangle(i, i + Row, i + 1);
                AddTriangle(i + 1, i + Row, i + Row + 1);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            renderer.enabled = triangles.Count > 0;
        }

        private void AddTriangle(int a, int b, int c)
        {
            if (!valid[a] && !valid[b] && !valid[c]) return;
            int count = 0;
            ClipEdge(a, b, ref count);
            ClipEdge(b, c, ref count);
            ClipEdge(c, a, ref count);
            for (int i = 1; i < count - 1; i++)
            {
                triangles.Add(polygon[0]);
                triangles.Add(polygon[i]);
                triangles.Add(polygon[i + 1]);
            }
        }

        private static Vector3 GridOffset(int i)
        {
            const float radius = TycoonOperations.SignPlacementRadius;
            const float step = 2f * radius / Cells;
            return new Vector3(i % Row * step - radius, 0f, i / Row * step - radius);
        }

        private bool Sample(Vector3 offset, out Vector3 vertex)
        {
            vertex = default;
            const float radius = TycoonOperations.SignPlacementRadius;
            if (offset.sqrMagnitude > radius * radius) return false;
            var ray = new Ray(center + offset + Vector3.up * 3f, Vector3.down);
            if (!placement.TrySamplePlacement(ray, out var contact)) return false;
            vertex = renderer.transform.InverseTransformPoint(contact + Vector3.up * .025f);
            return true;
        }

        private void ClipEdge(int a, int b, ref int count)
        {
            if (valid[a]) polygon[count++] = a;
            if (valid[a] == valid[b]) return;

            // Adjacent triangles share the last valid point on a boundary edge.
            int key = Mathf.Min(a, b) * valid.Length + Mathf.Max(a, b);
            if (!edgeVertices.TryGetValue(key, out int index))
            {
                int validEnd = valid[a] ? a : b;
                var inside = GridOffset(validEnd);
                var outside = GridOffset(valid[a] ? b : a);
                var vertex = vertices[validEnd];
                for (int i = 0; i < 4; i++)
                {
                    var middle = (inside + outside) * .5f;
                    if (Sample(middle, out var hit)) { inside = middle; vertex = hit; }
                    else outside = middle;
                }
                index = vertices.Count;
                vertices.Add(vertex);
                edgeVertices.Add(key, index);
            }
            polygon[count++] = index;
        }

        public void Hide()
        {
            lastPreview = null;
            renderer.enabled = false;
        }

        public void Dispose()
        {
            if (renderer != null) Object.Destroy(renderer.gameObject);
            Object.Destroy(mesh);
            Object.Destroy(fill);
        }
    }
}
