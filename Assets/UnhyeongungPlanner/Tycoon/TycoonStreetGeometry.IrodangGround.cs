using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private const float GravelFrom = 28.6f, GravelTo = 46.8f, GravelDepth = 3.28f;

        private void DressIrodangWalk(Transform garden, TycoonOperationConfig config)
        {
            // Leave the walking collider and its seamless sand projection in place. The narrow
            // surface follows its drainage fall and fades where foot traffic blends it into the yard.
            var root = new GameObject("Irodang rear path finish").transform;
            root.SetParent(garden, false);
            var dust = MakeIrodangEarth();
            var earth = Material(granite.shader, "Irodang weathered earth", "#FFFFFF", dust, .06f);
            earth.SetFloat("_Surface", 1f);
            earth.SetFloat("_ZWrite", 0f);
            earth.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            earth.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            earth.SetOverrideTag("RenderType", "Transparent");
            earth.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            earth.renderQueue = (int)RenderQueue.Transparent;
            if (config.CourtyardDirt != null)
            {
                earth.SetTexture("_DetailAlbedoMap", config.CourtyardDirt);
                earth.SetTextureScale("_DetailAlbedoMap", new Vector2(14f, 2.8f));
                earth.SetFloat("_DetailAlbedoMapScale", .26f);
                earth.EnableKeyword("_DETAIL_SCALED");
            }

            const int segments = 42;
            float[] offsets = { .012f, .17f, .63f, 1.24f, 2.20f, 2.85f, GravelDepth };
            int rows = offsets.Length;
            var points = new Vector3[(segments + 1) * rows];
            var uvs = new Vector2[points.Length];
            var triangles = new int[segments * (rows - 1) * 6];
            int index = 0;
            for (int col = 0; col <= segments; col++)
            {
                float u = col / (float)segments;
                float x = Mathf.Lerp(GravelFrom, GravelTo, u);
                for (int row = 0; row < rows; row++)
                {
                    int n = col * rows + row;
                    float z = offsets[row];
                    points[n] = WallPoint(x, RearWalkSurface(x, z) + .003f, z);
                    uvs[n] = new Vector2(u, z / GravelDepth);
                    if (row + 1 >= rows || col == segments) continue;
                    triangles[index++] = n; triangles[index++] = n + 1; triangles[index++] = n + 1 + rows;
                    triangles[index++] = n; triangles[index++] = n + 1 + rows; triangles[index++] = n + rows;
                }
            }
            var surface = new Mesh { name = "Worn ground beside Irodang" };
            surface.vertices = points;
            surface.uv = uvs;
            surface.triangles = triangles;
            surface.RecalculateNormals();
            surface.RecalculateTangents();
            assets.Add(surface);
            AddMesh(root, surface, earth, false);
            root.Find(earth.name).GetComponent<MeshRenderer>().receiveShadows = true;

            // Pea gravel gathers against the toe and between the bench legs. The centre of
            // the path has fewer embedded stones, all below the player's step and leaf surfaces.
            var stones = new[] { new Surface(), new Surface(), new Surface() };
            var random = new Random(80124);
            var edge = new Vector3[6];
            for (int i = 0; i < 1900; i++)
            {
                float x = Variation(random, GravelFrom, GravelTo);
                float offset = .045f + Mathf.Pow((float)random.NextDouble(), 2f) * 3.08f;
                float density = Mathf.Min(Mathf.InverseLerp(GravelFrom, GravelFrom + 1.1f, x),
                                          Mathf.InverseLerp(GravelTo, GravelTo - 1.4f, x));
                density *= .38f + .62f * Mathf.PerlinNoise(x * 1.83f, offset * 3.1f);
                if (random.NextDouble() > density) continue;
                var pos = WallPoint(x, RearWalkSurface(x, offset) + .005f, offset);
                float size = Variation(random, .009f, .029f);
                if (random.Next(16) == 0) size *= 1.5f;
                float angle = Variation(random, 0f, 6.28f);
                float narrow = size * Variation(random, .48f, .85f);
                var axis = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var side = Vector3.Cross(Vector3.up, axis);
                var crown = pos + Vector3.up * size * Variation(random, .27f, .55f) + axis * (size * .15f);
                for (int j = 0; j < edge.Length; j++)
                {
                    float a = j * Mathf.PI / 3f + Variation(random, -.12f, .12f);
                    edge[j] = pos + (axis * (size * Mathf.Cos(a)) + side * (narrow * Mathf.Sin(a)))
                        * Variation(random, .80f, 1.09f);
                }
                int color = random.Next(stones.Length);
                for (int j = 0; j < edge.Length; j++)
                    stones[color].Triangle(crown, edge[j], edge[(j + 1) % edge.Length], 1);
            }
            var tints = new[] { "#B9AE99", "#D0C5B1", "#AA987F" };
            for (int i = 0; i < stones.Length; i++)
            {
                string name = "Irodang rear gravel" + (i == 0 ? "" : " " + i);
                var material = Material(granite.shader, name, tints[i], bankGraniteGrain, .08f);
                var mesh = stones[i].Mesh();
                assets.Add(mesh);
                AddMesh(root, mesh, material, true);
            }
        }

        private static float RearWalkSurface(float x, float z)
        {
            for (int row = 0; row < 3; row++)
            {
                var a = PathPoint(x, row); var b = PathPoint(x, row + 1);
                float at = SurveyWallZ(x) + z;
                if (at <= b.z || row == 2)
                    return Mathf.Lerp(a.y, b.y, Mathf.InverseLerp(a.z, b.z, at));
            }
            return WalkY(x);
        }

        private Texture2D MakeIrodangEarth()
        {
            const int width = 768, height = 144;
            var pixels = new Color32[width * height];
            var random = new Random(80122);
            var loam = new Color(0.54f, .46f, .36f);
            var grit = new Color(.74f, .68f, .57f);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (x + .5f) / width, v = (y + .5f) / height;
                float patch = Mathf.PerlinNoise(3.71f + u * 17f, 6.3f + v * 3.7f);
                float fine = Mathf.PerlinNoise(u * 94f, v * 18f);
                float gritTone = Mathf.Clamp01(.37f * patch + .43f * fine + (float)random.NextDouble() * .35f);
                var tint = Color.Lerp(loam, grit, gritTone);
                float ends = Mathf.SmoothStep(0, 1, Mathf.Clamp01(u * 18f)) *
                    Mathf.SmoothStep(0, 1, Mathf.Clamp01((1f - u) * 15f));
                // Soil at the wall is darker, and thins unevenly towards the well-trodden yard.
                float edge = Mathf.Lerp(.28f, .96f, patch);
                float shade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.01f, edge, v));
                tint.a = ends * (.15f + shade * .61f + fine * .16f) *
                    (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.71f, 1f, v)));
                pixels[x + y * width] = tint;
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = "Irodang sand and earthen fines", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            assets.Add(texture);
            return texture;
        }
    }
}
