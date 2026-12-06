using System;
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

            var plantings = StreetGroup("Samil planted median and sidewalk gardens");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            broadleafBark = Material(lit, "Samil street tree bark", "#D7CFBD", config.StreetBark);
            broadleafBark.enableInstancing = true;
            var hedgeLeaves = LeafSpray(lit, config.StreetLeafSpray, "Evergreen hedge shoots", "#97A982");
            var hedgeInterior = Material(lit, "Evergreen hedge interior", "#E1E8DD", config.HedgeLeaves);
            var soil = Material(lit, "Street planting soil", "#4D4936");
            var hedges = new PlantMesh();
            var hedgeBodies = new PlantMesh();
            var random = new Random(276);
            // Follow the curb beside the gatehouse, keeping its narrow sidewalk clear.
            float GatehouseFront(float z) => Mathf.Clamp01(Mathf.Min(z - (gate.z - 31f), gate.z + 44f - z) / 3f);
            float EastHedge(float z) => EastCurb(z) + Mathf.Lerp(.88f, .42f, GatehouseFront(z));
            float WestHedge(float z) => WestCurb(z) - .95f;
            float CenterHedge(float z) => (TycoonSitePlan.MedianEdgeX(z, true) + TycoonSitePlan.MedianEdgeX(z, false)) * .5f;
            Hedge(CenterHedge, FirstIslandStart + 1.25f, FirstIslandEnd - 1.2f, true);
            Hedge(CenterHedge, SecondIslandStart + 1.3f, SecondIslandEnd - 1.3f, true);
            // The staff loading bay and the public gate have separate openings in the curbside planting.
            Hedge(EastHedge, -90f, -10.4f, false, true);
            Hedge(EastHedge, -3.3f, gate.z - 4.5f, false, true);
            Hedge(EastHedge, gate.z + 4.5f, 68f, false, true);
            Hedge(EastHedge, 96f, 101f, false, true);
            Hedge(WestHedge, -90f, 5f, false);
            Hedge(WestHedge, 24f, 68f, false);
            Hedge(WestHedge, 96f, 101f, false);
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
                new[] { -82f, -70.7f, -57.9f, -44f, -30f, -17.7f, -2.2f, 30.3f, 41.4f, 54.1f },
                new[] { -77.5f, -68.6f, -55.5f, -44f, -31.8f, -17.8f, 11f, 31.3f, 43.2f, 54.2f, 65.9f, 76f },
                new[] { -77.4f, -63.9f, -53f, -41.3f, -27.8f, -15.6f, -4.3f, 36.3f, 47.2f, 59.2f }
            };
            var treeVariation = new Random(156);
            for (int row = 0; row < rows.Length; row++)
            {
                bool median = row == 1;
                foreach (float z in rows[row])
                {
                    float x = row == 0 ? EastHedge(z) : median ? CenterHedge(z) : WestHedge(z);
                    int variant = treeVariation.Next(broadleafCrowns.Length);
                    float height = Variation(treeVariation, .93f, 1.14f) * (median ? .70f : 1f);
                    float spread = Variation(treeVariation, .87f, 1.09f) * (median ? .81f : 1f);
                    AddBoundaryTree(plantings, new Vector3(x, median ? .23f : .17f, z), variant,
                        Variation(treeVariation, 0f, 360f), height, spread, "Samil street tree");
                }
            }

            void Hedge(Func<float, float> centerX, float from, float to, bool median, bool gatehouseSide = false)
            {
                float HalfWidth(float z) => gatehouseSide ? Mathf.Lerp(.59f, .32f, GatehouseFront(z)) : (median ? .89f : .59f);
                float baseY = median ? .23f : .17f;
                RoadBand(SurfaceFor(soil), from, to, z => centerX(z) - HalfWidth(z), z => centerX(z) + HalfWidth(z),
                    baseY + .04f, baseY + .04f);
                var blocker = new Surface();
                RoadBand(blocker, from + .12f, to - .12f, z => centerX(z) - HalfWidth(z) * .86f,
                    z => centerX(z) + HalfWidth(z) * .86f, baseY + .68f, baseY + .68f, baseY);
                var collision = blocker.Mesh();
                collision.name = "Curved hedge collider";
                assets.Add(collision);
                plantings.gameObject.AddComponent<MeshCollider>().sharedMesh = collision;
                for (float z = from + .40f; z < to - .32f; z += .62f)
                {
                    float height = Variation(random, .62f, .82f);
                    float radius = HalfWidth(z) * Variation(random, .88f, 1.04f);
                    var center = new Vector3(centerX(z) + Variation(random, -.09f, .09f), baseY + .17f, z);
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
        private void AddBoundaryTree(Transform parent, Vector3 feet, int variant, float yaw,
            float heightScale, float spreadScale, string treeName = "Boundary broadleaf", bool solidTrunk = true)
        {
            if (broadleafCrowns[variant] == null) return;
            var tree = new GameObject(treeName).transform;
            tree.SetParent(parent, false);
            tree.localPosition = feet;
            tree.localRotation = Quaternion.Euler(0f, yaw, 0f);
            tree.localScale = new Vector3(spreadScale, heightScale, spreadScale);
            AddMesh(tree, broadleafTrunks[variant], broadleafBark, true);
            if (solidTrunk)
            {
                // The lower stem tapers from .34 to .225 m and leans towards the first fork.
                var trunk = tree.gameObject.AddComponent<CapsuleCollider>();
                trunk.center = new Vector3(.045f, 1.8f, -.03f);
                trunk.height = 3.6f;
                trunk.radius = .28f;
            }
            var crown = new GameObject(StreetCanopyName, typeof(MeshFilter), typeof(MeshRenderer));
            crown.transform.SetParent(tree, false);
            crown.GetComponent<MeshFilter>().sharedMesh = broadleafCrowns[variant];
            crown.GetComponent<MeshRenderer>().sharedMaterial = streetLeaves[variant];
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

        private void BuildEntranceCourt(TycoonOperationConfig config)
        {
            var court = Group("Western entrance courtyard");
            var ground = GameObject.Find("Heritage Ground");
            var groundRenderer = ground != null ? ground.GetComponent<MeshRenderer>() : null;
            var sand = groundRenderer != null ? groundRenderer.sharedMaterial :
                Material(granite.shader, "Entrance courtyard earth", "#E1D2B6", config.CourtyardSand);
            var floor = new Surface();
            // The old courtyard cube ends at Z=25. Join it below the flower-wall walk,
            // and reach just under the raised sidewalk at the western entrance.
            floor.Face(new Vector3(-46.8f, -.01f, 24.9f), new Vector3(-46.8f, -.01f, 55.35f) + TycoonSitePlan.MapOffset,
                new Vector3(51.4f, -.01f, 55.35f) + TycoonSitePlan.MapOffset, new Vector3(51.4f, -.01f, 24.9f), 1);
            var mesh = AddTerrainSurface(court, "Entrance courtyard sand", floor, sand, isSoil: true);
            if (groundRenderer != null) MatchCourtyardProjection(court, mesh, ground.GetComponent<MeshFilter>());

            BuildGatehouse(config);
        }

        // The return walls join the original estate at these two world-space points.
        private static readonly Vector3 SouthWallJoin = new(-46.6f, 0f, 10.96f);
        private static readonly Vector3 NorthWallJoin = new(51f, 0f, 23.3f);

        private static float FrontWallZ(float alongGate) => TycoonSitePlan.AuthoredGateCenter.z + GatehouseFacade +
            Mathf.Clamp(alongGate, GatehouseSouth, GatehouseNorth) * Mathf.Tan(-GatehouseYaw * Mathf.Deg2Rad);

        internal static bool IsInsideCourtyard(Bounds footprint)
        {
            var min = footprint.min;
            var max = footprint.max;
            return Inside(min.x, min.z) && Inside(max.x, min.z) && Inside(min.x, max.z) && Inside(max.x, max.z);

            static bool Inside(float x, float z)
            {
                var offset = TycoonSitePlan.MapOffset;
                float southT = Mathf.InverseLerp(SouthWallJoin.z, FrontWallZ(GatehouseSouth) + offset.z, z);
                float northT = Mathf.InverseLerp(NorthWallJoin.z, FrontWallZ(GatehouseNorth) + offset.z, z);
                float southX = SouthWallJoin.x + offset.x * southT;
                float northX = z <= NorthWallJoin.z ? SurveyEndX : NorthWallJoin.x + offset.x * northT;
                return x >= southX && x <= northX && z >= SurveyWallZ(x) &&
                    z <= FrontWallZ(x - TycoonSitePlan.GateCenter.x) + offset.z;
            }
        }

        private void BuildWallWalk(TycoonOperationConfig config)
        {
            var wall = SurveyGroup("Palace approach wall and tiled eaves");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var timber = Material(lit, "Palace wall timber", "#514033", config.StreetBark);
            var mortar = Material(lit, "Palace wall mortar", "#A6A49E");
            var stone = Material(lit, "Dressed grey wall blocks", "#BDBFC1", config.FacadeGranite);
            var clay = Material(lit, "Tiled stone wall - dark fired giwa", "#4E5355");
            var ridge = Material(lit, "Tiled stone wall - half-round caps", "#696C6A");
            var entrance = TycoonSitePlan.AuthoredGateCenter;
            float southCap = entrance.x + GatehouseSouth + .63f;
            float northCap = entrance.x + GatehouseNorth - .63f;
            float southFace = FrontWallZ(GatehouseSouth);
            float northFace = FrontWallZ(GatehouseNorth);
            var southCorner = new Vector3(SouthWallJoin.x, 0f, southFace);
            var northCorner = new Vector3(NorthWallJoin.x, 0f, northFace);
            WallRun(southCorner, new Vector3(southCap, 0f, southFace));
            WallRun(new Vector3(northCap, 0f, northFace), northCorner);
            // These two ends join the original estate walls, which stay in the original world frame.
            // The return beside Noandang meets an unscaled estate tile sunk 1 cm into the sand.
            float innerRidge = config.CourtyardWallTile != null ? config.CourtyardWallTile.bounds.max.y - .01f : 1.47f;
            WallRun(SouthWallJoin - TycoonSitePlan.MapOffset, southCorner, innerRidge);
            WallRun(NorthWallJoin - TycoonSitePlan.MapOffset, northCorner);

            void WallRun(Vector3 start, Vector3 end, float? targetRidge = null)
            {
                var segment = GroupUnder(wall, "Frontage wall section");
                segment.localPosition = start;
                segment.localRotation = Quaternion.LookRotation(end - start);
                const float ridgeHeight = 3.01f;
                if (targetRidge.HasValue)
                    segment.localScale = new Vector3(1f, targetRidge.Value / ridgeHeight, 1f);
                float length = Vector3.Distance(start, end);
                void Block(Material material, float along, float across, float bottom, float span, float depth,
                    float height, bool solid = false)
                {
                    Box(material, across, bottom, along, depth, height, span, solid ? segment : null);
                }
                Vector3 Eave(float along, float across, float y) =>
                    new Vector3(across, y, along);

                Block(mortar, length * .5f, 0f, .13f, length, .34f, 1.68f, !targetRidge.HasValue);
                if (targetRidge.HasValue)
                {
                    var stop = segment.gameObject.AddComponent<BoxCollider>();
                    stop.center = new Vector3(0f, ridgeHeight * .5f, length * .5f);
                    stop.size = new Vector3(.38f, ridgeHeight, length);
                }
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
                var soffit = SurfaceFor(timber);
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
                    var down = Vector3.down * .06f;
                    soffit.FaceToward(Vector3.down, a + down, b + down, c + down, d + down, 1);
                    roof.FaceToward(Vector3.right * side, c, d, d + down, c + down, 0);
                    roof.FaceToward(Vector3.back, a, d, d + down, a + down, 2);
                    roof.FaceToward(Vector3.forward, b, c, c + down, b + down, 2);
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
                        cap.FaceToward(Vector3.down, topA, topC, lowC, lowA, 1);
                        if (side > 0) cap.Triangle(lowA, lowB, lowC, 0);
                        else cap.Triangle(lowC, lowB, lowA, 0);
                    }
                }
                Block(ridge, length * .5f, 0f, 2.91f, length + .08f, .15f, .10f);
                Flush(segment);
            }
        }
    }
}
