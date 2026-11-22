using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private void PassageSidewalk(Transform section, Material stone, float edge, float back, float south)
        {
            const float z = TycoonStreet.AngukCrossingZ;
            const float half = 1.9f;
            const float top = .155f;
            float side = Mathf.Sign(back - edge);
            float landing = edge + side * 1.35f;
            float left = Mathf.Min(edge, back), right = Mathf.Max(edge, back);
            Span(section, stone, left, right, south, z - half, top, .45f);
            Span(section, stone, left, right, z + half, 81f, top, .45f);
            Span(section, stone, left, right, 94f, 108f, top, .45f);
            Span(section, stone, Mathf.Min(landing, back), Mathf.Max(landing, back), z - half, z + half, top, .45f);

            // A single walkable slope meets the asphalt at its actual height.
            float x0 = Mathf.Min(edge, landing), x1 = Mathf.Max(edge, landing);
            float y0 = x0 == edge ? .018f : top, y1 = x1 == edge ? .018f : top;
            var a = new Vector3(x0, y0, z - half);
            var b = new Vector3(x0, y0, z + half);
            var c = new Vector3(x1, y1, z + half);
            var d = new Vector3(x1, y1, z - half);
            SurfaceFor(stone).Face(a, b, c, d, 1);
            var ramp = new Mesh { name = "Dropped curb at Anguk crossing" };
            ramp.vertices = new[] { a, b, c, d };
            ramp.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            ramp.RecalculateBounds();
            section.gameObject.AddComponent<MeshCollider>().sharedMesh = ramp;
            assets.Add(ramp);

            float warning = landing + side * .24f;
            Line(yellow, warning, z, top + .009f, .46f, half * 2f - .12f);
            for (float dot = z - half + .12f; dot < z + half - .05f; dot += .12f)
                for (int col = -1; col <= 1; col++)
                    Box(yellow, warning + col * .12f, top + .009f, dot, .05f, .015f, .05f);
        }

        private void RaisedMedian(Transform section, float start, float end)
        {
            const float x = -60f, radius = 1.4f, road = .017f, lip = .223f;
            float first = start + radius, last = end - radius;
            // The turning pocket and intersection see the rounded granite ends at eye level.
            Box(curb, x, road, (first + last) * .5f, radius * 2f, lip - road, last - first, section);
            Box(planting, x, lip, (first + last) * .5f, radius * 2f - .30f, .052f, last - first);
            for (int side = -1; side <= 1; side += 2)
            {
                float edge = x + side * (radius + .13f);
                RoadStroke(yellow, edge, first, edge, last, .095f);
                float centerZ = side < 0 ? first : last;
                var center = new Vector3(x, lip, centerZ);
                var collision = new Surface();
                for (int i = 0; i < 10; i++)
                {
                    float angle = (side < 0 ? 0f : 180f) + i * 18f;
                    Vector3 r0 = Quaternion.Euler(0f, angle, 0f) * Vector3.right;
                    Vector3 r1 = Quaternion.Euler(0f, angle + 18f, 0f) * Vector3.right;
                    Vector3 v0 = center + radius * r0, v1 = center + radius * r1;
                    Vector3 lower0 = new Vector3(v0.x, road, v0.z);
                    Vector3 lower1 = new Vector3(v1.x, road, v1.z);
                    SurfaceFor(curb).Triangle(center, v0, v1, 1);
                    SurfaceFor(curb).Face(v0, lower0, lower1, v1, 0);
                    collision.Triangle(center, v0, v1, 1);
                    var soil = center + Vector3.up * .052f;
                    SurfaceFor(planting).Triangle(soil, soil + (radius - .15f) * r0, soil + (radius - .15f) * r1, 1);
                    Vector3 paint0 = center + (radius + .13f) * r0, paint1 = center + (radius + .13f) * r1;
                    RoadStroke(yellow, paint0.x, paint0.z, paint1.x, paint1.z, .095f);
                }
                var endMesh = collision.Mesh();
                section.gameObject.AddComponent<MeshCollider>().sharedMesh = endMesh;
                assets.Add(endMesh);
            }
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
            StationEntrance(section, -76.0f, 66.5f, "5");
            StationEntrance(section, -43.2f, 66.5f, "4");
            SpeedLimitSign(section, -71.0f, 34.8f);
            // Viewed from the west sidewalk looking east, south is on the right.
            Sign(section, new Vector3(-43.4f, 2.36f, TycoonStreet.AngukCrossingZ + 1.15f),
                90f, "안국역 4번 출구   |   운현궁  →", 3.55f);
            Sign(section, new Vector3(-43.7f, 1.88f, gate.z + 6.1f),
                180f, "←  운현궁", 1.65f);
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
