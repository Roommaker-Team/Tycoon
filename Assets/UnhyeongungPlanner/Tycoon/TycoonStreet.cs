using UnityEngine;
using Object = UnityEngine.Object;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonStreet
    {
        internal const float AngukCrossingZ = 76f;
        internal static readonly Vector3 Arrival = new(-74.3f, .18f, AngukCrossingZ);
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

        public void Tick(Vector3 feet, float delta, bool immediate = false)
        {
            if (!immediate) geometry.TickReflections();

            // The entrance forecourt is outside the compound. The west wing of the
            // historic enclosure starts farther west, below the forecourt's south wall.
            float mainCourt = Mathf.Min(feet.x - gate.x, 24f - feet.z, feet.z + 21f);
            float westCourt = Mathf.Min(feet.x + 46.3f, gate.z - 2.91f - feet.z, feet.z + 20f);
            float signedDistance = Mathf.Max(Mathf.Max(mainCourt, westCourt), geometry.ForecourtInteriorDistance(feet));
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
