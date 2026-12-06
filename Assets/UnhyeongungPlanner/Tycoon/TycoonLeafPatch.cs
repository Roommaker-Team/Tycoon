using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonLeafPatch
    {
        private const int LeafCapacity = 84;
        private const int VerticesPerRow = 3;
        private const float AtlasSize = 1024f;
        public const float SweepStep = .30f;
        public const float WallClearance = .34f;

        // Atlas pixel rows (left, right, y) follow the ochre leaf's outline.
        // GroundCoverRGBA has an opaque background, so the mesh ends inside the photographed edge.
        private static readonly Vector3[] LeafOutline =
        {
            new Vector3(152f, 179f, 128f),
            new Vector3(137f, 209f, 143f),
            new Vector3(78f, 228f, 164f),
            new Vector3(63f, 242f, 194f),
            new Vector3(63f, 250f, 230f),
            new Vector3(56f, 251f, 261f),
            new Vector3(68f, 242f, 292f),
            new Vector3(55f, 250f, 329f),
            new Vector3(59f, 246f, 368f),
            new Vector3(65f, 243f, 401f),
            new Vector3(83f, 235f, 430f),
            new Vector3(73f, 225f, 458f),
            new Vector3(73f, 213f, 490f),
            new Vector3(72f, 198f, 521f),
            new Vector3(90f, 178f, 553f),
            new Vector3(110f, 156f, 573f),
            new Vector3(131f, 138f, 588f)
        };

        private static readonly int VerticesPerLeaf = LeafOutline.Length * VerticesPerRow;

        private readonly struct Leaf
        {
            public readonly Vector3 Ground;
            public readonly Quaternion Rotation;
            public readonly Vector2 Size;
            public readonly float Arrival;

            public Leaf(Vector3 ground, Quaternion rotation, Vector2 size, float arrival)
            {
                Ground = ground;
                Rotation = rotation;
                Size = size;
                Arrival = arrival;
            }
        }

        private readonly Transform root, visual;
        private readonly Vector3 sackPoint;
        private readonly Material sackMaterial;
        private TycoonLeafSack sack;
        private readonly MeshFilter filter;
        private readonly MeshRenderer renderer;
        private readonly Mesh mound;
        private readonly Material moundMaterial;
        private readonly int moundThreshold;
        private Mesh cover;
        private Leaf[] leaves = new Leaf[LeafCapacity];
        private Vector3[] vertices = new Vector3[LeafCapacity * VerticesPerLeaf];
        private Vector3[] normals = new Vector3[LeafCapacity * VerticesPerLeaf];
        private Vector3 strokeEnd;
        private int collectedLeaves;
        private bool wasSwept;
        private readonly int patternSeed;
        private readonly Vector3 patternOrigin;

        [System.Serializable]
        internal sealed class SavedState
        {
            public Vector3 point, wallPoint, wallNormal, patternOrigin;
            public int patternSeed, collected, sources;
            public bool atWall, wasSwept;
            public float coverage;
        }

        public BoxCollider Target { get; }
        public Vector3 Point { get; private set; }
        public Vector3 GuidanceAnchor
        {
            get
            {
                if (renderer.enabled)
                {
                    var bounds = renderer.bounds;
                    if (bounds.size.sqrMagnitude > 0f) return bounds.center;
                }
                return sack != null && sack.Root.gameObject.activeSelf ? sack.Root.position : root.position;
            }
        }
        public Vector3 WallPoint { get; }
        public Vector3 WallNormal { get; }
        public bool AtWall { get; private set; }
        public bool IsMound => cover == null;
        public bool IsWorking { get; private set; }
        public float Coverage { get; private set; } = .18f;
        public int LeafCount => AtWall ? collectedLeaves : Mathf.CeilToInt(Coverage * LeafCapacity);
        public int SourceCount { get; private set; } = 1;
        public bool CanGrow => !IsWorking && !wasSwept && Coverage < 1f;

        public TycoonLeafPatch(Transform parent, Vector3 point, Vector3 wallPoint, Vector3 wallNormal, Material foliage,
            Mesh mound, Material moundMaterial, int moundThreshold, Material sackMaterial, SavedState saved = null)
        {
            Point = point;
            WallPoint = wallPoint;
            WallNormal = wallNormal;
            this.mound = mound;
            this.moundMaterial = moundMaterial;
            this.moundThreshold = moundThreshold;
            this.sackMaterial = sackMaterial;
            sackPoint = wallNormal * .68f;
            root = new GameObject("바닥에 쌓이는 낙엽").transform;
            root.SetParent(parent, false);
            Target = root.gameObject.AddComponent<BoxCollider>();
            Target.isTrigger = true;

            visual = new GameObject("낙엽 표면").transform;
            visual.SetParent(root, false);
            cover = new Mesh { name = "흩어진 낙엽 메시" };
            cover.MarkDynamic();
            filter = visual.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = cover;
            renderer = visual.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = foliage;
            patternSeed = saved?.patternSeed ?? Random.Range(1, int.MaxValue);
            patternOrigin = saved?.patternOrigin ?? point;
            var previousRandom = Random.state;
            try
            {
                Random.InitState(patternSeed);
                BuildCover(patternOrigin);
            }
            finally { Random.state = previousRandom; }
            if (saved != null)
            {
                Coverage = saved.coverage;
                SourceCount = saved.sources;
                AtWall = saved.atWall;
                wasSwept = saved.wasSwept;
                collectedLeaves = saved.collected;
            }
            if (AtWall)
            {
                root.name = "담장에 모인 낙엽";
                UpdateWallVisual();
            }
            else Restore();
        }

        internal SavedState CaptureState() => new SavedState
        {
            point = Point, wallPoint = WallPoint, wallNormal = WallNormal, patternOrigin = patternOrigin,
            patternSeed = patternSeed, collected = collectedLeaves, sources = SourceCount,
            atWall = AtWall, wasSwept = wasSwept, coverage = Coverage
        };

        internal static bool IsValidSave(SavedState data) => data != null &&
            TycoonSaveFile.Finite(data.point) && TycoonSaveFile.Finite(data.wallPoint) &&
            TycoonSaveFile.Finite(data.wallNormal) && data.wallNormal.sqrMagnitude > .9f && data.wallNormal.sqrMagnitude < 1.1f &&
            TycoonSaveFile.Finite(data.patternOrigin) && data.sources > 0 && data.sources <= 10000 &&
            data.coverage >= 0f && data.coverage <= 1f &&
            (data.atWall ? data.wasSwept && data.collected > 0 && data.collected <= data.sources * LeafCapacity :
                data.collected == 0 && data.sources == 1);

        public void Grow(float amount)
        {
            Coverage = Mathf.Clamp01(Coverage + amount);
            DrawCover(0f);
            UpdateTarget();
        }

        public void ShowWork(float progress)
        {
            if (!IsWorking)
            {
                IsWorking = true;
                var target = new Vector3(WallPoint.x, Point.y, WallPoint.z);
                strokeEnd = AtWall ? Point : Vector3.MoveTowards(Point, target, SweepStep);
                if (!AtWall && TryGround(strokeEnd, out var floor)) strokeEnd.y = floor.point.y;
                if (AtWall)
                {
                    sack ??= new TycoonLeafSack(root, sackPoint, WallNormal, sackMaterial);
                    sack.Root.gameObject.SetActive(true);
                }
            }

            float movement = Mathf.SmoothStep(0f, 1f, progress);
            root.position = Vector3.Lerp(Point, strokeEnd, movement);
            if (AtWall)
            {
                float fill = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .74f, progress));
                sack.SetFill(LeafCount, fill);
                RefreshVisual(fill);
            }
            else RefreshVisual(movement);
        }

        public bool FinishWork()
        {
            if (AtWall) return true;
            Point = strokeEnd;
            wasSwept = true;
            if (Mathf.Abs(Point.x - WallPoint.x) < .001f && Mathf.Abs(Point.z - WallPoint.z) < .001f)
            {
                collectedLeaves = LeafCount;
                AtWall = true;
                root.name = "담장에 모인 낙엽";
            }
            Restore();
            return false;
        }

        public void Merge(TycoonLeafPatch arriving)
        {
            collectedLeaves += arriving.LeafCount;
            SourceCount += arriving.SourceCount;
            Coverage = Mathf.Clamp01((float)collectedLeaves / LeafCapacity);
            UpdateWallVisual();
        }

        public void UpdateWallVisual()
        {
            if (!AtWall) return;
            if (collectedLeaves >= moundThreshold && !IsMound)
            {
                Object.Destroy(cover);
                cover = null;
                leaves = null;
                vertices = normals = null;
                filter.sharedMesh = mound;
                renderer.sharedMaterial = moundMaterial;
                visual.rotation = Quaternion.LookRotation(WallNormal);
                root.name = "담장 낙엽 더미";
            }
            Restore();
        }

        public void Restore()
        {
            IsWorking = false;
            root.position = Point;
            if (sack != null) sack.Root.gameObject.SetActive(false);
            RefreshVisual(0f);
            UpdateTarget();
        }

        public void Destroy()
        {
            Target.enabled = false;
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
            if (cover != null) Object.Destroy(cover);
            sack?.Dispose();
        }

        private void RefreshVisual(float progress)
        {
            renderer.enabled = !AtWall || progress < 1f;
            if (!IsMound)
            {
                if (renderer.enabled) DrawCover(progress);
                return;
            }
            float size = Mathf.Clamp(Mathf.Sqrt((float)collectedLeaves / moundThreshold), 1f, 1.7f);
            float shrink = 1f - .98f * progress;
            visual.localPosition = Vector3.Lerp(Vector3.zero, sackPoint - WallNormal * .20f + Vector3.up * .07f, progress);
            visual.localScale = new Vector3(.43f * size, .18f * size, Mathf.Min(.22f * size, .28f)) * shrink;
        }

        private void BuildCover(Vector3 origin)
        {
            var uv = new Vector2[vertices.Length];
            int indicesPerLeaf = (LeafOutline.Length - 1) * 12;
            var triangles = new int[LeafCapacity * indicesPerLeaf];
            for (int i = 0; i < leaves.Length; ++i)
            {
                var offset = Random.insideUnitCircle * .71f;
                var ground = new Vector3(offset.x, 0f, offset.y * .77f);
                var normal = Vector3.up;
                if (TryGround(origin + ground, out var hit))
                {
                    ground = hit.point - origin;
                    normal = hit.normal;
                }

                var rotation = Quaternion.FromToRotation(Vector3.up, normal) *
                    Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(0f, 360f), Random.Range(-9f, 9f));
                float length = Random.Range(.080f, .164f);
                leaves[i] = new Leaf(ground, rotation, new Vector2(length * Random.Range(.48f, .70f), length),
                    (float)i / LeafCapacity);

                int vertex = i * VerticesPerLeaf;
                int face = i * indicesPerLeaf;
                for (int row = 0; row < LeafOutline.Length; ++row)
                {
                    var outline = LeafOutline[row];
                    int first = vertex + row * VerticesPerRow;
                    for (int column = 0; column < VerticesPerRow; ++column)
                    {
                        float x = Mathf.Lerp(outline.x, outline.y, column * .5f);
                        uv[first + column] = new Vector2(x / AtlasSize, 1f - outline.z / AtlasSize);
                    }
                    if (row == LeafOutline.Length - 1) continue;
                    for (int panel = 0; panel < 2; ++panel)
                    {
                        int corner = first + panel;
                        triangles[face++] = corner;
                        triangles[face++] = corner + 1;
                        triangles[face++] = corner + VerticesPerRow;
                        triangles[face++] = corner + 1;
                        triangles[face++] = corner + 1 + VerticesPerRow;
                        triangles[face++] = corner + VerticesPerRow;
                    }
                }
            }
            cover.SetVertices(vertices);
            cover.SetUVs(0, uv);
            cover.SetTriangles(triangles, 0);
        }

        public static bool TryGround(Vector3 point, out RaycastHit hit) =>
            Physics.Raycast(point + Vector3.up * .32f, Vector3.down, out hit, .57f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            Mathf.Abs(hit.point.y - point.y) < .18f && hit.normal.y > .76f;

        private void DrawCover(float progress)
        {
            float distanceToWall = Vector3.Dot(root.position - WallPoint, WallNormal);
            float crowding = 1f - Mathf.Clamp01(distanceToWall / .64f);
            var tangent = Vector3.Cross(Vector3.up, WallNormal);
            for (int i = 0; i < leaves.Length; ++i)
            {
                var leaf = leaves[i];
                float visibility = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(leaf.Arrival, leaf.Arrival + .045f, Coverage));
                var center = leaf.Ground;
                float depth = Vector3.Dot(center, WallNormal);
                center -= WallNormal * depth;
                center += WallNormal * Mathf.Clamp(depth * (1f - .80f * crowding), -distanceToWall - .22f, .75f);
                if (AtWall)
                    center -= tangent * (Vector3.Dot(center, tangent) * .45f);
                center.y += .018f + Mathf.Sin(progress * Mathf.PI) * (AtWall ? .18f : .044f);
                if (AtWall)
                {
                    center = Vector3.Lerp(center, sackPoint - WallNormal * .20f + Vector3.up * .08f, progress);
                    visibility *= 1f - Mathf.InverseLerp(.78f, 1f, progress);
                }
                WriteLeaf(i, center, leaf.Rotation, leaf.Size * visibility);
            }
            cover.SetVertices(vertices);
            cover.SetNormals(normals);
            cover.RecalculateBounds();
        }

        private void WriteLeaf(int index, Vector3 center, Quaternion rotation, Vector2 size)
        {
            if (size == Vector2.zero) center = Vector3.zero;
            var right = rotation * Vector3.right * size.x;
            var along = rotation * Vector3.forward * size.y;
            var up = rotation * Vector3.up;
            int first = index * VerticesPerLeaf;
            for (int row = 0; row < LeafOutline.Length; ++row)
            {
                var outline = LeafOutline[row];
                var basePoint = center + along * ((358f - outline.z) / 460f);
                var left = basePoint + right * ((outline.x - 132f) / 246f);
                var rightEdge = basePoint + right * ((outline.y - 132f) / 246f);
                var ridge = up * ((outline.y - outline.x) / 246f * size.x * .12f);
                int vertex = first + row * VerticesPerRow;
                vertices[vertex] = left;
                vertices[vertex + 1] = (left + rightEdge) * .5f + ridge;
                vertices[vertex + 2] = rightEdge;
                normals[vertex] = normals[vertex + 1] = normals[vertex + 2] = up;
            }
        }

        private void UpdateTarget()
        {
            Bounds bounds = IsMound ? renderer.bounds : cover.bounds;
            if (IsMound) bounds.center -= root.position;
            Target.center = new Vector3(bounds.center.x, .07f, bounds.center.z);
            Target.size = new Vector3(Mathf.Max(.36f, bounds.size.x), IsMound ? .34f : .15f,
                Mathf.Max(.36f, bounds.size.z));
        }

        public static Mesh CreateMound()
        {
            const int sides = 20;
            const int rings = 3;
            var vertices = new Vector3[sides * rings + 1];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[sides * (rings * 2 - 1) * 3];
            int face = 0;
            for (int ring = 0; ring < rings; ++ring)
            {
                float radius = 1f - ring * .31f;
                for (int i = 0; i < sides; ++i)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    float uneven = Mathf.Sin(angle * 3f + ring) * .10f + Mathf.Cos(angle * 5f - ring) * .06f;
                    float x = Mathf.Cos(angle) * radius * (1f + uneven);
                    float z = Mathf.Sin(angle) * radius * (1f + uneven);
                    float y = ring == 0 ? .008f : Mathf.Sin(ring * .56f) + uneven;
                    int vertex = ring * sides + i;
                    vertices[vertex] = new Vector3(x, y, z);
                    uv[vertex] = new Vector2(.5f + x * .44f, .5f + z * .44f);
                    int next = ring * sides + (i + 1) % sides;
                    if (ring == rings - 1)
                    {
                        triangles[face++] = vertex;
                        triangles[face++] = vertices.Length - 1;
                        triangles[face++] = next;
                        continue;
                    }
                    triangles[face++] = vertex;
                    triangles[face++] = vertex + sides;
                    triangles[face++] = next;
                    triangles[face++] = next;
                    triangles[face++] = vertex + sides;
                    triangles[face++] = next + sides;
                }
            }
            vertices[vertices.Length - 1] = new Vector3(-.06f, 1f, .04f);
            uv[uv.Length - 1] = new Vector2(.47f, .52f);
            var mesh = new Mesh { name = "낙엽 봉우리" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        public static Mesh CreateFallingLeaf()
        {
            var vertices = new Vector3[VerticesPerLeaf];
            var uv = new Vector2[VerticesPerLeaf];
            var triangles = new int[(LeafOutline.Length - 1) * 12];
            int index = 0;
            for (int row = 0; row < LeafOutline.Length; ++row)
            {
                var outline = LeafOutline[row];
                for (int col = 0; col < VerticesPerRow; ++col)
                {
                    int vertex = row * VerticesPerRow + col;
                    float x = Mathf.Lerp(outline.x, outline.y, col * .5f);
                    vertices[vertex] = new Vector3((x - 132f) / 460f, (358f - outline.z) / 460f,
                        col == 1 ? .028f : 0f);
                    uv[vertex] = new Vector2(x / AtlasSize, 1f - outline.z / AtlasSize);
                    if (row == LeafOutline.Length - 1 || col == VerticesPerRow - 1) continue;
                    triangles[index++] = vertex;
                    triangles[index++] = vertex + VerticesPerRow;
                    triangles[index++] = vertex + 1;
                    triangles[index++] = vertex + 1;
                    triangles[index++] = vertex + VerticesPerRow;
                    triangles[index++] = vertex + VerticesPerRow + 1;
                }
            }

            var mesh = new Mesh { name = "바람에 떨어지는 낙엽" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
