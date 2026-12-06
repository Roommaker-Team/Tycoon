using UnityEngine;
using Object = UnityEngine.Object;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonStreet
    {
        private const float GateBlendHalfWidth = 2.6f;
        private readonly TycoonStreetGeometry geometry;
        private readonly Camera camera;
        private readonly float originalFarClip;
        private readonly Vector3 gate;
        private readonly AudioSource streetTraffic, courtyard;
        private readonly AudioLowPassFilter streetFilter;
        private float inside;

        public TycoonStreet(TycoonOperationConfig config, Transform parent, Camera camera, Vector3 gate)
        {
            this.camera = camera;
            originalFarClip = camera.farClipPlane;
            camera.farClipPlane = Mathf.Max(originalFarClip, TycoonNamsan.ViewDistance);
            this.gate = gate;
            geometry = new TycoonStreetGeometry(config, parent, gate, camera.cullingMask);

            streetTraffic = CreateAmbience("Samil-daero traffic", config.StreetTraffic);
            if (streetTraffic != null)
                streetFilter = streetTraffic.gameObject.AddComponent<AudioLowPassFilter>();
            courtyard = CreateAmbience("Unhyeongung courtyard ambience", config.CourtyardAmbience);
        }

        internal Pose StoneWallArrival(Quaternion inward)
        {
            // Looking into the gate, the north sidewalk runs to the left.
            // Start just outside the wall and face south along it toward the entrance.
            Vector3 position = gate + inward * new Vector3(-10f, .18f, -2.92f);
            return new Pose(position, inward * Quaternion.Euler(0f, 88f, 0f));
        }

        public void Tick(Vector3 feet, float delta, bool immediate = false)
        {
            if (!immediate) geometry.TickReflections();

            // The street follows the west wall. The front court and the inner halls
            // are on the same side of its gate; crossing an inner doorway keeps the quiet mix.
            Vector3 offset = feet - gate;
            float insideWestWall = -offset.z;
            float alongFrontage = Mathf.Min(offset.x + 59f, 88f - offset.x);
            float signedDistance = Mathf.Min(alongFrontage, Mathf.Min(insideWestWall, 84f - insideWestWall));
            float target = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-GateBlendHalfWidth, GateBlendHalfWidth, signedDistance));
            inside = immediate ? target : Mathf.Lerp(inside, target, 1f - Mathf.Exp(-delta * 5f));

            if (streetTraffic != null)
            {
                streetTraffic.volume = Mathf.Lerp(.67f, .065f, inside);
                streetFilter.cutoffFrequency = Mathf.Lerp(15000f, 1050f, inside);
            }
            if (courtyard != null) courtyard.volume = Mathf.Lerp(.025f, .50f, inside);
        }

        public void SetSeason(TycoonDayConditions.Season season) => geometry.SetStreetSeason(season);

        public void RefreshReflections() => geometry.RefreshReflections();

        public void Dispose()
        {
            if (camera != null) camera.farClipPlane = originalFarClip;
            geometry.Dispose();
            if (streetTraffic != null) Object.Destroy(streetTraffic.gameObject);
            if (courtyard != null) Object.Destroy(courtyard.gameObject);
        }

        private AudioSource CreateAmbience(string label, AudioClip clip)
        {
            if (clip == null) return null;
            var sourceObject = new GameObject(label);
            sourceObject.transform.SetParent(camera.transform, false);
            var source = sourceObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.Play();
            return source;
        }
    }
}
