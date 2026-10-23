using System;
using System.Collections.Generic;
using UnityEngine;

namespace Unhyeongung.Placement
{
    /// <summary>
    /// Non-destructive roof and wall visibility. Assign verified mesh renderer
    /// groups explicitly; this component never guesses from imported names.
    /// A shared renderer is visible only when both of its groups are visible.
    /// Original disabled states are respected and restored when this component
    /// is disabled. GameObjects and their scripts remain active throughout.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BuildingVisibility : MonoBehaviour
    {
        [SerializeField] public Renderer[] RoofRenderers = Array.Empty<Renderer>();
        [SerializeField] public Renderer[] WallRenderers = Array.Empty<Renderer>();
        [SerializeField] public Collider[] RoofColliders = Array.Empty<Collider>();
        [SerializeField] public Collider[] WallColliders = Array.Empty<Collider>();
        [Tooltip("Explicit collision policy. Off keeps physics unchanged when a group is hidden.")]
        public bool HideCollidersWithVisuals;

        [SerializeField] private bool roofVisible = true;
        [SerializeField] private bool wallsVisible = true;
        public bool RoofVisible => roofVisible;
        public bool WallsVisible => wallsVisible;
        public event Action Changed;

        private readonly Dictionary<Renderer, bool> _rendererStates = new Dictionary<Renderer, bool>();
        private readonly Dictionary<Collider, bool> _colliderStates = new Dictionary<Collider, bool>();

        private void OnEnable() { RefreshBindings(); }

        private void OnDisable()
        {
            RestoreOriginalStates();
            _rendererStates.Clear();
            _colliderStates.Clear();
        }

        /// <summary>
        /// Call after changing group assignments at runtime. Previously managed
        /// objects are restored before newly assigned state is captured.
        /// </summary>
        public void RefreshBindings()
        {
            RestoreOriginalStates();
            _rendererStates.Clear();
            _colliderStates.Clear();
            Remember(RoofRenderers);
            Remember(WallRenderers);
            Remember(RoofColliders);
            Remember(WallColliders);
            ApplyVisibility();
        }

        public void SetRoofVisible(bool visible)
        {
            bool changed = roofVisible != visible;
            roofVisible = visible;
            if (isActiveAndEnabled) ApplyVisibility();
            if (changed) Changed?.Invoke();
        }

        public void SetWallsVisible(bool visible)
        {
            bool changed = wallsVisible != visible;
            wallsVisible = visible;
            if (isActiveAndEnabled) ApplyVisibility();
            if (changed) Changed?.Invoke();
        }

        private void Remember(Renderer[] renderers)
        {
            if (renderers == null) return;
            foreach (Renderer renderer in renderers)
                if (renderer != null && !_rendererStates.ContainsKey(renderer))
                    _rendererStates.Add(renderer, renderer.enabled);
        }

        private void Remember(Collider[] colliders)
        {
            if (colliders == null) return;
            foreach (Collider collider in colliders)
                if (collider != null && !_colliderStates.ContainsKey(collider))
                    _colliderStates.Add(collider, collider.enabled);
        }

        private void ApplyVisibility()
        {
            // Newly added group members are captured before any group is hidden.
            Remember(RoofRenderers);
            Remember(WallRenderers);
            Remember(RoofColliders);
            Remember(WallColliders);
            foreach (KeyValuePair<Renderer, bool> pair in _rendererStates)
            {
                if (pair.Key == null) continue;
                bool show = (!Contains(RoofRenderers, pair.Key) || roofVisible) &&
                            (!Contains(WallRenderers, pair.Key) || wallsVisible);
                pair.Key.enabled = pair.Value && show;
            }
            foreach (KeyValuePair<Collider, bool> pair in _colliderStates)
            {
                if (pair.Key == null) continue;
                bool show = !HideCollidersWithVisuals ||
                            ((!Contains(RoofColliders, pair.Key) || roofVisible) &&
                             (!Contains(WallColliders, pair.Key) || wallsVisible));
                pair.Key.enabled = pair.Value && show;
            }
        }

        private static bool Contains<T>(T[] values, T candidate) where T : UnityEngine.Object
        {
            if (values == null) return false;
            foreach (T value in values) if (value == candidate) return true;
            return false;
        }

        private void RestoreOriginalStates()
        {
            foreach (KeyValuePair<Renderer, bool> pair in _rendererStates)
                if (pair.Key != null) pair.Key.enabled = pair.Value;
            foreach (KeyValuePair<Collider, bool> pair in _colliderStates)
                if (pair.Key != null) pair.Key.enabled = pair.Value;
        }
    }
}
