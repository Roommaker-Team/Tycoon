using System.Collections.Generic;
using UnityEngine;
using static Unhyeongung.Tycoon.TycoonFieldProps;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonBambooBroom
    {
        private readonly Material bamboo, node, binding;
        private readonly Material[] greens;
        private readonly Mesh bristles;

        public TycoonBambooBroom()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            bamboo = new Material(shader) { color = new Color(.80f, .68f, .44f) };
            node = new Material(shader) { color = new Color(.65f, .52f, .30f) };
            binding = new Material(shader) { color = new Color(.018f, .09f, .045f) };
            greens = new[]
            {
                new Material(shader) { color = new Color(.028f, .30f, .058f) },
                new Material(shader) { color = new Color(.045f, .53f, .10f) },
                new Material(shader) { color = new Color(.11f, .64f, .16f) }
            };
            foreach (var green in greens) green.SetFloat("_Smoothness", .30f);
            bristles = BuildBristles(greens.Length);
        }

        public Transform Create(Transform parent)
        {
            var broom = new GameObject("녹색 대비").transform;
            broom.SetParent(parent, false);
            AddPiece(broom, PrimitiveType.Cylinder, bamboo, Vector3.up * .075f, new Vector3(.023f, .50f, .023f));
            foreach (float joint in new[] { -.15f, .16f, .45f })
                AddPiece(broom, PrimitiveType.Cylinder, node, Vector3.up * joint, new Vector3(.0245f, .0025f, .0245f));
            AddPiece(broom, PrimitiveType.Cylinder, binding, Vector3.down * .411f, new Vector3(.039f, .018f, .037f));
            AddPiece(broom, PrimitiveType.Cylinder, binding, Vector3.down * .445f, new Vector3(.057f, .020f, .046f));

            var head = new GameObject("녹색 솔", typeof(MeshFilter), typeof(MeshRenderer));
            head.transform.SetParent(broom, false);
            head.GetComponent<MeshFilter>().sharedMesh = bristles;
            head.GetComponent<MeshRenderer>().sharedMaterials = greens;

            var cord = new GameObject("묶음 고리", typeof(LineRenderer)).GetComponent<LineRenderer>();
            cord.transform.SetParent(broom, false);
            cord.useWorldSpace = false;
            cord.loop = true;
            cord.widthMultiplier = .0045f;
            cord.sharedMaterial = binding;
            var points = new Vector3[20];
            for (int i = 0; i < points.Length; ++i)
            {
                float angle = 2f * Mathf.PI * i / points.Length;
                float drop = .061f * (1f - Mathf.Cos(angle));
                points[i] = new Vector3(.025f * Mathf.Sin(angle) + drop * .20f, -.449f - drop, .030f);
            }
            cord.positionCount = points.Length;
            cord.SetPositions(points);
            return broom;
        }

        public void Dispose()
        {
            Object.Destroy(bristles);
            Object.Destroy(bamboo);
            Object.Destroy(node);
            Object.Destroy(binding);
            foreach (var green in greens) Object.Destroy(green);
        }

        private static Mesh BuildBristles(int shades)
        {
            const int fiberCount = 276;
            const int sides = 4;
            var random = new System.Random(8319);
            var vertices = new List<Vector3>(fiberCount * sides * 3);
            var triangles = new List<int>[shades];
            for (int i = 0; i < shades; ++i) triangles[i] = new List<int>();

            for (int i = 0; i < fiberCount; ++i)
            {
                float width = Signed();
                float depth = Signed() * Mathf.Sqrt(1f - width * width);
                var top = new Vector3(width * .025f, -.454f, depth * .021f);
                var tip = new Vector3(width * .147f + Signed() * .007f,
                    -.768f + width * width * .037f + Signed() * .024f, depth * .041f + Signed() * .006f);
                var bend = Vector3.Lerp(top, tip, .52f);
                bend.x -= width * .020f;
                bend.z += Signed() * .007f;

                float radius = .0026f + (float)random.NextDouble() * .0014f;
                int first = vertices.Count;
                Ring(top, radius * .94f);
                Ring(bend, radius);
                Ring(tip, radius * .39f);

                var strip = triangles[random.Next(shades)];
                for (int ring = 0; ring < 2; ++ring)
                for (int side = 0; side < sides; ++side)
                {
                    int a = first + ring * sides + side;
                    int b = first + ring * sides + (side + 1) % sides;
                    strip.Add(a);
                    strip.Add(b);
                    strip.Add(a + sides);
                    strip.Add(b);
                    strip.Add(b + sides);
                    strip.Add(a + sides);
                }
            }

            var mesh = new Mesh { name = "펼쳐진 대비 솔" };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = shades;
            for (int i = 0; i < shades; ++i) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            return mesh;

            float Signed() => (float)random.NextDouble() * 2f - 1f;

            void Ring(Vector3 center, float radius)
            {
                vertices.Add(center + Vector3.right * radius);
                vertices.Add(center + Vector3.forward * radius);
                vertices.Add(center - Vector3.right * radius);
                vertices.Add(center - Vector3.forward * radius);
            }
        }
    }
}
