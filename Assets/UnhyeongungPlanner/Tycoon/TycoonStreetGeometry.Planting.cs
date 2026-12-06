using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        internal const string StreetCanopyName = "Street broadleaf crown";
        internal const string StreetLeafMaterialName = "Samil deciduous leaves";
        private readonly Material[] streetLeaves = new Material[3];
        private readonly Mesh[] broadleafTrunks = new Mesh[3];
        private readonly Mesh[] broadleafCrowns = new Mesh[3];
        private Material broadleafBark;

        private void BuildStreetPlanting(TycoonOperationConfig config)
        {
            BuildWallWalk(config);
            if (config.StreetLeafSpray == null) return;

            var plantings = Group("Samil planted median and sidewalk gardens");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            broadleafBark = Material(lit, "Samil street tree bark", "#D7CFBD", config.StreetBark);
            broadleafBark.enableInstancing = true;
            var hedgeLeaves = LeafSpray(lit, config.StreetLeafSpray, "Evergreen hedge shoots", "#97A982");
            var hedgeInterior = Material(lit, "Evergreen hedge interior", "#E1E8DD", config.HedgeLeaves);
            var soil = Material(lit, "Street planting soil", "#4D4936");
            var hedges = new PlantMesh();
            var hedgeBodies = new PlantMesh();
            var random = new Random(276);
            foreach (float x in new[] { -60f, -49.12f, -70.95f })
            {
                bool median = x == -60f;
                Hedge(x, -90f, 5f, median);
                Hedge(x, 24f, 68f, median);
                if (!median) Hedge(x, 96f, 103f, false);
            }
            Flush(plantings);
            var hedgeMesh = hedges.Create("Clipped hedge shoots");
            assets.Add(hedgeMesh);
            AddMesh(plantings, hedgeMesh, hedgeLeaves, true);
            var evergreenMesh = hedgeBodies.Create("Rounded evergreen crowns");
            assets.Add(evergreenMesh);
            AddMesh(plantings, evergreenMesh, hedgeInterior, true);

            for (int i = 0; i < broadleafCrowns.Length; i++)
            {
                streetLeaves[i] = LeafSpray(lit, config.StreetLeafSpray, StreetLeafMaterialName, "#FFFFFF");
                BuildBroadleaf(new Random(381 + i * 157), out broadleafTrunks[i], out broadleafCrowns[i]);
                assets.Add(broadleafTrunks[i]);
                assets.Add(broadleafCrowns[i]);
            }
            SetStreetSeason(TycoonDayConditions.Season.Autumn);

            // Fixed planting bays preserve the entrance view, traffic turning gap and northern crossing.
            float[][] rows =
            {
                new[] { -82f, -70.7f, -57.9f, -44f, -30f, -17.7f, -5f, 30.3f, 41.4f, 54.1f },
                new[] { -79.7f, -68.6f, -55.5f, -44f, -31.8f, -17.8f, -5.8f, 31.3f, 43.2f, 54.2f, 65.9f },
                new[] { -77.4f, -63.9f, -53f, -41.3f, -27.8f, -15.6f, -4.3f, 36.3f, 47.2f, 59.2f }
            };
            var treeVariation = new Random(156);
            for (int row = 0; row < rows.Length; row++)
            {
                bool median = row == 1;
                float x = row == 0 ? -49.12f : median ? -60f : -70.95f;
                foreach (float z in rows[row])
                {
                    int variant = treeVariation.Next(broadleafCrowns.Length);
                    float height = Variation(treeVariation, .93f, 1.14f) * (median ? .70f : 1f);
                    float spread = Variation(treeVariation, .87f, 1.09f) * (median ? .81f : 1f);
                    var tree = AddBoundaryTree(plantings, new Vector3(x, median ? .23f : .17f, z), variant,
                        Variation(treeVariation, 0f, 360f), height, spread, "Samil street tree");
                    var trunk = tree.gameObject.AddComponent<CapsuleCollider>();
                    trunk.center = Vector3.up * 1.8f;
                    trunk.height = 3.6f;
                    trunk.radius = .26f;
                }
            }

            void Hedge(float x, float from, float to, bool median)
            {
                float halfWidth = median ? .89f : .59f;
                float baseY = median ? .23f : .17f;
                Box(soil, x, baseY, (from + to) * .5f, 2f * halfWidth, .04f, to - from);
                var collider = plantings.gameObject.AddComponent<BoxCollider>();
                collider.center = new Vector3(x, baseY + .34f, (from + to) * .5f);
                collider.size = new Vector3(halfWidth * 1.72f, .68f, to - from - .24f);
                for (float z = from + .40f; z < to - .32f; z += .62f)
                {
                    float height = Variation(random, .62f, .82f);
                    float radius = halfWidth * Variation(random, .88f, 1.04f);
                    var center = new Vector3(x + Variation(random, -.09f, .09f), baseY + .17f, z);
                    hedgeBodies.Shrub(center, radius, height - .17f, Variation(random, .52f, .72f), random);
                    for (int shoot = 0; shoot < 15; shoot++)
                    {
                        float angle = Variation(random, 0f, Mathf.PI * 2f);
                        float latitude = Variation(random, .02f, 1.43f);
                        var outwards = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                        var start = center + Vector3.Scale(outwards, new Vector3(radius, 0f, .56f)) *
                            Mathf.Cos(latitude) * .93f + Vector3.up * ((height - .17f) * Mathf.Sin(latitude) - .07f);
                        var direction = Vector3.up * Variation(random, .15f, .28f) + outwards * .13f;
                        hedges.Spray(start, direction, Variation(random, .24f, .37f), angle + 1.52f);
                    }
                }
            }
        }

        // The street and the neighbouring gardens share the meshes and seasonal leaf materials.
        private Transform AddBoundaryTree(Transform parent, Vector3 feet, int variant, float yaw,
            float heightScale, float spreadScale, string treeName = "Boundary broadleaf")
        {
            if (broadleafCrowns[variant] == null) return null;
            var tree = new GameObject(treeName).transform;
            tree.SetParent(parent, false);
            tree.localPosition = feet;
            tree.localRotation = Quaternion.Euler(0f, yaw, 0f);
            tree.localScale = new Vector3(spreadScale, heightScale, spreadScale);
            AddMesh(tree, broadleafTrunks[variant], broadleafBark, true);
            var crown = new GameObject(StreetCanopyName, typeof(MeshFilter), typeof(MeshRenderer));
            crown.transform.SetParent(tree, false);
            crown.GetComponent<MeshFilter>().sharedMesh = broadleafCrowns[variant];
            crown.GetComponent<MeshRenderer>().sharedMaterial = streetLeaves[variant];
            return tree;
        }

        private Material LeafSpray(Shader lit, Texture2D texture, string label, string tint)
        {
            var material = Material(lit, label, tint, texture, .08f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", .35f);
            material.SetFloat("_AlphaToMask", 1f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.doubleSidedGI = true;
            material.enableInstancing = true;
            return material;
        }

        public void SetStreetSeason(TycoonDayConditions.Season season)
        {
            SetGardenShrubSeason(season);
            for (int i = 0; i < streetLeaves.Length; ++i)
            {
                if (streetLeaves[i] == null) continue;
                var tint = season switch
                {
                    TycoonDayConditions.Season.Spring => new Color(.79f, .98f, .64f),
                    TycoonDayConditions.Season.Summer => new Color(.61f, .86f, .60f),
                    _ => Color.Lerp(new Color(.81f, .95f, .79f), new Color(1f, .81f, .55f), i * .5f)
                };
                streetLeaves[i].SetColor("_BaseColor", tint);
            }
        }

        private static void BuildBroadleaf(Random random, out Mesh trunkMesh, out Mesh crownMesh)
        {
            var wood = new PlantMesh();
            var foliage = new PlantMesh();
            Vector3 fork = new Vector3(.09f, 3.05f, -.06f);
            Vector3 leader = new Vector3(-.12f, 5.85f, .16f);
            wood.Limb(Vector3.zero, fork, .34f, .225f);
            wood.Limb(fork, leader, .23f, .11f);
            wood.Limb(leader, new Vector3(.12f, 8.7f, -.15f), .12f, .026f);

            for (int i = 0; i < 11; i++)
            {
                float level = i / 10f;
                float angle = i * 2.40f + Variation(random, -.18f, .18f);
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var sideways = new Vector3(-radial.z, 0f, radial.x);
                var origin = Vector3.Lerp(fork, leader + Vector3.up * 1.5f, level);
                float reach = Mathf.Lerp(2.5f, 1.15f, level) * Variation(random, .87f, 1.16f);
                var joint = origin + radial * reach * .57f + Vector3.up * Variation(random, .74f, 1.22f);
                wood.Limb(origin, joint, Mathf.Lerp(.17f, .08f, level), .074f);
                for (int j = -1; j <= 1; j++)
                {
                    var tip = joint + radial * reach * .51f + sideways * (j * .81f) + Vector3.up * Variation(random, .81f, 1.54f);
                    wood.Limb(joint, tip, .08f, .023f);
                    // Small interior and hanging shoots soften the forked silhouette between the larger boughs.
                    var interior = Vector3.Lerp(joint, tip, .62f);
                    foliage.Spray(interior, radial * .93f + Vector3.up * 1.20f, 1.62f, angle + 1.1f);
                    foliage.Spray(tip, radial * 1.16f - Vector3.up * .62f + sideways * j * .31f, 1.43f, angle + 1.7f);
                    for (int k = -1; k <= 1; k++)
                    {
                        var twig = radial * Variation(random, .49f, 1.09f) + sideways * (k * .73f)
                                   + Vector3.up * Variation(random, .56f, 1.18f);
                        wood.Limb(tip, tip + twig, .030f, .009f);
                        var head = tip + twig * .36f;
                        foliage.Spray(head, twig * 1.43f, Variation(random, 1.69f, 2.18f), Variation(random, 0f, 6.28f));
                        foliage.Spray(head, Vector3.up * 1.44f + radial * .76f - sideways * (k * .42f), 1.72f, angle + k + 1.53f);
                    }
                }
            }
            trunkMesh = wood.Create("Forked broadleaf branches");
            crownMesh = foliage.Create("Broadleaf sprays");
        }

        private sealed class PlantMesh
        {
            private readonly List<Vector3> points = new();
            private readonly List<Vector3> normals = new();
            private readonly List<Vector2> uv = new();
            private readonly List<int> triangles = new();

            public void Shrub(Vector3 center, float width, float height, float length, Random random)
            {
                // Overlapping pruned shrubs retain a rounded, solid inner silhouette below their leaf tips.
                const int sides = 8, bands = 4;
                int start = points.Count;
                float rotation = Variation(random, 0f, Mathf.PI);
                float textureOffset = Variation(random, -.1f, .1f);
                for (int band = 0; band <= bands; band++)
                {
                    float latitude = Mathf.Lerp(-.50f, 1.55f, band / (float)bands);
                    for (int side = 0; side <= sides; side++)
                    {
                        float around = side * Mathf.PI * 2f / sides + rotation;
                        var n = new Vector3(Mathf.Cos(around) * Mathf.Cos(latitude), Mathf.Sin(latitude),
                            Mathf.Sin(around) * Mathf.Cos(latitude));
                        float lobe = 1f + Mathf.Sin(around * 3f + band * .33f) * .075f;
                        var point = center + Vector3.Scale(n, new Vector3(width * lobe, height, length * lobe));
                        var coord = new Vector2(textureOffset + 2f * side / sides, band / (float)bands);
                        Vertex(point, n, coord);
                        if (side < sides && band < bands)
                        {
                            int first = start + band * (sides + 1) + side;
                            Quad(first, first + sides + 1, first + sides + 2, first + 1);
                        }
                    }
                }
            }

            public void Limb(Vector3 from, Vector3 to, float radius, float tipRadius)
            {
                var axis = (to - from).normalized;
                var tangent = Vector3.Cross(axis, Vector3.forward).normalized;
                var bitangent = Vector3.Cross(axis, tangent);
                int start = points.Count;
                const int sides = 7;
                for (int i = 0; i <= sides; i++)
                {
                    float fraction = (float)i / sides;
                    float angle = fraction * Mathf.PI * 2f;
                    var n = tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle);
                    Vertex(from + n * radius, n, new Vector2(fraction, from.y * .40f));
                    Vertex(to + n * tipRadius, n, new Vector2(fraction, to.y * .40f));
                    if (i < sides) Quad(start + i * 2, start + i * 2 + 2, start + i * 2 + 3, start + i * 2 + 1);
                }
            }

            public void Spray(Vector3 from, Vector3 direction, float width, float azimuth)
            {
                var right = Vector3.ProjectOnPlane(new Vector3(Mathf.Cos(azimuth), 0f, Mathf.Sin(azimuth)), direction.normalized);
                right = right.normalized * width * .5f;
                var normal = (Vector3.up + new Vector3(direction.x, 0f, direction.z) * .3f).normalized;
                int first = points.Count;
                Vertex(from - right, normal, Vector2.zero);
                Vertex(from + right, normal, Vector2.right);
                Vertex(from + direction + right, normal, Vector2.one);
                Vertex(from + direction - right, normal, Vector2.up);
                Quad(first, first + 1, first + 2, first + 3);
            }

            private void Vertex(Vector3 point, Vector3 normal, Vector2 texcoord)
            {
                points.Add(point);
                normals.Add(normal);
                uv.Add(texcoord);
            }

            private void Quad(int a, int b, int c, int d)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(a); triangles.Add(c); triangles.Add(d);
            }

            public Mesh Create(string name)
            {
                var mesh = new Mesh { name = name };
                if (points.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                return mesh;
            }
        }

        private void BuildWallWalk(TycoonOperationConfig config)
        {
            var wall = Group("Palace approach wall and tiled eaves");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var timber = Material(lit, "Palace wall timber", "#514033", config.StreetBark);
            var mortar = Material(lit, "Palace wall mortar", "#A6A49E");
            var stone = Material(lit, "Dressed grey wall blocks", "#BDBFC1", config.FacadeGranite);
            var clay = Material(lit, "Tiled stone wall - dark fired giwa", "#4E5355");
            var ridge = Material(lit, "Tiled stone wall - half-round caps", "#696C6A");
            WallRun(-41.85f, 23.05f, 33.3f, false);
            WallRun(-41.85f, 23.05f, 19.0f, true);
            Flush(wall);

            void WallRun(float x, float z, float length, bool alongX)
            {
                void Block(Material material, float along, float across, float bottom, float span, float depth,
                    float height, bool solid = false)
                {
                    float cx = x + (alongX ? along : across);
                    float cz = z + (alongX ? -across : along);
                    Box(material, cx, bottom, cz, alongX ? span : depth, height, alongX ? depth : span,
                        solid ? wall : null);
                }
                Vector3 Eave(float along, float across, float y) =>
                    new Vector3(x + (alongX ? along : across), y, z + (alongX ? -across : along));

                Block(mortar, length * .5f, 0f, .13f, length, .34f, 1.68f, true);
                for (int course = 0; course < 6; course++)
                {
                    for (float along = (course % 2 == 0 ? 0f : -.32f); along < length; along += .64f)
                    {
                        float left = Mathf.Max(along, 0f), right = Mathf.Min(along + .64f, length);
                        if (right - left < .04f) continue;
                        Block(stone, (left + right) / 2f, 0f, .17f + course * .246f,
                            right - left - .025f, .38f, .221f);
                    }
                }
                Block(timber, length * .5f, 0f, 1.78f, length, .39f, .11f);
                Block(timber, length * .5f, 0f, 2.48f, length, .40f, .15f);
                for (float along = .13f; along < length; along += .235f)
                    Block(timber, along, 0f, 1.89f, .068f, .096f, .59f);
                for (float along = .12f; along < length - .02f; along += 2.78f)
                    Block(timber, along, 0f, .17f, .16f, .42f, 2.36f);
                Block(timber, length * .5f, 0f, 2.58f, length + .14f, 1.04f, .10f);
                var roof = SurfaceFor(clay);
                var cap = SurfaceFor(ridge);
                for (int side = -1; side <= 1; side += 2)
                {
                    float lip = side * .61f;
                    var a = Eave(0f, 0f, 2.94f);
                    var b = Eave(length, 0f, 2.94f);
                    var c = Eave(length, lip, 2.66f);
                    var d = Eave(0f, lip, 2.66f);
                    if (side > 0) roof.Face(a, b, c, d, 1);
                    else roof.Face(d, c, b, a, 1);
                    for (float at = .105f; at < length; at += .225f)
                    {
                        var topA = Eave(at - .041f, 0f, 2.946f);
                        var topB = Eave(at, 0f, 2.977f);
                        var topC = Eave(at + .041f, 0f, 2.946f);
                        var lowA = Eave(at - .041f, lip * 1.07f, 2.650f);
                        var lowB = Eave(at, lip * 1.07f, 2.691f);
                        var lowC = Eave(at + .041f, lip * 1.07f, 2.650f);
                        if (side > 0)
                        {
                            cap.Face(topA, topB, lowB, lowA, 1);
                            cap.Face(topB, topC, lowC, lowB, 1);
                        }
                        else
                        {
                            cap.Face(lowA, lowB, topB, topA, 1);
                            cap.Face(lowB, lowC, topC, topB, 1);
                        }
                    }
                }
                Block(ridge, length * .5f, 0f, 2.91f, length + .08f, .15f, .10f);
            }
        }
    }
}
