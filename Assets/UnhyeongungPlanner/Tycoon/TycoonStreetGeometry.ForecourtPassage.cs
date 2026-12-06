using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private void BuildForecourtSpecimenPine(TycoonOperationConfig config, Transform court, Material stone)
        {
            // 7995 looks back at the same solitary trunk and low polygonal edging seen in 8038.
            // Its roots occupy a small island of soil, with compacted sand continuous around it.
            var island = new GameObject("Forecourt specimen pine").transform;
            island.SetParent(court, false);
            var feet = new Vector3(14.65f, .035f, 36.2f);
            var pine = new PineStand(this, config, island);
            pine.Add(feet, 7995, 6.00f, 2.72f, specimen: true);
            pine.Finish();

            var edging = SurfaceFor(stone);
            var earth = Material(stone.shader, "Earth beneath forecourt pine", "#A3957C", config.CourtyardSand);
            var soil = SurfaceFor(earth);
            const int blocks = 8;
            for (int i = 0; i < blocks; ++i)
            {
                float start = (i + .32f) * Mathf.PI * 2f / blocks;
                float end = (i + 1.32f) * Mathf.PI * 2f / blocks;
                var a = Rim(start);
                var b = Rim(end);
                var gap = (b - a).normalized * .007f;
                var outerA = a + gap;
                var outerB = b - gap;
                var innerA = Vector3.Lerp(feet, a, .85f) + gap;
                var innerB = Vector3.Lerp(feet, b, .85f) - gap;
                var up = Vector3.up * .07f;
                edging.Face(outerA + up, innerA + up, innerB + up, outerB + up, 1);
                int axis = Mathf.Abs(a.x - b.x) > Mathf.Abs(a.z - b.z) ? 2 : 0;
                edging.Face(outerA, outerA + up, outerB + up, outerB, axis);
                edging.Face(innerB, innerB + up, innerA + up, innerA, axis);
                soil.Triangle(feet, b, a, 1);
            }
            Flush(island);

            Vector3 Rim(float angle) => feet + new Vector3(Mathf.Cos(angle) * 1.16f, 0f, Mathf.Sin(angle) * 1.04f);
        }

    }
}
