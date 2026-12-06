using UnityEngine;

namespace Unhyeongung.Tycoon
{
    // Ground-level passage beneath the east gallery. The upper wooden floor is a separate walking surface.
    internal readonly struct TycoonLowPassage
    {
        internal const float ClearHalfWidth = .67f;
        internal readonly Bounds Bay;
        internal readonly float GroundY, LintelY;
        internal bool Found => Bay.size.z > 0f;

        private TycoonLowPassage(Bounds bay, float groundY, float lintelY)
        {
            Bay = bay;
            GroundY = groundY;
            LintelY = lintelY;
        }

        internal static TycoonLowPassage Find()
        {
            var estate = GameObject.Find("/Heritage Estate");
            if (estate == null) return default;
            var floor = ColliderFor("SM_Unhyun_Iro_E_Haenggak_Floor_A001");
            var front = ColliderFor("SM_Unhyun_Iro_E_Haenggak_Wall_C002");
            var back = ColliderFor("SM_Unhyun_Iro_E_Haenggak_Wall_C001");
            var baseStone = ColliderFor("SM_Unhyun_Iro_E_Haenggak_Kidan_A001");
            if (floor == null || front == null || back == null || baseStone == null) return default;

            var center = floor.bounds.center;
            if (!baseStone.Raycast(new Ray(center, Vector3.down), out var ground, 3f)) return default;
            var probe = new Vector3(center.x, ground.point.y + .10f, front.bounds.center.z);
            if (!front.Raycast(new Ray(probe, Vector3.up), out var head, 3f)) return default;
            probe.z = back.bounds.center.z;
            if (!back.Raycast(new Ray(probe, Vector3.up), out var otherHead, 3f)) return default;
            var bay = front.bounds;
            bay.Encapsulate(back.bounds);
            return new TycoonLowPassage(bay, ground.point.y, Mathf.Min(head.point.y, otherHead.point.y));

            MeshCollider ColliderFor(string name) =>
                estate.transform.Find(name)?.GetComponentInChildren<MeshCollider>();
        }

        internal float WalkHeightAt(Vector3 feet, float radius, float standingHeight)
        {
            if (!Found || feet.y < GroundY - .3f || feet.y > GroundY + .4f ||
                Mathf.Abs(feet.x - Bay.center.x) > ClearHalfWidth + radius) return standingHeight;
            float outside = Mathf.Max(Bay.min.z - feet.z, feet.z - Bay.max.z);
            // Approach from either side and finish ducking before the capsule touches the carved lintel.
            float blend = Mathf.InverseLerp(radius + .72f, radius + .08f, outside);
            return Mathf.Lerp(standingHeight, LintelY - GroundY - .16f, Mathf.SmoothStep(0f, 1f, blend));
        }
    }

    internal sealed partial class TycoonStreetGeometry
    {
        private void BuildIrodangPassage(TycoonOperationConfig config, Texture2D grain)
        {
            var passage = TycoonLowPassage.Find();
            if (!passage.Found) return;
            var frame = Group("Irodang under-gallery passage");
            var bay = passage.Bay;
            frame.position = new Vector3(bay.center.x, passage.GroundY, bay.center.z);
            float halfDepth = bay.extents.z;
            float height = passage.LintelY - passage.GroundY;
            const float clear = TycoonLowPassage.ClearHalfWidth;
            var baseStone = Material(granite.shader, "Dressed passage granite", "#D3CFC8", config.FacadeGranite);
            baseStone.SetTextureScale("_BaseMap", new Vector2(3.1f, 3.1f));
            var timber = Material(granite.shader, "Weathered gallery joinery", "#D4BEA9", grain);
            var panels = Material(granite.shader, "Gallery door recessed timber", "#B8A185", grain);
            timber.SetTextureScale("_BaseMap", new Vector2(3.2f, 1.8f));
            panels.SetTextureScale("_BaseMap", new Vector2(3.6f, 1.6f));
            var paper = Material(granite.shader, "Gallery low-clearance plate", "#F4EFDD");

            // The open leaves lie back against the passage sides. The visible carved header is the imported mesh.
            foreach (int side in new[] {-1, 1})
            {
                float leafX = side * (clear + .041f);
                float doorLength = clear - .04f;
                float leafZ = -halfDepth + doorLength * .5f + .07f;
                Box(timber, leafX, .025f, leafZ, .066f, height - .18f, doorLength, frame);
                for (int panel = 0; panel < 2; ++panel)
                {
                    float z = leafZ + (panel - .5f) * doorLength * .47f;
                    Box(panels, leafX - side * .036f, .11f, z, .012f, height - .40f, doorLength * .38f);
                }
                Box(timber, leafX - side * .041f, height * .43f, leafZ, .018f, .043f, doorLength - .06f);
                foreach (int end in new[] {-1, 1})
                {
                    float z = end * (halfDepth - .035f);
                    float outer = bay.extents.x + .024f;
                    float width = outer - clear;
                    float mid = side * (clear + width * .5f);
                    // Batter the jamb faces like the sloped granite blocks under the timber posts.
                    var stone = SurfaceFor(baseStone);
                    float lo = mid - width * .5f, hi = mid + width * .5f;
                    var a = new Vector3(lo, -.015f, z - .14f);
                    var b = new Vector3(hi, -.015f, z - .14f);
                    var c = new Vector3(hi, -.015f, z + .14f);
                    var d = new Vector3(lo, -.015f, z + .14f);
                    var e = new Vector3(lo + .034f, .875f, z - .10f);
                    var f = new Vector3(hi - .034f, .875f, z - .10f);
                    var g = new Vector3(hi - .034f, .875f, z + .10f);
                    var h = new Vector3(lo + .034f, .875f, z + .10f);
                    stone.Face(a,e,f,b,2);
                    stone.Face(d,c,g,h,2);
                    stone.Face(a,d,h,e,0);
                    stone.Face(b,f,g,c,0);
                    stone.Face(e,h,g,f,1);
                    var jamb = frame.gameObject.AddComponent<BoxCollider>();
                    jamb.center = new Vector3(mid, .43f, z);
                    jamb.size = new Vector3(width, .89f, .27f);
                    Box(timber, mid, .87f, z, width - .018f, height - .865f, .155f, frame);
                }
            }
            // The site puts its low-headroom notice directly above the approach.
            foreach (int end in new[] {-1, 1})
            {
                float z = end * (halfDepth + .014f);
                Box(paper, 0, height + .06f, z, .34f, .14f, .016f);
                // The base font is authored on a world-space sign with a 1pt minimum. Draw at
                // twice the size, then scale the label to fit inside the edges of the small plaque.
                var label = "머리 조심";
                var labelHolder = new GameObject("Low lintel notice").transform;
                labelHolder.SetParent(frame, false);
                labelHolder.localPosition = new Vector3(0, height + .13f, z + end * .011f);
                labelHolder.localScale = Vector3.one * .5f;
                FacadeSign(labelHolder, label, Vector3.zero, .60f, .19f,
                    end < 0 ? 0f : 180f, new Color(.42f, .15f, .09f));
            }
            Flush(frame);
        }
    }
}
