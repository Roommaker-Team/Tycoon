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
        private const float RetentionPerSecond = .13f;
        private const float FirstWinterRetention = .31f;

        private readonly struct Coat
        {
            public readonly MeshRenderer Source, Overlay;
            public readonly bool Wall;

            public Coat(MeshRenderer source, MeshRenderer overlay, bool wall)
            {
                Source = source;
                Overlay = overlay;
                Wall = wall;
            }
        }

        private sealed class Tree
        {
            public readonly MeshRenderer Renderer;
            public readonly Material[] Original, Winter;
            public readonly Material Leaves;
            public float Remaining = 1f;
            public float LeafCredit;
            public bool WinterActive;

            public Tree(MeshRenderer renderer, Material[] original, int leafIndex, Shader shader)
            {
                Renderer = renderer;
                Original = original;
                Winter = (Material[])original.Clone();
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
                Winter[leafIndex] = Leaves;
            }

            public void Restore()
            {
                if (WinterActive && Renderer != null) Renderer.sharedMaterials = Original;
                WinterActive = false;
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
        private bool initialized, winter, snowing;
        private float accumulation, targetRetention = 1f;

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
            winter = conditions.CurrentSeason == TycoonDayConditions.Season.Winter;
            snowing = winter && conditions.CurrentWeather == TycoonDayConditions.Weather.Snow;
            if (winter && !initialized) BindScene();

            targetRetention = winter ? snowing ? 0f : FirstWinterRetention : 1f;
            if (!winter)
            {
                foreach (var tree in trees) tree.Restore();
                if (falling != null) falling.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            accumulation = snowing ? .46f : 0f;
            if (powder != null) powder.SetFloat(Amount, accumulation);
            SyncCoats();
        }

        // Notify the street probes once after the snow and foliage finish changing.
        public bool Tick(float delta)
        {
            if (!winter) return false;
            bool changed = false, stillChanging = false;
            if (snowing && powder != null && accumulation < 1f)
            {
                accumulation = Mathf.MoveTowards(accumulation, 1f, delta * .095f);
                powder.SetFloat(Amount, accumulation);
                changed = true;
                stillChanging = accumulation < 1f;
            }

            foreach (var tree in trees)
            {
                if (tree.Renderer == null || tree.Remaining <= targetRetention) continue;
                var distance = tree.Renderer.bounds.center - camera.position;
                distance.y = 0f;
                bool nearby = distance.sqrMagnitude <= DropRadius * DropRadius;
                if (!tree.WinterActive)
                {
                    tree.Renderer.sharedMaterials = tree.Winter;
                    tree.WinterActive = true;
                }

                float old = tree.Remaining;
                tree.Remaining = Mathf.MoveTowards(old, targetRetention, delta * RetentionPerSecond);
                tree.Leaves.SetFloat(Retention, tree.Remaining);
                changed = true;
                stillChanging |= tree.Remaining > targetRetention;
                if (!nearby || config.FallenLeafCover == null) continue;
                tree.LeafCredit += (old - tree.Remaining) * 66f;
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

        private void BindScene()
        {
            initialized = true;
            if (config.SnowCoatShader != null)
                powder = new Material(config.SnowCoatShader) { name = "지붕과 담장 적설", mainTexture = config.SnowTexture };

            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (renderer.gameObject.scene != parent.gameObject.scene) continue;
                string name = renderer.gameObject.name;
                bool wall = name.StartsWith("Tiled stone wall", StringComparison.Ordinal) ||
                    name.StartsWith("SM_Unhyun_Damjang_", StringComparison.Ordinal);
                bool roof = name.StartsWith("SM_Unhyun_", StringComparison.Ordinal) &&
                    name.IndexOf("_Roof_", StringComparison.Ordinal) >= 0;
                if (powder != null && (wall || roof)) AddCoat(renderer, wall);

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

        private void AddCoat(MeshRenderer source, bool wall)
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
            coats.Add(new Coat(source, overlay, wall));
        }

        private void SyncCoats()
        {
            foreach (var coat in coats)
                if (coat.Source != null && coat.Overlay != null)
                    coat.Overlay.enabled = snowing && coat.Source.enabled &&
                        (coat.Wall ? visibility.WallsVisible : visibility.RoofVisible);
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
            var root = new GameObject("겨울에 떨어지는 잎", typeof(ParticleSystem));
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
