using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private void BuildDuksungCampus()
        {
            var campus = StreetGroup("Duksung Unhyeon campus and Kyungwoon School");
            Span(campus, paving, -37f, 82f, -92f, -46f, .05f, .28f);

            // The south path beside Noandang (-42.5, -18.5) sees the two near wings
            // across the schoolyard. The east courtyard also sees their end walls.
            SchoolWing(campus, -29f, -54f, 16f, 18f, 4, brick);
            SchoolWing(campus, 17.5f, -61f, 31f, 16f, 3, lightStone);
            SchoolWing(campus, 65f, -67f, 21f, 15f, 4, masonry);
            SchoolWing(campus, 48f, -85f, 21f, 11f, 3, brick);

            // A recessed entrance and a glazed stair tower break the roof silhouette.
            Box(concrete, -32.7f, .05f, -43.4f, 7f, 3.6f, 3.3f, campus);
            Box(shadedGlass, -32.7f, .45f, -41.73f, 5.5f, 2.65f, .12f);
            Box(slate, -32.7f, 3.5f, -43.15f, 8.1f, .32f, 4.25f, snowRoof: true);
            SchoolStair(campus, -23.4f, -45.1f, 4);
            SchoolStair(campus, 30.8f, -53.1f, 3);
            Box(lightStone, 16f, .05f, -51.8f, 8.4f, 3.04f, 2.9f, campus);
            Box(gardenGlass, 16f, .18f, -50.31f, 6.2f, 2.55f, .12f);
            Box(concrete, 16f, 2.90f, -51.3f, 9.3f, .34f, 4.5f, snowRoof: true);

            Span(campus, planting, -37f, -19f, -41f, -35f, .17f, .35f);
            Span(campus, planting, 2f, 14f, -51.9f, -46.2f, .17f, .35f);
            Span(campus, planting, 39f, 53f, -56f, -48f, .17f, .35f);
            AddBoundaryTree(campus, new Vector3(-34.5f, .17f, -37.8f), 1, 37f, .93f, .88f);
            AddBoundaryTree(campus, new Vector3(-24.6f, .17f, -38.9f), 0, 116f, .77f, .8f);
            AddBoundaryTree(campus, new Vector3(4.7f, .17f, -47.8f), 2, 14f, .85f, 1.03f);
            AddBoundaryTree(campus, new Vector3(11.6f, .17f, -49.7f), 1, 61f, .7f, .69f);
            AddBoundaryTree(campus, new Vector3(42.1f, .17f, -51.2f), 0, 41f, .70f, .83f);
            AddBoundaryTree(campus, new Vector3(49.7f, .17f, -51.7f), 2, 103f, .93f, 1.08f);

            // Low bars and stone piers bound the planting without filling the sightline.
            for (int i = 0; i < 6; i++)
            {
                float x = -37f + i * 3.6f;
                Box(granite, x, .05f, -35f, .30f, 1.22f, .30f, campus);
                if (i == 5) break;
                Box(metal, x + 1.8f, .53f, -35f, 3.4f, .07f, .06f);
                Box(metal, x + 1.8f, .95f, -35f, 3.4f, .07f, .06f);
            }
            Flush(campus);
            BuildSchoolNeighbourhood();
            // The elementary school's stepped footprint runs behind the Western House, along a different axis.
            var elementary = SurveyGroup("Unhyeon Elementary School");
            elementary.localPosition = new Vector3(-25.6f, 0f, -82.4f);
            elementary.localRotation = Quaternion.Euler(0f, 22.6f, 0f);
            SchoolWing(elementary, 0f, 0f, 36.5f, 10.4f, 3, lightStone);
            SchoolWing(elementary, 12.65f, 7.55f, 11.2f, 4.7f, 3, lightStone, raisedBase: .18f);
            Flush(elementary);
        }

        private void BuildSchoolNeighbourhood()
        {
            var edge = StreetGroup("Gyodong school edge and Ikseon low roofs");
            // At the east courtyard the back of the grounds is seen past the four-storey wing.
            // Layer the more distant school building behind lower alley-facing houses.
            SchoolWing(null, 99f, -81f, 21f, 11f, 3, lightStone);
            LowStreetHouse(93f, -63f, 11.6f, 8.1f, 1, masonry, slate, 1.55f);
            LowStreetHouse(106.4f, -62f, 10.1f, 7.3f, 1, brick, dustyRoof, 1.32f);
            LowStreetHouse(119.3f, -77.7f, 13f, 9.3f, 2, distantLight, greenRoof, 0f);
            LowStreetHouse(123.5f, -57.3f, 9.8f, 8.8f, 1, lightStone, slate, 1.7f);
            LowStreetHouse(136.7f, -73.3f, 14.6f, 11f, 2, masonry, slate, .98f);
            LowStreetHouse(150f, -64.6f, 9.2f, 8.1f, 2, brick, metal, 0f);
            AddBoundaryTree(edge, new Vector3(83.8f, .04f, -60.8f), 2, 138f, .79f, .84f, solidTrunk: false);
            AddBoundaryTree(edge, new Vector3(114f, .04f, -70f), 0, 72f, .69f, .80f, solidTrunk: false);
            // Across the east-wall corner, a raised classroom and a lower rear link
            // step down into the alley. The tree stands forward of the classroom windows.
            SchoolWing(null, 111.25f, -34.35f, 7.1f, 11f, 1, lightStone, raisedBase: 2.65f);
            Box(lightStone, 115.1f, .05f, -42.6f, 6f, 2.50f, 11f);
            Box(concrete, 115.1f, 2.55f, -42.6f, 6.36f, .24f, 11.36f, snowRoof: true);
            AddBoundaryTree(edge, new Vector3(96.5f, .04f, -28f), 1, 79f, .82f, .69f,
                "Unhyeon school courtyard tree", solidTrunk: false);
            Flush(edge);
        }

        private void LowStreetHouse(float x, float z, float width, float depth, int floors,
            Material wall, Material roof, float ridge)
        {
            float eave = .55f + 2.83f * floors;
            Box(wall, x, -.06f, z, width, eave + .06f, depth);
            if (ridge > 0f)
                Roof(roof, x, eave, z, width + .57f, depth + .62f, ridge, snowRoof: true);
            else
            {
                Box(roof, x, eave, z, width + .3f, .23f, depth + .3f, snowRoof: true);
                Box(concrete, x + width * .23f, eave + .23f, z - depth * .18f, 2.6f, 1.05f, 2.3f);
            }
            for (int floor = 0; floor < floors; floor++)
            {
                float sill = .92f + 2.83f * floor;
                for (float bay = -width / 2f + 1.6f; bay < width / 2f - .85f; bay += 3.25f)
                    Box(distantGlass, x + bay, sill, z + depth / 2f + .035f, 1.8f, 1.24f, .08f);
                for (float bay = -depth / 2f + 1.45f; bay < depth / 2f - .80f; bay += 2.9f)
                    Box(distantTrim, x - width / 2f - .035f, sill, z + bay, .08f, 1.22f, 1.52f);
            }
        }

        private void SchoolWing(Transform collision, float x, float z, float width, float depth, int floors,
            Material wall, float raisedBase = 0f)
        {
            const float storey = 3.05f;
            float roof = raisedBase + floors * storey + .24f;
            float front = z + depth / 2f;
            Box(wall, x, .05f, z, width, roof - .05f, depth, collision);
            Box(concrete, x, roof - .13f, z, width + .46f, .31f, depth + .46f, snowRoof: true);
            Box(metal, x - width * .19f, roof + .18f, z - .8f, 4.1f, 1.25f, 3.1f);
            Box(slate, x - width * .19f, roof + 1.37f, z - .8f, 4.43f, .15f, 3.39f, snowRoof: true);

            for (int floor = 0; floor < floors; floor++)
            {
                float sill = raisedBase + .92f + floor * storey;
                Box(concrete, x, sill - .17f, front + .07f, width, .16f, .22f);
                for (float bay = -width / 2f + 2.27f; bay <= width / 2f - 1.70f; bay += 4.35f)
                {
                    Box(gardenGlass, x + bay, sill, front + .04f, 3.33f, 1.53f, .12f);
                    Box(metal, x + bay, sill + 1.02f, front + .12f, 3.33f, .06f, .07f);
                    Box(concrete, x + bay, sill, front + .12f, .11f, 1.53f, .07f);
                }

                // Both end walls are seen while moving between the two palace courtyards.
                for (int side = -1; side <= 1; side += 2)
                {
                    float edge = x + side * (width / 2f + .035f);
                    Box(concrete, edge, sill - .17f, z, .21f, .16f, depth);
                    for (float bay = -depth / 2f + 2.1f; bay < depth / 2f - 1.30f; bay += 3.65f)
                    {
                        Box(shadedGlass, edge, sill + .10f, z + bay, .11f, 1.30f, 2.33f);
                        Box(metal, edge + side * .07f, sill + .10f, z + bay, .06f, 1.30f, .11f);
                    }
                }
            }
        }

        private void SchoolStair(Transform campus, float x, float front, int floors)
        {
            float height = floors * 3.05f + 1.48f;
            Box(concrete, x, .05f, front, 3.25f, height, 2.1f, campus);
            Box(shadedGlass, x, .9f, front + 1.07f, 2.28f, height - 1.5f, .12f);
            Box(metal, x, .9f, front + 1.15f, .11f, height - 1.5f, .07f);
            for (float landing = 2.2f; landing < height - .2f; landing += 1.525f)
                Box(concrete, x, landing, front + 1.15f, 2.48f, .15f, .14f);
            Box(slate, x, height + .05f, front, 3.52f, .18f, 2.34f, snowRoof: true);
        }
    }
}
