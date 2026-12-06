using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonCleanupCompass
    {
        private const float ArrowSpacing = 30f;
        private readonly RectTransform ring;
        private readonly TMP_FontAsset font;
        private readonly Dictionary<ulong, Marker> markersById = new Dictionary<ulong, Marker>();
        private readonly List<Marker> active = new List<Marker>();
        private readonly Stack<Marker> pool = new Stack<Marker>();
        private readonly List<Rect> captions = new List<Rect>();

        public TycoonCleanupCompass(Transform canvas, TMP_FontAsset font)
        {
            this.font = font;
            ring = (RectTransform)new GameObject("Cleanup Guidance", typeof(RectTransform)).transform;
            ring.SetParent(canvas, false);
            ring.anchorMin = Vector2.zero;
            ring.anchorMax = Vector2.one;
            ring.offsetMin = ring.offsetMax = Vector2.zero;
            ring.gameObject.SetActive(false);
        }

        public void Show(List<TycoonCleaning.GuidanceTarget> targets, Vector3 feet, float yaw)
        {
            bool visible = targets.Count > 0;
            if (ring.gameObject.activeSelf != visible) ring.gameObject.SetActive(visible);
            foreach (var marker in active) marker.Seen = false;
            var toPlayerSpace = Quaternion.Euler(0f, -yaw, 0f);
            foreach (var target in targets)
            {
                if (!markersById.TryGetValue(target.Id, out var marker))
                {
                    marker = pool.Count > 0 ? pool.Pop() : new Marker(ring, font);
                    marker.Id = target.Id;
                    markersById.Add(target.Id, marker);
                    active.Add(marker);
                    marker.Root.gameObject.SetActive(true);
                }
                var offset = toPlayerSpace * (target.Point - feet);
                marker.SetTarget(target.Label, new Vector2(offset.x, offset.z));
            }
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var marker = active[i];
                if (marker.Seen) continue;
                markersById.Remove(marker.Id);
                active.RemoveAt(i);
                marker.Root.gameObject.SetActive(false);
                pool.Push(marker);
            }
            if (!visible) return;

            // Leave room for the day and delivery at the top and the controls at the bottom.
            var size = ring.rect.size;
            float top = Mathf.Min(126f, size.y * .22f);
            float bottom = Mathf.Min(54f, size.y * .10f);
            var radii = new Vector2(Mathf.Max(1f, size.x * .5f - 24f), Mathf.Max(1f, (size.y - top - bottom) * .5f));
            var center = new Vector2(0f, (bottom - top) * .5f);
            active.Sort(CompareDistance);
            for (int i = 0; i < active.Count; i++) PlaceArrow(i, center, radii);
            captions.Clear();
            var captionArea = Rect.MinMaxRect(-size.x * .5f + 4f, center.y - radii.y - 12f,
                size.x * .5f - 4f, center.y + radii.y + 12f);
            foreach (var marker in active) PlaceCaption(marker, center, captionArea);
        }

        private static int CompareDistance(Marker a, Marker b)
        {
            int byRange = a.Range.CompareTo(b.Range);
            return byRange != 0 ? byRange : a.Id.CompareTo(b.Id);
        }

        private static Vector2 OnEllipse(float angle, Vector2 radii)
            => new Vector2(Mathf.Sin(angle) * radii.x, Mathf.Cos(angle) * radii.y);

        private void PlaceArrow(int index, Vector2 center, Vector2 radii)
        {
            var marker = active[index];
            // Intersect the ray from the reticle with the ellipse. Its center is slightly
            // below the reticle, and using the bearing as the ellipse parameter skews diagonals.
            var direction = new Vector2(Mathf.Sin(marker.Bearing), Mathf.Cos(marker.Bearing));
            var ray = new Vector2(direction.x / radii.x, direction.y / radii.y);
            var origin = new Vector2(0f, -center.y / radii.y);
            float projection = Vector2.Dot(origin, ray);
            float distance = (Mathf.Sqrt(projection * projection + ray.sqrMagnitude * (1f - origin.sqrMagnitude)) - projection)
                / ray.sqrMagnitude;
            var point = direction * distance;
            float angle = Mathf.Atan2((point.x - center.x) / radii.x, (point.y - center.y) / radii.y);
            // Spread coincident bearings along the arc. The arrow keeps the event's true direction.
            float arcSpeed = OnEllipse(angle + Mathf.PI * .5f, radii).magnitude;
            float step = ArrowSpacing * 1.1f / arcSpeed;
            for (int attempt = 0; attempt < 4 * index + 2; attempt++)
            {
                bool overlaps = false;
                for (int j = 0; j < index; j++)
                {
                    if ((point - active[j].Root.anchoredPosition).sqrMagnitude >= ArrowSpacing * ArrowSpacing) continue;
                    overlaps = true;
                    break;
                }
                if (!overlaps) break;
                int slot = attempt / 2 + 1;
                float shift = (attempt % 2 == 0 ? slot : -slot) * step;
                point = center + OnEllipse(angle + shift, radii);
            }
            marker.Root.anchoredPosition = point;
            marker.Arrow.localRotation = Quaternion.Euler(0f, 0f, -marker.Bearing * Mathf.Rad2Deg);
        }

        private void PlaceCaption(Marker marker, Vector2 center, Rect area)
        {
            var point = marker.Root.anchoredPosition;
            var inward = (center - point).normalized;
            var size = marker.Caption.sizeDelta;
            float baseAngle = Mathf.Atan2(inward.y, inward.x);
            // Try adjacent positions first so a caption remains visibly paired with its arrow.
            for (int row = 0; row < 4; row++)
            {
                for (int i = 0; i < 7; i++)
                {
                    int turn = (i + 1) / 2 * (i % 2 == 0 ? -1 : 1);
                    float angle = baseAngle + turn * Mathf.PI / 6f;
                    var side = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    float reach = Mathf.Min((size.x * .5f + 12f) / Mathf.Max(.001f, Mathf.Abs(side.x)),
                        (size.y * .5f + 12f) / Mathf.Max(.001f, Mathf.Abs(side.y)));
                    var offset = side * (reach + row * 16f);
                    var bounds = new Rect(point + offset - size * .5f - Vector2.one, size + Vector2.one * 2f);
                    if (!area.Contains(bounds.min) || !area.Contains(bounds.max) || CaptionOverlaps(bounds)) continue;
                    marker.Caption.anchoredPosition = offset;
                    if (!marker.Caption.gameObject.activeSelf) marker.Caption.gameObject.SetActive(true);
                    captions.Add(bounds);
                    return;
                }
            }
            if (marker.Caption.gameObject.activeSelf) marker.Caption.gameObject.SetActive(false);
        }

        private bool CaptionOverlaps(Rect bounds)
        {
            foreach (var occupied in captions)
                if (bounds.Overlaps(occupied)) return true;
            var padded = Rect.MinMaxRect(bounds.xMin - 9f, bounds.yMin - 9f, bounds.xMax + 9f, bounds.yMax + 9f);
            foreach (var marker in active)
                if (padded.Contains(marker.Root.anchoredPosition)) return true;
            return false;
        }

        private sealed class Marker
        {
            public readonly RectTransform Root, Arrow, Caption;
            public ulong Id;
            public float Bearing, Range;
            public bool Seen;
            private readonly TMP_Text text;
            private readonly GameObject atFeet;
            private string lastLabel;
            private int lastMeters = -1;

            public Marker(Transform parent, TMP_FontAsset font)
            {
                Root = (RectTransform)new GameObject("Event Marker", typeof(RectTransform)).transform;
                Root.SetParent(parent, false);
                Root.sizeDelta = new Vector2(18f, 18f);
                var graphic = new GameObject("Direction", typeof(RectTransform), typeof(TycoonDirectionArrow), typeof(Shadow))
                    .GetComponent<TycoonDirectionArrow>();
                Arrow = graphic.rectTransform;
                Arrow.SetParent(Root, false);
                Arrow.sizeDelta = Root.sizeDelta;
                graphic.color = new Color(.99f, .84f, .50f);
                graphic.raycastTarget = false;
                var shadow = graphic.GetComponent<Shadow>();
                shadow.effectColor = new Color(.12f, .09f, .05f, .92f);
                shadow.effectDistance = new Vector2(1f, -1.5f);

                var diamond = new GameObject("At Feet", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                atFeet = diamond.gameObject;
                diamond.rectTransform.SetParent(Root, false);
                diamond.rectTransform.sizeDelta = new Vector2(9f, 9f);
                diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                diamond.color = graphic.color;
                diamond.raycastTarget = false;
                atFeet.SetActive(false);

                var plate = new GameObject("Caption", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                Caption = plate.rectTransform;
                Caption.SetParent(Root, false);
                plate.color = new Color(.06f, .10f, .09f, .80f);
                plate.raycastTarget = false;
                text = TycoonHud.Label(Caption, "Task Distance", font, new Vector2(.5f, .5f), Vector2.zero, 14f);
                text.rectTransform.anchorMin = Vector2.zero;
                text.rectTransform.anchorMax = Vector2.one;
                text.rectTransform.sizeDelta = Vector2.zero;
            }

            public void SetTarget(string label, Vector2 offset)
            {
                Seen = true;
                Range = offset.magnitude;
                bool hasBearing = Range >= .01f;
                Bearing = hasBearing ? Mathf.Atan2(offset.x, offset.y) : Mathf.PI;
                if (Arrow.gameObject.activeSelf != hasBearing)
                {
                    Arrow.gameObject.SetActive(hasBearing);
                    atFeet.SetActive(!hasBearing);
                }
                int meters = Range <= .5f ? 0 : Mathf.CeilToInt(Range);
                if (lastLabel == label && lastMeters == meters) return;
                lastLabel = label;
                lastMeters = meters;
                text.text = meters == 0 ? $"{label} · 발밑" : $"{label} · {meters} m";
                // Measure unconstrained so a short previous caption can't wrap the next one.
                float width = text.GetPreferredValues(text.text, Mathf.Infinity, Mathf.Infinity).x;
                Caption.sizeDelta = new Vector2(Mathf.Ceil(width) + 14f, 23f);
            }
        }
    }
}
