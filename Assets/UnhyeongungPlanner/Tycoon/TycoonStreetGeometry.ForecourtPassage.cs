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
            var feet = new Vector3(14.65f, .035f, 41.20f);
            var pine = new PineStand(this, config);
            pine.Add(feet, 7995, 6.00f, 2.72f, island);
            pine.Finish(island);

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

        private void BuildRearPassageGallery(Transform court, Material stone, Texture2D grain)
        {
            // The photographed gate opens on a shaded timber bay. There is a gallery to walk
            // into, with a leftward return behind the wall and daylight at the open west end.
            var gallery = new GameObject("Sheltered return behind flower wall passage").transform;
            gallery.SetParent(court, false);
            var boards = Material(stone.shader, "Shaded weathered gallery boards", "#665449", grain, .11f);
            var frame = Material(stone.shader, "Gallery posts and beams", "#9F8370", grain, .10f);
            var inner = Material(stone.shader, "Dark backs of passage boards", "#423B35", grain, .10f);
            const float left = 6.45f, right = 17.45f, innerZ = LandingBack - 2.14f, backZ = LandingBack - .35f;
            const float front = 56.12f, eave = 2.53f;
            float midX = (left + right) * .5f;
            float width = right - left;
            // Through the outer gate a second open bay reveals the darker back wall of the room.
            // Its door frame, side walls and floor remain accessible around the turn of the gallery.
            const float doorway = 14.86f, jambOffset = 1.03f;
            BoardedWall(left, doorway - jambOffset);
            BoardedWall(doorway + jambOffset, right);
            Box(inner, doorway, .02f, backZ, jambOffset * 2f + .24f, 2.62f, .18f, gallery);
            foreach (int side in new[] { -1, 1 })
            {
                float jambX = doorway + side * jambOffset;
                Box(boards, jambX, .03f, (innerZ + backZ) * .5f, .13f, 2.41f, backZ - innerZ, gallery);
                Box(frame, jambX, .03f, innerZ - .11f, .16f, 2.25f, .21f, gallery);
            }
            Box(frame, doorway, 2.26f, innerZ - .11f, jambOffset * 2f + .20f, .19f, .22f, gallery);
            Box(inner, doorway, 2.45f, innerZ, jambOffset * 2f, .20f, .16f);
            foreach (float px in new[] { left, left + 3.15f, right - .10f })
            {
                Box(stone, px, .016f, front, .34f, .15f, .34f, gallery);
                Box(frame, px, .16f, front, .23f, eave - .11f, .24f, gallery);
                Box(frame, px, .12f, innerZ - .15f, .19f, eave, .16f);
            }
            Box(frame, midX, eave - .18f, front, width + .34f, .23f, .28f);
            float ridgeZ = (front + backZ) * .5f;
            var tile = SurfaceFor(slate, snowRoof: true);
            var underside = SurfaceFor(boards);
            float halfDepth = (backZ - front) * .5f + .55f;
            const int strips = 72;
            for (int n = 0; n < strips; n++)
            {
                float x0 = Mathf.Lerp(left - .59f, right + .59f, (float)n / strips);
                float x1 = Mathf.Lerp(left - .59f, right + .59f, (n + 1f) / strips);
                foreach (int s in new[] { -1, 1 })
                {
                    var a = new Vector3(x0, eave + (n % 2) * .042f, ridgeZ + halfDepth * s);
                    var b = new Vector3(x1, eave + ((n + 1) % 2) * .042f, a.z);
                    var c = new Vector3(x1, eave + 1.04f, ridgeZ);
                    var d = new Vector3(x0, eave + 1.04f, ridgeZ);
                    if (s < 0) { (a, b) = (b, a); (c, d) = (d, c); }
                    tile.Face(a, b, c, d, 1);
                    var drop = Vector3.down * .095f;
                    underside.Face(d + drop, c + drop, b + drop, a + drop, 1);
                    tile.Face(b, a, a + drop, b + drop, 2);
                }
            }
            Box(slate, midX, eave + 1.01f, ridgeZ, width + .94f, .13f, .20f, snowRoof: true);
            Flush(gallery);

            void BoardedWall(float a, float b)
            {
                float x = (a + b) * .5f;
                Box(inner, x, .03f, innerZ, b - a, 2.62f, .16f, gallery);
                int count = Mathf.CeilToInt((b - a) / .22f);
                float board = (b - a) / count;
                for (int i = 0; i < count; i++)
                    Box(boards, a + (i + .5f) * board, .085f, innerZ - .093f, board - .012f, 2.39f, .04f);
                Box(frame, x, .76f, innerZ - .13f, b - a, .096f, .10f);
                Box(frame, x, 2.26f, innerZ - .13f, b - a, .12f, .10f);
            }
        }

        private void BuildPassageThreshold(Transform passage, Material timber, Texture2D grain)
        {
            // The grey-panelled gate in 7993/7994 has a short boarded rise over the sill.
            var bleached = Material(timber.shader, "Worn passage threshold boards", "#D4BDA2", grain);
            var threshold = SurfaceFor(bleached);
            const int boards = 14;
            const float halfLength = 1.05f, halfWidth = 1.08f;
            var collision = new Surface();
            for (int i = 0; i < boards; ++i)
            {
                float a = halfLength * (2f * i / boards - 1f);
                float b = halfLength * (2f * (i + 1) / boards - 1f);
                Strip(collision, a, b);
                Strip(threshold, a + .002f, b - .002f);
            }
            var mesh = collision.Mesh();
            assets.Add(mesh);
            passage.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;

            void Strip(Surface surface, float a, float b)
            {
                float yA = .025f + .095f * (1f - Mathf.Abs(a) / halfLength);
                float yB = .025f + .095f * (1f - Mathf.Abs(b) / halfLength);
                surface.Face(new Vector3(PassageX - halfWidth, yA, PassageZ + a),
                    new Vector3(PassageX - halfWidth, yB, PassageZ + b),
                    new Vector3(PassageX + halfWidth, yB, PassageZ + b),
                    new Vector3(PassageX + halfWidth, yA, PassageZ + a), 1);
            }
        }

        private void BuildForecourtDrain(Vector3 from, Vector3 to, Vector3 inward, Material graniteLid, Material bed)
        {
            var along = (to - from).normalized;
            float length = Vector3.Distance(from, to);
            from += inward * .44f;
            var channel = SurfaceFor(bed);
            var lids = SurfaceFor(graniteLid);
            const float halfWidth = .135f;
            int count = Mathf.CeilToInt(length / .58f);
            float pitch = length / count;
            // 'along' and 'inward' form a consistently oriented horizontal basis on both runs.
            Quad(channel, 0f, length, -halfWidth, halfWidth, .017f);
            for (int i = 0; i < count; i++)
            {
                float a = i * pitch + .0035f, b = (i + 1) * pitch - .0035f;
                Quad(lids, a, b, -halfWidth, -.044f, .032f);
                Quad(lids, a, b, .044f, halfWidth, .032f);
                float middle = (a + b) * .5f;
                Quad(lids, a, middle - .105f, -.044f, .044f, .032f);
                Quad(lids, middle - .025f, middle + .025f, -.044f, .044f, .032f);
                Quad(lids, middle + .105f, b, -.044f, .044f, .032f);
            }

            void Quad(Surface surface, float a, float b, float l, float r, float y)
            {
                var lo = from + Vector3.up * y + along * a;
                var hi = from + Vector3.up * y + along * b;
                surface.Face(lo + inward * l, lo + inward * r, hi + inward * r, hi + inward * l, 1);
            }
        }
    }
}
