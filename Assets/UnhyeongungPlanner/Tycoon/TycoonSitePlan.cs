using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal static class TycoonSitePlan
    {
        // Map data © OpenStreetMap contributors, ODbL 1.0 (https://www.openstreetmap.org/copyright).
        // OSM way 709490451 anchors the public entrance. Street geometry is authored with +Z towards Anguk.
        // In the palace model the Noandang–Norakdang–Irodang axis runs towards +X, inland is -Z.
        internal static readonly Vector3 AuthoredGateCenter = new(-6f, 0f, 55f);
        // Fit the mapped frontage to the connected palace roof outline (OSM relation 8815075).
        // Palace geometry, placement targets and saved furniture share the existing world frame.
        internal static readonly Vector3 MapOffset = new(-0.65f, 0f, -2.38f);
        internal static readonly Vector3 GateCenter = AuthoredGateCenter + MapOffset;
        private static readonly Vector3 streetGate = new(-47f, 0f, 14.15f);
        internal static readonly Quaternion StreetRotation = Quaternion.Euler(0f, 90f, 0f);

        internal static Vector3 StreetPoint(Vector3 local) => GateCenter + StreetRotation * (local - streetGate);
        internal static Vector3 StreetLocal(Vector3 world) => streetGate + Quaternion.Inverse(StreetRotation) * (world - GateCenter);

        // Profile samples are (distance along the street, distance west of the gate), in metres.
        // OSM carriageway axes 782892487 / 180368916 are separate until the Anguk junction.
        private static readonly Vector2[] northbound = {
            new(-123.95f, 5.90f), new(-90.58f, 8.31f), new(-42.42f, 8.92f), new(-6.87f, 9.73f),
            new(.53f, 9.95f), new(69f, 11.21f), new(91.16f, 11.39f)
        };
        private static readonly Vector2[] southbound = {
            new(-150.74f, 15.38f), new(-90.36f, 21.41f), new(-37.08f, 23.42f), new(-17.42f, 24.05f),
            new(-1.93f, 24.23f), new(13.86f, 23.96f), new(67.21f, 25.47f), new(90.74f, 23.20f)
        };
        // The long sides of planted islands 1227548047 and 1227548048 define the inner lane edges.
        private static readonly Vector2[] medianPalaceSide = {
            new(-93.91f, 12.86f), new(-24.48f, 14.86f), new(-6.59f, 15.44f), new(64.47f, 17.77f)
        };
        private static readonly Vector2[] medianOppositeSide = {
            new(-93.90f, 16.06f), new(-24.28f, 18.01f), new(-6.33f, 17.55f), new(64.32f, 19.59f)
        };

        private static float ProfileX(Vector2[] samples, float streetZ)
        {
            float station = streetZ - streetGate.z;
            for (int i = 1; i < samples.Length; i++)
            {
                if (station > samples[i].x) continue;
                float t = Mathf.InverseLerp(samples[i - 1].x, samples[i].x, station);
                return streetGate.x - Mathf.Lerp(samples[i - 1].y, samples[i].y, t);
            }
            return streetGate.x - samples[samples.Length - 1].y;
        }

        internal static float LaneX(float streetZ, bool northboundTravel, int laneFromCurb)
        {
            float centre = ProfileX(northboundTravel ? northbound : southbound, streetZ);
            float inner = MedianEdgeX(streetZ, northboundTravel);
            return centre + (laneFromCurb - 1) * (inner - centre) * (2f / 3f);
        }

        internal static float MedianEdgeX(float z, bool palaceSide) =>
            ProfileX(palaceSide ? medianPalaceSide : medianOppositeSide, z);
        internal static float CurbX(float z, bool palaceSide) =>
            2f * ProfileX(palaceSide ? northbound : southbound, z) - MedianEdgeX(z, palaceSide);
    }
}
