using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonLeafSack
    {
        private const int WidthSegments = 12;
        private const int LengthSegments = 16;
        private const int Stride = WidthSegments + 1;
        private const int FaceVertexCount = Stride * (LengthSegments + 1);
        private readonly Mesh mesh;
        private readonly Vector3[] vertices = new Vector3[FaceVertexCount * 2];
        private float lastFill = -1f;
        private int lastLoad;

        public Transform Root { get; }

        public TycoonLeafSack(Transform parent, Vector3 location, Vector3 outward, Material fabric)
        {
            Root = new GameObject("직조 낙엽 수거 자루").transform;
            Root.SetParent(parent, false);
            Root.localPosition = location;
            Root.localRotation = Quaternion.LookRotation(outward);

            mesh = new Mesh { name = "납작한 자루에서 부푼 자루로" };
            mesh.MarkDynamic();
            Root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            Root.gameObject.AddComponent<MeshRenderer>().sharedMaterial = fabric;

            var uv = new Vector2[vertices.Length];
            var triangles = new int[12 * WidthSegments * LengthSegments + 6 * (2 * LengthSegments + WidthSegments)];
            int index = 0;
            for (int row = 0; row <= LengthSegments; ++row)
            for (int col = 0; col <= WidthSegments; ++col)
            {
                int a = row * Stride + col;
                var texcoord = new Vector2((float)col / WidthSegments, (float)row / LengthSegments);
                uv[a] = uv[a + FaceVertexCount] = texcoord;
                if (row == LengthSegments || col == WidthSegments) continue;
                Quad(a, a + Stride, a + 1, a + Stride + 1);
                int under = a + FaceVertexCount;
                Quad(under, under + 1, under + Stride, under + Stride + 1);
            }

            // The mouth at row zero is open. Stitch the two long sides and the far end.
            for (int row = 0; row < LengthSegments; ++row)
            {
                int left = row * Stride;
                Stitch(left + Stride, left);
                Stitch(left + WidthSegments, left + Stride + WidthSegments);
            }
            for (int col = 0; col < WidthSegments; ++col)
            {
                int end = LengthSegments * Stride + col;
                Stitch(end + 1, end);
            }

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            SetFill(0, 0f);

            void Stitch(int from, int to) => Quad(from, to, from + FaceVertexCount, to + FaceVertexCount);

            void Quad(int a, int b, int c, int d)
            {
                triangles[index++] = a;
                triangles[index++] = b;
                triangles[index++] = c;
                triangles[index++] = c;
                triangles[index++] = b;
                triangles[index++] = d;
            }
        }

        public void SetFill(int load, float fill)
        {
            if (lastLoad == load && Mathf.Approximately(lastFill, fill)) return;
            lastLoad = load;
            lastFill = fill;

            float capacity = Mathf.Sqrt(Mathf.Clamp01(load / 145f));
            float volume = capacity * fill;
            float width = .44f + .10f * volume;
            float length = .64f + .13f * volume;
            float loft = (.085f + .23f * capacity) * fill;
            float mouth = Mathf.Sin(fill * Mathf.PI) * .075f;

            for (int row = 0; row <= LengthSegments; ++row)
            {
                float v = (float)row / LengthSegments;
                float along = Mathf.Sin(v * Mathf.PI);
                for (int col = 0; col <= WidthSegments; ++col)
                {
                    float u = (float)col / WidthSegments;
                    float across = Mathf.Sin(u * Mathf.PI);
                    float bulge = Mathf.Pow(Mathf.Max(0f, across * along), .67f);
                    float rim = Mathf.Clamp01(1f - v * 5f) * across;
                    float wrinkles = Mathf.Sin(u * 24f + v * 11f) * Mathf.Sin(v * 20f + u * 5f);
                    float x = (u - .5f) * width * (.91f + .09f * along) + .011f * Mathf.Sin(v * 11f);
                    float z = (v - .5f) * length + (1f - across) * (v - .5f) * -.028f;
                    z += rim * (.018f + mouth * .65f);
                    float upper = .012f + .0045f * wrinkles + loft * bulge + mouth * rim;
                    int vertex = row * Stride + col;
                    vertices[vertex] = new Vector3(x, upper, z);
                    vertices[vertex + FaceVertexCount] = new Vector3(x, .004f, z - rim * .025f);
                }
            }

            mesh.SetVertices(vertices);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        public void Dispose() => Object.Destroy(mesh);
    }
}
