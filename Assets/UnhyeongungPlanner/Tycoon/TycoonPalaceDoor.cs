using System.Collections.Generic;
using UnityEngine;

namespace Unhyeongung.Tycoon
{
    public sealed class TycoonPalaceDoor : MonoBehaviour
    {
        private static readonly List<TycoonPalaceDoor> Doors = new List<TycoonPalaceDoor>();
        private const float SlideSeconds = .4f;
        private Transform[] panels;
        private Vector3[] closedPositions, travel;
        private BoxCollider closedBarrier;
        private Bounds aimBounds;
        private float slide;

        public string BuildingName { get; private set; }
        public bool IsOpen { get; private set; }

        public bool IsObstructed
        {
            get
            {
                // The player is on Ignore Raycast. Include that layer in the safety check.
                Vector3 half = aimBounds.extents;
                half.z += .06f;
                return Physics.CheckBox(transform.position, half, transform.rotation,
                    Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            }
        }

        internal static TycoonPalaceDoor CreateWestEntrance(string buildingName, Renderer first, Renderer second)
        {
            var opening = first.bounds;
            opening.Encapsulate(second.bounds);
            var center = opening.center;
            float width = opening.size.z;
            var inward = Vector3.right;
            var panels = new[] { first.transform, second.transform };
            var frame = new GameObject(buildingName + " 출입문");
            frame.transform.SetPositionAndRotation(center, Quaternion.LookRotation(inward, Vector3.up));
            frame.transform.SetParent(panels[0].parent, true);
            var door = frame.AddComponent<TycoonPalaceDoor>();
            door.BuildingName = buildingName;
            door.panels = panels;
            door.closedPositions = new Vector3[panels.Length];
            door.travel = new Vector3[panels.Length];
            var across = frame.transform.right;
            for (int i = 0; i < panels.Length; ++i)
            {
                var panel = panels[i];
                var bounds = panel.GetComponent<Renderer>().bounds;
                float side = Mathf.Sign(Vector3.Dot(bounds.center - center, across));
                door.closedPositions[i] = panel.localPosition;
                // Slide on a track just in front of the neighbouring fixed lattice.
                var displacement = across * (side * (width * .5f + .025f)) - inward * .048f;
                door.travel[i] = panel.parent.InverseTransformVector(displacement);
            }
            door.aimBounds = new Bounds(Vector3.zero, new Vector3(width, opening.size.y, .24f));
            door.closedBarrier = frame.AddComponent<BoxCollider>();
            door.closedBarrier.size = new Vector3(width, opening.size.y, .06f);
            return door;
        }

        public bool TrySetOpen(bool open)
        {
            if (open == IsOpen) return true;
            if (!open && IsObstructed) return false;
            IsOpen = open;
            closedBarrier.enabled = !open;
            return true;
        }

        internal static bool TryFromRay(Ray ray, float range, out TycoonPalaceDoor door, out float distance)
        {
            door = null;
            distance = range;
            foreach (var candidate in Doors)
            {
                var frame = candidate.transform;
                var local = new Ray(frame.InverseTransformPoint(ray.origin), frame.InverseTransformDirection(ray.direction));
                float hit = 0f;
                if (!candidate.aimBounds.Contains(local.origin) &&
                    !candidate.aimBounds.IntersectRay(local, out hit)) continue;
                if (hit < 0f || hit > distance) continue;
                distance = hit;
                door = candidate;
            }
            return door != null;
        }

        internal static float WalkHeightAt(Vector3 feet, float radius, float standingHeight)
        {
            foreach (var door in Doors)
            {
                float headroom = door.aimBounds.size.y - .10f;
                if (!door.IsOpen || headroom >= standingHeight) continue;
                var local = door.transform.InverseTransformPoint(feet);
                if (Mathf.Abs(local.x) <= door.aimBounds.extents.x + radius &&
                    Mathf.Abs(local.z) <= radius + .42f && Mathf.Abs(local.y) <= standingHeight)
                    return headroom;
            }
            return standingHeight;
        }

        private void OnEnable() => Doors.Add(this);
        private void OnDisable() => Doors.Remove(this);

        private void Update()
        {
            float target = IsOpen ? 1f : 0f;
            if (slide == target) return;
            slide = Mathf.MoveTowards(slide, target, Time.deltaTime / SlideSeconds);
            float t = Mathf.SmoothStep(0f, 1f, slide);
            for (int i = 0; i < panels.Length; ++i)
                panels[i].localPosition = closedPositions[i] + travel[i] * t;
        }
    }
}
