using System;
using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private const float AngukCrossingZ = 105.10f;
        private const float RoadSouthEnd = -121f;
        private const float RoadNorthEnd = 126f;
        private const float FirstIslandStart = -80.77f, FirstIslandEnd = -8.99f;
        private const float SecondIslandStart = 6.31f, SecondIslandEnd = 81.02f;

        private static float EastCurb(float z) => TycoonSitePlan.CurbX(z, true);
        private static float WestCurb(float z) => TycoonSitePlan.CurbX(z, false);
        private static float WestBack(float z)
        {
            // The five-exit stairs occupy a deeper sidewalk pocket north of the palace.
            return z >= 77f && z <= 99f ? Mathf.Min(-91.15f, WestCurb(z) - 7.7f) : WestCurb(z) - 7.7f;
        }
        private static float EastBack(float z)
        {
            if (z < -30f) return Mathf.Max(-46.5f, EastCurb(z) + 3.15f);
            if (z >= 83f && z <= 103f) return -42.7f;
            return Mathf.Max(-46.85f, EastCurb(z) + 3.15f);
        }

        // Each cross-section uses the same map functions as the lane markings and vehicles.
        private static void RoadBand(Surface mesh, float from, float to, Func<float, float> left,
            Func<float, float> right, float leftY, float rightY, float bottom = 1f)
        {
            int count = Mathf.CeilToInt((to - from) / 2f);
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.Lerp(from, to, (float)i / count);
                float b = Mathf.Lerp(from, to, (float)(i + 1) / count);
                var l0 = new Vector3(left(a), leftY, a);
                var l1 = new Vector3(left(b), leftY, b);
                var r0 = new Vector3(right(a), rightY, a);
                var r1 = new Vector3(right(b), rightY, b);
                mesh.Face(l0, l1, r1, r0, 1);
                if (bottom >= Mathf.Min(leftY, rightY)) continue;
                mesh.Face(l1, l0, new Vector3(l0.x, bottom, a), new Vector3(l1.x, bottom, b), 0);
                mesh.Face(r0, r1, new Vector3(r1.x, bottom, b), new Vector3(r0.x, bottom, a), 0);
                if (i == 0) mesh.Face(l0, r0, new Vector3(r0.x, bottom, a), new Vector3(l0.x, bottom, a), 2);
                if (i == count - 1) mesh.Face(r1, l1, new Vector3(l1.x, bottom, b), new Vector3(r1.x, bottom, b), 2);
            }
        }

        private static float YulgokZ(float x) => 121.85f + .252f * (x + 66.81f);

        private void PassageSidewalk(Transform section, Material stone, bool palaceSide)
        {
            const float top = .155f, half = 1.9f;
            Func<float, float> edge = palaceSide ? EastCurb : WestCurb;
            Func<float, float> back = palaceSide ? EastBack : WestBack;
            float end = YulgokZ(edge(AngukCrossingZ)) - 8f;
            float z0 = AngukCrossingZ - half, z1 = AngukCrossingZ + half;
            float side = palaceSide ? 1f : -1f;
            float Landing(float z) => edge(z) + side * 1.35f;
            var walk = new Surface();
            RoadBand(walk, RoadSouthEnd, z0, palaceSide ? edge : back, palaceSide ? back : edge, top, top, -.20f);
            RoadBand(walk, z1, end, palaceSide ? edge : back, palaceSide ? back : edge, top, top, -.20f);
            RoadBand(walk, z0, z1, palaceSide ? Landing : back, palaceSide ? back : Landing, top, top);
            RoadBand(walk, z0, z1, palaceSide ? edge : Landing, palaceSide ? Landing : edge,
                palaceSide ? .017f : top, palaceSide ? top : .017f);
            var label = palaceSide ? "Palace sidewalk" : "Opposite sidewalk";
            AddTerrainSurface(section, label, walk, stone);
            var rim = new Surface();
            RoadBand(rim, RoadSouthEnd, z0, z => edge(z) - .10f, z => edge(z) + .10f, .177f, .177f, .017f);
            RoadBand(rim, z1, end, z => edge(z) - .10f, z => edge(z) + .10f, .177f, .177f, .017f);
            AddTerrainSurface(section, label + " curb", rim, curb);

            float warning = Landing(AngukCrossingZ) + side * .24f;
            Line(yellow, warning, AngukCrossingZ, top + .009f, .46f, half * 2f - .12f);
            for (float z = z0 + .12f; z < z1 - .05f; z += .12f)
                for (int col = -1; col <= 1; col++)
                    Box(yellow, warning + col * .12f, top + .009f, z, .05f, .015f, .05f);
        }

        private void PlantedIsland(Transform section, string name, Vector2[] outline)
        {
            // Coordinates are the mapped perimeter, including both tapered ends.
            Vector3 Point(Vector2 p) => new Vector3(gate.x + p.x, .223f, gate.z + p.y);
            var center = Vector3.zero;
            foreach (var corner in outline) center += Point(corner);
            center /= outline.Length;
            var rim = new Surface();
            var soil = SurfaceFor(planting);
            for (int i = 0; i < outline.Length; i++)
            {
                var a = Point(outline[i]);
                var b = Point(outline[(i + 1) % outline.Length]);
                if (Vector3.Cross(a - center, b - center).y < 0f) (a, b) = (b, a);
                rim.Triangle(center, a, b, 1);
                rim.Face(a, a + Vector3.down * .206f, b + Vector3.down * .206f, b, 0);
                Vector3 Inset(Vector3 p) => Vector3.MoveTowards(p, center, .10f) + Vector3.up * .018f;
                soil.Triangle(center + Vector3.up * .018f, Inset(a), Inset(b), 1);
                RoadStroke(yellow, a.x, a.z, b.x, b.z, .11f);
            }
            AddTerrainSurface(section, name, rim, curb);
        }

        private void RoadStroke(Material material, float x0, float z0, float x1, float z1, float width)
        {
            var a = new Vector3(x0, .029f, z0);
            var b = new Vector3(x1, .029f, z1);
            Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized) * (width / 2f);
            SurfaceFor(material).Face(a - side, b - side, b + side, a + side, 1);
        }

        private void RoadArrow(float x, float z, float direction)
        {
            RoadStroke(paint, x, z, x, z + 3.3f * direction, .25f);
            var tip = new Vector3(x, .03f, z + 4.45f * direction);
            var left = new Vector3(x - .58f * direction, .03f, z + 3f * direction);
            var right = new Vector3(x + .58f * direction, .03f, z + 3f * direction);
            SurfaceFor(paint).Triangle(left, tip, right, 1);
        }

        private void BuildAngukWayfinding(Transform section)
        {
            // Exit 5: OSM node 3403538923, measured at the open end of the stairway.
            StationEntrance(section, gate.x - 42.30f, gate.z + 75.01f - 3.7f, "5");
            // The mapped exit is the north (open) end of the stairs, 79.5 m along the road from the gate.
            float stairsZ = gate.z + 79.5f - 3.7f;
            StationEntrance(section, EastCurb(stairsZ) + 2.5f, stairsZ, "4");
            SpeedLimitSign(section, WestCurb(34.8f) - 1f, 34.8f);
            // Viewed from the west sidewalk looking east, south is on the right.
            Sign(section, new Vector3(EastCurb(AngukCrossingZ) + 2.55f, 2.36f, AngukCrossingZ + 1.15f),
                90f, "안국역 4번 출구   |   운현궁  →", 3.55f);
        }

        private void StationEntrance(Transform section, float x, float z, string exitNumber)
        {
            const float width = 1.92f, length = 7.4f;
            Box(granite, x, .16f, z, width, .22f, length);
            for (int side = -1; side <= 1; side += 2)
            {
                float edge = x + side * width * .5f;
                Box(granite, edge, .18f, z, .16f, .62f, length, section);
                Box(metal, edge, .93f, z, .065f, .07f, length);
                Box(concrete, edge, 2.78f, z, .10f, .16f, length + .2f);
                for (int i = -1; i <= 1; i++)
                    Box(metal, edge, .48f, z + i * 3.56f, .095f, 2.32f, .10f);
                var a = new Vector3(edge, .81f, z - 3.56f);
                var b = a + Vector3.up * 1.91f;
                var c = b + Vector3.forward * 7.12f;
                var d = a + Vector3.forward * 7.12f;
                var pane = SurfaceFor(EntranceGlazing());
                if (side > 0) pane.Face(a, b, c, d, 0);
                else pane.Face(d, c, b, a, 0);
            }
            for (int i = -1; i <= 1; i++)
                Box(metal, x, 2.72f, z + i * 3.52f, width, .10f, .09f);
            Box(shadedGlass, x, 2.81f, z, width + .13f, .08f, length);
            // A dark soffit and the frame identify the stair entrance from the crossing.
            float head = z + length * .5f;
            Box(darkGlass, x, 2.26f, head, width + .12f, .47f, .13f);
            FacadeSign(section, exitNumber + "   안국  Anguk", new Vector3(x, 2.49f, head + .075f),
                width - .1f, .39f, 180f, Color.white);
            for (int i = 0; i < 5; i++)
                Box(granite, x, .38f, head - .35f - i * .36f, width - .18f, .10f - i * .016f, .35f);
        }

        private void SpeedLimitSign(Transform section, float x, float z)
        {
            Box(metal, x, .16f, z, .09f, 2.99f, .09f, section);
            var center = new Vector3(x, 2.94f, z + .10f);
            var rim = SurfaceFor(redReflector);
            var face = SurfaceFor(paint);
            for (int i = 0; i < 32; i++)
            {
                float angle = i * (Mathf.PI / 16f), next = (i + 1) * (Mathf.PI / 16f);
                var a = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                var b = new Vector3(Mathf.Cos(next), Mathf.Sin(next), 0f);
                rim.Triangle(center, center + .36f * a, center + .36f * b, 2);
                var inset = center + Vector3.forward * .006f;
                face.Triangle(inset, inset + .295f * a, inset + .295f * b, 2);
            }
            FacadeSign(section, "30", center + Vector3.forward * .012f, .47f, .45f, 180f, Color.black);
        }

        private void Sign(Transform section, Vector3 center, float yaw, string caption, float width)
        {
            bool acrossRoad = yaw == 90f;
            Box(metal, center.x, .15f, center.z, .075f, center.y - .15f, .075f, section);
            Box(darkGlass, center.x, center.y - .235f, center.z, acrossRoad ? .10f : width, .47f, acrossRoad ? width : .10f);
            var normal = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
            FacadeSign(section, caption, center + normal * .06f, width - .11f, .4f, yaw, Color.white);
        }
    }
}
