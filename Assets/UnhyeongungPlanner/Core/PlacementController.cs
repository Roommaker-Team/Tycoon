using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Unhyeongung.Placement
{
    public sealed class PlacementController : MonoBehaviour
    {
        public Camera WorldCamera;
        public FurnitureDefinition[] Catalogue = Array.Empty<FurnitureDefinition>();
        public PlacementTarget[] Targets = Array.Empty<PlacementTarget>();
        public Material PreviewMaterial;
        public Material TargetMaterial;
        public LayerMask SurfaceMask = ~0;
        public LayerMask ObstacleMask = ~0;
        [Tooltip("Provisional collision validation; a game-design decision, not a historical rule.")]
        public bool CheckCollisions = true;
        [Range(0, 89)] public float MaximumSurfaceSlope = 35;
        [Min(0.1f)] public float RotationStep = 15;
        public bool ShowTargets = true;
        public Transform FurnitureParent;

        [Header("Placement Sound Effects")]
        public AudioSource PlacementAudioSource;
        public AudioClip SuccessSound;
        public AudioClip FailureSound;

        public FurnitureDefinition SelectedDefinition { get; private set; }
        public FurnitureInstance Preview { get; private set; }
        public List<FurnitureInstance> PlacedInstances = new List<FurnitureInstance>();
        public event Action Changed;
        public Func<FurnitureDefinition, int> AvailableStock { get; set; }
        public Predicate<FurnitureDefinition> RequiresExposedSoil { get; set; }
        public Func<FurnitureDefinition, Vector3, Bounds, string> PlacementError { get; set; }
        public Func<FurnitureDefinition, string> ValidPlacementHint { get; set; }
        public string Status { get; private set; } = "가구를 선택해 배치를 시작하세요.";
        public float Completion { get; private set; }
        public int CompletedTargets { get; private set; }
        public int ApprovedTargetCount { get; private set; }
        public double CompletedWeight { get; private set; }
        public double ApprovedTargetWeight { get; private set; }
        public bool CanPlace { get; private set; }
        public bool HasPlacementSurface => hasSurface;
        GameObject previewArrow;
        public bool IsMovingExisting => Preview != null && movingExisting;

        readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
        readonly Dictionary<Renderer, bool> originalVisibility = new Dictionary<Renderer, bool>();
        readonly Dictionary<Collider, bool> originalColliders = new Dictionary<Collider, bool>();
        readonly Dictionary<Rigidbody, bool> originalKinematic = new Dictionary<Rigidbody, bool>();
        readonly HashSet<PlacementTarget> completed = new HashSet<PlacementTarget>();
        readonly List<GameObject> highlights = new List<GameObject>();
        readonly List<RaycastResult> uiRaycasts = new List<RaycastResult>();
        PointerEventData uiPointer;
        EventSystem uiEventSystem;
        Material runtimePreviewMaterial;
        Vector3 originalPosition;
        Quaternion originalRotation;
        Bounds previewLocalBounds;
        RaycastHit[] surfaceHits = new RaycastHit[16];
        Collider[] obstacles = new Collider[16];
        bool movingExisting;
        bool soilOnly;
        bool hasSurface;
        bool highlightSetting;

        void Start()
        {
            if (WorldCamera == null) WorldCamera = Camera.main;
            highlightSetting = ShowTargets;
            RefreshEvaluation();
        }

        void Update()
        {
            if (highlightSetting != ShowTargets)
            {
                highlightSetting = ShowTargets;
                RebuildHighlights();
            }
            var keyboard = Keyboard.current;
            if (keyboard != null && !IsTypingInUI())
            {
                if (keyboard.escapeKey.wasPressedThisFrame) Cancel();
                if (Preview != null && keyboard.qKey.wasPressedThisFrame) Rotate(-RotationStep);
                if (Preview != null && keyboard.eKey.wasPressedThisFrame) Rotate(RotationStep);
                if (Preview != null && keyboard.deleteKey.wasPressedThisFrame) DeleteSelected();
            }
            var mouse = Mouse.current;
            if (mouse == null || WorldCamera == null) return;
            Vector2 pointerPosition = mouse.position.ReadValue();
            if (PointerOverUI(pointerPosition)) return;
            Ray ray = WorldCamera.ScreenPointToRay(pointerPosition);
            if (Preview != null)
            {
                MovePreviewToSurface(ray);
                if (mouse.leftButton.wasPressedThisFrame) Confirm();
            }
            else if (mouse.leftButton.wasPressedThisFrame)
            {
                var instance = PickPlacedFurniture(ray);
                if (instance != null) BeginMove(instance);
            }
        }

        bool PointerOverUI(Vector2 position)
        {
            var current = EventSystem.current;
            if (current == null) return false;
            if (uiPointer == null || uiEventSystem != current)
            {
                uiEventSystem = current;
                uiPointer = new PointerEventData(current);
            }
            uiPointer.Reset();
            uiPointer.position = position;
            uiRaycasts.Clear();
            current.RaycastAll(uiPointer, uiRaycasts);
            // IsPointerOverGameObject can still describe the previous frame when this Update
            // runs before EventSystem.Update. Query the current click position directly instead.
            foreach (var hit in uiRaycasts)
                if (hit.module is UnityEngine.UI.GraphicRaycaster) return true;
            return false;
        }

        FurnitureInstance PickPlacedFurniture(Ray ray)
        {
            var hits = Physics.RaycastAll(ray, 1000, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            var groups = FindObjectsByType<BuildingVisibility>();
            foreach (var hit in hits)
            {
                bool hiddenBuildingPart = false;
                foreach (var group in groups)
                {
                    if (!group.isActiveAndEnabled) continue;
                    if ((!group.RoofVisible && group.RoofColliders != null &&
                         Array.IndexOf(group.RoofColliders, hit.collider) >= 0) ||
                        (!group.WallsVisible && group.WallColliders != null &&
                         Array.IndexOf(group.WallColliders, hit.collider) >= 0))
                    {
                        hiddenBuildingPart = true;
                        break;
                    }
                }
                // Hiding the roof/walls must permit selection through those visual groups,
                // even when their physical colliders are intentionally retained for placement validation.
                if (hiddenBuildingPart) continue;
                var instance = hit.collider.GetComponentInParent<FurnitureInstance>();
                return instance != null && PlacedInstances.Contains(instance) ? instance : null;
            }
            return null;
        }

        internal static bool IsTypingInUI()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null) return false;
            var tmpInput = selected.GetComponentInParent<TMPro.TMP_InputField>();
            if (tmpInput != null && tmpInput.isFocused) return true;
            var legacyInput = selected.GetComponentInParent<UnityEngine.UI.InputField>();
            return legacyInput != null && legacyInput.isFocused;
        }

        public void SelectFurniture(FurnitureDefinition definition)
        {
            Cancel();
            if (definition == null || definition.Prefab == null)
            {
                SetStatus("이 항목에는 배치할 프리팹이 연결되지 않았습니다.");
                return;
            }
            if (AvailableStock != null && AvailableStock(definition) <= 0)
            {
                SetStatus("B를 눌러 현장 상점에서 구입해 주세요.");
                return;
            }
            SelectedDefinition = definition;
            var root = Instantiate(definition.Prefab, FurnitureParent);
            root.name = definition.DisplayName + " · 배치 중";
            Preview = root.GetComponent<FurnitureInstance>();
            if (Preview == null) Preview = root.AddComponent<FurnitureInstance>();
            Preview.Definition = definition;
            movingExisting = false;
            PreparePreview();
            // A newly selected object exists immediately, but is hidden until a valid surface ray is available.
            SetPreviewVisible(false);
            SetStatus("바닥 위로 마우스를 이동하세요. Q / E 회전 · 클릭 배치 · Esc 취소");
            RebuildHighlights();
            Changed?.Invoke();
        }

        public void BeginMove(FurnitureInstance instance)
        {
            if (instance == null || instance.IsPreview || !PlacedInstances.Contains(instance)) return;
            Cancel();
            Preview = instance;
            SelectedDefinition = instance.Definition;
            originalPosition = instance.transform.position;
            originalRotation = instance.transform.rotation;
            movingExisting = true;
            PreparePreview();
            RefreshEvaluation();
            SetStatus("가구 이동 중 · Q / E 회전 · 클릭 배치 · Esc 원래 위치");
        }

        void PreparePreview()
        {
            Preview.IsPreview = true;
            soilOnly = RequiresExposedSoil?.Invoke(SelectedDefinition) == true;
            hasSurface = false;
            CanPlace = false;
            originalMaterials.Clear();
            originalVisibility.Clear();
            originalColliders.Clear();
            originalKinematic.Clear();
            previewLocalBounds = CalculateLocalBounds(Preview.transform, Preview.Definition);
            foreach (var collider in Preview.GetComponentsInChildren<Collider>(true))
            {
                originalColliders[collider] = collider.enabled;
                collider.enabled = false;
            }
            foreach (var body in Preview.GetComponentsInChildren<Rigidbody>(true))
            {
                originalKinematic[body] = body.isKinematic;
                body.isKinematic = true;
            }
            if (PreviewMaterial != null) runtimePreviewMaterial = new Material(PreviewMaterial);
            foreach (var renderer in Preview.GetComponentsInChildren<Renderer>(true))
            {
                originalMaterials[renderer] = renderer.sharedMaterials;
                originalVisibility[renderer] = renderer.forceRenderingOff;
                if (runtimePreviewMaterial == null) continue;
                var materials = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; ++i) materials[i] = runtimePreviewMaterial;
                renderer.sharedMaterials = materials;
            }
            previewArrow = new GameObject("배치 방향");
            previewArrow.transform.SetParent(Preview.transform, false);
            previewArrow.AddComponent<PlacementDirectionArrow>().Initialize(this, null, Preview, previewLocalBounds);
        }

        public bool MovePreviewToSurface(Ray ray)
        {
            if (Preview == null) return false;
            if (TryFindSurface(ray, out var contact))
            {
                var root = Preview.transform;
                root.position += contact - root.TransformPoint(SelectedDefinition.PivotToBase);
                hasSurface = true;
                SetPreviewVisible(true);
                ValidatePreview();
                return true;
            }
            hasSurface = false;
            CanPlace = false;
            SetPreviewVisible(false);
            SetStatus(soilOnly ? "운현궁 안의 빈 흙바닥을 가리켜 주세요." : "배치 가능한 바닥을 가리켜 주세요.");
            return false;
        }

        bool TryFindSurface(Ray ray, out Vector3 contact)
        {
            contact = default;
            if (soilOnly)
            {
                // A roof, stone step or other object in front of the soil blocks this ray.
                if (!Physics.Raycast(ray, out var first, 1000f, SurfaceMask, QueryTriggerInteraction.Ignore) ||
                    !AcceptsSurface(first)) return false;
                contact = first.point;
                return true;
            }

            int count;
            while ((count = Physics.RaycastNonAlloc(ray, surfaceHits, 1000f, SurfaceMask, QueryTriggerInteraction.Ignore)) == surfaceHits.Length)
                Array.Resize(ref surfaceHits, surfaceHits.Length * 2);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = surfaceHits[i];
                if (hit.distance >= nearest || !AcceptsSurface(hit)) continue;
                nearest = hit.distance;
                contact = hit.point;
            }
            return nearest < float.PositiveInfinity;
        }

        bool AcceptsSurface(RaycastHit hit)
        {
            var surface = hit.collider.GetComponentInParent<PlacementSurface>();
            return surface != null && (soilOnly ? surface.IsSoil : surface.AcceptPlacement) &&
                Vector3.Angle(Vector3.up, hit.normal) <= MaximumSurfaceSlope &&
                hit.collider.GetComponentInParent<FurnitureInstance>() == null;
        }

        internal bool TrySamplePlacement(Ray ray, out Vector3 contact)
        {
            contact = default;
            return Preview != null && TryFindSurface(ray, out contact) && ErrorAt(contact) == null;
        }

        public void Rotate(float degrees)
        {
            if (Preview == null) return;
            Vector3 contact = Preview.transform.TransformPoint(SelectedDefinition.PivotToBase);
            Preview.transform.Rotate(Vector3.up, degrees, Space.World);
            Preview.transform.position += contact - Preview.transform.TransformPoint(SelectedDefinition.PivotToBase);
            if (hasSurface) ValidatePreview();
            Changed?.Invoke();
        }

        void ValidatePreview()
        {
            CanPlace = Preview != null && hasSurface;
            if (!CanPlace) return;
            Physics.SyncTransforms();
            string error = ErrorAt(Preview.transform.TransformPoint(SelectedDefinition.PivotToBase));
            CanPlace = error == null;
            if (runtimePreviewMaterial != null)
            {
                var color = CanPlace ? new Color(0.2f, 0.88f, 0.68f, 0.65f) : new Color(0.95f, 0.3f, 0.26f, 0.65f);
                if (runtimePreviewMaterial.HasProperty("_BaseColor")) runtimePreviewMaterial.SetColor("_BaseColor", color);
                if (runtimePreviewMaterial.HasProperty("_Color")) runtimePreviewMaterial.SetColor("_Color", color);
            }
            SetStatus(error ?? ValidPlacementHint?.Invoke(SelectedDefinition) ?? "클릭하여 배치 · Q / E 회전 · Esc 취소");
        }

        string ErrorAt(Vector3 contact)
        {
            var root = Preview.transform;
            var center = contact + root.TransformVector(previewLocalBounds.center - SelectedDefinition.PivotToBase);
            if (CheckCollisions)
            {
                Vector3 scaled = Vector3.Scale(previewLocalBounds.extents, Abs(root.lossyScale));
                // A small inset avoids numerical contact at a floor or an adjoining object counting as penetration.
                Vector3 halfExtents = Vector3.Max(scaled - Vector3.one * 0.008f, Vector3.one * 0.001f);
                int count;
                while ((count = Physics.OverlapBoxNonAlloc(center, halfExtents, obstacles, root.rotation, ObstacleMask,
                    QueryTriggerInteraction.Ignore)) == obstacles.Length)
                    Array.Resize(ref obstacles, obstacles.Length * 2);
                for (int i = 0; i < count; i++)
                {
                    var other = obstacles[i];
                    if (other.transform.IsChildOf(root)) continue;
                    if (other.GetComponentInParent<PlacementTarget>() != null) continue;
                    var support = other.GetComponentInParent<PlacementSurface>();
                    if (support != null && (!soilOnly || support.IsSoil) &&
                        other.GetComponentInParent<FurnitureInstance>() == null) continue;
                    return "다른 물체와 겹칩니다. 위치를 조정하세요.";
                }
            }
            if (!movingExisting && AvailableStock != null && AvailableStock(SelectedDefinition) <= 0)
                return "배치할 수 있는 재고가 없습니다.";
            if (PlacementError == null) return null;
            var extents = previewLocalBounds.extents;
            var worldExtents = Abs(root.TransformVector(extents.x, 0, 0)) + Abs(root.TransformVector(0, extents.y, 0)) +
                Abs(root.TransformVector(0, 0, extents.z));
            return PlacementError(SelectedDefinition, contact, new Bounds(center, 2f * worldExtents));
        }

        public bool Confirm()
        {
            float previousCompletion = Completion;
            if (Preview == null) return false;
            if (!hasSurface)
            {
                PlayPlacementSound(FailureSound);
                return false;
            }
            ValidatePreview();
            if (!CanPlace)
            {
                PlayPlacementSound(FailureSound);
                return false;
            }
            var committed = Preview;
            RestorePreview();
            RegisterPlaced(committed, previewLocalBounds);
            Preview = null;
            SelectedDefinition = null;
            movingExisting = false;
            hasSurface = false;
            CanPlace = false;
            RefreshEvaluation();
            SetStatus(ApprovedTargetCount == 0
                ? "배치했습니다. 설정된 배치 목표가 아직 없습니다."
                : "배치했습니다. 가중 완성도 " + (Completion * 100f).ToString("0.#") +
                  "% · 맞춘 목표 " + CompletedTargets + " / " + ApprovedTargetCount + "개");
            if (Completion > previousCompletion + 0.0001f)
            {
                PlayPlacementSound(SuccessSound);
            }
            return true;
        }

        internal void RestorePlaced(FurnitureDefinition definition, Vector3 position, Quaternion rotation)
        {
            var root = Instantiate(definition.Prefab, position, rotation, FurnitureParent);
            var item = root.GetComponent<FurnitureInstance>() ?? root.AddComponent<FurnitureInstance>();
            item.Definition = definition;
            RegisterPlaced(item, CalculateLocalBounds(root.transform, definition));
        }

        private void RegisterPlaced(FurnitureInstance item, Bounds bounds)
        {
            item.IsPreview = false;
            item.name = item.Definition.DisplayName;
            if (!PlacedInstances.Contains(item)) PlacedInstances.Add(item);
            if (item.GetComponentsInChildren<Collider>().Length != 0) return;
            var collider = item.gameObject.AddComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = bounds.size;
        }

        void PlayPlacementSound(AudioClip clip)
        {
            if (PlacementAudioSource == null || clip == null) return;
            PlacementAudioSource.PlayOneShot(clip);
        }

        public void Cancel()
        {
            if (Preview != null)
            {
                var oldPreview = Preview;
                RestorePreview();
                if (movingExisting)
                {
                    oldPreview.transform.SetPositionAndRotation(originalPosition, originalRotation);
                    oldPreview.IsPreview = false;
                }
                else
                {
                    // Destroy is deferred until the end of the frame; stop its restored colliders immediately.
                    oldPreview.gameObject.SetActive(false);
                    Destroy(oldPreview.gameObject);
                }
            }
            Preview = null;
            SelectedDefinition = null;
            movingExisting = false;
            hasSurface = false;
            CanPlace = false;
            RefreshEvaluation();
            SetStatus("가구를 선택해 배치를 시작하세요.");
        }

        public void DeleteSelected()
        {
            if (Preview == null) return;
            var removed = Preview;
            RestorePreview();
            PlacedInstances.Remove(removed);
            Preview = null;
            SelectedDefinition = null;
            movingExisting = false;
            hasSurface = false;
            CanPlace = false;
            removed.gameObject.SetActive(false);
            Destroy(removed.gameObject);
            RefreshEvaluation();
            SetStatus("선택한 가구를 제거했습니다.");
        }

        void RestorePreview()
        {
            if (previewArrow != null) { previewArrow.SetActive(false); Destroy(previewArrow); }
            previewArrow = null;
            SetPreviewVisible(true);
            foreach (var item in originalMaterials) if (item.Key != null) item.Key.sharedMaterials = item.Value;
            foreach (var item in originalVisibility) if (item.Key != null) item.Key.forceRenderingOff = item.Value;
            foreach (var item in originalColliders) if (item.Key != null) item.Key.enabled = item.Value;
            foreach (var item in originalKinematic) if (item.Key != null) item.Key.isKinematic = item.Value;
            originalMaterials.Clear();
            originalVisibility.Clear();
            originalColliders.Clear();
            originalKinematic.Clear();
            if (runtimePreviewMaterial != null) Destroy(runtimePreviewMaterial);
            runtimePreviewMaterial = null;
        }

        void SetPreviewVisible(bool visible)
        {
            foreach (var renderer in originalMaterials.Keys) if (renderer != null) renderer.forceRenderingOff = !visible;
        }

        public bool IsCompleted(PlacementTarget target) => completed.Contains(target);

        public void RefreshEvaluation()
        {
            PlacedInstances.RemoveAll(instance => instance == null);
            completed.Clear();
            var validTargets = new List<PlacementTarget>();
            var targetOrder = new Dictionary<PlacementTarget, int>();
            if (Targets != null)
                foreach (var target in Targets)
                    if (target != null && target.IsScorable && !targetOrder.ContainsKey(target))
                    {
                        targetOrder.Add(target, validTargets.Count);
                        validTargets.Add(target);
                    }
            validTargets.Sort((a, b) =>
            {
                int weightOrder = b.Weight.CompareTo(a.Weight);
                return weightOrder != 0 ? weightOrder : targetOrder[a].CompareTo(targetOrder[b]);
            });
            ApprovedTargetCount = validTargets.Count;
            ApprovedTargetWeight = 0;
            CompletedWeight = 0;
            var instances = new List<FurnitureInstance>();
            var uniqueInstances = new HashSet<FurnitureInstance>();
            foreach (var instance in PlacedInstances)
                if (!instance.IsPreview && uniqueInstances.Add(instance)) instances.Add(instance);
            // Matchable target subsets form a transversal matroid. Greedy by descending target
            // weight, accepting only when an augmenting path preserves all earlier targets,
            // therefore finds a maximum-weight feasible set, including overlapping tolerances.
            // Deduplicate graph vertices so repeated list entries cannot multiply one object.
            int[] owner = new int[instances.Count];
            for (int i = 0; i < owner.Length; ++i) owner[i] = -1;
            for (int t = 0; t < validTargets.Count; ++t)
            {
                ApprovedTargetWeight += validTargets[t].Weight;
                if (MatchTarget(t, validTargets, instances, owner, new bool[instances.Count]))
                    completed.Add(validTargets[t]);
            }
            // Sum in the same target order as the denominator. Float weights accumulate in
            // double so even several float.MaxValue weights retain finite totals.
            foreach (var target in validTargets)
                if (completed.Contains(target)) CompletedWeight += target.Weight;
            CompletedTargets = completed.Count;
            Completion = ApprovedTargetWeight == 0 ? 0 : (float)(CompletedWeight / ApprovedTargetWeight);
            RebuildHighlights();
            Changed?.Invoke();
        }

        bool MatchTarget(int targetIndex, List<PlacementTarget> targets, List<FurnitureInstance> instances,
            int[] owner, bool[] seen)
        {
            for (int i = 0; i < instances.Count; ++i)
            {
                if (seen[i] || !targets[targetIndex].Matches(instances[i])) continue;
                seen[i] = true;
                if (owner[i] >= 0 && !MatchTarget(owner[i], targets, instances, owner, seen)) continue;
                owner[i] = targetIndex;
                return true;
            }
            return false;
        }

        void RebuildHighlights()
        {
            foreach (var highlight in highlights)
                if (highlight != null) { highlight.SetActive(false); Destroy(highlight); }
            highlights.Clear();
            if (!ShowTargets || PreviewMaterial == null || Targets == null) return;
            foreach (var target in Targets)
            {
                if (target == null || !target.IsScorable || completed.Contains(target)) continue;
                if (SelectedDefinition != null && target.Furniture != SelectedDefinition) continue;
                if (target.Furniture.Prefab == null) continue;
                var marker = new GameObject("목표 · " + target.Furniture.DisplayName);
                marker.hideFlags = HideFlags.DontSave;
                marker.transform.SetParent(target.transform, false);
                marker.AddComponent<TargetModelHighlight>().Initialize(target.Furniture.Prefab, PreviewMaterial);
                var arrow = new GameObject("목표 방향");
                arrow.transform.SetParent(marker.transform, false);
                arrow.transform.localScale = target.Furniture.Prefab.transform.localScale;
                arrow.AddComponent<PlacementDirectionArrow>().Initialize(this, target, null,
                    CalculateLocalBounds(target.Furniture.Prefab.transform, target.Furniture));
                highlights.Add(marker);
            }
        }
        void SetStatus(string status)
        {
            if (Status == status) return;
            Status = status;
            Changed?.Invoke();
        }

        void OnDestroy()
        {
            foreach (var highlight in highlights) if (highlight != null) Destroy(highlight);
            if (runtimePreviewMaterial != null) Destroy(runtimePreviewMaterial);
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        public static Bounds CalculateLocalBounds(Transform root, FurnitureDefinition definition)
        {
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            bool initialized = false;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Bounds source;
                Matrix4x4 matrix;
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    source = skinned.localBounds;
                    matrix = root.worldToLocalMatrix * renderer.localToWorldMatrix;
                }
                else if (renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
                {
                    source = filter.sharedMesh.bounds;
                    matrix = root.worldToLocalMatrix * renderer.localToWorldMatrix;
                }
                else
                {
                    source = renderer.bounds;
                    matrix = root.worldToLocalMatrix;
                }
                for (int i = 0; i < 8; ++i)
                {
                    Vector3 sign = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                    Vector3 point = matrix.MultiplyPoint3x4(source.center + Vector3.Scale(source.extents, sign));
                    if (!initialized) { bounds = new Bounds(point, Vector3.zero); initialized = true; }
                    else bounds.Encapsulate(point);
                }
            }
            if (!initialized)
            {
                Vector3 size = definition != null ? Vector3.Max(Abs(definition.Footprint), Vector3.one * 0.01f) : Vector3.one;
                Vector3 basePoint = definition != null ? definition.PivotToBase : Vector3.zero;
                bounds = new Bounds(basePoint + Vector3.up * size.y * 0.5f, size);
            }
            return bounds;
        }
    }
}
