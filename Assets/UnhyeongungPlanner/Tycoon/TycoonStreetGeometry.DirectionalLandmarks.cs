using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private void BuildDirectionalLandmarks()
        {
            BuildNorthernCourtyard();
            BuildGyeDongOffice();
            BuildYulgokLowRoofs();
            BuildInno88();
            BuildCentralTemple();
        }

        // Keep the back court low between Irodang and the taller Yulgok-ro frontage.
        private void BuildNorthernCourtyard()
        {
            var court = SurveyGroup("Yeongnodang roofs beyond Irodang");
            var wood = Material(slate.shader, "North court weathered timber", "#60483C");
            NorthCourtWing(wood, 60.5f, 14f, 15.8f, 4f, 2.73f);
            NorthCourtWing(wood, 65.7f, 3.6f, 18.2f, 5.3f, 3.37f);
            NorthCourtWing(wood, 69.5f, -6.4f, 11.8f, 4.4f, 2.92f);
            Flush(court);
            // The trees nearest the return of the flower wall are red pines in the field photographs.
            // They are built with the forecourt. Taller deciduous crowns remain behind the next wing.
            AddBoundaryTree(court, new Vector3(57.2f, .04f, 19.5f), 0, 97f, 1.11f, .82f, solidTrunk: false);
            AddBoundaryTree(court, new Vector3(76.2f, .04f, 8.4f), 2, 220f, 1.02f, .94f, solidTrunk: false);
        }

        private void NorthCourtWing(Material timber, float x, float z, float length, float depth, float eaves)
        {
            Box(granite, x, .01f, z, length + .54f, .40f, depth + .72f);
            Box(lightStone, x, .4f, z, length, eaves - .4f, depth);
            float front = z - depth * .5f;
            int bays = Mathf.RoundToInt(length / 2.5f);
            for (int bay = 0; bay <= bays; bay++)
            {
                float post = x - length * .5f + length * bay / bays;
                Box(timber, post, .4f, front - .11f, .17f, eaves - .36f, .28f);
                if (bay == bays) continue;
                float bayCenter = post + .5f * length / bays;
                Box(timber, bayCenter, .65f, front - .045f, 1.46f, 1.6f, .11f);
                Box(distantTrim, bayCenter, .78f, front - .111f, 1.25f, 1.36f, .042f);
                Box(timber, bayCenter, .78f, front - .139f, .06f, 1.36f, .04f);
            }
            Box(timber, x, eaves - .20f, z, length + .87f, .23f, depth + .94f);

            TiledGableRoof(x, z, length, depth, eaves, timber);
        }

        private void TiledGableRoof(float x, float z, float length, float depth, float eaves, Material timber)
        {
            // Fluted roof planes rise at the tips and flatten towards the outer eave.
            float run = (depth + 1.68f) / 2f;
            float rise = run * .55f;
            float halfLength = length * .5f + .88f;
            int segments = 2 * Mathf.RoundToInt(halfLength * 2f / .26f);
            var tiles = SurfaceFor(slate, snowRoof: true);
            var edge = SurfaceFor(slate);
            var soffit = SurfaceFor(timber);
            const float thickness = .14f;
            for (int col = 0; col < segments; col++)
            {
                float from = col * 2f / segments - 1f;
                float to = (col + 1) * 2f / segments - 1f;
                for (int side = -1; side <= 1; side += 2)
                for (int row = 0; row < 3; row++)
                {
                    var a = Point(from, row / 3f, side, col);
                    var b = Point(from, (row + 1) / 3f, side, col);
                    var c = Point(to, (row + 1) / 3f, side, col + 1);
                    var d = Point(to, row / 3f, side, col + 1);
                    tiles.FaceToward(Vector3.up, a, b, c, d, 1);
                    // The boards follow the curved roof, below the ridges of the individual tiles.
                    var leftDrop = Vector3.down * (thickness + Flute(col));
                    var rightDrop = Vector3.down * (thickness + Flute(col + 1));
                    var lowerA = a + leftDrop; var lowerB = b + leftDrop;
                    var lowerC = c + rightDrop; var lowerD = d + rightDrop;
                    soffit.FaceToward(Vector3.down, lowerA, lowerB, lowerC, lowerD, 1);
                    if (row == 0) edge.FaceToward(Vector3.forward * side, a, d, lowerD, lowerA, 2);

                    if (col == 0) CloseGable(-1, side, a, b, lowerA, lowerB);
                    if (col == segments - 1) CloseGable(1, side, d, c, lowerD, lowerC);
                }
            }
            Box(slate, x, eaves + rise, z, length + .47f, .22f, .31f, snowRoof: true);

            void CloseGable(int end, int side, Vector3 topA, Vector3 topB, Vector3 lowerA, Vector3 lowerB)
            {
                edge.FaceToward(Vector3.right * end, topA, topB, lowerB, lowerA, 0);
                var baseCenter = new Vector3(x + end * halfLength, eaves + .23f - thickness, z);
                if (end * side < 0) edge.Triangle(lowerA, lowerB, baseCenter, 0);
                else edge.Triangle(baseCenter, lowerB, lowerA, 0);
            }

            static float Flute(int col) => (col % 2) * .063f;

            Vector3 Point(float across, float slope, int side, int col)
            {
                float curl = .23f * Mathf.Pow(Mathf.Abs(across), 5f) * (1f - slope);
                return new Vector3(x + across * (halfLength - .64f * slope),
                    eaves + rise * slope * slope + curl + Flute(col), z + side * run * (1f - slope));
            }
        }

        private void BuildGyeDongOffice()
        {
            // Across Yulgok-ro, behind the lower Unni-dong blocks.
            Vector3 p = gate + Bearing(14f) * 270f;
            var office = StreetGroup("Hyundai Building");
            const float width = 39f, depth = 17f, storey = 2.88f;
            float height = 15 * storey;
            var limestone = Material(granite.shader, "Gye-dong pale limestone", "#F5EDD9", smoothness:.15f);
            var sill = Material(granite.shader, "Gye-dong stone reveals", "#C9C5B6", smoothness:.16f);
            var transom = Material(metal.shader, "Gye-dong blue grey window frames", "#657D87", smoothness:.35f);
            var upperPane = Material(metal.shader, "Gye-dong sky-blue spandrel glass", "#82A9B7", smoothness:.72f);
            upperPane.SetFloat("_Metallic", .19f);
            const int bays = 10;
            float glassZ = p.z - depth * .5f;
            float bay = width / bays;
            float arcadeBase = height - 3.3f * storey;
            float archBase = height - 1.14f * storey;
            float glassWidth = bay - .72f;
            Box(limestone, p.x, 0f, p.z, width, height, depth);
            Box(shadedGlass, p.x, .21f, glassZ - .02f, width - .42f, arcadeBase - .1f, .10f);
            Box(glass, p.x, .21f, p.z + depth * .5f, width - .42f, height - .70f, .10f);
            for (int side = -1; side <= 1; side += 2)
                Box(glass, p.x + side * width * .5f, .21f, p.z, .10f, height - .70f, depth - .40f);
            for (int floor = 0; floor <= 11; floor++)
                Box(limestone, p.x, floor * storey, p.z, width + .30f, .72f, depth + .30f);
            for (int b = 0; b <= bays; b++)
                Box(limestone, p.x - width * .5f + b * bay, 0f, glassZ - .14f, .62f, height, .45f);
            for (int pier = -2; pier <= 2; pier++)
                Box(sill, p.x, 0f, p.z + depth * pier / 4.1f, width + .38f, height, .74f);
            for (int b = 0; b < bays; b++)
            {
                float x = p.x - width * .5f + (b + .5f) * bay;
                bool arched = b > 0 && b < bays - 1;
                float crown = arched ? archBase : archBase + .65f;
                float face = glassZ - .145f;
                Box(shadedGlass, x, arcadeBase, face, glassWidth, crown - arcadeBase, .12f);
                if (arched)
                {
                    var glazing = SurfaceFor(shadedGlass);
                    var surround = SurfaceFor(sill);
                    var centre = new Vector3(x, crown, face-.061f);
                    float radius = glassWidth * .5f;
                    for (int arc = 0; arc < 12; arc++)
                    {
                        float a = Mathf.PI * arc / 12f, next = Mathf.PI * (arc + 1) / 12f;
                        var first = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                        var second = new Vector3(Mathf.Cos(next), Mathf.Sin(next), 0f);
                        glazing.Triangle(centre, centre + second * radius, centre + first * radius, 2);
                        var forward = Vector3.back * .20f;
                        surround.Face(centre + first * radius, centre + second * radius,
                            centre + second * (radius+.18f) + forward, centre + first * (radius+.18f) + forward, 2);
                    }
                }
                for (int f = 1; f <= 2; f++)
                {
                    float y = arcadeBase + f * storey;
                    Box(transom, x, y, face - .12f, glassWidth + .04f, .14f, .17f);
                    Box(upperPane, x, y - .82f, face - .068f, glassWidth - .03f, .70f, .04f);
                }
                Box(transom, x, arcadeBase, face-.13f, .06f, crown - arcadeBase, .14f);
                Box(sill, x, arcadeBase - .15f, face, glassWidth + .28f, .22f, .58f);
            }
            // The raised centre and stepped limestone ends form the bright silhouette above the conifers.
            Box(limestone, p.x, height-.55f, p.z, width+.57f, .63f, depth+.58f);
            Box(limestone, p.x + 1.65f, height+.08f, p.z, width-7.2f, 1.13f, depth-.82f);
            Box(sill, p.x + 1.65f, height+1.21f, p.z, width-6.87f, .18f, depth-.60f);
            Box(limestone, p.x + 3.1f, height + 1.39f, p.z + 1.7f, 18.3f, 1.04f, 8.3f);
            Flush(office);
        }

        private void BuildYulgokLowRoofs()
        {
            // Two staggered lanes of Unni-dong rooftops seen over Irodang's northeast wall.
            var lane = StreetGroup("Unni-dong low roofs below INNO88");
            LaneBuilding(86.2f, 46.4f, 10.4f, 12.8f, 2, masonry, slate, true);
            LaneBuilding(94.8f, 32.7f, 12.7f, 11.5f, 3, lightStone, metal, false);
            LaneBuilding(88.3f, 17.9f, 10.2f, 13.5f, 2, brick, greenRoof, false);
            LaneBuilding(92.2f, 3.0f, 12.6f, 11.4f, 1, masonry, dustyRoof, true);
            LaneBuilding(99.2f, -12.5f, 10.4f, 13.8f, 2, distantStone, slate, true);

            LaneBuilding(115.5f, 30.2f, 13.8f, 15.3f, 2, brick, slate, true);
            LaneBuilding(126.0f, 12.3f, 12.9f, 15.9f, 3, distantStone, metal, false);
            LaneBuilding(116.4f, -5.0f, 11.8f, 12.4f, 2, lightStone, dustyRoof, true);
            LaneBuilding(122.5f, -23.1f, 13.2f, 16.0f, 3, masonry, greenRoof, false);
            Flush(lane);
        }

        private void LaneBuilding(float x, float z, float width, float depth, int floors, Material wall,
            Material roof, bool pitched)
        {
            const float storey = 2.85f;
            float height = floors * storey + .43f;
            float west = x - width / 2f, south = z - depth / 2f;
            Box(wall, x, 0f, z, width, height, depth);
            for (int floor = 0; floor < floors; floor++)
            {
                float sill = .90f + floor * storey;
                for (int bay = -1; bay <= 1; bay++)
                {
                    float bayZ = z + bay * depth * .31f;
                    Box(distantTrim, west - .055f, sill - .10f, bayZ, .12f, 1.48f, 2.40f);
                    Box(distantGlass, west - .125f, sill, bayZ, .03f, 1.24f, 2.18f);
                    Box(wall, west - .16f, sill, bayZ, .05f, 1.24f, .08f);
                    Box(distantTrim, x + bay * width * .29f, sill, south - .035f, 1.60f, 1.32f, .09f);
                }
            }
            if (pitched)
            {
                Roof(roof, x, height, z, width + .70f, depth + .78f, 1.47f, snowRoof: true);
                return;
            }
            Box(roof, x, height, z, width + .30f, .29f, depth + .32f, snowRoof: true);
            Box(wall, x + width * .15f, height + .29f, z + depth * .19f, 3.2f, 1.46f, 3.68f);
            Box(roof, x + width * .15f, height + 1.75f, z + depth * .19f, 3.48f, .19f, 3.96f, snowRoof: true);
        }

        private void BuildInno88()
        {
            // Contemporary glass frontage and pale framing above the roofs on the 60째 sightline.
            Vector3 p = gate + Bearing(60f) * 141f;
            var office = StreetGroup("INNO88 Tower on Yulgok-ro");
            const float width = 24f, depth = 15.3f, storey = 2.26f;
            const float height = storey * 13f;
            Box(shadedGlass, p.x, .0f, p.z, width, height, depth);
            for (int floor = 0; floor <= 13; floor++)
                Box(metal, p.x, floor * storey, p.z, width + .09f, .16f, depth + .09f);
            for (int bay = -4; bay <= 4; bay++)
                Box(distantLight, p.x + width * bay / 8.15f, 0f, p.z, .34f, height, depth + .34f);
            for (int bay = -3; bay <= 3; bay++)
                Box(distantLight, p.x, 0f, p.z + depth * bay / 6.18f, width + .32f, height, .27f);
            Box(concrete, p.x, height, p.z, width + .42f, .58f, depth + .42f);
            Box(distantTrim, p.x + 2.2f, height + .58f, p.z + 1.6f, width * .48f, 1.02f, depth * .45f);
            Flush(office);
        }

        private void BuildCentralTemple()
        {
            // Set back behind Suun Hall. The axial tower peeks out towards the end of the block.
            var temple = StreetGroup("Cheondogyo Central Great Temple behind Suun Hall");
            const float x = -145f, z = -59.6f, east = x + 11f;
            Box(granite, x, 0f, z, 23f, .75f, 14.9f);
            Box(brick, x, .75f, z, 22f, 8.8f, 14.2f);
            Roof(slate, x, 9.55f, z, 22.8f, 14.9f, 3.15f, snowRoof: true);
            Box(brick, east - .25f, .75f, z, 5.6f, 12.5f, 5.8f);
            Box(granite, east - .25f, 12.88f, z, 5.98f, .48f, 6.14f);
            Box(brick, east - .25f, 13.36f, z, 4.85f, 2.65f, 5.17f);
            Roof(slate, east - .25f, 16.01f, z, 5.40f, 5.72f, 1.9f, snowRoof: true);
            Box(metal, east - .25f, 17.86f, z, .16f, 1.5f, .16f);
            for (int wing = -1; wing <= 1; wing += 2)
            {
                Box(granite, east + .11f, .75f, z + wing * 6.85f, .35f, 8.75f, .52f);
                ArchedEastWindow(east + .10f, 3.1f, z + wing * 4.75f, 1.88f, 2.51f);
            }
            ArchedEastWindow(east + 2.62f, 5.10f, z, 2.8f, 3.15f);
            Flush(temple);
        }

        private void ArchedEastWindow(float x, float sill, float z, float width, float height)
        {
            float radius = width * .5f;
            Box(darkGlass, x, sill, z, .085f, height, width);
            var glassFace = SurfaceFor(darkGlass);
            var arch = SurfaceFor(granite);
            var center = new Vector3(x + .055f, sill + height, z);
            for (int segment = 0; segment < 10; segment++)
            {
                float a = Mathf.PI * segment / 10f, b = Mathf.PI * (segment + 1) / 10f;
                var left = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a));
                var right = new Vector3(0f, Mathf.Sin(b), Mathf.Cos(b));
                glassFace.Triangle(center, center + radius * right, center + radius * left, 0);
                arch.Face(center + radius * left, center + radius * right,
                    center + (radius + .18f) * right, center + (radius + .18f) * left, 0);
            }
        }
    }
}
