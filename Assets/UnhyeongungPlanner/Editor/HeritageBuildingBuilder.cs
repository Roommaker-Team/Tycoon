using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unhyeongung.Placement.Editor
{
    public static class HeritageBuildingBuilder
    {
        public const string SourceScene = "Assets/Unhyeongung/Scenes/Demo.unity";
        public const string TargetScene = "Assets/UnhyeongungPlanner/Scenes/UnhyeongungPlanner.unity";

        public static string Build()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            var target = SceneManager.GetActiveScene();
            if (target.path != TargetScene) throw new InvalidOperationException("Open the planner scene first.");
            if (target.GetRootGameObjects().Any(g => g.name == "Heritage Estate"))
                throw new InvalidOperationException("An estate already exists; inspect before replacing it.");
            var service = UnityEngine.Object.FindAnyObjectByType<BuildingVisibility>();
            var controller = UnityEngine.Object.FindAnyObjectByType<PlacementController>();
            var ui = UnityEngine.Object.FindAnyObjectByType<RoomPlannerUI>();
            var orbit = UnityEngine.Object.FindAnyObjectByType<OrbitCameraController>();
            if (service == null || controller == null || ui == null || orbit == null)
                throw new InvalidOperationException("Planner scene services are missing.");

            GameObject estate = null;
            var source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Additive);
            try
            {
                var model = source.GetRootGameObjects().Single(g => g.name == "Model");
                var sourceMaterials = model.GetComponentsInChildren<Renderer>(true)
                    .Where(r => r.GetComponent<MeshFilter>()?.sharedMesh != null)
                    .SelectMany(r => r.sharedMaterials).Distinct().ToArray();
                // Conversion preflights supported variants before this scene is changed.
                var mapping = HeritageMaterialCopies.ConvertAll(sourceMaterials);
                estate = UnityEngine.Object.Instantiate(model);
                estate.name = "Heritage Estate";
                SceneManager.MoveGameObjectToScene(estate, target);
                foreach (var renderer in estate.GetComponentsInChildren<Renderer>(true))
                {
                    // The source Demo has one empty door placeholder with no mesh/material.
                    if (renderer.GetComponent<MeshFilter>()?.sharedMesh == null) { renderer.enabled = false; continue; }
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(m => mapping[m]).ToArray();
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(source, true);
                SceneManager.SetActiveScene(target);
            }

            var roofs = new List<Renderer>();
            var walls = new List<Renderer>();
            var roofColliders = new List<Collider>();
            var wallColliders = new List<Collider>();
            var surfaces = new List<PlacementSurface>();
            var renderers = estate.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.GetComponent<MeshFilter>()?.sharedMesh != null).ToArray();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                // Explicit tokens are verified in the publisher's prefab inventory.
                string[] tokens = renderer.name.Split('_');
                bool roof = tokens.Contains("Roof") || tokens.Contains("Ceiling");
                bool wall = tokens.Contains("Wall") || tokens.Contains("Door") || tokens.Contains("Win") || tokens.Contains("Damjang") || tokens.Contains("Pillar") || tokens.Contains("Joo");
                bool floor = tokens.Contains("Floor") || tokens.Contains("Maru");
                var filter = renderer.GetComponent<MeshFilter>();
                Collider collider = renderer.GetComponent<Collider>();
                if (filter != null && filter.sharedMesh != null && collider == null)
                {
                    var meshCollider = renderer.gameObject.AddComponent<MeshCollider>();
                    meshCollider.sharedMesh = filter.sharedMesh;
                    collider = meshCollider;
                }
                if (roof)
                {
                    roofs.Add(renderer);
                    if (collider != null) roofColliders.Add(collider);
                }
                if (wall)
                {
                    walls.Add(renderer);
                    if (collider != null) wallColliders.Add(collider);
                }
                if (floor && collider != null)
                {
                    var surface = renderer.gameObject.AddComponent<PlacementSurface>();
                    surface.AcceptPlacement = true;
                    surfaces.Add(surface);
                }
            }
            if (roofs.Count == 0 || walls.Count == 0 || surfaces.Count == 0)
                throw new InvalidOperationException("Verified building groups were not found; inspect the generated estate.");
            service.RoofRenderers = roofs.ToArray();
            service.WallRenderers = walls.ToArray();
            service.RoofColliders = roofColliders.ToArray();
            service.WallColliders = wallColliders.ToArray();
            service.RefreshBindings();
            service.SetRoofVisible(true);
            service.SetWallsVisible(true);
            orbit.DistanceLimits = new Vector2(1f, Mathf.Max(120f, bounds.size.magnitude * 3f));
            orbit.Yaw = -35;
            orbit.Pitch = 45;
            orbit.Frame(bounds);
            controller.Targets = Array.Empty<PlacementTarget>();
            ui.SourceStatus = "국가유산청 운현궁 에셋 · 자유 배치 · 역사 원형의 목표 위치는 근거 확인 후 확정";
            EditorSceneManager.MarkSceneDirty(target);
            EditorSceneManager.SaveScene(target);
            return $"Building connected: {renderers.Length} renderers, {roofs.Count} roof/ceiling, {walls.Count} wall/door/window, {surfaces.Count} floor/veranda surfaces; historical targets=0. Bounds={bounds}";
        }
    }
}
