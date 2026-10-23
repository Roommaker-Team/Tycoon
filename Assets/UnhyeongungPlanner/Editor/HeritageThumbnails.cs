using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Unhyeongung.Placement.Editor
{
    /// <summary>
    /// Renders only planner-owned catalogue prefabs in PreviewRenderUtility's isolated scene.
    /// Inspect BuildOne's PNG before calling BuildAll. No source prefab or material is modified.
    /// </summary>
    public static class HeritageThumbnails
    {
        public const string Destination = PlannerSetup.Root + "/Catalogue/Thumbnails";
        const string Ownership = "UnhyeongungPlanner.Thumbnail.v1:";

        [Serializable] public sealed class BuildReport
        {
            public int created;
            public int reused;
            public List<string> pngPaths = new List<string>();
            public List<string> errors = new List<string>();
        }

        public static string BuildOne(FurnitureDefinition definition, int size = 192, bool overwrite = false)
        {
            RequireIdle();
            if (size != 128 && size != 192) throw new ArgumentOutOfRangeException(nameof(size), "Use 128 or 192 pixels.");
            string definitionPath = AssetDatabase.GetAssetPath(definition);
            if (definition == null || !definitionPath.StartsWith(HeritageCatalogueBuilder.DefinitionRoot + "/", StringComparison.Ordinal))
                throw new ArgumentException("Use a generated, planner-owned heritage FurnitureDefinition.", nameof(definition));
            string prefabPath = AssetDatabase.GetAssetPath(definition.Prefab);
            if (definition.Prefab == null || !prefabPath.StartsWith(HeritageCatalogueBuilder.PrefabRoot + "/", StringComparison.Ordinal))
                throw new ArgumentException("The definition must reference its planner-owned heritage prefab.", nameof(definition));

            string guid = AssetDatabase.AssetPathToGUID(definitionPath);
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("The definition has no asset GUID.");
            string pngPath = Destination + "/" + guid + ".png";
            if (definition.Icon != null && AssetDatabase.GetAssetPath(definition.Icon) != pngPath)
                throw new InvalidOperationException("The definition already has another icon; preserving it.");
            var existingImporter = AssetImporter.GetAtPath(pngPath) as TextureImporter;
            string absolutePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", pngPath));
            if (File.Exists(absolutePath))
            {
                if (existingImporter == null || existingImporter.userData != Ownership + guid)
                    throw new InvalidOperationException("An unrecognized thumbnail already exists; preserving it: " + pngPath);
                if (!overwrite)
                {
                    ValidateExistingPng(absolutePath);
                    AssignIcon(definition, pngPath);
                    return pngPath;
                }
            }

            byte[] png = RenderPng(definition.Prefab, size);
            EnsureFolder(Destination);
            File.WriteAllBytes(absolutePath, png);
            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(pngPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("PNG import did not produce a TextureImporter: " + pngPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            importer.maxTextureSize = 256;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = false;
            importer.sRGBTexture = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.userData = Ownership + guid;
            importer.SaveAndReimport();
            AssignIcon(definition, pngPath);
            return pngPath;
        }

        public static BuildReport BuildAll(int size = 192, bool overwrite = false)
        {
            RequireIdle();
            if (size != 128 && size != 192) throw new ArgumentOutOfRangeException(nameof(size), "Use 128 or 192 pixels.");
            var report = new BuildReport();
            string[] guids = AssetDatabase.FindAssets("t:FurnitureDefinition", new[] { HeritageCatalogueBuilder.DefinitionRoot });
            Array.Sort(guids, StringComparer.Ordinal);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var definition = AssetDatabase.LoadAssetAtPath<FurnitureDefinition>(path);
                bool existed = AssetImporter.GetAtPath(Destination + "/" + guid + ".png") != null;
                try
                {
                    report.pngPaths.Add(BuildOne(definition, size, overwrite));
                    if (existed && !overwrite) report.reused++; else report.created++;
                }
                catch (Exception exception) { report.errors.Add(path + ": " + exception.Message); }
            }
            return report;
        }

        static byte[] RenderPng(GameObject prefab, int size)
        {
            PreviewRenderUtility preview = null;
            Texture2D texture = null;
            RenderTexture originalTarget = RenderTexture.active;
            bool previewOpened = false;
            try
            {
                preview = new PreviewRenderUtility();
                // Instantiate directly into the private preview scene, never the user's active scene.
                GameObject clone = preview.InstantiatePrefabInScene(prefab);
                if (clone == null) throw new InvalidOperationException("Could not clone the prefab for its thumbnail.");
                foreach (var transform in clone.GetComponentsInChildren<Transform>(true))
                {
                    // Changing HideAndDontSave after insertion can remove objects from scene culling.
                    // The private preview scene already owns their lifetime and cannot be saved.
                    transform.gameObject.layer = 0;
                }
                foreach (var behaviour in clone.GetComponentsInChildren<Behaviour>(true)) behaviour.enabled = false;
                foreach (var collider in clone.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                foreach (var lod in clone.GetComponentsInChildren<LODGroup>(true)) lod.ForceLOD(0);
                clone.transform.position = Vector3.zero;
                clone.transform.rotation = Quaternion.identity;
                clone.SetActive(true);
                preview.AddSingleGO(clone);

                bool found = false;
                Bounds bounds = default;
                foreach (var renderer in clone.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled) continue;
                    // Match Unity's SRP object-preview setup; no probes exist in this private scene.
                    renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    if (!found) { bounds = renderer.bounds; found = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }
                if (!found || !Finite(bounds.center) || !Finite(bounds.size) || bounds.size.sqrMagnitude < 0.00000001f)
                    throw new InvalidOperationException("The prefab has no finite, visible geometry bounds.");

                var camera = preview.camera;
                Quaternion rotation = Quaternion.Euler(23, 135, 0);
                Quaternion inverse = Quaternion.Inverse(rotation);
                Vector3 extents = bounds.extents;
                float halfFrame = 0;
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                        {
                            Vector3 projected = inverse * Vector3.Scale(extents, new Vector3(x, y, z));
                            halfFrame = Mathf.Max(halfFrame, Mathf.Abs(projected.x), Mathf.Abs(projected.y));
                        }
                float radius = Mathf.Max(extents.magnitude, 0.01f);
                camera.orthographic = true;
                camera.orthographicSize = Mathf.Max(halfFrame * 1.14f, 0.01f);
                camera.aspect = 1;
                camera.nearClipPlane = Mathf.Max(radius * 0.01f, 0.001f);
                camera.farClipPlane = radius * 8 + 1;
                camera.transform.SetPositionAndRotation(bounds.center - rotation * Vector3.forward * (radius * 3 + 0.1f), rotation);
                camera.clearFlags = CameraClearFlags.SolidColor;
                var background = new Color(0.93f, 0.91f, 0.86f, 1);
                camera.backgroundColor = QualitySettings.activeColorSpace == ColorSpace.Linear ? background.linear : background;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.cullingMask = 1;
                preview.ambientColor = new Color(0.35f, 0.35f, 0.35f, 1);
                var lights = preview.lights;
                lights[0].intensity = 1.1f;
                lights[0].color = Color.white;
                lights[0].transform.rotation = Quaternion.Euler(40, 25, 0);
                lights[1].intensity = 0.65f;
                lights[1].color = Color.white;
                lights[1].transform.rotation = Quaternion.Euler(340, 210, 0);
                foreach (var light in lights) light.cullingMask = 1;

                preview.BeginStaticPreview(new Rect(0, 0, size, size));
                previewOpened = true;
                // Unity 6000.6's public overload explicitly enables the active SRP for the preview camera.
                preview.Render(allowScriptableRenderPipeline: true, updatefov: false);
                texture = preview.EndStaticPreview();
                previewOpened = false;
                if (texture == null || texture.width != size || texture.height != size)
                    throw new InvalidOperationException("The preview did not return the requested image size.");
                RequireNonUniformImage(texture);
                byte[] png = texture.EncodeToPNG();
                if (png == null || png.Length == 0) throw new InvalidOperationException("Thumbnail PNG encoding failed.");
                return png;
            }
            finally
            {
                try
                {
                    if (previewOpened && preview != null)
                    {
                        var unfinished = preview.EndStaticPreview();
                        if (unfinished != null) UnityEngine.Object.DestroyImmediate(unfinished);
                    }
                }
                finally
                {
                    if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
                    preview?.Cleanup();
                    RenderTexture.active = originalTarget;
                }
            }
        }

        static void AssignIcon(FurnitureDefinition definition, string path)
        {
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (icon == null) throw new InvalidOperationException("The thumbnail has no imported Sprite: " + path);
            if (definition.Icon == icon) return;
            definition.Icon = icon;
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssetIfDirty(definition);
        }

        static void ValidateExistingPng(string absolutePath)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(absolutePath)))
                    throw new InvalidOperationException("Existing thumbnail PNG could not be read; regenerate it with overwrite: true.");
                RequireNonUniformImage(texture);
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }

        static void RequireNonUniformImage(Texture2D texture)
        {
            var pixels = texture.GetPixels32();
            int minR = 255, minG = 255, minB = 255, maxR = 0, maxG = 0, maxB = 0;
            foreach (var pixel in pixels)
            {
                minR = Mathf.Min(minR, pixel.r); maxR = Mathf.Max(maxR, pixel.r);
                minG = Mathf.Min(minG, pixel.g); maxG = Mathf.Max(maxG, pixel.g);
                minB = Mathf.Min(minB, pixel.b); maxB = Mathf.Max(maxB, pixel.b);
            }
            if (pixels.Length == 0 || Mathf.Max(maxR - minR, maxG - minG, maxB - minB) <= 4)
                throw new InvalidOperationException("Thumbnail is blank or nearly uniform (RGB ranges " +
                    (maxR - minR) + "/" + (maxG - minG) + "/" + (maxB - minB) +
                    "); no icon was assigned. Inspect the preview rendering and regenerate with overwrite: true.");
        }

        static bool Finite(Vector3 value) =>
            !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
            !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
            !float.IsNaN(value.z) && !float.IsInfinity(value.z);

        static void RequireIdle()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Generate thumbnails only in idle Edit mode after import has finished.");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int split = path.LastIndexOf('/');
            if (split <= 0) throw new InvalidOperationException("Invalid asset folder: " + path);
            string parent = path.Substring(0, split);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(split + 1));
        }
    }
}
