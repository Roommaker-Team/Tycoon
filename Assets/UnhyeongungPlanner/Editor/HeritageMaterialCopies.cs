using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Rendering.Universal;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Unhyeongung.Placement
{
    /// <summary>
    /// Converts only planner-owned copies of Standard material assets. Existing
    /// URP Lit materials pass through without mutation. Embedded materials use
    /// GUID_localFileID filenames to avoid collisions within the same model.
    /// Workflow: CreateRepresentativeCopy -> inspect it in the actual scene ->
    /// ApproveRepresentative(source, visualEvidence) -> GetOrCreate / ConvertAll.
    /// Approvals intentionally expire after a domain reload. Unsupported shaders
    /// and unreviewed shader/surface variants fail before bulk writes begin.
    /// </summary>
    public static class HeritageMaterialCopies
    {
        public const string Destination = "Assets/UnhyeongungPlanner/Materials/Heritage";
        const string TargetShader = "Universal Render Pipeline/Lit";
        const string Physical3DsMaxGraph = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/PhysicalMaterial3DsMax/PhysicalMaterial3DsMax.shadergraph";
        const string ProvenancePrefix = "UnhyeongungPlanner.MaterialCopy.v1:";
        static readonly Dictionary<string, Approval> approvals = new Dictionary<string, Approval>();

        sealed class Approval { public Material Source; public string Hash; public string Evidence; }
        sealed class TextureState { public Texture Texture; public Vector2 Scale; public Vector2 Offset; }
        sealed class Snapshot
        {
            public string Path, Guid, SourceKey, Shader, Hash, SourceJson;
            public int Mode, Queue;
            public bool Instancing, DoubleSided;
            public MaterialGlobalIlluminationFlags GI;
            public readonly Dictionary<string, TextureState> Textures = new Dictionary<string, TextureState>();
            public readonly Dictionary<string, float> Floats = new Dictionary<string, float>();
            public readonly Dictionary<string, Color> Colors = new Dictionary<string, Color>();
            public bool Specular => Shader == "Standard (Specular setup)";
            public string Variant => Shader + "|mode=" + Mode;
            public string CopyPath => Destination + "/" + SourceKey + ".mat";
            public float Value(string name, float fallback = 0f) => Floats.TryGetValue(name, out var value) ? value : fallback;
        }

        static readonly string[] textureProperties = {
            "_MainTex", "_BumpMap", "_MetallicGlossMap", "_SpecGlossMap", "_OcclusionMap",
            "_ParallaxMap", "_EmissionMap", "_DetailMask", "_DetailAlbedoMap", "_DetailNormalMap"
        };
        static readonly string[] floatProperties = {
            "_BumpScale", "_Metallic", "_Glossiness", "_GlossMapScale", "_SmoothnessTextureChannel",
            "_SpecularHighlights", "_GlossyReflections", "_OcclusionStrength", "_Parallax",
            "_Cutoff", "_DetailNormalMapScale", "_UVSec", "_Mode"
        };
        static readonly string[] colorProperties = { "_Color", "_SpecColor", "_EmissionColor" };

        public static Material CreateRepresentativeCopy(Material source)
        {
            return CreateCopy(source, Capture(source));
        }

        /// <summary>Call only after a representative capture has actually been inspected.</summary>
        public static string ApproveRepresentative(Material source, string visualEvidence)
        {
            if (string.IsNullOrWhiteSpace(visualEvidence))
                throw new ArgumentException("Record the inspected scene/capture and observed material appearance.");
            var snapshot = Capture(source);
            var copy = AssetDatabase.LoadAssetAtPath<Material>(snapshot.CopyPath);
            if (copy == null) throw new InvalidOperationException("Create and visually inspect the representative copy first.");
            Verify(snapshot, copy);
            EnsureSourceUnchanged(source, snapshot);
            approvals[snapshot.Variant] = new Approval { Source = source, Hash = snapshot.Hash, Evidence = visualEvidence };
            return "Approved " + snapshot.Variant + " using " + snapshot.Path + ": " + visualEvidence;
        }

        /// <summary>Returns a verified copy; requires prior representative approval for its shader/surface variant.</summary>
        public static Material GetOrCreate(Material source)
        {
            if (IsAlreadyCompatible(source)) return source;
            var snapshot = Capture(source);
            RequireApproval(snapshot);
            return CreateCopy(source, snapshot);
        }

        /// <summary>Preflights the entire selection before writing any bulk copies.</summary>
        public static Dictionary<Material, Material> ConvertAll(Material[] sources)
        {
            if (sources == null) throw new ArgumentNullException(nameof(sources));
            var snapshots = new Dictionary<Material, Snapshot>();
            foreach (var source in sources)
            {
                if (IsAlreadyCompatible(source)) continue;
                var snapshot = Capture(source);
                RequireApproval(snapshot);
                snapshots[source] = snapshot;
            }
            var result = new Dictionary<Material, Material>();
            foreach (var source in sources) if (IsAlreadyCompatible(source)) result[source] = source;
            foreach (var pair in snapshots) result[pair.Key] = CreateCopy(pair.Key, pair.Value);
            return result;
        }

        public static string ValidateCopy(Material source)
        {
            if (IsAlreadyCompatible(source)) return AssetDatabase.GetAssetPath(source) + "; already URP compatible (" + source.shader.name + "), original preserved unchanged";
            var snapshot = Capture(source);
            var copy = AssetDatabase.LoadAssetAtPath<Material>(snapshot.CopyPath);
            if (copy == null) throw new InvalidOperationException("Missing copy: " + snapshot.CopyPath);
            Verify(snapshot, copy);
            EnsureSourceUnchanged(source, snapshot);
            return snapshot.Path + " -> " + snapshot.CopyPath + "; textures, colours, surface and workflow verified";
        }

        static void RequireApproval(Snapshot snapshot)
        {
            if (!approvals.TryGetValue(snapshot.Variant, out var approval) || approval.Source == null)
                throw new InvalidOperationException("Visually validate one representative first: " + snapshot.Variant);
            string sourcePath = AssetDatabase.GetAssetPath(approval.Source);
            if (FileHash(sourcePath) != approval.Hash)
                throw new InvalidOperationException("Representative changed after validation: " + sourcePath);
        }

        static Snapshot Capture(Material source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            string shader = source.shader != null ? source.shader.name : "<missing>";
            if (shader != "Standard" && shader != "Standard (Specular setup)")
                throw new NotSupportedException("Unsupported source shader '" + shader + "' on " + source.name + ". No copy was converted.");
            string path = AssetDatabase.GetAssetPath(source);
            bool standalone = path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase);
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) || (!standalone && !AssetDatabase.IsSubAsset(source)))
                throw new NotSupportedException("Only imported material assets under Assets are supported: " + path);
            if (source.parent != null) throw new NotSupportedException("Material variants require separate review: " + path);
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long localId))
                throw new InvalidOperationException("No persistent source identity: " + path);
            var snapshot = new Snapshot {
                Path = path, Guid = guid, SourceKey = standalone ? guid : guid + "_" + localId, Shader = shader,
                Hash = FileHash(path), SourceJson = EditorJsonUtility.ToJson(source),
                Mode = Mathf.RoundToInt(source.GetFloat("_Mode")), Queue = source.renderQueue,
                Instancing = source.enableInstancing, DoubleSided = source.doubleSidedGI, GI = source.globalIlluminationFlags
            };
            if (snapshot.Mode < 0 || snapshot.Mode > 3) throw new NotSupportedException("Unknown Standard surface mode: " + snapshot.Mode);
            foreach (string property in textureProperties)
                if (source.HasProperty(property)) snapshot.Textures[property] = new TextureState {
                    Texture = source.GetTexture(property), Scale = source.GetTextureScale(property), Offset = source.GetTextureOffset(property)
                };
            foreach (string property in floatProperties)
                if (source.HasProperty(property)) snapshot.Floats[property] = source.GetFloat(property);
            foreach (string property in colorProperties)
                if (source.HasProperty(property)) snapshot.Colors[property] = source.GetColor(property);
            if (snapshot.Value("_UVSec") != 0 && (Texture(snapshot, "_DetailAlbedoMap") != null || Texture(snapshot, "_DetailNormalMap") != null))
                throw new NotSupportedException("Secondary-UV detail textures need a separately reviewed URP shader: " + path);
            return snapshot;
        }

        static Material CreateCopy(Material source, Snapshot snapshot)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(snapshot.CopyPath);
            if (existing != null)
            {
                var importer = AssetImporter.GetAtPath(snapshot.CopyPath);
                if (importer == null || importer.userData != ProvenancePrefix + snapshot.SourceKey)
                    throw new InvalidOperationException("Refusing to overwrite an unowned destination: " + snapshot.CopyPath);
                Verify(snapshot, existing);
                return existing;
            }
            if (File.Exists(snapshot.CopyPath)) throw new InvalidOperationException("Destination is occupied: " + snapshot.CopyPath);
            Shader target = Shader.Find(TargetShader);
            if (target == null) throw new InvalidOperationException("URP Lit shader is unavailable.");
            EnsureFolders(Destination);
            Material copy = new Material(source) { name = source.name + " · Planner URP", shader = target };
            bool created = false;
            try
            {
                // Invoke the specific 3D upgrader, never the ambiguous 2D/3D registry.
                // Convert reads source only; unlike Upgrade it does not trigger global SaveAssets/free-memory work.
                new StandardUpgrader(snapshot.Shader).Convert(source, copy);
                if (snapshot.Specular) StandardUpgrader.UpdateStandardSpecularMaterialKeywords(copy);
                else StandardUpgrader.UpdateStandardMaterialKeywords(copy);

                // Restore base data from the pre-conversion snapshot, never from a renamed shader property.
                RestoreBase(snapshot, copy);
                BaseShaderGUI.SetMaterialKeywords(copy, LitGUI.SetMaterialKeywords, SetDetailKeywords);
                copy.enableInstancing = snapshot.Instancing;
                copy.doubleSidedGI = snapshot.DoubleSided;
                copy.globalIlluminationFlags = snapshot.GI;
                copy.renderQueue = snapshot.Queue;
                Verify(snapshot, copy);
                EnsureSourceUnchanged(source, snapshot);

                AssetDatabase.CreateAsset(copy, snapshot.CopyPath);
                created = true;
                var importer = AssetImporter.GetAtPath(snapshot.CopyPath);
                importer.userData = ProvenancePrefix + snapshot.SourceKey;
                EditorUtility.SetDirty(copy);
                AssetDatabase.SaveAssetIfDirty(copy);
                AssetDatabase.WriteImportSettingsIfDirty(snapshot.CopyPath);
                AssetDatabase.ImportAsset(snapshot.CopyPath, ImportAssetOptions.ForceSynchronousImport);
                Material reloaded = AssetDatabase.LoadAssetAtPath<Material>(snapshot.CopyPath);
                Verify(snapshot, reloaded);
                EnsureSourceUnchanged(source, snapshot);
                return reloaded;
            }
            catch
            {
                if (!created) UnityEngine.Object.DestroyImmediate(copy);
                // A failed generated asset remains available for inspection; no original asset is ever deleted or modified.
                throw;
            }
        }

        static void RestoreBase(Snapshot source, Material copy)
        {
            TextureState main = source.Textures["_MainTex"];
            copy.SetTexture("_BaseMap", main.Texture);
            copy.SetTextureScale("_BaseMap", main.Scale);
            copy.SetTextureOffset("_BaseMap", main.Offset);
            copy.SetColor("_BaseColor", source.Colors["_Color"]);
        }

        static void SetDetailKeywords(Material material)
        {
            bool hasDetail = material.GetTexture("_DetailAlbedoMap") != null || material.GetTexture("_DetailNormalMap") != null;
            bool scaled = material.GetFloat("_DetailAlbedoMapScale") != 1f;
            CoreUtils.SetKeyword(material, "_DETAIL_MULX2", hasDetail && !scaled);
            CoreUtils.SetKeyword(material, "_DETAIL_SCALED", hasDetail && scaled);
        }

        static void Verify(Snapshot source, Material copy)
        {
            if (copy == null || copy.shader == null || copy.shader.name != TargetShader)
                throw new InvalidOperationException("Copy did not persist on the expected URP Lit shader: " + source.Path);
            foreach (var pair in source.Textures)
            {
                string target = pair.Key == "_MainTex" ? "_BaseMap" : pair.Key;
                if (!copy.HasProperty(target)) throw new InvalidOperationException("Texture property lost: " + target);
                if (copy.GetTexture(target) != pair.Value.Texture) throw new InvalidOperationException("Texture reference lost: " + source.Path + " / " + target);
                Vector2 scale = pair.Value.Scale, offset = pair.Value.Offset;
                if (pair.Key == "_DetailAlbedoMap")
                {
                    var main = source.Textures["_MainTex"];
                    scale = new Vector2(main.Scale.x == 0 ? 0 : scale.x / main.Scale.x, main.Scale.y == 0 ? 0 : scale.y / main.Scale.y);
                    offset -= Vector2.Scale(main.Offset, scale);
                }
                if ((copy.GetTextureScale(target) - scale).sqrMagnitude > 0.0000001f ||
                    (copy.GetTextureOffset(target) - offset).sqrMagnitude > 0.0000001f)
                    throw new InvalidOperationException("Texture tiling/offset mismatch: " + source.Path + " / " + target);
            }
            foreach (var pair in source.Colors)
            {
                string target = pair.Key == "_Color" ? "_BaseColor" : pair.Key;
                if (!copy.HasProperty(target) || ((Vector4)copy.GetColor(target) - (Vector4)pair.Value).sqrMagnitude > 0.0000001f)
                    throw new InvalidOperationException("Colour mismatch: " + source.Path + " / " + target);
            }
            foreach (var pair in source.Floats)
            {
                string target = pair.Key;
                if (target == "_Mode" || target == "_UVSec" || target == "_Glossiness" || target == "_GlossMapScale") continue;
                if (target == "_GlossyReflections") target = "_EnvironmentReflections";
                CheckFloat(copy, target, pair.Value, source.Path);
            }
            bool hasGlossMap = Texture(source, source.Specular ? "_SpecGlossMap" : "_MetallicGlossMap") != null;
            CheckFloat(copy, "_Smoothness", source.Value(hasGlossMap ? "_GlossMapScale" : "_Glossiness", 0.5f), source.Path);
            CheckFloat(copy, "_WorkflowMode", source.Specular ? 0 : 1, source.Path);
            CheckFloat(copy, "_Surface", source.Mode >= 2 ? 1 : 0, source.Path);
            CheckFloat(copy, "_AlphaClip", source.Mode == 1 ? 1 : 0, source.Path);
            CheckFloat(copy, "_Blend", source.Mode == 3 ? 1 : 0, source.Path);
            if (copy.IsKeywordEnabled("_SPECULAR_SETUP") != source.Specular)
                throw new InvalidOperationException("Specular workflow keyword mismatch: " + source.Path);
            if (copy.IsKeywordEnabled("_ALPHATEST_ON") != (source.Mode == 1))
                throw new InvalidOperationException("Alpha clipping keyword mismatch: " + source.Path);
            if (copy.enableInstancing != source.Instancing || copy.doubleSidedGI != source.DoubleSided || copy.renderQueue != source.Queue)
                throw new InvalidOperationException("Render-state mismatch: " + source.Path);
        }

        static void CheckFloat(Material material, string name, float expected, string source)
        {
            if (!material.HasProperty(name) || Mathf.Abs(material.GetFloat(name) - expected) > 0.00001f)
                throw new InvalidOperationException("Property mismatch: " + source + " / " + name + " expected " + expected);
        }

        static Texture Texture(Snapshot source, string property) => source.Textures.TryGetValue(property, out var state) ? state.Texture : null;

        static void EnsureSourceUnchanged(Material source, Snapshot snapshot)
        {
            if (FileHash(snapshot.Path) != snapshot.Hash || EditorJsonUtility.ToJson(source) != snapshot.SourceJson)
                throw new InvalidOperationException("Source changed during copy verification: " + snapshot.Path);
        }

        static string FileHash(string path)
        {
            // Embedded model materials share potentially large files; use Unity's
            // imported dependency hash rather than re-reading an FBX per material.
            if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.GetAssetDependencyHash(path).ToString();
            using (var sha = SHA256.Create())
            using (var file = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(file));
        }

        static bool IsAlreadyCompatible(Material source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source.shader == null) return false;
            if (source.shader.name == TargetShader) return true;
            // This is Unity's URP package-owned importer shader, not an arbitrary
            // graph with a similar name. Preserve its physical shading unchanged.
            if (AssetDatabase.GetAssetPath(source.shader) != Physical3DsMaxGraph) return false;
            if (!source.shader.isSupported || source.GetTag("RenderPipeline", false) != "UniversalPipeline")
                throw new NotSupportedException("Official 3Ds Max graph is not supported by the active URP renderer: " + source.name);
            if (!source.HasProperty("_BASE_COLOR_MAP") || source.GetTexture("_BASE_COLOR_MAP") == null)
                throw new NotSupportedException("Official 3Ds Max material has no resolved base-colour texture; inspect its import before using it: " + source.name);
            return true;
        }

        static void EnsureFolders(string path)
        {
            string[] parts = path.Split('/'); string current = parts[0];
            for (int i = 1; i < parts.Length; ++i)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
