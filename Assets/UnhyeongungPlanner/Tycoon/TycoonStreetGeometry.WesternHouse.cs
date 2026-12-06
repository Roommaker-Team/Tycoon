using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        // The villa sits east of the palace on a terrace behind Norakdang.
        private void BuildWesternHouse()
        {
            const float centerX = -10.4f, centerZ = -37.6f;
            const float terrace = 1.45f;
            var garden = SurveyGroup("Yangwan hillside behind Norakdang");
            float[] xs = { centerX - 16f, centerX - 11f, centerX - 6f, centerX + 1f, centerX + 7f, centerX + 12f, centerX + 17f };
            float joinZ = BankJoinZ - TycoonSitePlan.MapOffset.z;
            float[] zs = { centerZ - 14f, centerZ - 9f, centerZ - 5f, centerZ, joinZ };
            var soil = SurfaceFor(planting);
            for (int x = 0; x + 1 < xs.Length; ++x)
                for (int z = 0; z + 1 < zs.Length; ++z)
                    soil.Face(Ground(xs[x], zs[z]), Ground(xs[x], zs[z + 1]),
                        Ground(xs[x + 1], zs[z + 1]), Ground(xs[x + 1], zs[z]), 1);
            Flush(garden);

            AddBoundaryTree(garden, Ground(-24f, -35.7f), 2, 8f, .86f, .85f);
            AddBoundaryTree(garden, Ground(-18f, -29.2f), 0, 126f, .88f, .92f);
            AddBoundaryTree(garden, Ground(-7.6f, -27.5f), 1, 49f, .80f, .84f);
            AddBoundaryTree(garden, Ground(2.2f, -34.2f), 2, 174f, 1.10f, 1.15f);
            AddBoundaryTree(garden, Ground(-21.7f, -42.6f), 0, 241f, .94f, .86f);

            var house = SurveyGroup("Unhyeongung Western House");
            house.localPosition = new Vector3(centerX, terrace, centerZ);
            house.localRotation = Quaternion.Euler(0f, 28f, 0f);
            var render = Material(lightStone.shader, "Yangwan washed cement render", "#EBE8E0",
                lightStone.GetTexture("_BaseMap") as Texture2D, .13f, lightStone.GetTexture("_BumpMap") as Texture2D);
            const float width = 10.4f, length = 15.8f, eave = 7.12f;
            const float face = -width / 2f, veranda = face - 1.25f;
            Box(granite, 0f, -terrace, 0f, width + .56f, terrace + .45f, length + .58f, house);
            Box(render, 0f, .45f, 0f, width, eave - .45f, length, house);
            Box(concrete, 0f, eave - .22f, 0f, width + .35f, .28f, length + .40f);
            Box(concrete, 0f, 3.57f, 0f, width + .18f, .14f, length + .18f);

            // Open arches stand away from the windows, giving the two loggias real shadow depth.
            const float bay = 2.08f, radius = .85f;
            for (int level = 0; level < 2; level++)
            {
                float floor = .45f + level * 3.24f;
                Box(concrete, (face + veranda) / 2f, floor - .17f, 0f, 1.70f, .22f, 10.92f);
                for (int i = -2; i <= 2; ++i)
                {
                    float z = i * bay;
                    Box(gardenGlass, face - .02f, floor + .25f, z, .07f, 2.15f, 1.14f);
                    Box(lightStone, face - .07f, floor + .25f, z, .08f, 2.15f, .07f);
                    BuildVerandaArch(render, veranda, floor + 1.92f, z, radius, .29f);
                    if (level == 1)
                    {
                        Box(concrete, veranda, floor + .73f, z, .18f, .12f, bay);
                        for (int baluster = -2; baluster <= 2; baluster++)
                            Box(render, veranda, floor + .04f, z + baluster * .31f, .11f, .69f, .10f);
                    }
                }
                for (int i = 0; i <= 5; i++)
                {
                    float z = (i - 2.5f) * bay;
                    Box(render, veranda, floor, z, .42f, 3.13f, bay - 2f * radius);
                    Box(concrete, veranda, floor + 1.88f, z, .52f, .12f, .55f);
                }
                Box(render, veranda, floor + 2.76f, 0f, .39f, .40f, 10.78f);
            }
            // Both end walls can be seen obliquely between trees from the rear lane.
            foreach (float side in new[] { -1f, 1f })
            {
                float z = side * (length * .5f + .034f);
                for (int storey = 0; storey < 2; ++storey)
                {
                    float sill = 1.05f + storey * 3.24f;
                    for (int window = -1; window <= 1; ++window)
                    {
                        float x = window * 2.52f;
                        Box(gardenGlass, x, sill, z, 1.12f, 1.76f, .09f);
                        Box(concrete, x, sill - .10f, z + side * .05f, 1.42f, .12f, .18f);
                        Box(render, x, sill, z + side * .065f, .065f, 1.76f, .075f);
                    }
                }
                float wingZ = side * 6.64f;
                Box(render, face - .31f, .45f, wingZ, .62f, 6.66f, 2.42f);
                for (int storey = 0; storey < 2; ++storey)
                    Box(gardenGlass, face - .64f, 1.02f + storey * 3.24f, wingZ, .08f, 1.85f, 1.17f);
            }
            BuildWesternHouseRoof(width, length, eave);
            Flush(house);

            Vector3 Ground(float x, float z)
            {
                if (z >= joinZ)
                {
                    var world = new Vector3(x, 0f, z) + TycoonSitePlan.MapOffset;
                    return new Vector3(x, SurveyBankY(world.x, world.z), z);
                }
                float cross = Mathf.InverseLerp(17f, 5f, Mathf.Abs(x - centerX));
                float depth = Mathf.InverseLerp(13f, 5.8f, Mathf.Abs(z - centerZ));
                return new Vector3(x, .018f + terrace * Mathf.SmoothStep(0f, 1f, cross * depth), z);
            }
        }

        private void BuildVerandaArch(Material render, float x, float spring, float z, float radius, float thickness)
        {
            var surface = SurfaceFor(render);
            const int segments = 12;
            for (int i = 0; i < segments; i++)
            {
                float a = Mathf.PI * i / segments, b = Mathf.PI * (i + 1) / segments;
                var left = new Vector3(x - .20f, spring + radius * Mathf.Sin(a), z - radius * Mathf.Cos(a));
                var right = new Vector3(x - .20f, spring + radius * Mathf.Sin(b), z - radius * Mathf.Cos(b));
                var back = Vector3.right * .40f;
                var topLeft = new Vector3(left.x, spring + radius + thickness, left.z);
                var topRight = new Vector3(right.x, topLeft.y, right.z);
                surface.Face(left, right, topRight, topLeft, 0);
                surface.Face(topLeft + back, topRight + back, right + back, left + back, 0);
                surface.Face(left + back, right + back, right, left, 1);
            }
        }

        private void BuildWesternHouseRoof(float width, float length, float eave)
        {
            // A steep lower pitch and shallow crown give the roof its broken mansard profile.
            var roof = SurfaceFor(slate, snowRoof: true);
            Vector3 Corner(int i, float w, float l, float y) => new Vector3(
                i < 2 ? -w * .5f : w * .5f, y, i == 0 || i == 3 ? -l * .5f : l * .5f);
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                var a = Corner(i, width + .85f, length + .83f, eave + .06f);
                var b = Corner(next, width + .85f, length + .83f, eave + .06f);
                var upperA = Corner(i, width - 1.22f, length - 1.24f, eave + 2.04f);
                var upperB = Corner(next, width - 1.22f, length - 1.24f, eave + 2.04f);
                roof.Face(a, b, upperB, upperA, 1);
                // Close the exposed strip between the mansard and the top of the cornice.
                var corniceA = Corner(i, width + .35f, length + .40f, eave + .06f);
                var corniceB = Corner(next, width + .35f, length + .40f, eave + .06f);
                SurfaceFor(concrete).Face(a, corniceA, corniceB, b, 1);
            }
            Roof(slate, 0f, eave + 2.04f, 0f, width - 1.22f, length - 1.24f, .82f, snowRoof: true);
            foreach (float z in new[] { -4.8f, 0f, 4.8f })
            {
                float x = -width / 2f + .04f;
                Box(lightStone, x + .45f, eave + .16f, z, .90f, 1.02f, 1.03f);
                Box(darkGlass, x - .03f, eave + .29f, z, .07f, .74f, .71f);
                Roof(slate, x + .45f, eave + 1.16f, z, 1.10f, 1.26f, .43f, snowRoof: true);
            }
            foreach (float z in new[] { -4.8f, 4.8f })
            {
                Box(brick, 2.75f, eave + 1.61f, z, .68f, 1.80f, .81f);
                Box(concrete, 2.75f, eave + 3.38f, z, .84f, .15f, .96f);
            }
        }
    }
}
