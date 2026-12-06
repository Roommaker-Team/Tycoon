using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        // Gatehouse footprint 709490447, in the same frame as the entrance reference 709490451.
        // The OSM footprint follows the roof. The sidewalk passes beneath the projecting street eave.
        private const float GatehouseSouth = -26.58f, GatehouseNorth = 39.05f;
        private const float GatehouseYaw = -1.4f, GatehouseFacade = 1.62f;
        private const float GatehouseDepth = 7.02f;

        private void BuildGatehouse(TycoonOperationConfig config)
        {
            var house = SurveyGroup("Samil-daero main gate");
            house.localPosition = TycoonSitePlan.AuthoredGateCenter;
            house.localRotation = Quaternion.Euler(0f, GatehouseYaw, 0f);
            var frame = Material(slate.shader, "Gatehouse oiled pine", "#7E6958", config.PalaceTimber);
            var sash = Material(slate.shader, "Gatehouse dark lattice", "#4A3930", config.PalaceTimber);
            var stone = Material(slate.shader, "Gatehouse granite blocks", "#C9C6BD", config.FacadeGranite);
            var mortar = Material(slate.shader, "Gatehouse mortar", "#9B978B");
            var brickBand = Material(slate.shader, "Gatehouse grey brick band", "#61615C");
            var plaster = Material(slate.shader, "Gatehouse lime plaster", "#EDE7DA");
            var paper = Material(slate.shader, "Gatehouse window paper", "#D9D1B6");

            Wing("South gatehouse wing", GatehouseSouth, -2.35f, 7);
            Wing("North gatehouse wing", 2.35f, GatehouseNorth, 11);

            var passage = GroupUnder(house, "Public gate passage");
            const float innerPost = 2.02f, front = 1.80f, rear = -2.15f;
            foreach (float x in new[] { -innerPost, innerPost })
            {
                foreach (float z in new[] { front, rear })
                {
                    Box(stone, x, .09f, z, .31f, .32f, .37f, passage);
                    Box(frame, x, .41f, z, .27f, 2.69f, .33f, passage);
                }
                Box(plaster, x, .19f, (front + rear) * .5f, .18f, 2.58f, front - rear, passage);
                Box(frame, x, .22f, (front + rear) * .5f, .23f, .11f, front - rear);
                Box(frame, x, 1.32f, (front + rear) * .5f, .23f, .11f, front - rear);
                // Both open leaves rest along the passage jambs.
                float side = Mathf.Sign(x);
                for (int plank = 0; plank < 7; plank++)
                    Box(frame, x - side * .16f, .18f, rear + .19f + plank * .235f, .105f, 2.35f, .23f);
                foreach (float y in new[] { .61f, 1.63f })
                    Box(metal, x - side * .217f, y, rear + .90f, .025f, .05f, 1.54f);
            }
            foreach (float z in new[] { front, rear })
            {
                Box(frame, 0, 2.57f, z, 4.30f, .21f, .33f, passage);
                Box(frame, 0, 3.13f, z, 4.56f, .22f, .36f);
                for (int picket = -10; picket <= 10; picket++)
                    Box(sash, picket * .176f, 2.78f, z, .060f, .36f, .11f);
            }

            GatehouseRoof(passage, 0f, 5.68f, GatehouseDepth + .17f, 3.31f, frame);
            var tread = new Surface();
            const float clear = 1.85f;
            tread.Face(new Vector3(-clear, .04f, rear - .24f), new Vector3(-clear, .16f, front + .33f),
                new Vector3(clear, .16f, front + .33f), new Vector3(clear, .04f, rear - .24f), 1);
            AddTerrainSurface(passage, "Gate passage stone threshold", tread, stone);
            GatehousePlaque(passage, config.PalaceGatePlaque, front + .19f);
            Flush(passage);

            void Wing(string label, float from, float to, int bays)
            {
                var wing = GroupUnder(house, label);
                float length = to - from, x = (from + to) * .5f;
                // The outer bay ends are inset under their gables. Adjoining inner bays meet the jambs.
                float start = from < 0f ? from + .63f : innerPost;
                float end = to > 0f ? to - .63f : -innerPost;
                float span = end - start, cx = (start + end) * .5f, bay = span / bays;
                const float outside = GatehouseFacade, courtFace = -1.88f, sill = .26f, eaves = 2.65f;
                float depth = outside - courtFace, cz = (outside + courtFace) * .5f;
                Box(stone, cx, .025f, cz - .23f, span + .1f, sill - .025f, depth + .58f, wing);
                Box(plaster, cx, sill, cz, span, 2.43f - sill, depth, wing);
                Box(mortar, cx, sill, outside + .017f, span, 1.29f, .075f);
                for (int course = 0; course < 6; course++)
                {
                    float bottom = sill + .015f + course * .209f;
                    for (float block = start - (course % 2) * .25f; block < end; block += .50f)
                    {
                        float left = Mathf.Max(block, start), right = Mathf.Min(block + .50f, end);
                        if (right - left > .035f)
                            Box(stone, (left + right) * .5f, bottom, outside + .057f, right - left - .018f, .192f, .061f);
                    }
                }
                for (int course = 0; course < 2; course++)
                    for (float block = start - course * .16f; block < end; block += .32f)
                    {
                        float left = Mathf.Max(start, block), right = Mathf.Min(end, block + .32f);
                        if (right - left > .035f)
                            Box(brickBand, (left + right) * .5f, 1.53f + course * .085f, outside + .051f, right - left - .012f, .072f, .049f);
                    }
                Box(frame, cx, 1.71f, outside + .06f, span, .11f, .13f);
                Box(frame, cx, 2.38f, outside + .05f, span, .16f, .20f);
                Box(frame, cx, 2.42f, courtFace - .10f, span, .17f, .22f);
                Box(frame, cx, sill, courtFace - .32f, span, .06f, .76f);
                for (int i = 0; i <= bays; i++)
                {
                    float post = start + i * bay;
                    Box(frame, post, sill, outside + .050f, .17f, 2.29f, .19f);
                    Box(frame, post, sill, courtFace - .31f, .18f, 2.29f, .18f);
                    if (i == bays) break;
                    float mid = post + bay * .5f;
                    float width = bay * .62f;
                    Box(sash, mid, 1.85f, outside + .055f, width, .39f, .10f);
                    for (int bar = 1; bar < 14; bar++)
                        Box(frame, mid + width * (bar / 14f - .5f), 1.86f, outside + .113f, .031f, .37f, .025f);
                    // From the courtyard the lattice and paper bays sit above a timber kickboard.
                    Box(sash, mid, sill + .07f, courtFace - .06f, width + .19f, 1.90f, .12f);
                    foreach (int leaf in new[] { -1, 1 })
                    {
                        float leafX = mid + leaf * width * .25f;
                        Box(paper, leafX, .85f, courtFace - .14f, width * .46f, 1.08f, .033f);
                        for (int bar = 1; bar < 10; bar++)
                            Box(sash, leafX + width * .46f * (bar / 10f - .5f), .85f, courtFace - .174f, .022f, 1.08f, .033f);
                        for (int bar = 1; bar < 5; bar++)
                            Box(frame, leafX, .85f + 1.08f * bar / 5f, courtFace - .18f, width * .46f, .032f, .035f);
                    }
                }
                // The low ridges tuck under the raised entrance gable. Keep the surveyed outer ends fixed.
                const float gableLap = 1.12f;
                float inward = from < 0f ? 1f : -1f;
                GatehouseRoof(wing, x + inward * gableLap * .5f, length + gableLap, GatehouseDepth, eaves, frame);
                Flush(wing);
            }
        }

        private void GatehouseRoof(Transform parent, float x, float length, float depth, float eaves, Material timber)
        {
            TiledGableRoof(x, 0f, length - 1.76f, depth - 1.68f, eaves, timber);
            var roof = new Surface();
            var soffit = SurfaceFor(timber);
            float half = depth * .5f;
            for (int side = -1; side <= 1; side += 2)
                for (int row = 0; row < 4; row++)
                {
                    Vector3 At(float end, float slope) => new Vector3(x + end * (length * .5f - .64f * slope),
                        eaves - .09f + half * .55f * slope * slope, side * half * (1f - slope));
                    var a = At(-1f, row * .25f); var b = At(-1f, (row + 1) * .25f);
                    var c = At(1f, (row + 1) * .25f); var d = At(1f, row * .25f);
                    if (side > 0) (a, d, b, c) = (d, a, c, b);
                    roof.Face(a, b, c, d, 1);
                    roof.Face(d, c, b, a, 1);
                }
            // The street and courtyard reveal the exposed round rafter ends underneath the eaves.
            for (float r = x - length * .5f + .22f; r < x + length * .5f - .1f; r += .27f)
                foreach (var side in new[] { -1, 1 })
                {
                    float curl = .23f * Mathf.Pow(Mathf.Abs((r - x) / (length * .5f)), 5f);
                    var tip = new Vector3(r, eaves - .138f + curl, side * (half - .04f));
                    var joint = new Vector3(r, eaves + .20f + curl * (1f - 1.68f / half), side * (half - 1.68f));
                    TimberRafter(soffit, tip, joint);
                }
            var mesh = roof.Mesh();
            mesh.name = "Gatehouse pitched roof collision";
            assets.Add(mesh);
            parent.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void TimberRafter(Surface timber, Vector3 tip, Vector3 joint)
        {
            Vector3 side = Vector3.Cross((joint - tip).normalized, Vector3.right);
            for (int edge = 0; edge < 8; ++edge)
            {
                Vector3 Rim(int i)
                {
                    float a = i * Mathf.PI * .25f;
                    return .088f * (Vector3.right * Mathf.Cos(a) + side * Mathf.Sin(a));
                }
                var u = Rim(edge); var v = Rim(edge + 1);
                timber.Face(tip + v, joint + v, joint + u, tip + u, 0);
                timber.Triangle(tip, tip + v, tip + u, 2);
            }
        }

        private void GatehousePlaque(Transform passage, Texture2D artwork, float z)
        {
            var lacquer = Material(slate.shader, "Gate plaque vermilion frame", "#773D2A");
            var black = Material(slate.shader, "Gate plaque black lacquer", "#242522");
            const float width = 2.27f, height = .588f, centerY = 2.99f;
            Box(lacquer, 0f, centerY - height * .5f - .043f, z, width + .091f, height + .086f, .088f);
            Box(black, 0f, centerY - height * .5f, z + .052f, width, height, .026f);
            if (artwork == null) return;

            // Rectified face of the photographed plaque (IMG_7989), viewed from the street.
            var material = Material(slate.shader, "Photographed Unhyeongung gate plaque", "#FFFFFF", artwork);
            float top = centerY + height / 2f, bottom = centerY - height / 2f;
            float left = width / 2f, right = -left;
            float faceZ = z + .067f;
            var face = new Mesh { name = "Gate plaque face" };
            face.vertices = new[] { new Vector3(left, top, faceZ), new Vector3(right, top, faceZ),
                new Vector3(right, bottom, faceZ), new Vector3(left, bottom, faceZ) };
            face.uv = new[] { Vector2.up, Vector2.one, Vector2.right, Vector2.zero };
            face.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            face.RecalculateNormals();
            face.RecalculateBounds();
            assets.Add(face);
            AddMesh(passage, face, material, false, "Gate plaque face");
        }
    }
}
