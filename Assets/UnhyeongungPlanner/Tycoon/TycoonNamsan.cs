using System;
using System.Globalization;
using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal static class TycoonNamsan
    {
        private const float HorizontalScale = .18f;
        private const float HeightScale = .20f;
        private const float GateElevation = 36f;

        public static Vector3 Position(Vector3 origin, float bearing, float distance, float elevation) =>
            origin + TycoonStreetGeometry.Bearing(bearing) * (distance * HorizontalScale) +
            Vector3.up * ((elevation - GateElevation) * HeightScale);

        public static Mesh Build(TextAsset elevation, Vector3 origin)
        {
            var lines = elevation.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var header = lines[0].Split(',');
            int eastOffset = Integer(header[0]);
            int northOffset = Integer(header[1]);
            int stride = Integer(header[2]);
            int columns = Integer(header[3]);
            int rows = lines.Length - 1;
            Vector3 east = TycoonStreetGeometry.Bearing(90f);
            Vector3 north = TycoonStreetGeometry.Bearing(0f);
            var points = new Vector3[rows * columns];
            var surface = new Vector2[points.Length];
            var triangles = new int[(rows - 1) * (columns - 1) * 6];
            int triangle = 0;
            for (int row = 0; row < rows; row++)
            {
                var heights = lines[row + 1].Split(',');
                for (int column = 0; column < columns; column++)
                {
                    int i = row * columns + column;
                    float x = eastOffset + column * stride;
                    float z = northOffset + row * stride;
                    float altitude = Integer(heights[column]);
                    float sideEdge = Mathf.Min(column, columns - 1 - column) / 5f;
                    float depthEdge = Mathf.Min(row, rows - 1 - row) / 4f;
                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(sideEdge, depthEdge));
                    float y = Mathf.Lerp(-10f, altitude - GateElevation, edge);
                    points[i] = origin + (east * x + north * z) * HorizontalScale + Vector3.up * (y * HeightScale);
                    surface[i] = new Vector2(y, Mathf.PerlinNoise(x / 830f, z / 470f));
                    if (row == rows - 1 || column == columns - 1) continue;
                    triangles[triangle++] = i;
                    triangles[triangle++] = i + columns;
                    triangles[triangle++] = i + columns + 1;
                    triangles[triangle++] = i;
                    triangles[triangle++] = i + columns + 1;
                    triangles[triangle++] = i + 1;
                }
            }

            var mesh = new Mesh { name = "Namsan sampled elevation" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, surface);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private static int Integer(string token) => int.Parse(token, CultureInfo.InvariantCulture);
    }
}
