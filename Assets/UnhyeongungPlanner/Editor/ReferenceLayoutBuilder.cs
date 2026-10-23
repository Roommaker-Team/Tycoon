using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Unhyeongung.Placement.Editor
{
    /// <summary>
    /// Connects explicitly reviewed, reference-based gameplay targets to the existing planner.
    /// Contains no furniture choices, poses, importance assignments, or historical assertions.
    /// Call in Edit mode, inspect the result, and save the scene through the caller's normal workflow.
    /// </summary>
    public static class ReferenceLayoutBuilder
    {
        public const string GroupName = "Reference Layout Targets";

        public sealed class TargetSpec
        {
            public readonly string Id;
            public readonly FurnitureDefinition Furniture;
            // World-space furniture root pose, not a camera-space point or inferred photo measurement.
            public readonly Vector3 Position;
            public readonly float Yaw;
            public readonly float Weight;
            public readonly string SourceUrl;
            public readonly string AdaptationNote;

            public TargetSpec(string id, FurnitureDefinition furniture, Vector3 position, float yaw,
                float weight, string sourceUrl, string adaptationNote)
            {
                Id = id;
                Furniture = furniture;
                Position = position;
                Yaw = yaw;
                Weight = weight;
                SourceUrl = sourceUrl;
                AdaptationNote = adaptationNote;
            }
        }

        public static PlacementTarget[] Create(PlacementController controller, RoomPlannerUI ui,
            TargetSpec[] specs, string sourceStatus)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Create reference targets in idle Edit mode.");
            if (controller == null || ui == null || ui.Controller != controller)
                throw new ArgumentException("Pass the existing, connected planner controller and UI.");
            var scene = controller.gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded || scene.path != HeritageBuildingBuilder.TargetScene ||
                ui.gameObject.scene != scene)
                throw new InvalidOperationException("Reference targets belong in the loaded planner scene.");
            if (controller.Targets != null && controller.Targets.Length != 0)
                throw new InvalidOperationException("Existing targets must be reviewed before replacing them.");
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == GroupName)
                    throw new InvalidOperationException("A reference target group already exists; inspect it before continuing.");
            if (specs == null || specs.Length == 0 || string.IsNullOrWhiteSpace(sourceStatus))
                throw new ArgumentException("Supply explicit target specifications and the reviewed source description.");

            // Validate every entry before creating any scene object. Catalogue references are reused verbatim.
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var spec in specs)
            {
                if (spec == null || string.IsNullOrWhiteSpace(spec.Id) || !ids.Add(spec.Id))
                    throw new ArgumentException("Target identifiers must be nonempty and unique.");
                if (spec.Furniture == null || spec.Furniture.Prefab == null || controller.Catalogue == null ||
                    Array.IndexOf(controller.Catalogue, spec.Furniture) < 0)
                    throw new ArgumentException("Target furniture must reference an existing catalogue entry: " + spec.Id);
                if (!Finite(spec.Position.x) || !Finite(spec.Position.y) || !Finite(spec.Position.z) || !Finite(spec.Yaw))
                    throw new ArgumentException("Supply a finite, reviewed world pose: " + spec.Id);
                if (!Finite(spec.Weight) || spec.Weight <= 0)
                    throw new ArgumentException("Supply a positive, finite importance weight: " + spec.Id);
                if (!Uri.TryCreate(spec.SourceUrl, UriKind.Absolute, out var source) ||
                    (source.Scheme != Uri.UriSchemeHttps && source.Scheme != Uri.UriSchemeHttp) ||
                    string.IsNullOrWhiteSpace(spec.AdaptationNote))
                    throw new ArgumentException("Supply the public reference URL and explain its gameplay adaptation: " + spec.Id);
            }

            var previousTargets = controller.Targets;
            var previousSourceStatus = ui.SourceStatus;
            GameObject group = null;
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create reference layout targets");
            try
            {
                group = new GameObject(GroupName);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(group, scene);
                Undo.RegisterCreatedObjectUndo(group, "Create reference layout targets");
                var targets = new PlacementTarget[specs.Length];
                for (int i = 0; i < specs.Length; ++i)
                {
                    var spec = specs[i];
                    var go = new GameObject(spec.Id + " · " + spec.Furniture.DisplayName);
                    go.transform.SetParent(group.transform, false);
                    go.transform.SetPositionAndRotation(spec.Position, Quaternion.Euler(0, spec.Yaw, 0));
                    var target = go.AddComponent<PlacementTarget>();
                    target.Id = spec.Id;
                    target.Furniture = spec.Furniture;
                    target.PositionTolerance = 0.15f;
                    target.AngleTolerance = 8f;
                    target.Weight = spec.Weight;
                    target.Evidence = "공개 전시 자료를 참고한 게임용 배치. 역사 원형의 정확한 좌표·방향을 주장하지 않음.\n" +
                        "참고: " + spec.SourceUrl + "\n각색: " + spec.AdaptationNote;
                    target.Approved = true; // The caller has reviewed this reference-based gameplay target.
                    targets[i] = target;
                }
                Undo.RecordObject(controller, "Connect reference layout targets");
                Undo.RecordObject(ui, "Describe reference layout sources");
                controller.Targets = targets;
                ui.SourceStatus = sourceStatus;
                EditorUtility.SetDirty(controller);
                EditorUtility.SetDirty(ui);
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(undoGroup);
                // Start/RefreshEvaluation in Play mode builds highlights and updates the existing UI.
                // Avoid runtime-only Destroy/highlight calls while editing and do not save unrelated scene work.
                return targets;
            }
            catch
            {
                Undo.RevertAllDownToGroup(undoGroup);
                controller.Targets = previousTargets;
                ui.SourceStatus = previousSourceStatus;
                if (group != null) UnityEngine.Object.DestroyImmediate(group);
                throw;
            }
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
