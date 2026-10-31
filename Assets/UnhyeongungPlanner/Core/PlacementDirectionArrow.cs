using UnityEngine;
using UnityEngine.Rendering;

namespace Unhyeongung.Placement
{
    public sealed class PlacementDirectionArrow : MonoBehaviour
    {
        PlacementController controller;
        PlacementTarget target;
        FurnitureInstance furniture;
        LineRenderer line;

        public void Initialize(PlacementController owner, PlacementTarget goal, FurnitureInstance instance, Bounds bounds)
        {
            controller = owner;
            target = goal;
            furniture = instance;
            line = gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = owner.TargetMaterial != null ? owner.TargetMaterial : owner.PreviewMaterial;
            line.useWorldSpace = false;
            line.widthMultiplier = 0.035f;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            float length = Mathf.Clamp(bounds.size.z * 0.65f, 0.35f, 1.2f);
            // Halfway between the model's bottom and top, regardless of its pivot.
            float height = bounds.min.y + bounds.size.y * 0.5f;
            Vector3 start = new Vector3(bounds.center.x, height, bounds.center.z);
            Vector3 tip = start + Vector3.forward * length;
            line.positionCount = 5;
            line.SetPositions(new[] { start, tip, tip + new Vector3(-0.14f, 0, -0.2f), tip, tip + new Vector3(0.14f, 0, -0.2f) });
            gameObject.layer = 2;
        }

        void LateUpdate()
        {
            if (line == null || controller == null) return;
            var preview = controller.Preview;
            bool matched = false;
            if (preview != null && controller.CanPlace && controller.Targets != null)
                foreach (var goal in controller.Targets)
                    if (goal != null && (target == null || target == goal) &&
                        goal.MatchesPose(preview.Definition, preview.transform))
                    { matched = true; break; }
            line.enabled = !matched && (furniture == null || (preview == furniture && controller.HasPlacementSurface));
        }
    }
}
