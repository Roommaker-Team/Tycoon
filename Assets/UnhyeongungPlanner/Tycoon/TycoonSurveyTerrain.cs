using Unhyeongung.Placement;
using UnityEngine;
using Random = System.Random;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        // Relative levels follow field photographs 8012–8017 of the lower walk,
        // dressed granite retaining course, planted bank and upper garden.
        internal const float SurveyStartX = -9.14853f;
        internal const float SurveyEndX = 52.15f;
        private const float BankJoinZ = -29f;
        private static readonly float[] YangwanSeamX = { 4f, 9f, 14f, 21f, 27f, 32f, 37f };

        internal static float SurveyWallZ(float x)
        {
            float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 28f, x));
            return Mathf.Lerp(-21.35f, -11.82f, turn);
        }

        private static float WalkY(float x) =>
            .036f + .054f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(12f, 34f, x));

        // A short inclined cap joins the high cheek near Irodang to the low continuous wall.
        private static float WallTop(float x) =>
            WalkY(x) + 1.13f + 1.04f * Mathf.InverseLerp(33.4f, 35.0f, x);

        internal static float SurveyCrestZ(float x) =>
            SurveyWallZ(x) - 4.15f - .45f * Mathf.Sin(x * .18f);

        internal static float SurveyBankY(float x, float z)
        {
            float lip = SurveyWallZ(x) - .43f;
            float crest = SurveyCrestZ(x);
            float toeHeight = WallTop(x) - .075f;
            float crestHeight = toeHeight + 1.62f + .33f * Mathf.Sin(x * .176f);
            if (z >= crest)
            {
                float t = Mathf.InverseLerp(lip, crest, z);
                // Keep some variation across the bank, tapering it out at both surveyed edges.
                return Mathf.Lerp(toeHeight, crestHeight, t) +
                       .22f * Mathf.Sin(t * Mathf.PI) * (Mathf.PerlinNoise(x * .32f, z * .47f) - .5f);
            }
            // Meet the existing Yangwan garden footprint at its mesh's -29 m row.
            float seam = 0f;
            for (int i = 1; i < YangwanSeamX.Length; ++i)
            {
                float a = YangwanSeamX[i - 1], b = YangwanSeamX[i];
                if (x < a || x > b) continue;
                float Height(float sample) => .018f + 1.45f * Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(17f, 5f, Mathf.Abs(sample - 20f)));
                seam = Mathf.Lerp(Height(a), Height(b), Mathf.InverseLerp(a, b, x));
                break;
            }
            return Mathf.Lerp(crestHeight, seam, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(crest, BankJoinZ, z)));
        }

        private void BuildSurveyTerrain(TycoonOperationConfig config)
        {
            var garden = Group("Surveyed palace garden terrace");
            var weathered = BankGranite(config, "Retaining wall recessed joints", "#CFCEC4");
            var dryBank = Material(granite.shader, "Garden soil and dry turf", "#FFFFFF", SurveyTurf(), .04f);
            if (config.CourtyardDirt != null)
            {
                dryBank.SetTexture("_DetailAlbedoMap", config.CourtyardDirt);
                dryBank.SetFloat("_DetailAlbedoMapScale", .17f);
                dryBank.EnableKeyword("_DETAIL_SCALED");
            }
            var courtyard = GameObject.Find("Heritage Ground");
            var courtyardRenderer = courtyard != null ? courtyard.GetComponent<MeshRenderer>() : null;
            var walkMaterial = courtyardRenderer != null && courtyardRenderer.sharedMaterial != null
                ? courtyardRenderer.sharedMaterial
                : Material(granite.shader, "Packed rear walk", "#FAF5EB", config.CourtyardSand, .06f);
            var walk = new Surface();
            var core = new Surface();
            var bank = new Surface();
            const int stations = 128;
            for (int i = 0; i < stations; ++i)
            {
                float a = Mathf.Lerp(SurveyStartX, SurveyEndX, (float)i / stations);
                float b = Mathf.Lerp(SurveyStartX, SurveyEndX, (float)(i + 1) / stations);
                core.Face(WallPoint(a, -.07f), WallPoint(b, -.07f), WallPoint(b, WallTop(b)), WallPoint(a, WallTop(a)), 2);
                core.Face(WallPoint(a, WallTop(a)), WallPoint(b, WallTop(b)),
                    WallPoint(b, WallTop(b), -.46f), WallPoint(a, WallTop(a), -.46f), 1);
                for (int row = 0; row < 12; ++row)
                    bank.Face(BankPoint(a, row), BankPoint(b, row), BankPoint(b, row + 1), BankPoint(a, row + 1), 1);
                for (int row = 0; row < 3; ++row)
                    walk.Face(PathPoint(a, row), PathPoint(a, row + 1), PathPoint(b, row + 1), PathPoint(b, row), 1);
            }

            // Close the end cuts at both junctions with the older boundary.
            foreach (float x in new[] { SurveyStartX, SurveyEndX })
            {
                for (int row = 0; row < 12; ++row)
                {
                    var a = BankPoint(x, row);
                    var b = BankPoint(x, row + 1);
                    var c = new Vector3(b.x, -.08f, b.z);
                    var d = new Vector3(a.x, -.08f, a.z);
                    if (x == SurveyStartX) bank.Face(a, b, c, d, 0);
                    else bank.Face(a, d, c, b, 0);
                }
            }
            AddTerrainSurface(garden, RetainingWallColliderName, core, weathered);
            AddTerrainSurface(garden, "Raised garden bank", bank, dryBank);
            var walkMesh = AddTerrainSurface(garden, "Lower rear walk", walk, walkMaterial, isSoil: true);
            if (courtyardRenderer != null)
                MatchCourtyardProjection(garden, walkMesh, courtyard.GetComponent<MeshFilter>());

            FaceSurveyWall(config);
            PlantSurveyBank();
            Flush(garden);
            DressIrodangWalk(garden, config);
            PlantIrodangGrove(garden, config);
            // Place the root flares on the reconstructed bank, above the paved passage.
            const float iroTree = 41.65f, endTree = 47.8f;
            float iroZ = SurveyCrestZ(iroTree) - 1.75f;
            float endZ = SurveyCrestZ(endTree) + 2.12f;
            AddBoundaryTree(garden, new Vector3(iroTree, SurveyBankY(iroTree, iroZ), iroZ), 2, 31f, .92f, .76f);
            AddBoundaryTree(garden, new Vector3(endTree, SurveyBankY(endTree, endZ), endZ), 0, 143f, .81f, .88f);
        }

        private static Vector3 WallPoint(float x, float y, float offset = 0f) =>
            new Vector3(x, y, SurveyWallZ(x) + offset);

        private static Vector3 BankPoint(float x, int row)
        {
            float crest = SurveyCrestZ(x);
            float z = row <= 6 ? Mathf.Lerp(SurveyWallZ(x) - .43f, crest, row / 6f) :
                Mathf.Lerp(crest, BankJoinZ, (row - 6f) / 6f);
            return new Vector3(x, SurveyBankY(x, z), z);
        }

        private static Vector3 PathPoint(float x, int row)
        {
            // Shallow drainage fall against the wall, a compacted centre and a feathered courtyard edge.
            float width = Mathf.Lerp(3.05f, 3.5f, Mathf.InverseLerp(18f, 28f, x));
            return row switch
            {
                0 => WallPoint(x, WalkY(x), -.012f),
                1 => WallPoint(x, WalkY(x) - .020f, .17f),
                2 => WallPoint(x, WalkY(x) + .014f, width - .65f),
                _ => WallPoint(x, .006f, width)
            };
        }

        private Mesh AddTerrainSurface(Transform parent, string name, Surface surface, Material material, bool isSoil = false)
        {
            var mesh = surface.Mesh();
            mesh.name = name;
            if (material.IsKeywordEnabled("_DETAIL_SCALED")) mesh.RecalculateTangents();
            assets.Add(mesh);
            AddMesh(parent, mesh, material, true, name);
            var piece = parent.Find(name).gameObject;
            piece.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (isSoil)
            {
                var support = piece.AddComponent<PlacementSurface>();
                support.IsSoil = true;
                support.AcceptPlacement = false;
            }
            return mesh;
        }

        private static void MatchCourtyardProjection(Transform walkRoot, Mesh walk, MeshFilter courtyard)
        {
            // The courtyard is a scaled unit cube. Project its top-face UVs onto the walk so that
            // grains cross the low edge with the same orientation, scale and phase on both meshes.
            if (courtyard == null || courtyard.sharedMesh == null || !courtyard.sharedMesh.isReadable) return;
            var ground = courtyard.sharedMesh;
            var corners = ground.vertices;
            var normals = ground.normals;
            var uv = ground.uv;
            if (normals.Length != corners.Length || uv.Length != corners.Length) return;
            int origin = -1, right = -1, forward = -1;
            for (int i = 0; i < corners.Length; ++i)
            {
                if (normals[i].y < .99f) continue;
                if (corners[i].x < 0 && corners[i].z < 0) origin = i;
                else if (corners[i].x > 0 && corners[i].z < 0) right = i;
                else if (corners[i].x < 0 && corners[i].z > 0) forward = i;
            }
            if (origin < 0 || right < 0 || forward < 0) return;
            var worldToGround = courtyard.transform.worldToLocalMatrix * walkRoot.localToWorldMatrix;
            var path = walk.vertices;
            var projected = new Vector2[path.Length];
            for (int i = 0; i < path.Length; ++i)
            {
                var point = worldToGround.MultiplyPoint3x4(path[i]) - corners[origin];
                projected[i] = uv[origin] + (uv[right] - uv[origin]) * point.x +
                               (uv[forward] - uv[origin]) * point.z;
            }
            walk.uv = projected;
        }

        private Texture2D bankGraniteGrain;

        // Weathered pale feldspar, grey quartz and the occasional darker mica flake from photo 8012.
        // Keep the markings in the stone colour so they also read on the shaded, north-facing wall.
        private Material BankGranite(TycoonOperationConfig config, string name, string tint)
        {
            if (bankGraniteGrain == null) bankGraniteGrain = MakeBankGraniteGrain();
            var stone = Material(granite.shader, name, tint, bankGraniteGrain, .07f, config.FacadeGraniteNormal);
            stone.SetTextureScale("_BaseMap", new Vector2(4.1f, 4.1f));
            stone.SetFloat("_BumpScale", .30f);
            if (config.FacadeGranite != null)
            {
                stone.SetTexture("_DetailAlbedoMap", config.FacadeGranite);
                stone.SetTextureScale("_DetailAlbedoMap", new Vector2(1.4f, 1.4f));
                stone.SetFloat("_DetailAlbedoMapScale", .24f);
                stone.EnableKeyword("_DETAIL_SCALED");
            }
            return stone;
        }

        private Texture2D MakeBankGraniteGrain()
        {
            const int width = 256;
            var random = new Random(80125);
            var pixels = new Color32[width * width];
            for (int i = 0; i < pixels.Length; i++)
            {
                int value = random.Next(222, 256);
                pixels[i] = new Color32((byte)value, (byte)(value - 1), (byte)(value - 4), 255);
            }
            // Sub-centimetre, broken mineral grains. A wrapped neighbourhood prevents seams between stones.
            for (int i = 0; i < 5800; i++)
            {
                int cx = random.Next(width), cy = random.Next(width);
                int mineral = random.Next(100);
                var pigment = mineral < 9 ? new Color32(101, 105, 102, 255) :
                    mineral < 39 ? new Color32(164, 169, 166, 255) :
                    mineral < 62 ? new Color32(205, 192, 177, 255) : new Color32(255, 254, 245, 255);
                float angle = Variation(random, 0f, Mathf.PI);
                var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float length = Variation(random, .8f, mineral < 12 ? 2.1f : 3.3f);
                float breadth = length * Variation(random, .37f, .78f);
                int radius = Mathf.CeilToInt(length);
                for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                {
                    float along = (x * axis.x + y * axis.y) / length;
                    float across = (y * axis.x - x * axis.y) / breadth;
                    float coverage = Mathf.Clamp01((1.12f - Mathf.Abs(along) - Mathf.Abs(across) * .86f) * 1.8f);
                    if (coverage == 0f) continue;
                    int p = ((cy + y + width) % width) * width + (cx + x + width) % width;
                    pixels[p] = Color32.Lerp(pixels[p], pigment, coverage);
                }
            }
            var texture = new Texture2D(width, width, TextureFormat.RGBA32, true)
            {
                name = "Irodang mineral grain", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, anisoLevel = 6
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            assets.Add(texture);
            return texture;
        }

        private void FaceSurveyWall(TycoonOperationConfig config)
        {
            var tints = new[] { "#F6F4EC", "#EBE9E0", "#FDFBF3", "#E7EAE6", "#F3EFE3" };
            var stone = new Surface[tints.Length];
            for (int i = 0; i < tints.Length; i++)
                stone[i] = SurfaceFor(BankGranite(config, "Irodang pale granite " + i, tints[i]));
            var coping = SurfaceFor(BankGranite(config, "Overhanging granite coping", "#F4F3E8"));
            var random = new Random(8012);

            // Masons run long shallow stones across several short blocks and occasionally place a deeper
            // bond stone through two courses. The split between courses changes at those bonded joints.
            var levels = new[] { -.045f, .68f, 1.44f, 2.31f };
            for (int pair = 0; pair < levels.Length - 1; pair++)
            {
                float x = SurveyStartX;
                while (x < SurveyEndX - .015f)
                {
                    float end = Mathf.Min(x + Variation(random, 2.5f, 4.6f), SurveyEndX);
                    float divide = Mathf.Lerp(levels[pair], levels[pair + 1], Variation(random, .38f, .58f));
                    if (end - x > 2.5f && random.Next(5) == 0)
                    {
                        float bondEnd = x + Variation(random, .53f, .86f);
                        Ashlar(x, bondEnd, levels[pair], levels[pair + 1]);
                        x = bondEnd;
                    }
                    Course(x, end, levels[pair], divide);
                    Course(x, end, divide, levels[pair + 1]);
                    x = end;
                }
            }
            // Terminate the level stones at either end of the diagonal capping stone.
            CapRun(SurveyStartX, 33.4f);
            CapRun(33.4f, 35f);
            CapRun(35f, SurveyEndX);

            void Course(float x, float end, float baseHeight, float height)
            {
                while (x < end - .014f)
                {
                    float next = Mathf.Min(end, x + Variation(random, .53f, 1.40f));
                    if (end - next < .32f) next = end;
                    Ashlar(x, next, baseHeight, height);
                    x = next;
                }
            }

            void Ashlar(float left, float right, float baseHeight, float height)
            {
                const float halfJoint = .0033f;
                float a = left + halfJoint, b = right - halfJoint;
                float relief = Variation(random, .010f, .020f);
                float lowerA = RockLevel(a, baseHeight) + halfJoint;
                float lowerB = RockLevel(b, baseHeight) + halfJoint;
                float upperA = Mathf.Min(RockLevel(a, height) - halfJoint, WallTop(a) - .103f);
                float upperB = Mathf.Min(RockLevel(b, height) - halfJoint, WallTop(b) - .103f);
                if ((upperA <= lowerA && upperB <= lowerB) || b - a < .022f) return;
                Vector3 p = StoneCorner(a, lowerA, relief), q = StoneCorner(b, lowerB, relief);
                Vector3 r = StoneCorner(b, Mathf.Max(lowerB, upperB), relief), s = StoneCorner(a, Mathf.Max(lowerA, upperA), relief);
                var surface = stone[random.Next(stone.Length)];
                // A small hand-dressed bevel catches the sky along each face and breaks the straight joints.
                float bevel = Mathf.Min(Variation(random, .005f, .010f), (b - a) * .1f);
                var front = Vector3.forward * .004f;
                var p1 = p + new Vector3(bevel, bevel, 0) + front;
                var q1 = q + new Vector3(-bevel, bevel, 0) + front;
                var r1 = r + new Vector3(-bevel, -bevel, 0) + front;
                var s1 = s + new Vector3(bevel, -bevel, 0) + front;
                surface.Face(p1, q1, r1, s1, 2);
                surface.Face(p, q, q1, p1, 2);
                surface.Face(q, r, r1, q1, 2);
                surface.Face(r, s, s1, r1, 2);
                surface.Face(s, p, p1, s1, 2);
                var recess = Vector3.back * relief;
                surface.Face(s, r, r + recess, s + recess, 1);
                surface.Face(p, s, s + recess, p + recess, 0);
                surface.Face(r, q, q + recess, r + recess, 0);
            }
            float RockLevel(float x, float y) =>
                y + .011f * Mathf.Sin(x * 1.26f + y * 3.01f) + .007f * Mathf.Sin(x * .61f - y * 2.03f);

            Vector3 StoneCorner(float x, float y, float offset) => WallPoint(
                Mathf.Clamp(x + .015f * Mathf.Sin(x * .95f + y * 4.8f) + .008f * Mathf.Sin(x * 2.73f - y * 2.4f),
                    SurveyStartX, SurveyEndX), y, offset);

            void CapRun(float x, float end)
            {
                while (x < end - .013f)
                {
                    float next = Mathf.Min(end, x + Variation(random, .83f, 1.62f));
                    if (end - next < .4f) next = end;
                    float a = x + .003f, b = next - .003f;
                    x = next;
                    var p = WallPoint(a, WallTop(a) + .007f, .068f);
                    var q = WallPoint(b, WallTop(b) + .007f, .068f);
                    var back = Vector3.back * .54f;
                    var down = Vector3.down * .11f;
                    var bevel = new Vector3(0, -.016f, .014f);
                    coping.Face(p + down + bevel, q + down + bevel, q + bevel, p + bevel, 2);
                    coping.Face(p + bevel, q + bevel, q, p, 2);
                    coping.Face(p, q, q + back, p + back, 1);
                    coping.Face(p + down + back, q + down + back, q + down, p + down, 1);
                    coping.Face(p + down + back, p + down, p, p + back, 0);
                    coping.Face(q + down, q + down + back, q + back, q, 0);
                }
            }
        }

        private void PlantIrodangGrove(Transform garden, TycoonOperationConfig config)
        {
            var grove = new GameObject("Irodang bank grove").transform;
            grove.SetParent(garden, false);
            var pines = new PineStand(this, config, grove);
            // The closest pines rise above the door. Farther along the descending wall, lower
            // crowns screen the slabs of the street buildings between the eaves and the upper garden.
            // The upper bank leaves a break between the door trees. Afternoon light reaches
            // individual capstones and filters through the outside boughs onto the footpath.
            Pine(42.35f, -15.84f, 6.55f, 2.82f, 8012);
            Pine(37.75f, -19.36f, 7.08f, 2.92f, 8014);
            // The pine on the bank lip grows out into the light over the walk. Broken tips shade
            // a few stones on the bright wall, above the long shadow of the opposite eaves.
            Pine(33.72f, -13.05f, 5.08f, 3.88f, 8031);
            Pine(31.82f, -14.27f, 6.27f, 3.60f, 8015);
            Pine(28.70f, -12.94f, 5.82f, 4.34f, 8034);
            Pine(25.60f, -16.75f, 7.10f, 4.24f, 8041);
            Pine(22.30f, -20.88f, 7.45f, 3.69f, 8039);
            pines.Finish();

            var wood = new PlantMesh();
            var shoots = new PlantMesh();
            var random = new Random(8016);
            // Evergreen shrubs fill the shady lower storey in irregular clumps with strips of bank showing.
            foreach (var centre in new[] {
                new Vector2(26.3f, -17.46f), new Vector2(29.1f, -16.52f), new Vector2(31.5f, -16.97f),
                new Vector2(34.3f, -16.45f), new Vector2(37.2f, -17.41f), new Vector2(41.5f, -16.75f),
                new Vector2(44.5f, -14.72f), new Vector2(49.3f, -15.12f) })
            {
                int clumps = random.Next(2, 5);
                for (int i = 0; i < clumps; i++)
                {
                    float x = centre.x + Variation(random, -.85f, .85f);
                    float z = centre.y + Variation(random, -.45f, .6f);
                    var foot = new Vector3(x, SurveyBankY(x,z) - .035f, z);
                    float height = Variation(random, .54f, 1.37f);
                    float radius = Variation(random, .53f, .91f);
                    float phase = Variation(random, 0f, 6.28f);
                    for (int cane = 0; cane < 9; cane++)
                    {
                        float a = phase + cane * 2.40f;
                        var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        var side = new Vector3(-radial.z, 0, radial.x);
                        var elbow = foot + Vector3.up * (height * .46f) + radial * (radius * .36f);
                        wood.Limb(foot + radial * .09f, elbow, .022f, .012f);
                        for (int arm = -1; arm <= 1; arm++)
                        {
                            var tip = elbow + Vector3.up * height * Variation(random, .2f, .49f)
                                + radial * radius * Variation(random, .31f, .64f) + side * (radius * arm * .32f);
                            wood.Limb(elbow, tip, .012f, .004f);
                            for (int k = 0; k < 6; k++)
                            {
                                float bearing = a + k * 2.4f;
                                var direction = new Vector3(Mathf.Cos(bearing), Variation(random, .18f, .94f), Mathf.Sin(bearing));
                                shoots.Spray(Vector3.Lerp(elbow, tip, .36f + k * .12f),
                                    direction * Variation(random, .18f, .32f), Variation(random, .24f, .39f), bearing+1.38f);
                            }
                        }
                    }
                }
            }
            var twigs = wood.Create("Irodang bank shrub stems");
            var leaves = shoots.Create("Irodang bank understory foliage");
            assets.Add(twigs);
            assets.Add(leaves);
            AddMesh(grove, twigs, Material(granite.shader, "Irodang bank shrub stems", "#82745F", config.StreetBark), true);
            AddMesh(grove, leaves, LeafSpray(granite.shader, config.StreetLeafSpray, "Irodang bank understory foliage", "#789367"), true);

            void Pine(float x, float z, float height, float radius, int seed)
            {
                pines.Add(new Vector3(x, SurveyBankY(x,z), z), seed, height, radius);
            }
        }

        // Fallen blades lie flat in the clipped late-autumn lawn. Bake those into one small
        // repeating surface texture, leaving the mesh tufts for the strands above the ground.
        private Texture2D SurveyTurf()
        {
            const int size = 256;
            var moss = new Color32(139, 142, 94, 255);
            var soil = new Color32(120, 106, 79, 255);
            var pixels = new Color32[size * size];
            var random = new Random(8017);
            for (int y = 0; y < size; ++y)
            for (int x = 0; x < size; ++x)
            {
                float u = x * 2f * Mathf.PI / size, v = y * 2f * Mathf.PI / size;
                float patch = .50f + .18f * Mathf.Sin(u + 2f * v) + .17f * Mathf.Cos(2f * u - v)
                                   + .25f * ((float)random.NextDouble() - .5f);
                pixels[y * size + x] = Color32.Lerp(soil, moss, patch);
            }
            var strands = new[] { new Color32(176, 160, 111, 255), new Color32(148, 150, 91, 255),
                new Color32(191, 176, 134, 255), new Color32(112, 117, 74, 255) };
            for (int i = 0; i < 8400; ++i)
            {
                int x = random.Next(size), y = random.Next(size), length = random.Next(2, 9);
                float angle = (float)random.NextDouble() * 2f * Mathf.PI;
                float dx = Mathf.Cos(angle), dy = Mathf.Sin(angle);
                var strand = strands[random.Next(strands.Length)];
                for (int step = 0; step < length; ++step)
                {
                    int px = (x + Mathf.RoundToInt(dx * step) + size) % size;
                    int py = (y + Mathf.RoundToInt(dy * step) + size) % size;
                    int p = py * size + px;
                    pixels[p] = Color32.Lerp(pixels[p], strand, .75f);
                }
            }
            var turf = new Texture2D(size, size, TextureFormat.RGBA32, true)
                { name = "Cut garden grass and thatch", wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            turf.SetPixels32(pixels);
            turf.Apply(true, true);
            assets.Add(turf);
            return turf;
        }

        private void PlantSurveyBank()
        {
            // Short, splayed clumps break up the cut grass under the trees.
            var straw = SurfaceFor(Material(granite.shader, "Dry garden grass", "#ACA467"));
            var olive = SurfaceFor(Material(granite.shader, "Garden grass", "#76805A"));
            var random = new Random(8016);
            for (int i = 0; i < 3900; ++i)
            {
                float x = Mathf.Lerp(SurveyStartX, SurveyEndX, (float)random.NextDouble());
                float z = Mathf.Lerp(SurveyWallZ(x) - .58f, SurveyCrestZ(x) - .7f, (float)random.NextDouble());
                var foot = new Vector3(x, SurveyBankY(x, z) - .026f, z);
                var grass = Mathf.PerlinNoise(x * .52f, z * .82f) > .49f ? straw : olive;
                for (int blade = 0; blade < 5; ++blade)
                {
                    float angle = (float)random.NextDouble() * 2f * Mathf.PI;
                    var spread = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    var side = Vector3.Cross(Vector3.up, spread) * .015f;
                    var basePoint = foot + .035f * spread;
                    var tip = basePoint + Vector3.up * (.055f + .085f * (float)random.NextDouble()) + .09f * spread;
                    grass.Triangle(basePoint - side, tip, basePoint + side, 1);
                }
            }
        }
    }
}
