using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private const float SchoolWallX = -44.8f;
        private const float SchoolGateZ = -86f;

        private void BuildSchoolFrontage(Material sidewalk)
        {
            var frontage = Group("Samil-daero schools and Gyodong gate");
            var timber = Material(metal.shader, "Stained school fence slats", "#614438", smoothness: .19f);
            var iron = Material(metal.shader, "Painted school gate iron", "#313938", smoothness: .38f);
            var enamel = Material(metal.shader, "School history panel enamel", "#E9DEBB", smoothness: .26f);
            var brass = Material(metal.shader, "School gate bronze", "#B29A66", smoothness: .39f);

            // The existing 3.5 m footway ends at -94. Keep its grade and stop short of
            // the first arcade column at -123. The apron stays on the school's side.
            Span(frontage, sidewalk, -50f, -46.5f, -120.7f, -94f, .155f, .45f);
            Span(frontage, curb, -50.11f, -49.89f, -120.7f, -94f, .177f, .23f);
            Span(frontage, sidewalk, -46.5f, SchoolWallX, -119f, -30f, .155f, .26f);
            Span(frontage, paving, SchoolWallX, -37f, -119f, -30f, .075f, .22f);
            Span(frontage, sidewalk, SchoolWallX, -36.97f, -51f, -46f, .15f, .21f);
            Span(frontage, sidewalk, SchoolWallX, -36.97f, SchoolGateZ - 3.2f, SchoolGateZ + 3.2f, .15f, .21f);

            SchoolFence(frontage, -46f, -30f, iron, false);
            SchoolFence(frontage, -67.5f, -51f, iron, false);
            SchoolFence(frontage, SchoolGateZ + 3.2f, -67.5f, timber, true);
            SchoolFence(frontage, -117f, SchoolGateZ - 3.2f, timber, true);

            SchoolGatePier(frontage, SchoolGateZ - 3.2f);
            SchoolGatePier(frontage, SchoolGateZ + 3.2f);
            BuildIronSchoolGate(frontage, iron, brass);

            // The illustrated history wall belongs to Gyodong, farther south than the campus entrance.
            SchoolHistoryPanel(frontage, -78.1f, "1894   관립교동소학교 개교", enamel, brass);
            SchoolHistoryPanel(frontage, -94.7f, "1994   개교 100주년", enamel, brass);
            SchoolHistoryPanel(frontage, -100.3f, "2015   학교 역사의 벽", enamel, brass);
            Box(darkGlass, SchoolWallX - .27f, .90f, -81.45f, .09f, .41f, 1.94f);
            FacadeSign(frontage, "서울교동초등학교", new Vector3(SchoolWallX - .322f, 1.11f, -81.45f),
                1.80f, .32f, 90f, new Color(.91f, .83f, .61f));

            var clay = Material(paving.shader, "Compacted schoolyard earth", "#B29E7D",
                asphalt.GetTexture("_BaseMap") as Texture2D);
            Span(frontage, clay, -36.97f, -9f, -103f, -72f, .083f, .16f);
            // One worn court marking is visible between the gate bars.
            for (int side = -1; side <= 1; side += 2)
            {
                Box(paint, -23f + side * 9f, .092f, -86f, .075f, .004f, 16f);
                Box(paint, -23f, .092f, -86f + side * 8f, 18f, .004f, .075f);
            }
            Box(paint, -23f, .092f, -86f, 18f, .004f, .075f);
            AddBoundaryTree(frontage, new Vector3(-40.55f, .08f, -39f), 0, 47f, .88f, .82f);
            AddBoundaryTree(frontage, new Vector3(-39.2f, .08f, -66.5f), 1, 126f, .87f, .74f);
            AddBoundaryTree(frontage, new Vector3(-39.45f, .08f, -95.9f), 2, 67f, .98f, .92f);
            AddBoundaryTree(frontage, new Vector3(-38.25f, .08f, -111f), 0, 214f, .81f, .83f);
            Flush(frontage);
        }

        private void SchoolFence(Transform parent, float start, float end, Material slats, bool historyWall)
        {
            float length = end - start, z = (start + end) * .5f;
            float sill = historyWall ? .97f : .61f;
            float eave = historyWall ? 1.77f : 1.41f;
            Box(granite, SchoolWallX, .065f, z, .39f, .26f, length);
            Box(historyWall ? brick : masonry, SchoolWallX, .325f, z, .32f, sill - .325f, length);
            Box(curb, SchoolWallX, sill - .055f, z, .39f, .075f, length);
            int bays = Mathf.RoundToInt(length / 2.62f);
            float bayWidth = length / bays;
            for (int bay = 0; bay <= bays; bay++)
            {
                float bayZ = start + bay * bayWidth;
                Box(historyWall ? brick : granite, SchoolWallX, .24f, bayZ, .38f, eave - .22f, .32f);
                Box(slate, SchoolWallX, eave, bayZ, .48f, .085f, .42f, snowRoof: true);
                if (bay == bays) break;
                const int bars = 12;
                for (int bar = 1; bar <= bars; bar++)
                {
                    float barZ = bayZ + .14f + (bayWidth - .28f) * bar / (bars + 1);
                    Box(slats, SchoolWallX, sill, barZ, .065f, eave - sill, historyWall ? .088f : .038f);
                }
            }
            Box(slats, SchoolWallX, sill + .09f, z, .085f, .06f, length);
            Box(slats, SchoolWallX, eave - .12f, z, .085f, .07f, length);
            if (historyWall)
            {
                Box(slate, SchoolWallX, eave + .015f, z, .44f, .068f, length, snowRoof: true);
                SchoolFenceCoping(start, end, eave + .08f);
            }
            var boundary = parent.gameObject.AddComponent<BoxCollider>();
            boundary.center = new Vector3(SchoolWallX, (.07f + eave) * .5f, z);
            boundary.size = new Vector3(.36f, eave - .07f, length);
        }

        private void SchoolFenceCoping(float start, float end, float eave)
        {
            var tile = SurfaceFor(slate, true);
            var ridgeStart = new Vector3(SchoolWallX, eave + .12f, start);
            var ridgeEnd = new Vector3(SchoolWallX, eave + .12f, end);
            Box(slate, SchoolWallX, eave + .10f, (start + end) * .5f, .11f, .076f, end - start, snowRoof: true);
            for (int side = -1; side <= 1; side += 2)
            {
                float lipX = SchoolWallX + side * .265f;
                var lipStart = new Vector3(lipX, eave, start);
                var lipEnd = new Vector3(lipX, eave, end);
                if (side > 0) tile.Face(ridgeStart, ridgeEnd, lipEnd, lipStart, 1);
                else tile.Face(lipStart, lipEnd, ridgeEnd, ridgeStart, 1);
                for (float z = start + .12f; z < end - .05f; z += .235f)
                {
                    var top = new Vector3(SchoolWallX, eave + .134f, z);
                    var lip = new Vector3(lipX + side * .028f, eave + .006f, z);
                    var width = Vector3.forward * .04f;
                    var raised = Vector3.up * .023f;
                    if (side > 0)
                    {
                        tile.Face(top - width, top + raised, lip + raised, lip - width, 1);
                        tile.Face(top + raised, top + width, lip + width, lip + raised, 1);
                    }
                    else
                    {
                        tile.Face(lip - width, lip + raised, top + raised, top - width, 1);
                        tile.Face(lip + raised, lip + width, top + width, top + raised, 1);
                    }
                }
            }
        }

        private void SchoolGatePier(Transform parent, float z)
        {
            Box(curb, SchoolWallX, .10f, z, .96f, .28f, .97f);
            Box(masonry, SchoolWallX, .38f, z, .84f, .53f, .86f);
            Box(granite, SchoolWallX, .86f, z, .88f, .105f, .89f);
            Box(brick, SchoolWallX, .965f, z, .75f, 1.57f, .77f);
            Box(granite, SchoolWallX, 2.49f, z, .83f, .15f, .85f);
            Box(slate, SchoolWallX, 2.64f, z, 1.10f, .105f, 1.17f, snowRoof: true);
            Roof(slate, SchoolWallX, 2.745f, z, 1.1f, 1.17f, .25f, snowRoof: true);
            Box(slate, SchoolWallX, 2.97f, z, .11f, .08f, .65f, snowRoof: true);
            var pier = parent.gameObject.AddComponent<BoxCollider>();
            pier.center = new Vector3(SchoolWallX, 1.37f, z);
            pier.size = new Vector3(.86f, 2.54f, .89f);
        }

        private void BuildIronSchoolGate(Transform parent, Material iron, Material brass)
        {
            float gateX = SchoolWallX + .05f;
            const float halfOpening = 2.84f;
            for (int side = -1; side <= 1; side += 2)
            {
                float center = SchoolGateZ + side * halfOpening / 2f;
                Box(iron, gateX, .34f, center, .09f, .115f, halfOpening - .03f);
                Box(iron, gateX, 1.11f, center, .08f, .07f, halfOpening - .03f);
                Box(iron, gateX, .34f, SchoolGateZ + side * .04f, .095f, 1.30f, .065f);
                // The gently scalloped top rail rises towards each masonry hinge pier.
                const int intervals = 14;
                for (int bar = 0; bar <= intervals; bar++)
                {
                    float t = bar / (float)intervals;
                    float z = SchoolGateZ + side * Mathf.Lerp(.065f, halfOpening, t);
                    float top = 1.65f + .43f * t * t;
                    Box(iron, gateX, .40f, z, .041f, top - .39f, .035f);
                    if (bar == intervals) break;
                    float nextT = (bar + 1f) / intervals;
                    float nextZ = SchoolGateZ + side * Mathf.Lerp(.065f, halfOpening, nextT);
                    GateIronStroke(iron, gateX, z, top, nextZ, 1.65f + .43f * nextT * nextT, .058f);
                }
                // Leaf-shaped scrollwork on each wing is visible from the gate approach.
                for (int leaf = 0; leaf < 3; leaf++)
                {
                    float z = SchoolGateZ + side * (.65f + .72f * leaf);
                    float tip = z + side * .29f;
                    GateIronStroke(brass, gateX - .055f, z, .76f, z + side * .04f, .98f, .028f);
                    GateIronStroke(brass, gateX - .055f, z + side * .04f, .98f, tip, 1.085f, .028f);
                    GateIronStroke(brass, gateX - .055f, tip, 1.085f, z + side * .25f, .86f, .028f);
                    GateIronStroke(brass, gateX - .055f, z + side * .25f, .86f, z, .76f, .028f);
                }
            }
            var closedGate = parent.gameObject.AddComponent<BoxCollider>();
            closedGate.center = new Vector3(gateX, 1.13f, SchoolGateZ);
            closedGate.size = new Vector3(.085f, 1.58f, halfOpening * 2f);
        }

        private void GateIronStroke(Material material, float x, float z0, float y0, float z1, float y1, float width)
        {
            var a = new Vector3(x, y0, z0);
            var b = new Vector3(x, y1, z1);
            var normal = Vector3.Cross(b - a, Vector3.right).normalized * (width * .5f);
            var surface = SurfaceFor(material);
            surface.Face(a - normal, b - normal, b + normal, a + normal, 0);
            var back = Vector3.right * .035f;
            surface.Face(a + normal + back, b + normal + back, b - normal + back, a - normal + back, 0);
            surface.Face(a + normal, b + normal, b + normal + back, a + normal + back, 0);
            surface.Face(a - normal + back, b - normal + back, b - normal, a - normal, 0);
        }

        private void SchoolHistoryPanel(Transform parent, float z, string caption, Material enamel, Material brass)
        {
            Box(darkGlass, SchoolWallX - .15f, .72f, z, .075f, .83f, 2.36f);
            Box(enamel, SchoolWallX - .20f, .75f, z, .068f, .77f, 2.30f);
            Box(brass, SchoolWallX - .238f, .81f, z - .85f, .015f, .62f, .057f);
            FacadeSign(parent, caption, new Vector3(SchoolWallX - .244f, 1.13f, z + .09f),
                1.89f, .33f, 90f, new Color(.18f, .22f, .20f));
        }
    }
}
