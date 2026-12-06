using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Unhyeongung.Placement.Editor
{
    public static class PlannerSetup
    {
        public const string Root = "Assets/UnhyeongungPlanner";

        public static void EnsureFolders()
        {
            foreach (string folder in new[] { "Scenes", "Materials", "Catalogue", "Prefabs", "Fonts", "Evidence" })
                Directory.CreateDirectory(Root + "/" + folder);
            AssetDatabase.Refresh();
        }

        public static TMP_FontAsset EnsureFont()
        {
            string path = Root + "/Fonts/NotoKorean.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Fonts/NotoSansCJKkr-Regular.otf");
            if (source == null) throw new InvalidOperationException("Korean source font is missing.");
            var font = TMP_FontAsset.CreateFontAsset(source, 48, 5, GlyphRenderMode.SDFAA,
                2048, 2048, AtlasPopulationMode.Dynamic, true);
            font.name = "Noto Korean";
            font.isMultiAtlasTexturesEnabled = true;
            AssetDatabase.CreateAsset(font, path);
            foreach (var texture in font.atlasTextures)
            {
                texture.name = "Noto Korean Atlas";
                AssetDatabase.AddObjectToAsset(texture, font);
            }
            font.material.name = "Noto Korean Material";
            AssetDatabase.AddObjectToAsset(font.material, font);
            AssetDatabase.SaveAssets();
            return font;
        }

        public static Material EnsureMaterial(string name, string shaderName, Color color)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Missing shader: " + shaderName);
            var material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (name == "PlacementPreview")
            {
                material.SetFloat("_Surface", 1);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0);
                material.SetOverrideTag("RenderType", "Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = 3000;
            }
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        public static string CreateScene(bool verification)
        {
            EnsureFolders();
            string path = Root + "/Scenes/" + (verification ? "InteractionVerification" : "UnhyeongungPlanner") + ".unity";
            if (File.Exists(path)) return "Already exists: " + path;
            var koreanFont = EnsureFont();
            var current = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (current.isDirty) throw new InvalidOperationException("Current scene has unsaved work; save it before creating a new scene.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Planner Camera", typeof(Camera), typeof(AudioListener), typeof(OrbitCameraController));
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.20f, 0.23f);
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 1000;
            var orbit = cameraObject.GetComponent<OrbitCameraController>();
            var light = new GameObject("Daylight", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.5f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(31, 140, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.6f, 0.64f, 0.67f);
            var systems = new GameObject("Room Planner");
            var controller = systems.AddComponent<PlacementController>();
            controller.WorldCamera = camera;
            controller.PreviewMaterial = EnsureMaterial("PlacementPreview", "Universal Render Pipeline/Lit", new Color(0.2f, 0.88f, 0.68f, 0.65f));
            controller.TargetMaterial = EnsureMaterial("TargetXRay", "Unhyeongung/Placement XRay", new Color(0.2f, 0.92f, 0.74f, 0.9f));
            controller.FurnitureParent = new GameObject("Placed Furniture").transform;
            var building = new GameObject("Building");
            var visibility = building.AddComponent<BuildingVisibility>();
            var ui = systems.AddComponent<RoomPlannerUI>();
            ui.Font = koreanFont;
            ui.Controller = controller;
            ui.Visibility = visibility;
            ui.Orbit = orbit;
            ui.SourceStatus = verification ? "기능 검증용 공간 · 운현궁 실제 배치가 아닙니다" : "운현궁 원본 에셋과 실내 배치 자료를 연결하는 중입니다";
            if (verification) ConfigureVerification(controller, visibility, orbit);
            else orbit.Frame(new Bounds(Vector3.zero, new Vector3(12, 4, 10)));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);
            AssetDatabase.SaveAssets();
            return path;
        }

        private static GameObject Cube(string name, Vector3 position, Vector3 scale, Material material)
        {
            var result = GameObject.CreatePrimitive(PrimitiveType.Cube);
            result.name = name;
            result.transform.SetPositionAndRotation(position, Quaternion.identity);
            result.transform.localScale = scale;
            result.GetComponent<Renderer>().sharedMaterial = material;
            return result;
        }

        private static void ConfigureVerification(PlacementController controller, BuildingVisibility visibility, OrbitCameraController orbit)
        {
            var paper = EnsureMaterial("VerificationFloor", "Universal Render Pipeline/Lit", new Color(0.65f, 0.56f, 0.43f));
            var wall = EnsureMaterial("VerificationWall", "Universal Render Pipeline/Lit", new Color(0.77f, 0.80f, 0.77f));
            var wood = EnsureMaterial("VerificationFurniture", "Universal Render Pipeline/Lit", new Color(0.21f, 0.39f, 0.36f));
            var floor = Cube("TEST ONLY • placement floor", new Vector3(0, -0.15f, 0), new Vector3(10, 0.3f, 8), paper);
            floor.AddComponent<PlacementSurface>();
            var back = Cube("TEST ONLY • occluding wall", new Vector3(0, 1.2f, 1.2f), new Vector3(7, 2.4f, 0.15f), wall);
            var roof = Cube("TEST ONLY • roof", new Vector3(0, 3.5f, 0), new Vector3(9, 0.12f, 7), wall);
            visibility.WallRenderers = new[] { back.GetComponent<Renderer>() };
            visibility.RoofRenderers = new[] { roof.GetComponent<Renderer>() };
            visibility.RoofColliders = new[] { roof.GetComponent<Collider>() };
            visibility.WallColliders = new[] { back.GetComponent<Collider>() };
            visibility.RefreshBindings();
            var root = new GameObject("Verification fixture");
            var box = Cube("Synthetic mesh", new Vector3(0, 0.45f, 0), new Vector3(1.4f, 0.9f, 0.7f), wood);
            box.transform.SetParent(root.transform, true);
            string prefabPath = Root + "/Prefabs/VerificationFixture.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            string definitionPath = Root + "/Catalogue/VerificationFixture.asset";
            var definition = AssetDatabase.LoadAssetAtPath<FurnitureDefinition>(definitionPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<FurnitureDefinition>();
                definition.Id = "verification-only";
                definition.DisplayName = "판정 검증용 모형";
                definition.Category = "검증";
                definition.Provenance = "Synthetic fixture. Not a cultural heritage asset or historical arrangement.";
                definition.Prefab = prefab;
                definition.Footprint = new Vector3(1.4f, 0.9f, 0.7f);
                AssetDatabase.CreateAsset(definition, definitionPath);
            }
            controller.Catalogue = new[] { definition };
            var targets = new PlacementTarget[2];
            for (int i = 0; i < targets.Length; i++)
            {
                targets[i] = new GameObject("TEST ONLY target " + (i + 1)).AddComponent<PlacementTarget>();
                targets[i].transform.SetPositionAndRotation(new Vector3(i == 0 ? -2 : 2, 0, 2.3f), Quaternion.Euler(0, i * 90, 0));
                targets[i].Id = "verification-target-" + i;
                targets[i].Furniture = definition;
                targets[i].PositionTolerance = 0.15f;
                targets[i].AngleTolerance = 8;
                targets[i].Approved = true;
                targets[i].Evidence = "Synthetic verification only; not an asserted historical position.";
            }
            controller.Targets = targets;
            orbit.Yaw = 0;
            orbit.Pitch = 42;
            orbit.Frame(new Bounds(new Vector3(-1, 0.5f, 0), new Vector3(10, 2, 8)));
        }

        public static string CreateDefinition(string prefabPath, string displayName, string category, string provenance)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) throw new ArgumentException("Prefab missing: " + prefabPath);
            var definition = ScriptableObject.CreateInstance<FurnitureDefinition>();
            definition.Id = AssetDatabase.AssetPathToGUID(prefabPath);
            definition.DisplayName = displayName;
            definition.Category = category;
            definition.Provenance = provenance;
            definition.Prefab = prefab;
            var bounds = PlacementController.CalculateLocalBounds(prefab.transform, definition);
            definition.Footprint = bounds.size;
            definition.PivotToBase = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            string path = Root + "/Catalogue/" + definition.Id + ".asset";
            if (File.Exists(path)) { UnityEngine.Object.DestroyImmediate(definition); return path; }
            AssetDatabase.CreateAsset(definition, path);
            AssetDatabase.SaveAssets();
            return path;
        }
    }
}
