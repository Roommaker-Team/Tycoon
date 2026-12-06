using System.Collections.Generic;
using UnityEngine;
using Unhyeongung.Placement;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonVisitorTours
    {
        internal enum Action { Walk, Photograph, Selfie, GroupPhoto, ReadSign, EnterPorch, Interior, LeavePorch, Rest, Discard, Sit }

        internal readonly struct Stop
        {
            public readonly Vector3 Point, LookAt;
            public readonly Action Activity;
            public readonly int ExitShortcut;

            public Stop(Vector3 point, Action action = Action.Walk, Vector3 lookAt = default, int exitShortcut = -1)
            {
                Point = point;
                Activity = action;
                LookAt = lookAt;
                ExitShortcut = exitShortcut;
            }
        }

        private static readonly Vector3 GroupPhotoPoint = new Vector3(-41.5f, 0f, -11.8f);
        private static readonly Vector3 Building = new Vector3(-34.2f, 2.8f, -8.6f);
        private static readonly Vector3 WestView = new Vector3(-42.4f, 0f, -9.35f);
        private static readonly Vector3 SouthView = new Vector3(-41.5f, 0f, -12.65f);
        private static readonly Vector3 NorthView = new Vector3(-40.55f, 0f, -6.45f);
        private static readonly Vector3 WestTurn = new Vector3(-42.05f, 0f, -12.85f);
        private static readonly Vector3[] HallViews =
        {
            Building, new Vector3(-3.98f, 4.2f, -4.13f), new Vector3(31.11f, 4.4f, 2.86f)
        };
        private static readonly Vector3[] SignDirections = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
        private readonly TycoonOperationConfig config;
        private readonly TycoonOperations operations;
        private readonly PlacementController placement;
        private readonly Renderer siteSign;

        public TycoonVisitorTours(TycoonOperationConfig config, TycoonOperations operations, PlacementController placement, Renderer siteSign)
        {
            this.config = config;
            this.operations = operations;
            this.placement = placement;
            this.siteSign = siteSign;
        }

        public List<Stop> Plan(int ordinal)
        {
            var route = config.TourRoute;
            int porchIndex = config.ExhibitWaypoint;
            var porch = route[porchIndex];
            var stair = route[porchIndex - 1];
            var court = Vector3.Lerp(route[porchIndex - 2], stair, .37f);
            var stops = new List<Stop>(route.Length + 11);
            int variant = Random.Range(0, 3);
            bool group = (ordinal - 1) / 3 % 3 == 0;
            float lateralOffset = Random.Range(-2.8f, 2.8f);
            bool wantsPhoto = Random.value < .6f;
            for (int i = 0; i <= porchIndex - 2; ++i)
            {
                if (i > 0) AddCourtyardWalk(stops, route[i - 1], route[i], lateralOffset, ref wantsPhoto);
                stops.Add(new Stop(route[i], i == 0 ? Action.Discard : Action.Walk));
                // The second stop is inside the gate, where a visitor can step aside and photograph it.
                if (i != 1 || group || variant != 2) continue;
                var photoPoint = route[i] + new Vector3(1.4f, 0f, -.65f);
                if (!CanWalkLevel(route[i], photoPoint)) continue;
                stops.Add(new Stop(photoPoint, Action.Photograph, TycoonSitePlan.GateCenter + Vector3.up * 2.3f));
                stops.Add(new Stop(route[i]));
            }
            stops.Add(new Stop(court));

            if (group)
            {
                int slot = (ordinal - 1) % 3;
                var point = GroupPhotoPoint + (slot == 0 ? Vector3.left * 1.5f : Vector3.forward * ((slot - 1.5f) * .73f));
                if (Clear(court, point))
                {
                    stops.Add(new Stop(point, Action.GroupPhoto, Building));
                    stops.Add(new Stop(court));
                }
            }

            if (variant == 0 && Clear(court, SouthView) && Clear(SouthView, stair))
                stops.Add(new Stop(SouthView, Action.Photograph, Building));
            if (variant == 1 && Clear(court, WestTurn) && Clear(WestTurn, WestView) && Clear(WestView, stair))
            {
                stops.Add(new Stop(WestTurn));
                stops.Add(new Stop(WestView, Action.Selfie, Building));
            }
            stops.Add(new Stop(stair));
            if (variant == 2 && Clear(stair, NorthView))
            {
                stops.Add(new Stop(NorthView, Action.Selfie, Building));
                stops.Add(new Stop(stair));
            }

            if (TryFindSign(stair, out var signStop))
            {
                stops.Add(signStop);
                stops.Add(new Stop(stair));
            }

            int approachIndex = stops.Count - 1;
            stops.Add(new Stop(porch, Action.EnterPorch, Building));
            if (Random.value < .72f && Clear(porch, config.InteriorStop))
                stops.Add(new Stop(config.InteriorStop, Action.Interior, config.InteriorStop + Vector3.right + Vector3.up * 1.15f));
            stops.Add(new Stop(porch, Action.LeavePorch, exitShortcut: approachIndex));
            stops.Add(new Stop(stair, exitShortcut: approachIndex - 1));
            var rest = route[route.Length - 1];
            var offset = Random.insideUnitCircle * 1.3f;
            var restSpot = rest + new Vector3(offset.x, 0f, offset.y);
            stops.Add(new Stop(CanWalkLevel(stair, restSpot) ? restSpot : rest, Action.Rest, Building));
            return stops;
        }

        private static void AddCourtyardWalk(List<Stop> stops, Vector3 start, Vector3 end, float lateralOffset, ref bool wantsPhoto)
        {
            var along = end - start;
            float length = along.magnitude;
            if (length < 4f || Mathf.Abs(along.y) > .12f) return;
            var across = Vector3.Cross(Vector3.up, along.normalized);
            int legs = Mathf.Max(2, Mathf.CeilToInt(length / 9f));
            int photoStop = wantsPhoto && length > 18f ? Random.Range(1, legs) : -1;
            var previous = start;
            float offset = Mathf.Clamp(lateralOffset, -length * .22f, length * .22f);
            for (int i = 1; i < legs; ++i)
            {
                float t = (float)i / legs;
                var center = Vector3.Lerp(start, end, t);
                var nextCenter = Vector3.Lerp(start, end, (float)(i + 1) / legs);
                var shift = across * (offset * Random.Range(.77f, 1.13f));
                var point = center;
                // Both legs must be usable, including the return to the authored path at a bottleneck.
                for (int attempt = 0; attempt < 3; ++attempt)
                {
                    var candidate = center + shift;
                    if (CanWalkLevel(previous, candidate) && CanWalkLevel(candidate, nextCenter))
                    {
                        point = candidate;
                        break;
                    }
                    shift *= .5f;
                }
                var stop = new Stop(point);
                if (i == photoStop)
                {
                    var view = HallViews[0];
                    foreach (var hall in HallViews)
                        if ((hall - point).sqrMagnitude < (view - point).sqrMagnitude) view = hall;
                    var eye = point + Vector3.up * 1.52f;
                    if (!Physics.Linecast(eye, view, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                        (hit.point - view).sqrMagnitude < 4f)
                    {
                        stop = new Stop(point, Action.Photograph, view);
                        wantsPhoto = false;
                    }
                }
                stops.Add(stop);
                previous = point;
            }
        }

        private static bool CanWalkLevel(Vector3 from, Vector3 to)
        {
            if (!Clear(from, to)) return false;
            int samples = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / 1f));
            for (int i = 1; i <= samples; ++i)
            {
                var point = Vector3.Lerp(from, to, (float)i / samples);
                if (!Physics.Raycast(point + Vector3.up * .19f, Vector3.down, out var hit,
                        .38f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < .85f)
                    return false;
            }
            return true;
        }

        public Transform AddBenchVisit(List<Stop> route, Vector3 from, HashSet<Transform> occupied)
        {
            foreach (var instance in placement.PlacedInstances)
            {
                if (instance == null || instance.IsPreview || occupied.Contains(instance.transform) ||
                    !operations.IsKind(instance.Definition, TycoonOperationConfig.ItemKind.Bench)) continue;
                var bench = instance.transform;
                var front = BenchApproach(bench);
                if (!Clear(from, front) && !AddSideApproach(route, bench, from, front)) continue;
                route.Add(new Stop(front, Action.Sit));
                return bench;
            }
            return null;
        }

        private static bool AddSideApproach(List<Stop> route, Transform bench, Vector3 from, Vector3 front)
        {
            float nearSide = bench.InverseTransformPoint(from).x >= 0f ? 1.1f : -1.1f;
            for (int i = 0; i < 2; ++i)
            {
                float side = i == 0 ? nearSide : -nearSide;
                var corner = bench.TransformPoint(new Vector3(side, 0f, .68f));
                if (!Clear(corner, front)) continue;
                if (!Clear(from, corner))
                {
                    var rear = bench.TransformPoint(new Vector3(side, 0f, -.68f));
                    if (!Clear(from, rear) || !Clear(rear, corner)) continue;
                    route.Add(new Stop(rear));
                }
                route.Add(new Stop(corner));
                return true;
            }
            return false;
        }

        public static Vector3 BenchApproach(Transform bench) => bench.TransformPoint(Vector3.forward * .68f);

        internal Transform FindPlacedBench(Vector3 savedPosition)
        {
            foreach (var instance in placement.PlacedInstances)
                if (instance != null && !instance.IsPreview &&
                    operations.IsKind(instance.Definition, TycoonOperationConfig.ItemKind.Bench) &&
                    (instance.transform.position - savedPosition).sqrMagnitude < .0001f)
                    return instance.transform;
            return null;
        }

        private bool TryFindSign(Vector3 start, out Stop stop)
        {
            foreach (var sign in placement.PlacedInstances)
            {
                if (sign == null || sign.IsPreview || !operations.IsKind(sign.Definition, TycoonOperationConfig.ItemKind.Sign)) continue;
                var basePoint = sign.transform.TransformPoint(sign.Definition.PivotToBase);
                var lookAt = basePoint + Vector3.up * Mathf.Clamp(sign.Definition.Footprint.y * .64f, .55f, 1.35f);
                foreach (var offset in SignDirections)
                {
                    var point = basePoint + sign.transform.rotation * offset * 1.05f;
                    point.y = start.y;
                    if (!Clear(start, point)) continue;
                    var eye = point + Vector3.up * 1.48f;
                    if (Physics.Linecast(eye, lookAt, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                        hit.collider.GetComponentInParent<FurnitureInstance>() != sign) continue;
                    stop = new Stop(point, Action.ReadSign, lookAt);
                    return true;
                }
            }
            if (siteSign != null && siteSign.enabled && siteSign.gameObject.activeInHierarchy)
            {
                var target = siteSign.bounds.center;
                var point = new Vector3(start.x - .95f, start.y, Mathf.Clamp(target.z, -12f, -6.7f));
                var eye = point + Vector3.up * 1.45f;
                if (Clear(start, point) &&
                    (!Physics.Linecast(eye, target, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                     hit.collider.gameObject == siteSign.gameObject))
                {
                    stop = new Stop(point, Action.ReadSign, target);
                    return true;
                }
            }
            stop = default;
            return false;
        }

        internal static bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 lower = from + Vector3.up * .38f;
            Vector3 upper = from + Vector3.up * 1.43f;
            Vector3 delta = to - from;
            const float radius = .17f;
            return !TycoonStreetGeometry.CrossesGardenBed(from, to, radius) &&
                   !Physics.CheckCapsule(to + Vector3.up * .38f, to + Vector3.up * 1.43f, radius,
                       Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                   (delta.sqrMagnitude < .001f ||
                    !Physics.CapsuleCast(lower, upper, radius, delta.normalized, delta.magnitude,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
        }
    }
}
