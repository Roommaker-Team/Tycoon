using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private void BuildEntryBuildings(TycoonOperationConfig config)
        {
            var frame = Material(slate.shader, "Entrance court oiled timber", "#806149", config.PalaceTimber, .14f);
            var plaster = Material(slate.shader, "Entrance court lime plaster", "#E8DDC9", config.MineralPlaster);
            var doors = Material(slate.shader, "Entrance court lattice backing", "#AB9E86");
            var baseStone = Material(slate.shader, "Entrance court dressed stone", "#C1B9A9", config.FacadeGranite);

            // Footprints from the Seoul plan and OSM ways 634120499 and 414771659.
            // Each origin is a roof centre. Its open veranda faces the entrance court.
            Wing("Sujiksa", -37.5f, 39.35f, -90f, 31.2f, 9.7f, 9, 2.9f);
            Wing("Relic exhibition hall", 41.3f, 36.1f, 90f, 19.6f, 8.5f, 6, 3.15f);
            Wing("Relic exhibition hall return", 35.55f, 41.55f, 0f, 7.1f, 8.55f, 2, 2.92f);

            void Wing(string name, float x, float z, float yaw, float roofLength, float roofDepth, int bays, float eaves)
            {
                var wing = SurveyGroup(name);
                wing.localPosition = new Vector3(x, 0f, z);
                wing.localRotation = Quaternion.Euler(0f, yaw, 0f);
                float length = roofLength - 1.76f;
                float depth = roofDepth - 1.68f;
                float front = -depth * .5f;
                const float deck = .33f;
                const float veranda = 1.12f;
                float facade = front + veranda;
                float bay = length / bays;

                Box(baseStone, 0, .01f, 0, length + .32f, deck - .01f, depth + .28f, wing);
                Box(frame, 0, deck, front + veranda * .5f, length, .065f, veranda + .10f);
                Box(plaster, 0, deck, veranda * .5f, length, eaves - deck, depth - veranda, wing);
                Box(frame, 0, eaves - .20f, 0, length + .45f, .23f, depth + .44f);
                Box(frame, 0, eaves - .44f, front - .06f, length + .25f, .17f, .22f);
                float postHeight = eaves - deck - .14f;
                for (int i = 0; i <= bays; ++i)
                {
                    float post = -length * .5f + i * bay;
                    Box(baseStone, post, deck, front, .31f, .17f, .33f);
                    Box(frame, post, deck + .16f, front, .19f, postHeight - .16f, .19f, wing);
                    Box(frame, post, deck, facade - .055f, .17f, postHeight, .14f);
                    if (i == bays) continue;
                    float center = post + bay * .5f;
                    float width = bay * .77f;
                    Box(frame, center, deck + .13f, facade - .064f, width + .16f, 1.82f, .11f);
                    Box(doors, center, deck + .45f, facade - .128f, width, 1.37f, .031f);
                    for (int bar = 1; bar < 10; ++bar)
                    {
                        float barX = center + (bar / 10f - .5f) * width;
                        Box(frame, barX, deck + .45f, facade - .153f, bar == 5 ? .062f : .023f, 1.37f, .034f);
                    }
                    for (int bar = 1; bar <= 4; ++bar)
                        Box(frame, center, deck + .45f + bar * .255f, facade - .157f, width, .029f, .034f);
                }
                Box(baseStone, 0, .01f, front - .38f, Mathf.Min(3.4f, bay), .17f, .49f, wing);
                TiledGableRoof(0f, 0f, length, depth, eaves, frame);
                Flush(wing);
            }
        }
    }
}
