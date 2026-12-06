using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unhyeongung.Placement;
using Object = UnityEngine.Object;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonWinterLandscape
    {
        private static readonly int Amount = Shader.PropertyToID("_Amount");
        private static readonly int Retention = Shader.PropertyToID("_Retention");
        private static readonly int Cutoff = Shader.PropertyToID("_Cutoff");
        private const float DropRadius = 28f;
        private const float AutumnRetentionPerSecond = .0013f;
        private const float LateAutumnRetention = .16f;

        private enum Cover { PalaceWall, PalaceRoof, NeighbourhoodRoof }

        private readonly struct Coat
        {
            public readonly MeshRenderer Source, Overlay;
            public readonly Cover Surface;

            public Coat(MeshRenderer source, MeshRenderer overlay, Cover surface)
            {
                Source = source;
                Overlay = overlay;
                Surface = surface;
            }
        }

        private sealed class Tree
        {
            public readonly MeshRenderer Renderer;
            public readonly Material[] Original, Seasonal;
            public readonly Material Leaves;
            public float Remaining = 1f;
            public float LeafCredit;
            private bool seasonalActive;

            public Tree(MeshRenderer renderer, Material[] original, int leafIndex, Shader shader)
            {
                Renderer = renderer;
                Original = original;
                Seasonal = (Material[])original.Clone();
                var source = original[leafIndex];
                Leaves = new Material(shader)
                {
                    name = source.name + " · 계절 잎",
                    mainTexture = source.mainTexture,
                    mainTextureOffset = source.mainTextureOffset,
                    mainTextureScale = source.mainTextureScale,
                    color = source.color
                };
                Leaves.SetFloat(Cutoff, source.HasProperty(Cutoff) ? source.GetFloat(Cutoff) : .5f);
                Seasonal[leafIndex] = Leaves;
            }

            public void SetRetention(float remaining)
            {
                if (!seasonalActive) Renderer.sharedMaterials = Seasonal;
                seasonalActive = true;
                Remaining = remaining;
                Leaves.SetFloat(Retention, remaining);
            }

            public void Restore()
            {
                if (seasonalActive && Renderer != null) Renderer.sharedMaterials = Original;
                seasonalActive = false;
                Remaining = 1f;
                LeafCredit = 0f;
            }
        }

        private readonly TycoonOperationConfig config;
        private readonly BuildingVisibility visibility;
        private readonly Transform parent, camera;
        private readonly List<Coat> coats = new List<Coat>();
        private readonly List<Tree> trees = new List<Tree>();
        private readonly System.Random random = new System.Random(4419);
        private Material powder;
        private Mesh fallingMesh;
        private ParticleSystem falling;
        private bool treesBound, coatsBound, autumn, snowing;
        private float accumulation, leavesPerSecond;

        [Serializable]
        internal sealed class SavedState
        {
            public float accumulation;
            public SavedTree[] trees;
        }

        [Serializable]
        internal struct SavedTree
        {
            public Vector3 position;
            public float retention, leafCredit;
        }

        internal SavedState CaptureState()
        {
            var saved = new List<SavedTree>();
            if (autumn)
                foreach (var tree in trees)
                    if (tree.Renderer != null) saved.Add(new SavedTree { position = tree.Renderer.transform.position,
                        retention = tree.Remaining, leafCredit = tree.LeafCredit });
            return new SavedState { accumulation = accumulation, trees = saved.ToArray() };
        }

        internal static bool IsValidSave(SavedState saved)
        {
            if (saved == null || saved.trees == null || saved.trees.Length > 10000 ||
                !(saved.accumulation >= 0f && saved.accumulation <= 1f)) return false;
            foreach (var tree in saved.trees)
                if (!TycoonSaveFile.Finite(tree.position) || !(tree.retention >= 0f && tree.retention <= 1f) ||
                    !(tree.leafCredit >= 0f && tree.leafCredit <= 1f)) return false;
            return true;
        }

        internal void RestoreState(SavedState saved)
        {
            accumulation = saved.accumulation;
            if (powder != null) powder.SetFloat(Amount, accumulation);
            SyncCoats();
            if (!autumn) return;
            // Scene traversal order can change between Editor and Player. Match each canopy by its planted position.
            foreach (var source in saved.trees)
            {
                var tree = trees.Find(candidate => candidate.Renderer != null &&
                    (candidate.Renderer.transform.position - source.position).sqrMagnitude < .0001f);
                if (tree == null) continue;
                tree.SetRetention(source.retention);
                tree.LeafCredit = source.leafCredit;
            }
        }

        public TycoonWinterLandscape(TycoonOperationConfig config, BuildingVisibility visibility,
            Transform parent, Transform camera)
        {
            this.config = config;
            this.visibility = visibility;
            this.parent = parent;
            this.camera = camera;
            visibility.Changed += SyncCoats;
        }

        public void StartDay(TycoonDayConditions conditions)
        {
            bool enteringAutumn = conditions.HasFallenLeaves && !autumn;
            autumn = conditions.HasFallenLeaves;
            bool winter = conditions.CurrentSeason == TycoonDayConditions.Season.Winter;
            snowing = winter && conditions.CurrentWeather == TycoonDayConditions.Weather.Snow;
            if (!treesBound && (autumn || winter)) BindScene(bindSnow: false);
            if (!coatsBound && snowing) BindScene(bindSnow: true);
            leavesPerSecond = conditions.CurrentWeather == TycoonDayConditions.Weather.Windy ? 1.5f : .65f;
            if (enteringAutumn)
            {
                foreach (var tree in trees)
                {
                    tree.Restore();
                    tree.LeafCredit = RandomBetween(0f, 1f);
                }
            }
            if (!autumn)
            {
                if (falling != null) falling.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                foreach (var tree in trees)
                {
                    if (winter && tree.Renderer != null) tree.SetRetention(0f);
                    else tree.Restore();
                }
            }

            accumulation = snowing ? .46f : 0f;
            if (powder != null) powder.SetFloat(Amount, accumulation);
            SyncCoats();
        }

        // Notify the street probes once after the snow and foliage finish changing.
        public bool Tick(float delta)
        {
            bool changed = false, stillChanging = false;
            if (snowing && powder != null && accumulation < 1f)
            {
                accumulation = Mathf.MoveTowards(accumulation, 1f, delta * .095f);
                powder.SetFloat(Amount, accumulation);
                changed = true;
                stillChanging = accumulation < 1f;
            }

            if (!autumn) return changed && !stillChanging;
            foreach (var tree in trees)
            {
                if (tree.Renderer == null) continue;
                if (tree.Remaining > LateAutumnRetention)
                {
                    tree.SetRetention(Mathf.MoveTowards(tree.Remaining, LateAutumnRetention, delta * AutumnRetentionPerSecond));
                    changed = true;
                    stillChanging |= tree.Remaining > LateAutumnRetention;
                }
                var distance = tree.Renderer.bounds.center - camera.position;
                distance.y = 0f;
                bool nearby = distance.sqrMagnitude <= DropRadius * DropRadius;
                if (!nearby || config.FallenLeafCover == null) continue;
                tree.LeafCredit += delta * leavesPerSecond;
                int count = Mathf.FloorToInt(tree.LeafCredit);
                tree.LeafCredit -= count;
                if (count > 0) DropLeaves(tree.Renderer.bounds, count);
            }
            return changed && !stillChanging;
        }

        public void Dispose()
        {
            visibility.Changed -= SyncCoats;
            foreach (var coat in coats)
                if (coat.Overlay != null) Object.Destroy(coat.Overlay.gameObject);
            foreach (var tree in trees)
            {
                tree.Restore();
                Object.Destroy(tree.Leaves);
            }
            if (powder != null) Object.Destroy(powder);
            if (falling != null) Object.Destroy(falling.gameObject);
            if (fallingMesh != null) Object.Destroy(fallingMesh);
        }

        private void BindScene(bool bindSnow)
        {
            if (bindSnow) coatsBound = true;
            else treesBound = true;
            if (bindSnow && config.SnowCoatShader != null)
                powder = new Material(config.SnowCoatShader) { name = "지붕과 담장 적설", mainTexture = config.SnowTexture };

            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (renderer.gameObject.scene != parent.gameObject.scene) continue;
                string name = renderer.gameObject.name;
                if (bindSnow)
                {
                    if (powder == null) continue;
                    bool wall = name.StartsWith("Tiled stone wall", StringComparison.Ordinal) ||
                        name.StartsWith("SM_Unhyun_Damjang_", StringComparison.Ordinal) ||
                        name == "Overhanging granite coping";
                    bool roof = name.StartsWith("SM_Unhyun_", StringComparison.Ordinal) &&
                        name.IndexOf("_Roof_", StringComparison.Ordinal) >= 0;
                    if (wall) AddCoat(renderer, Cover.PalaceWall);
                    else if (roof) AddCoat(renderer, Cover.PalaceRoof);
                    else if (name == TycoonStreetGeometry.NeighbourhoodRoofName) AddCoat(renderer, Cover.NeighbourhoodRoof);
                    continue;
                }

                if (config.WinterFoliageShader == null || (name != "AutumnBroadleaf" &&
                    name != TycoonStreetGeometry.StreetCanopyName)) continue;
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; ++i)
                {
                    var material = materials[i];
                    if (material == null || (material.name != "Amber Maple" && material.name != "Crimson Maple" &&
                        material.name != "Golden Shade Tree" && material.name != TycoonStreetGeometry.StreetLeafMaterialName)) continue;
                    trees.Add(new Tree(renderer, materials, i, config.WinterFoliageShader));
                    break;
                }
            }
        }

        private void AddCoat(MeshRenderer source, Cover surface)
        {
            var originalFilter = source.GetComponent<MeshFilter>();
            if (originalFilter == null || originalFilter.sharedMesh == null) return;
            var mesh = originalFilter.sharedMesh;
            var layer = new GameObject("윗면 적설", typeof(MeshFilter), typeof(MeshRenderer));
            layer.layer = source.gameObject.layer;
            layer.transform.SetParent(source.transform, false);
            layer.GetComponent<MeshFilter>().sharedMesh = mesh;
            var overlay = layer.GetComponent<MeshRenderer>();
            var materials = new Material[mesh.subMeshCount];
            for (int i = 0; i < materials.Length; ++i) materials[i] = powder;
            overlay.sharedMaterials = materials;
            overlay.shadowCastingMode = ShadowCastingMode.Off;
            overlay.renderingLayerMask = source.renderingLayerMask;
            overlay.enabled = false;
            coats.Add(new Coat(source, overlay, surface));
        }

        private void SyncCoats()
        {
            foreach (var coat in coats)
                if (coat.Source != null && coat.Overlay != null)
                    coat.Overlay.enabled = snowing && coat.Source.enabled && (coat.Surface switch
                    {
                        Cover.PalaceWall => visibility.WallsVisible,
                        Cover.PalaceRoof => visibility.RoofVisible,
                        _ => true
                    });
        }

        private void DropLeaves(Bounds canopy, int count)
        {
            if (falling == null) CreateLeafEmitter();
            if (!falling.isPlaying) falling.Play();

            for (int i = 0; i < count; ++i)
            {
                float angle = RandomBetween(0f, 2f * Mathf.PI);
                float radius = RandomBetween(.24f, .89f);
                var offset = new Vector3(Mathf.Cos(angle) * canopy.extents.x * radius,
                    canopy.size.y * RandomBetween(.50f, .91f), Mathf.Sin(angle) * canopy.extents.z * radius);
                var emit = new ParticleSystem.EmitParams
                {
                    position = new Vector3(canopy.center.x, canopy.min.y, canopy.center.z) + offset,
                    velocity = new Vector3(RandomBetween(.13f, .49f), RandomBetween(-1.10f, -.74f), RandomBetween(-.31f, .38f)),
                    rotation3D = new Vector3(RandomBetween(0f, 360f), RandomBetween(0f, 360f), RandomBetween(0f, 360f)),
                    startLifetime = RandomBetween(3.7f, 5.5f),
                    startSize = RandomBetween(.12f, .22f)
                };
                falling.Emit(emit, 1);
            }
        }

        private void CreateLeafEmitter()
        {
            var root = new GameObject("가을에 떨어지는 잎", typeof(ParticleSystem));
            root.transform.SetParent(parent, false);
            falling = root.GetComponent<ParticleSystem>();
            falling.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = falling.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 220;
            main.gravityModifierMultiplier = .03f;
            var emission = falling.emission;
            emission.enabled = false;
            var rotation = falling.rotationOverLifetime;
            rotation.enabled = true;
            rotation.separateAxes = true;
            rotation.x = new ParticleSystem.MinMaxCurve(-2.2f, 2.6f);
            rotation.y = new ParticleSystem.MinMaxCurve(-1.7f, 1.8f);
            rotation.z = new ParticleSystem.MinMaxCurve(-2.9f, 3.1f);
            var noise = falling.noise;
            noise.enabled = true;
            noise.strength = .27f;
            noise.frequency = .78f;
            var collision = falling.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.collidesWith = Physics.DefaultRaycastLayers;
            collision.lifetimeLoss = 1f;

            fallingMesh = TycoonLeafPatch.CreateFallingLeaf();
            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = fallingMesh;
            renderer.sharedMaterial = config.FallenLeafCover;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private float RandomBetween(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());
    }
}
