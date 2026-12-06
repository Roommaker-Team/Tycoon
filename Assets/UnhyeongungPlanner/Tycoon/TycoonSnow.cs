using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Unhyeongung.Tycoon.TycoonFieldProps;
using Object = UnityEngine.Object;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonSnow
    {
        private const float ClearSeconds = .95f;
        private const float RegrowthSeconds = 16f;
        private const float GrowthSeconds = 34f;
        private const float NearbyReach = 1.55f;

        private sealed class Section
        {
            public readonly BoxCollider Target;
            public readonly Transform Surface;
            public readonly Vector2 Size;
            public float Cover, Regrowth;

            public Section(Transform parent, TycoonOperationConfig.SnowSection setup, Vector3 ground,
                Mesh mesh, Material material)
            {
                Size = setup.Size;
                var root = new GameObject(setup.Label).transform;
                root.SetParent(parent, false);
                root.position = ground;
                Target = root.gameObject.AddComponent<BoxCollider>();
                Target.isTrigger = true;

                var snow = new GameObject("쌓인 눈", typeof(MeshFilter), typeof(MeshRenderer));
                Surface = snow.transform;
                Surface.SetParent(root, false);
                snow.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = snow.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                SetCover(0f);
            }

            public void SetCover(float cover)
            {
                Cover = cover;
                Target.gameObject.SetActive(cover > 0f);
                if (cover <= 0f) return;
                float footprint = Mathf.Lerp(.26f, 1f, Mathf.Sqrt(cover));
                float width = Size.x * footprint;
                float length = Size.y * footprint;
                Surface.localPosition = Vector3.zero;
                Surface.localScale = new Vector3(width, Mathf.Lerp(.45f, 1f, cover), length);
                Target.center = Vector3.up * .065f;
                Target.size = new Vector3(width, .16f, length);
            }

            public void ShowClearing(float progress, float side)
            {
                float width = Size.x * Mathf.Lerp(.26f, 1f, Mathf.Sqrt(Cover));
                var scale = Surface.localScale;
                scale.x = width * Mathf.Lerp(1f, .12f, progress);
                scale.y = Mathf.Lerp(.45f, 1f, Cover) * Mathf.Lerp(1f, .27f, progress);
                Surface.localScale = scale;
                Surface.localPosition = Vector3.right * (side * width * .49f * progress);
            }
        }

        private readonly TycoonOperationConfig config;
        private readonly Transform parent, camera;
        private readonly Func<bool> canAddTask;
        private readonly List<Section> sections = new List<Section>();
        private Mesh surfaceMesh;
        private Material snowMaterial, toolWood, toolMetal, flakeMaterial;
        private Texture2D flakeTexture;
        private ParticleSystem flakes;
        private Transform shovel;
        private Section clearing;
        private float workTime, pushSide, roofTimer;

        public bool IsSnowing { get; private set; }
        public bool IsWorking => clearing != null;
        public int PendingCount { get; private set; }

        [Serializable]
        internal sealed class SavedState
        {
            public bool snowing;
            public SavedSection[] sections;
            public int clearingIndex = -1;
            public float workTime, pushSide;
        }

        [Serializable]
        internal sealed class SavedSection
        {
            public string label;
            public Vector3 ground;
            public float cover, regrowth;
        }

        internal SavedState CaptureState()
        {
            var saved = new SavedState { snowing = IsSnowing, sections = IsSnowing ? new SavedSection[sections.Count] :
                Array.Empty<SavedSection>(), clearingIndex = -1 };
            if (!IsSnowing) return saved;
            for (int i = 0; i < sections.Count; ++i)
            {
                var section = sections[i];
                saved.sections[i] = new SavedSection { label = section.Target.name, ground = section.Target.transform.position,
                    cover = section.Cover, regrowth = section.Regrowth };
                if (section != clearing) continue;
                saved.clearingIndex = i;
                saved.workTime = workTime;
                saved.pushSide = pushSide;
            }
            return saved;
        }

        internal static bool IsValidSave(SavedState saved)
        {
            if (saved == null || saved.sections == null || saved.sections.Length > 1024 ||
                !saved.snowing && saved.sections.Length != 0 ||
                saved.clearingIndex < -1 || saved.clearingIndex >= saved.sections.Length ||
                !(saved.workTime >= 0f && saved.workTime < ClearSeconds) ||
                (saved.clearingIndex >= 0 && Mathf.Abs(saved.pushSide) != 1f)) return false;
            var names = new HashSet<string>();
            foreach (var section in saved.sections)
                if (section == null || string.IsNullOrEmpty(section.label) || !names.Add(section.label) ||
                    !TycoonSaveFile.Finite(section.ground) || !(section.cover >= 0f && section.cover <= 1f) ||
                    !(section.regrowth >= 0f && section.regrowth <= RegrowthSeconds)) return false;
            return saved.clearingIndex < 0 || saved.sections[saved.clearingIndex].cover > 0f;
        }

        internal void RestoreState(SavedState saved)
        {
            Cancel();
            IsSnowing = saved.snowing;
            PendingCount = 0;
            if (IsSnowing && surfaceMesh == null) CreateVisuals();
            foreach (var section in sections) section.SetCover(0f);
            for (int i = 0; i < saved.sections.Length; ++i)
            {
                var source = saved.sections[i];
                var section = sections.Find(value => value.Target.name == source.label);
                if (section == null)
                {
                    int index = Array.FindIndex(config.SnowSections, value => value.Label == source.label);
                    if (index < 0) throw new InvalidOperationException("Unknown saved snow section " + source.label);
                    section = new Section(parent, config.SnowSections[index], source.ground, surfaceMesh, snowMaterial);
                    sections.Add(section);
                }
                section.Target.transform.position = source.ground;
                section.SetCover(source.cover);
                section.Regrowth = source.regrowth;
                if (source.cover > 0f) PendingCount++;
                if (i == saved.clearingIndex) clearing = section;
            }
            if (clearing == null) return;
            workTime = saved.workTime;
            pushSide = saved.pushSide;
            shovel ??= CreateShovel();
            shovel.gameObject.SetActive(true);
            TickPlayerWork(0f, true, float.PositiveInfinity);
        }

        public TycoonSnow(TycoonOperationConfig config, Transform parent, Transform camera, Func<bool> canAddTask)
        {
            this.config = config;
            this.parent = parent;
            this.camera = camera;
            this.canAddTask = canAddTask;
        }

        public void StartDay(bool snowing)
        {
            Cancel();
            IsSnowing = snowing && config.SnowSections.Length > 0;
            PendingCount = 0;
            if (IsSnowing && surfaceMesh == null) CreateVisuals();
            foreach (var section in sections) section.SetCover(0f);
            roofTimer = 0f;
            if (!IsSnowing)
            {
                if (flakes != null) flakes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }

            foreach (var section in sections)
            {
                section.Regrowth = 0f;
                if (!canAddTask()) continue;
                section.SetCover(.82f);
                PendingCount++;
            }
        }

        public void Tick(float delta, bool open)
        {
            if (!IsSnowing) return;
            TickFlakes(delta);
            if (!open) return;
            foreach (var section in sections)
            {
                if (section == clearing) continue;
                if (section.Cover > 0f)
                {
                    if (section.Cover < 1f) section.SetCover(Mathf.Min(1f, section.Cover + delta / GrowthSeconds));
                    continue;
                }

                section.Regrowth = Mathf.Max(0f, section.Regrowth - delta);
                if (section.Regrowth > 0f || !canAddTask()) continue;
                section.SetCover(.14f);
                PendingCount++;
            }
        }

        internal void AppendGuidanceTargets(List<TycoonCleaning.GuidanceTarget> targets)
        {
            if (PendingCount == 0) return;
            var meshCenter = surfaceMesh.bounds.center;
            foreach (var section in sections)
                if (section.Cover > 0f && section.Target.enabled && section.Target.gameObject.activeInHierarchy)
                    targets.Add(new TycoonCleaning.GuidanceTarget(section.Target, section.Target.transform.position,
                        "쌓인 눈", section.Surface.TransformPoint(meshCenter)));
        }

        public bool TryInteract(Collider target, bool use, out string label)
        {
            if (IsSnowing)
                foreach (var section in sections)
                    if (section.Cover > 0f && section.Target == target)
                    {
                        label = Interact(section, use);
                        return true;
                    }
            label = null;
            return false;
        }

        public string FindNearby(Vector3 feet, Vector3 forward, bool use)
        {
            if (!IsSnowing) return null;
            if (clearing != null) return "통행로 눈을 치우는 중";
            Section nearest = null;
            float distance = NearbyReach * NearbyReach;
            foreach (var section in sections)
            {
                if (section.Cover <= 0f || Mathf.Abs(section.Target.transform.position.y - feet.y) > .40f) continue;
                var ground = section.Target.bounds.ClosestPoint(feet);
                ground.y = feet.y;
                var offset = ground - feet;
                float sqr = offset.sqrMagnitude;
                if (sqr >= distance || Vector3.Dot(offset, forward) < 0f ||
                    Physics.Linecast(feet + Vector3.up * .27f, ground + Vector3.up * .27f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                nearest = section;
                distance = sqr;
            }
            return nearest == null ? null : Interact(nearest, use);
        }

        public void TickPlayerWork(float delta, bool allow, float reach)
        {
            if (clearing == null) return;
            if (!allow || clearing.Target.bounds.SqrDistance(camera.position) > reach * reach)
            {
                Cancel();
                return;
            }

            workTime += delta;
            float progress = Mathf.Clamp01(workTime / ClearSeconds);
            float push = Mathf.SmoothStep(0f, 1f, progress);
            clearing.ShowClearing(push, pushSide);
            shovel.localPosition = new Vector3(.41f - .26f * push, -.15f, .96f + .21f * push);
            shovel.localRotation = Quaternion.Euler(-16f - 18f * Mathf.Sin(progress * Mathf.PI), 0f, -20f + push * 33f);
            if (progress < 1f) return;
            clearing.SetCover(0f);
            clearing.Regrowth = RegrowthSeconds;
            PendingCount--;
            clearing = null;
            shovel.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            Cancel();
            foreach (var section in sections) Object.Destroy(section.Target.gameObject);
            if (shovel != null) Object.Destroy(shovel.gameObject);
            if (flakes != null) Object.Destroy(flakes.gameObject);
            if (surfaceMesh != null) Object.Destroy(surfaceMesh);
            if (snowMaterial != null) Object.Destroy(snowMaterial);
            if (toolWood != null) Object.Destroy(toolWood);
            if (toolMetal != null) Object.Destroy(toolMetal);
            if (flakeMaterial != null) Object.Destroy(flakeMaterial);
            if (flakeTexture != null) Object.Destroy(flakeTexture);
        }

        private string Interact(Section section, bool use)
        {
            if (clearing != null) return "통행로 눈을 치우는 중";
            if (!use) return $"E  {section.Target.name} 눈 치우기";
            clearing = section;
            workTime = 0f;
            pushSide = camera.position.x <= section.Target.transform.position.x ? 1f : -1f;
            if (shovel == null) shovel = CreateShovel();
            shovel.gameObject.SetActive(true);
            TickPlayerWork(0f, true, float.PositiveInfinity);
            return "통행로 눈을 치우는 중";
        }

        private void Cancel()
        {
            if (clearing == null) return;
            clearing.SetCover(clearing.Cover);
            clearing = null;
            if (shovel != null) shovel.gameObject.SetActive(false);
        }

        private void CreateVisuals()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            snowMaterial = new Material(shader)
            {
                name = "통행로에 쌓인 눈",
                mainTexture = config.SnowTexture,
                color = new Color(.92f, .96f, 1f)
            };
            snowMaterial.SetFloat("_Smoothness", .14f);
            surfaceMesh = CreateSurface();
            foreach (var setup in config.SnowSections)
                if (setup.Size.x > 0f && setup.Size.y > 0f && TycoonLeafPatch.TryGround(setup.Center, out var floor))
                    sections.Add(new Section(parent, setup, floor.point, surfaceMesh, snowMaterial));
            flakes = CreateFlakes();
        }

        private static Mesh CreateSurface()
        {
            const int columns = 18;
            const int rows = 26;
            var vertices = new List<Vector3>((columns + 1) * (rows + 1));
            var uv = new List<Vector2>(vertices.Capacity);
            var triangles = new List<int>(columns * rows * 6);
            for (int row = 0; row <= rows; ++row)
            for (int column = 0; column <= columns; ++column)
            {
                float u = (float)column / columns;
                float v = (float)row / rows;
                float across = Mathf.Sin(u * Mathf.PI);
                float along = Mathf.Sin(v * Mathf.PI);
                float edge = Mathf.Sin(v * 16f) * .045f + Mathf.Sin(v * 32f) * .017f;
                float x = (u - .5f) * (.48f + .51f * Mathf.Pow(Mathf.Max(0f, along), .31f) + edge);
                x += Mathf.Sin(v * 11f) * .023f;
                float z = (v - .5f) * (.91f + across * .09f) + Mathf.Sin(u * 15f) * .012f * (1f - along);
                float y = .007f + Mathf.Max(0f, across * along) * (.033f + Mathf.Sin(u * 13f + v * 19f) * .009f);
                int index = vertices.Count;
                vertices.Add(new Vector3(x, y, z));
                uv.Add(new Vector2(u, v));
                if (row == rows || column == columns) continue;
                int next = index + columns + 1;
                triangles.Add(index);
                triangles.Add(next);
                triangles.Add(index + 1);
                triangles.Add(index + 1);
                triangles.Add(next);
                triangles.Add(next + 1);
            }

            // Small outlying clumps keep the edge from reading as a solid cutout.
            var random = new System.Random(204);
            const int clumps = 24;
            const int sides = 8;
            for (int i = 0; i < clumps; ++i)
            {
                float angle = (i + (float)random.NextDouble()) * Mathf.PI * 2f / clumps;
                float distance = .45f + (float)random.NextDouble() * .049f;
                float radius = .010f + (float)random.NextDouble() * .021f;
                var center = new Vector3(Mathf.Cos(angle) * distance, .014f, Mathf.Sin(angle) * distance);
                int hub = vertices.Count;
                vertices.Add(center);
                uv.Add(new Vector2(center.x + .5f, center.z + .5f));
                for (int j = 0; j < sides; ++j)
                {
                    float point = j * Mathf.PI * 2f / sides;
                    float span = radius * (.73f + (float)random.NextDouble() * .33f);
                    var edge = new Vector3(center.x + Mathf.Cos(point) * span, .004f, center.z + Mathf.Sin(point) * span);
                    vertices.Add(edge);
                    uv.Add(new Vector2(edge.x + .5f, edge.z + .5f));
                    triangles.Add(hub);
                    triangles.Add(hub + 1 + (j + 1) % sides);
                    triangles.Add(hub + 1 + j);
                }
            }

            var mesh = new Mesh { name = "불규칙한 적설 표면" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private Transform CreateShovel()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            toolWood = new Material(shader) { color = new Color(.61f, .47f, .30f) };
            toolMetal = new Material(shader) { color = new Color(.36f, .43f, .48f) };
            toolMetal.SetFloat("_Smoothness", .33f);
            var tool = new GameObject("제설 삽").transform;
            tool.SetParent(camera, false);
            AddPiece(tool, PrimitiveType.Cylinder, toolWood, Vector3.up * .08f, new Vector3(.034f, .37f, .034f));
            AddPiece(tool, PrimitiveType.Cube, toolMetal, Vector3.down * .356f, new Vector3(.28f, .18f, .030f));
            AddPiece(tool, PrimitiveType.Cube, toolMetal, new Vector3(0f, -.443f, -.019f), new Vector3(.29f, .024f, .068f));
            for (int side = -1; side <= 1; side += 2)
                AddPiece(tool, PrimitiveType.Cube, toolMetal, new Vector3(side * .132f, -.362f, -.012f),
                    new Vector3(.024f, .165f, .050f));
            return tool;
        }

        private void TickFlakes(float delta)
        {
            flakes.transform.position = camera.position + Vector3.up * 3.2f;
            roofTimer -= delta;
            if (roofTimer > 0f) return;
            roofTimer = .25f;
            bool covered = Physics.Raycast(camera.position, Vector3.up, 6f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            if (covered && flakes.isEmitting) flakes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            else if (!covered && !flakes.isEmitting) flakes.Play();
        }

        private ParticleSystem CreateFlakes()
        {
            var particles = new GameObject("겨울 눈발", typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            particles.transform.SetParent(parent, false);
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.4f, 5f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(.021f, .048f);
            main.maxParticles = 180;
            var emission = particles.emission;
            emission.rateOverTime = 34f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(10f, 1.1f, 10f);
            var drift = particles.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = new ParticleSystem.MinMaxCurve(.18f, .40f);
            drift.y = new ParticleSystem.MinMaxCurve(-1.32f, -.83f);
            drift.z = new ParticleSystem.MinMaxCurve(-.12f, .31f);

            const int resolution = 16;
            flakeTexture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
            var pixels = new Color32[resolution * resolution];
            for (int y = 0; y < resolution; ++y)
            for (int x = 0; x < resolution; ++x)
            {
                var offset = new Vector2(x + .5f, y + .5f) / resolution - Vector2.one * .5f;
                byte alpha = (byte)(Mathf.Clamp01((.50f - offset.magnitude) * 4f) * 234);
                pixels[y * resolution + x] = new Color32(243, 248, 255, alpha);
            }
            flakeTexture.SetPixels32(pixels);
            flakeTexture.Apply(false, true);
            flakeMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = flakeTexture };
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = flakeMaterial;
            return particles;
        }
    }
}
