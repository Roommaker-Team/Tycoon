using UnityEngine;
using Random = System.Random;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private const float PineBedFront = 17.08f, PineBedBack = 20.42f;
        private const float GalleryBedFront = 9.85f, GalleryBedBack = 12.05f;
        private static readonly Vector2[] PineBedRuns = { new(-11f, 5f), new(9f, 25f), new(30f, 43f) };
        private static readonly Vector2[] GalleryBedRuns =
            { new(-11f, -4.75f), new(-2.15f, 4.55f), new(9.4f, 15.8f), new(18.5f, 24.15f) };

        // The physically stepable curbs belong to the player. Tour paths leave clearance around each planted
        // island, including its edging. Test the entire segment in plan so narrow corner crossings cannot slip through.
        internal static bool CrossesGardenBed(Vector3 from, Vector3 to, float guestRadius)
        {
            var midpoint = new Vector2((from.x + to.x) * .5f, (from.z + to.z) * .5f);
            var halfLeg = new Vector2((to.x - from.x) * .5f, (to.z - from.z) * .5f);
            float dx = Mathf.Abs(halfLeg.x), dz = Mathf.Abs(halfLeg.y);
            return TouchesBand(PineBedRuns, PineBedFront, PineBedBack, .17f + guestRadius) ||
                   TouchesBand(GalleryBedRuns, GalleryBedFront, GalleryBedBack, .10f + guestRadius);

            bool TouchesBand(Vector2[] runs, float near, float far, float margin)
            {
                float zOffset = midpoint.y - (near + far) * .5f;
                float zExtent = (far - near) * .5f + margin;
                if (Mathf.Abs(zOffset) > zExtent + dz) return false;
                foreach (var run in runs)
                {
                    float xOffset = midpoint.x - (run.x + run.y) * .5f;
                    float xExtent = (run.y - run.x) * .5f + margin;
                    if (Mathf.Abs(xOffset) > xExtent + dx) continue;
                    // The beds' two axes overlap. Only the normal to the line segment can still separate them.
                    if (Mathf.Abs(xOffset * halfLeg.y - zOffset * halfLeg.x) <= xExtent * dz + zExtent * dx)
                        return true;
                }
                return false;
            }
        }

        // Along the front gallery the drains lie at path level, below the narrow granite planting curb.
        private void BuildGardenWalk(TycoonOperationConfig config)
        {
            var walk = Group("Palace front garden walk");
            var soil = GardenLoam("Garden planting earth");
            var gallerySoil = GardenLoam("Gallery planting earth");
            var stone = Material(granite.shader, "Palace walk cut granite", "#B9B4A5", config.PalaceSidewalkGranite);
            var edging = Material(granite.shader, "Hand-dressed garden edging", "#D4CDC0", config.FacadeGranite,
                .1f, config.FacadeGraniteNormal);
            var channel = Material(granite.shader, "Shaded channel bed", "#413D35");
            var grass = new[] { Grass("Garden liriope in shade", "#667646"), Grass("Green garden liriope", "#86914F"),
                Grass("Garden straw tips", "#A6A069") };
            var shrubs = new GardenShrubArt(this, config);
            var grassRandom = new Random(8002);
            var rng = new Random(8012);
            const float front = PineBedFront, back = PineBedBack;
            const float middleZ = (front + back) * .5f;
            foreach (var run in PineBedRuns) Bed(run.x, run.y);
            // Align the breaks with the gallery, both public gates and the approach to Irodang's steps.
            foreach (var run in GalleryBedRuns) GalleryBed(run.x, run.y);
            Flush(walk);
            foreach (var material in new[] { soil, gallerySoil, edging })
            {
                var surface = walk.Find(material.name);
                surface.gameObject.AddComponent<MeshCollider>().sharedMesh = surface.GetComponent<MeshFilter>().sharedMesh;
            }
            shrubs.Finish(walk);

            // The crooked pines reach across the walk, with deciduous trees between the evergreens.
            var pineBark = Material(planting.shader, "Red pine bark", "#CEA68D", config.StreetBark);
            var needles = LeafSpray(planting.shader, PineSprig(), "Korean red pine needles", "#FFFFFF");
            needles.SetFloat("_Cutoff", .28f);
            GardenPine(-7.2f, 19.05f, 8001, -16f, .95f);
            GardenPine(1.3f, 18.65f, 8002, 11f, 1.02f);
            PlantTree(12.8f, 19.45f, 2, 308f, 1.06f, 1.04f);
            GardenPine(21.2f, 18.72f, 8005, -23f, .94f);
            PlantTree(32.6f, 19.25f, 1, 218f, .98f, .92f);
            PlantTree(40.7f, 18.84f, 2, 128f, .88f, .97f);

            float SoilY(float z) => Mathf.Lerp(.235f, .105f, Mathf.Abs(z - middleZ) / (middleZ - front));

            Material GardenLoam(string name)
            {
                var loam = Material(planting.shader, name, "#DBCCAE", config.CourtyardSand, .06f);
                loam.SetTextureScale("_BaseMap", new Vector2(1.7f, 1.7f));
                if (config.CourtyardDirt != null)
                {
                    loam.SetTexture("_DetailAlbedoMap", config.CourtyardDirt);
                    loam.SetTextureScale("_DetailAlbedoMap", new Vector2(2.8f, 2.8f));
                    loam.SetFloat("_DetailAlbedoMapScale", .20f);
                    loam.EnableKeyword("_DETAIL_SCALED");
                }
                return loam;
            }

            Surface Grass(string name, string tint)
            {
                var grassMaterial = Material(planting.shader, name, tint, smoothness: .16f);
                grassMaterial.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                return SurfaceFor(grassMaterial);
            }

            void GardenPine(float x, float z, int seed, float yaw, float height)
            {
                AddGardenPine(walk, new Vector3(x, SoilY(z), z), seed, yaw, height, pineBark, needles);
            }

            void PlantTree(float x, float z, int variant, float yaw, float height, float spread)
            {
                var tree = AddBoundaryTree(walk, new Vector3(x, SoilY(z), z), variant, yaw, height, spread,
                    "Palace garden tree");
                if (tree == null) return;
                var trunk = tree.gameObject.AddComponent<CapsuleCollider>();
                trunk.center = Vector3.up * 1.8f;
                trunk.height = 3.6f;
                trunk.radius = .26f;
            }

            void Bed(float start, float end)
            {
                float width = end - start;
                float mid = (start + end) * .5f;
                var earth = SurfaceFor(soil);
                // Linear cross-sections keep the plant root heights identical to the collision mesh.
                RidgeFace(front, .105f, middleZ, .235f);
                RidgeFace(middleZ, .235f, back, .105f);
                Box(stone, mid, -.035f, front - .085f, width, .195f, .17f, walk);
                Box(stone, mid, -.035f, back + .065f, width, .16f, .13f, walk);
                foreach (float x in new[] { start - .07f, end + .07f })
                    Box(stone, x, -.035f, middleZ, .14f, .17f, back - front + .27f, walk);

                // One continuous walking collider per run; the paired apertures are in the display mesh only.
                const float drainZ = 16.61f;
                Box(channel, mid, -.018f, drainZ, width, .025f, .37f);
                var lidCollision = walk.gameObject.AddComponent<BoxCollider>();
                lidCollision.center = new Vector3(mid, .003f, drainZ);
                lidCollision.size = new Vector3(width, .052f, .37f);
                int lids = Mathf.RoundToInt(width / .74f);
                float lidWidth = width / lids;
                var lidsSurface = SurfaceFor(stone);
                for (int i = 0; i < lids; ++i)
                {
                    float left = start + i * lidWidth + .006f;
                    float cell = (lidWidth - .012f) / 2f;
                    for (int row = 0; row < 2; ++row)
                        for (int col = 0; col < 2; ++col)
                            DrainOpening(lidsSurface, left + (col + .5f) * cell,
                                drainZ + (row == 0 ? -.0925f : .0925f), cell * .5f, .0925f);
                }

                for (float x = start + .96f; x < end - .75f; x += Variation(rng, 1.23f, 1.76f))
                {
                    float z = Variation(rng, 17.88f, 18.22f);
                    Shrub(x, SoilY(z), z, rng.Next(4) == 0, 1f);
                }
                for (float x = start + 1.45f; x < end - .85f; x += Variation(rng, 1.74f, 2.50f))
                {
                    float z = Variation(rng, 19.36f, 19.62f);
                    Shrub(x, SoilY(z), z, rng.Next(3) == 0, 1.08f);
                }
                GrassBorder(start + .16f, end - .16f, front, 1f, SoilY);

                void RidgeFace(float z1, float h1, float z2, float h2) => earth.Face(
                    new Vector3(start, h1, z1), new Vector3(start, h2, z2),
                    new Vector3(end, h2, z2), new Vector3(end, h1, z1), 1);
            }

            void GalleryBed(float start, float end)
            {
                const float near = GalleryBedFront, far = GalleryBedBack, centre = (near + far) * .5f;
                const float corner = .44f, soilEdge = .132f, crest = .222f;
                var earth = SurfaceFor(gallerySoil);
                var prior = Section(start, corner);
                foreach (var next in new[] { Section(start + corner, 0), Section(end - corner, 0), Section(end, corner) })
                {
                    earth.Face(prior.front, prior.ridge, next.ridge, next.front, 1);
                    earth.Face(prior.ridge, prior.back, next.back, next.ridge, 1);
                    prior = next;
                }
                (Vector3 front, Vector3 ridge, Vector3 back) Section(float x, float cut) =>
                    (new Vector3(x, soilEdge, near + cut), new Vector3(x, crest, centre), new Vector3(x, soilEdge, far - cut));

                // Clipped corners give the short side paths a turning apron. The blocks meet with a small mortar joint.
                var outline = new[] { new Vector2(start, near + corner), new Vector2(start, far - corner),
                    new Vector2(start + corner, far), new Vector2(end - corner, far), new Vector2(end, far - corner),
                    new Vector2(end, near + corner), new Vector2(end - corner, near), new Vector2(start + corner, near) };
                GardenEdging(SurfaceFor(edging), outline, rng);

                int row = 0;
                for (float x = start + .93f; x < end - .64f; x += Variation(rng, .94f, 1.34f))
                {
                    float z = centre + ((row++ % 2 == 0) ? .28f : -.25f) + Variation(rng, -.07f, .07f);
                    float y = Mathf.Lerp(crest, soilEdge, Mathf.Abs(z - centre) / (far - centre));
                    Shrub(x, y, z, row % 4 == 2, 1.12f);
                }
                GrassBorder(start + corner, end - corner, far, -1f,
                    z => Mathf.Lerp(crest, soilEdge, Mathf.Abs(z - centre) / (far - centre)));
            }

            void GrassBorder(float start, float end, float edge, float inward, System.Func<float, float> surfaceHeight)
            {
                // Short runners spread beside the granite, gathering into broad patches with gaps of sandy soil.
                // Adjacent clumps overlap; a bent tip and changing blade width keep the close silhouette fine.
                float x = start;
                while (x < end - .12f)
                {
                    float patchEnd = Mathf.Min(end, x + Variation(grassRandom, .75f, 2.16f));
                    float patchWidth = Variation(grassRandom, .28f, .68f);
                    float lean = Variation(grassRandom, 0f, 2f * Mathf.PI);
                    float patchHeight = Variation(grassRandom, .105f, .22f);
                    int clumps = Mathf.Max(2, Mathf.RoundToInt((patchEnd - x) * patchWidth * 53));
                    for (int i = 0; i < clumps; i++)
                    {
                        float t = (float)grassRandom.NextDouble();
                        float spread = patchWidth * (.32f + .68f * Mathf.Sin(t * Mathf.PI));
                        float centreX = Mathf.Lerp(x, patchEnd, t);
                        float centreZ = edge + inward * (.12f + spread * Variation(grassRandom, .02f, 1f));
                        float height = patchHeight * Variation(grassRandom, .69f, 1.17f);
                        int blades = grassRandom.Next(14, 24);
                        for (int j = 0; j < blades; j++)
                        {
                            float a = j * 2.4f + Variation(grassRandom, -.42f, .42f);
                            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                            var side = new Vector3(-dir.z, 0, dir.x);
                            float rootX = centreX + Variation(grassRandom, -.046f, .046f);
                            float rootZ = centreZ + Variation(grassRandom, -.045f, .045f);
                            var rootPoint = new Vector3(rootX, surfaceHeight(rootZ) - .006f, rootZ);
                            float rise = height * Variation(grassRandom, .64f, 1.31f);
                            float width = Variation(grassRandom, .0065f, .013f);
                            float reach = rise * Variation(grassRandom, .44f, 1.19f);
                            var arch = rootPoint + dir * (reach * .39f) + Vector3.up * rise;
                            var tip = rootPoint + dir * reach + Vector3.up * (rise * Variation(grassRandom, .46f, .95f))
                                + new Vector3(Mathf.Cos(lean), 0, Mathf.Sin(lean)) * .037f;
                            int tone = grassRandom.Next(10);
                            var strand = grass[tone < 5 ? 0 : tone < 9 ? 1 : 2];
                            strand.Face(rootPoint - side * width, rootPoint + side * width,
                                arch + side * (width * .64f), arch - side * (width * .64f), 1);
                            strand.Triangle(arch - side * (width * .64f), arch + side * (width * .64f), tip, 1);
                        }
                    }
                    x = patchEnd + Variation(grassRandom, .05f, .63f);
                }
            }

            void Shrub(float x, float y, float z, bool evergreen, float size)
            {
                var point = new Vector3(x, y, z);
                float rx = size * Variation(rng, .53f, .83f);
                float rz = size * Variation(rng, .48f, .65f);
                float height = size * (evergreen ? Variation(rng, .30f, .52f) : Variation(rng, .58f, 1.02f));
                shrubs.Add(point, rx, rz, height, rng.Next(), evergreen);
                var stems = walk.gameObject.AddComponent<CapsuleCollider>();
                stems.radius = Mathf.Min(rz * .47f, height * .46f);
                stems.height = height * .94f;
                stems.center = point + Vector3.up * stems.height * .5f;
            }
        }

        // The near edges are visible at eye level. Bevel the caps and vary the individual stone lengths and heights.
        private static void GardenEdging(Surface stone, Vector2[] corners, Random random)
        {
            var miters = new Vector2[corners.Length];
            for (int i = 0; i < corners.Length; ++i)
            {
                Vector2 incoming = (corners[i] - corners[(i + corners.Length - 1) % corners.Length]).normalized;
                Vector2 outgoing = (corners[(i + 1) % corners.Length] - corners[i]).normalized;
                var outward = new Vector2(-outgoing.y, outgoing.x);
                var bisector = (outward + new Vector2(-incoming.y, incoming.x)).normalized;
                miters[i] = bisector / Vector2.Dot(bisector, outward);
            }
            for (int i = 0; i < corners.Length; ++i)
            {
                int j = (i + 1) % corners.Length;
                GardenEdgingRun(stone, corners[i], corners[j], miters[i], miters[j], random);
            }
        }

        private static void GardenEdgingRun(Surface stone, Vector2 from, Vector2 to,
            Vector2 startMiter, Vector2 endMiter, Random random)
        {
            var axis = (to - from).normalized;
            var outward = new Vector2(-axis.y, axis.x);
            float length = Vector2.Distance(from, to);
            const float halfWidth = .10f, bevel = .018f;
            float offset = 0;
            while (offset < length - .001f)
            {
                float next = offset + Variation(random, .58f, .98f);
                if (next > length - .36f) next = length;
                float top = Variation(random, .168f, .199f);
                var low = Ring(offset + .002f, next - .002f, halfWidth, -.018f);
                var shoulder = Ring(offset + .002f, next - .002f, halfWidth, top - bevel);
                var cap = Ring(offset + .002f + bevel, next - .002f - bevel, halfWidth - bevel, top);
                stone.Face(cap[0], cap[1], cap[2], cap[3], 1);
                for (int i = 0; i < 4; i++)
                {
                    int j = (i + 1) % 4;
                    int uvAxis = Mathf.Abs(shoulder[i].x - shoulder[j].x) > Mathf.Abs(shoulder[i].z - shoulder[j].z) ? 2 : 0;
                    stone.Face(low[i], low[j], shoulder[j], shoulder[i], uvAxis);
                    stone.Face(shoulder[i], shoulder[j], cap[j], cap[i], uvAxis);
                }
                offset = next;
            }
            Vector3[] Ring(float start, float end, float half, float y)
            {
                Vector3 At(float x, float z)
                {
                    Vector2 section = x < .03f ? startMiter : x > length - .03f ? endMiter : outward;
                    var p = from + axis * x + section * z;
                    return new Vector3(p.x, y, p.y);
                }
                return new[] { At(start, -half), At(start, half), At(end, half), At(end, -half) };
            }
        }

        // Each grate cell's octagonal opening looks down onto the shaded channel bed.
        private static void DrainOpening(Surface surface, float x, float z, float halfX, float halfZ)
        {
            const int sides = 8;
            Vector3 centre = new Vector3(x, .029f, z);
            Vector3 outer = default, inner = default;
            for (int i = 0; i <= sides; ++i)
            {
                float a = (i % sides) * (Mathf.PI * 2f / sides);
                float dx = Mathf.Cos(a), dz = Mathf.Sin(a);
                float edge = 1f / Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
                var nextOuter = centre + new Vector3(halfX * dx * edge, 0f, halfZ * dz * edge);
                var nextInner = centre + new Vector3(dx, 0f, dz) * .032f;
                if (i != 0) surface.Face(outer, inner, nextInner, nextOuter, 1);
                outer = nextOuter;
                inner = nextInner;
            }
        }
    }
}
