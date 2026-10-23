using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unhyeongung.Placement.Editor
{
    /// <summary>
    /// Makes planner-owned copies from the inspected source inventory.
    /// Source assets and scenes are never saved or edited. Demo world positions are not historical targets.
    /// Run Build(inventoryJsonPath) after import and representative material verification have finished.
    /// </summary>
    public static class HeritageCatalogueBuilder
    {
        public const string SourceRoot = "Assets/UnhyeongungCollect";
        public const string DemoScenePath = SourceRoot + "/Scenes/Demo.unity";
        public const string PrefabRoot = PlannerSetup.Root + "/Prefabs/Heritage";
        public const string DefinitionRoot = PlannerSetup.Root + "/Catalogue/Heritage";

        [Serializable] public sealed class BuildReport
        {
            public string inventoryPath;
            public string sourceScene = DemoScenePath;
            public int built;
            public int reused;
            public int singlePrefabs;
            public int authoredAssemblies;
            public bool sourceSceneWasAlreadyOpen;
            public bool originalActiveSceneRestored;
            public List<BuiltItem> items = new List<BuiltItem>();
            public List<string> skipped = new List<string>();
            public List<string> errors = new List<string>();
            public List<string> notes = new List<string>();
        }

        [Serializable] public sealed class BuiltItem
        {
            public string id;
            public string displayName;
            public string category;
            public string source;
            public string prefabPath;
            public string definitionPath;
            public bool reused;
            public bool assembled;
            public Vector3 size;
        }

        // These DTO fields are populated by JsonUtility from the inspected inventory.
#pragma warning disable CS0649
        [Serializable] sealed class Inventory { public Candidate[] catalogueCandidates; }
        [Serializable] sealed class Candidate
        {
            public string catalogueCandidateId;
            public string koreanLabelCandidate;
            public string categoryCandidate;
            public string[] prefabPaths;
            public bool assemblyRequired;
            public int meshPartCount;
            public AssemblyReference[] sampleSceneAssemblyReferences;
        }
        [Serializable] sealed class AssemblyReference
        {
            public string scene;
            public string group;
            public string transformFileId;
            public int partCount;
        }
#pragma warning restore CS0649

        public static BuildReport Build(string inventoryJsonPath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Build the catalogue only in idle Edit mode after package import has finished.");
            if (string.IsNullOrWhiteSpace(inventoryJsonPath) || !File.Exists(inventoryJsonPath))
                throw new FileNotFoundException("The inspected props inventory is missing.", inventoryJsonPath);
            var inventory = JsonUtility.FromJson<Inventory>(File.ReadAllText(inventoryJsonPath));
            if (inventory == null || inventory.catalogueCandidates == null)
                throw new InvalidDataException("Inventory has no catalogueCandidates array.");

            var report = new BuildReport { inventoryPath = Path.GetFullPath(inventoryJsonPath) };
            report.notes.Add("Display names are translated filename candidates, not verified official Korean object names.");
            report.notes.Add("Demo scene child transforms are technical assembly evidence only; no historical placement targets are generated.");
            report.notes.Add("No sources are rescaled. Owned roots are identity transforms with geometry translated to a bottom-centre origin.");
            var originalActive = SceneManager.GetActiveScene();
            Scene demo = default;
            Scene staging = default;
            bool openedDemo = false;
            try
            {
                demo = SceneManager.GetSceneByPath(DemoScenePath);
                report.sourceSceneWasAlreadyOpen = demo.IsValid() && demo.isLoaded;
                if (report.sourceSceneWasAlreadyOpen && demo.isDirty)
                    throw new InvalidOperationException("The source Demo scene has unsaved edits; refusing to use or close it.");
                if (!report.sourceSceneWasAlreadyOpen)
                {
                    demo = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Additive);
                    openedDemo = true;
                }
                // All clones and new scene objects live in this disposable scene, never the source or user's scene.
                staging = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(staging);
                EnsureFolder(PrefabRoot);
                EnsureFolder(DefinitionRoot);
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var candidate in inventory.catalogueCandidates)
                {
                    string id = candidate != null ? candidate.catalogueCandidateId : null;
                    if (string.IsNullOrEmpty(id) || !Regex.IsMatch(id, @"^[A-Za-z0-9_]+$") || !seen.Add(id))
                    {
                        report.errors.Add("Invalid or duplicate candidate identifier: " + (id ?? "null"));
                        continue;
                    }
                    try { BuildCandidate(candidate, demo, report); }
                    catch (Exception exception)
                    {
                        report.errors.Add(id + ": " + exception.GetType().Name + ": " + exception.Message);
                    }
                }
            }
            finally
            {
                if (originalActive.IsValid() && originalActive.isLoaded) SceneManager.SetActiveScene(originalActive);
                if (staging.IsValid() && staging.isLoaded) EditorSceneManager.CloseScene(staging, true);
                if (openedDemo && demo.IsValid() && demo.isLoaded) EditorSceneManager.CloseScene(demo, true);
                if (originalActive.IsValid() && originalActive.isLoaded)
                {
                    SceneManager.SetActiveScene(originalActive);
                    report.originalActiveSceneRestored = SceneManager.GetActiveScene() == originalActive;
                }
            }
            return report;
        }

        static void BuildCandidate(Candidate candidate, Scene demo, BuildReport report)
        {
            string id = candidate.catalogueCandidateId;
            string[] expectedPaths = candidate.prefabPaths ?? Array.Empty<string>();
            if (expectedPaths.Length == 0)
            {
                report.skipped.Add(id + ": No source prefab. Mesh-only candidates are not assembled automatically.");
                return;
            }
            foreach (string path in expectedPaths) ValidateSourcePath(path, ".prefab");
            GameObject source;
            string provenanceSource;
            if (!candidate.assemblyRequired)
            {
                if (expectedPaths.Length != 1 || candidate.meshPartCount != 1)
                    throw new InvalidDataException("Single-part candidate does not contain exactly one prefab and mesh.");
                source = AssetDatabase.LoadAssetAtPath<GameObject>(expectedPaths[0]);
                if (source == null) throw new FileNotFoundException("Source prefab is not fully imported.", expectedPaths[0]);
                provenanceSource = expectedPaths[0];
            }
            else
            {
                var references = (candidate.sampleSceneAssemblyReferences ?? Array.Empty<AssemblyReference>())
                    .Where(reference => reference != null && reference.scene == DemoScenePath).ToArray();
                if (references.Length != 1)
                {
                    report.skipped.Add(id + ": No unique explicit assembled parent in the author's Demo scene; assembly not guessed.");
                    return;
                }
                var reference = references[0];
                if (reference.partCount != expectedPaths.Length || reference.partCount != candidate.meshPartCount)
                {
                    report.skipped.Add(id + ": Incomplete Demo parent (" + reference.partCount + " of " +
                        expectedPaths.Length + " expected parts); detached parts are not reassembled automatically.");
                    return;
                }
                var matches = demo.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .Where(transform => transform.name == reference.group).ToArray();
                if (matches.Length != 1) throw new InvalidDataException("The author assembly parent is missing or ambiguous: " + reference.group);
                var group = matches[0];
                if (ulong.TryParse(reference.transformFileId, out ulong fileId) &&
                    GlobalObjectId.GetGlobalObjectIdSlow(group).targetObjectId != fileId)
                    throw new InvalidDataException("Assembly parent file ID differs from the inspected inventory.");
                ValidateAssemblyParts(group, expectedPaths);
                source = group.gameObject;
                provenanceSource = DemoScenePath + " :: " + HierarchyPath(group);
            }

            string prefabPath = PrefabRoot + "/" + id + ".prefab";
            string definitionPath = DefinitionRoot + "/" + id + ".asset";
            var previousPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var previousDefinition = AssetDatabase.LoadAssetAtPath<FurnitureDefinition>(definitionPath);
            if (previousPrefab != null && previousDefinition != null &&
                previousDefinition.Id == id && previousDefinition.Prefab == previousPrefab)
            {
                report.reused++;
                if (candidate.assemblyRequired) report.authoredAssemblies++; else report.singlePrefabs++;
                report.items.Add(Item(candidate, provenanceSource, prefabPath, definitionPath, previousDefinition, true));
                return;
            }
            if (AssetDatabase.LoadMainAssetAtPath(prefabPath) != null || AssetDatabase.LoadMainAssetAtPath(definitionPath) != null ||
                File.Exists(prefabPath) || File.Exists(definitionPath))
                throw new InvalidOperationException("Partial or unrelated owned output already exists. It was preserved for inspection: " + prefabPath);

            GameObject owned = null;
            FurnitureDefinition definition = null;
            try
            {
                owned = new GameObject(id);
                var clone = UnityEngine.Object.Instantiate(source, owned.transform, false);
                clone.name = source.name;
                clone.transform.localPosition = Vector3.zero;
                // Preserve authored orientation, scale, and every child's relative pose; only sample world placement is removed.
                clone.transform.localRotation = source.transform.localRotation;
                clone.transform.localScale = source.transform.localScale;
                foreach (var transform in owned.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(transform.gameObject, 0);
                var renderers = owned.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) throw new InvalidDataException("Source has no renderable geometry.");
                RemapMaterials(renderers);
                Bounds bounds = PlacementController.CalculateLocalBounds(owned.transform, null);
                ValidateBounds(bounds);
                clone.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                bounds = PlacementController.CalculateLocalBounds(owned.transform, null);
                ValidateBounds(bounds);
                if (owned.GetComponentsInChildren<Collider>(true).Length == 0)
                {
                    var collider = owned.AddComponent<BoxCollider>();
                    collider.center = bounds.center;
                    collider.size = Vector3.Max(bounds.size, Vector3.one * 0.001f);
                }
                var savedPrefab = PrefabUtility.SaveAsPrefabAsset(owned, prefabPath);
                if (savedPrefab == null) throw new IOException("Unity did not return the saved prefab: " + prefabPath);
                definition = ScriptableObject.CreateInstance<FurnitureDefinition>();
                definition.Id = id;
                definition.DisplayName = DisplayName(candidate);
                definition.Category = Category(candidate);
                definition.Prefab = savedPrefab;
                definition.Footprint = bounds.size;
                definition.PivotToBase = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                definition.Provenance = "원본: " + provenanceSource + "\n" +
                    "구성: " + (candidate.assemblyRequired ? "저작자 Demo의 완전한 부모-자식 조립을 복제함." : "원본 단일 프리팹을 복제함.") + "\n" +
                    "표시명: " + (string.IsNullOrWhiteSpace(candidate.koreanLabelCandidate)
                        ? "한국어 명칭 미확인; 원본 식별자를 유지함."
                        : "영문 파일 식별자의 번역 후보이며 공식 한국어 유물 명칭이 아님. 숫자는 원본 식별자의 variant 구분값이며 의미는 미확인.") + "\n" +
                    "분류: " + candidate.categoryCandidate + " → " + definition.Category + " (탐색용 UI 분류; 고증 분류 아님).\n" +
                    "배치: 표본 씬의 월드 좌표는 제거함. 실제 운현궁 정답 위치·방향을 주장하지 않음.\n" +
                    "원본 부품: " + string.Join(", ", expectedPaths);
                AssetDatabase.CreateAsset(definition, definitionPath);
                AssetDatabase.SaveAssetIfDirty(definition);
                report.built++;
                if (candidate.assemblyRequired) report.authoredAssemblies++; else report.singlePrefabs++;
                report.items.Add(Item(candidate, provenanceSource, prefabPath, definitionPath, definition, false));
            }
            finally
            {
                if (owned != null) UnityEngine.Object.DestroyImmediate(owned);
                if (definition != null && !AssetDatabase.Contains(definition)) UnityEngine.Object.DestroyImmediate(definition);
            }
        }

        static void ValidateAssemblyParts(Transform group, string[] expectedPaths)
        {
            if (group.childCount != expectedPaths.Length)
                throw new InvalidDataException("Live author assembly child count differs from the inventory.");
            var actual = new List<string>();
            foreach (Transform child in group)
            {
                if (PrefabUtility.GetNearestPrefabInstanceRoot(child.gameObject) != child.gameObject)
                    throw new InvalidDataException("An assembly child is not an explicit prefab instance root: " + child.name);
                actual.Add(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(child.gameObject));
            }
            if (actual.Count != actual.Distinct(StringComparer.Ordinal).Count() ||
                !new HashSet<string>(actual, StringComparer.Ordinal).SetEquals(expectedPaths))
                throw new InvalidDataException("Live assembly parts do not exactly match the inspected source prefab set.");
        }

        static void RemapMaterials(Renderer[] renderers)
        {
            var converted = new Dictionary<Material, Material>();
            foreach (var renderer in renderers)
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; ++i)
                {
                    var source = materials[i];
                    if (source == null) throw new InvalidDataException("Null material slot on source renderer: " + renderer.name);
                    if (!converted.TryGetValue(source, out var target))
                    {
                        target = Unhyeongung.Placement.HeritageMaterialCopies.GetOrCreate(source);
                        if (target == null) throw new InvalidDataException("Material converter returned null for " + source.name);
                        converted.Add(source, target);
                    }
                    materials[i] = target;
                }
                renderer.sharedMaterials = materials;
            }
        }

        static BuiltItem Item(Candidate candidate, string source, string prefabPath, string definitionPath, FurnitureDefinition definition, bool reused)
        {
            return new BuiltItem
            {
                id = candidate.catalogueCandidateId, displayName = definition.DisplayName, category = definition.Category,
                source = source, prefabPath = prefabPath, definitionPath = definitionPath, reused = reused,
                assembled = candidate.assemblyRequired, size = definition.Footprint
            };
        }

        static string DisplayName(Candidate candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate.koreanLabelCandidate)) return "명칭 확인 · " + candidate.catalogueCandidateId;
            string variant = Regex.Match(candidate.catalogueCandidateId, @"\d+$").Value;
            return candidate.koreanLabelCandidate + (variant.Length == 0 ? "" : " " + variant);
        }

        static string Category(Candidate candidate)
        {
            return candidate.categoryCandidate == "가구" || candidate.categoryCandidate == "수납가구" ||
                   candidate.categoryCandidate == "상·탁자" ? "가구" : "소품";
        }

        static string HierarchyPath(Transform transform)
        {
            string path = transform.name;
            for (var parent = transform.parent; parent != null; parent = parent.parent) path = parent.name + "/" + path;
            return path;
        }

        static void ValidateSourcePath(string path, string extension)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith(SourceRoot + "/", StringComparison.Ordinal) ||
                path.Contains("..") || !path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unexpected source asset path: " + path);
        }

        static void ValidateBounds(Bounds bounds)
        {
            Vector3 size = bounds.size;
            if (float.IsNaN(size.x + size.y + size.z) || float.IsInfinity(size.x + size.y + size.z) ||
                size.x <= 0 || size.y <= 0 || size.z <= 0)
                throw new InvalidDataException("Source bounds are empty or invalid; no substitute geometry was generated.");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            if (slash < 0) throw new InvalidOperationException("Invalid owned folder: " + path);
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
