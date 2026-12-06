using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Unhyeongung.Placement;

namespace Unhyeongung.Tycoon
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RoomPlannerUI))]
    public sealed partial class TycoonDayController : MonoBehaviour
    {
        public enum DayPhase { BeforeOpening, Open, Closing, AfterClosing }

        [SerializeField] private Vector3 playerStart;
        [SerializeField] private float startYaw = -90f;
        [SerializeField] private BoxCollider gateTarget;
        [SerializeField, Min(1f)] private float openingSeconds = 240f;
        [SerializeField, Min(0.1f)] private float walkSpeed = 3.5f;
        [SerializeField, Min(1f)] private float sprintMultiplier = 1.75f;
        [SerializeField, Range(0.05f, 0.45f)] private float stepHeight = 0.4f;
        [SerializeField, Min(0.1f)] private float jumpHeight = 0.75f;
        [SerializeField, Min(0.01f)] private float lookSensitivity = 0.12f;
        [SerializeField, Min(0.1f)] private float interactionDistance = 3.2f;

        public DayPhase Phase { get; private set; }
        public int Day { get; private set; } = 1;
        public float RemainingOpenSeconds { get; private set; }
        public bool IsInPlacement { get; private set; }
        public bool CanEnterPlacement => (Phase == DayPhase.BeforeOpening || Phase == DayPhase.AfterClosing) &&
            delivery?.IsCarrying != true;

        private const float Gravity = 20f;
        private const float GroundStickSpeed = 2f;
        private const float TerminalFallSpeed = 30f;
        private const float StandingHeight = 1.7f;
        private const float EyeToCrown = .14f;
        private float eyeHeight = StandingHeight - EyeToCrown;
        private TycoonLowPassage iroPassage;
        private RoomPlannerUI planner;
        private PlacementController placement;
        private OrbitCameraController orbit;
        private BuildingVisibility visibility;
        private Camera worldCamera;
        private CharacterController player;
        private FurnitureInstance furnitureToMove;
        private TycoonHud hud;
        private readonly List<TycoonCleaning.GuidanceTarget> guidanceTargets = new List<TycoonCleaning.GuidanceTarget>();
        private float yaw, pitch, verticalSpeed;
        private bool placementTargets, placementRoof, placementWalls;
        private bool skipMouseDelta;

        private void Awake()
        {
            planner = GetComponent<RoomPlannerUI>();
            placement = planner.Controller;
            orbit = planner.Orbit;
            visibility = planner.Visibility;
            worldCamera = placement != null ? placement.WorldCamera : null;
            if (placement == null || orbit == null || visibility == null || worldCamera == null || gateTarget == null ||
                operationConfig == null || courtyardGround == null)
            {
                Debug.LogError("Tycoon needs the planner, camera, gate, courtyard ground and operation configuration.", this);
                enabled = false;
                return;
            }

            iroPassage = TycoonLowPassage.Find();
            ConfigureOperations();
            planner.ShowStageSelectOnStart = false;
            planner.enabled = false;
            placement.enabled = false;
            orbit.enabled = false;
            placementTargets = placement.ShowTargets;
            placementRoof = visibility.RoofVisible;
            placementWalls = visibility.WallsVisible;
            placement.ShowTargets = false;
            visibility.SetRoofVisible(true);
            visibility.SetWallsVisible(true);

            var body = new GameObject("Tycoon Player") { layer = 2 }; // Ignore Raycast
            body.transform.SetParent(transform, false);
            var entrance = new Pose(playerStart, Quaternion.Euler(0f, startYaw, 0f));
            var arrival = street != null ? street.StoneWallArrival(entrance.rotation) : entrance;
            body.transform.position = arrival.position;
            player = body.AddComponent<CharacterController>();
            player.height = StandingHeight;
            player.radius = 0.24f;
            player.center = Vector3.up * (StandingHeight * .5f);
            player.stepOffset = stepHeight;
            player.skinWidth = 0.035f;
            player.minMoveDistance = 0f;
            yaw = arrival.rotation.eulerAngles.y;
            street?.Tick(body.transform.position, 0f, immediate: true);
            ApplyFirstPersonView();
        }

        private void Start()
        {
            hud = new TycoonHud(transform, planner.Font);
            StartOperations();
            SetCursorLocked(true);
            RestorePendingSave();
            RefreshHud();
        }

        private void Update()
        {
            var keys = Keyboard.current;
            if (paused)
            {
                if (keys != null && keys.escapeKey.wasPressedThisFrame) ResumeGame();
                return;
            }
            if (!IsInPlacement && !operationsUI.Visible && keys != null && keys.escapeKey.wasPressedThisFrame)
            {
                PauseGame();
                return;
            }
            if (!operationsUI.ConfirmingClose)
            {
                AdvanceClock(Time.deltaTime);
                TickOperations(Time.deltaTime);
            }
            if (HandleOperationsInput(keys))
            {
                RefreshHud();
                return;
            }
            if (keys != null && keys.tabKey.wasPressedThisFrame)
            {
                if (IsInPlacement) ExitPlacement();
                else TryEnterPlacement();
                RefreshHud();
                return;
            }

            if (IsInPlacement)
            {
                if (keys != null && keys.escapeKey.wasPressedThisFrame) ExitPlacement();
                RefreshHud();
                return;
            }

            var mouse = Mouse.current;
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (mouse != null && mouse.leftButton.wasPressedThisFrame) SetCursorLocked(true);
                RefreshHud();
                return;
            }

            if (keys != null && keys.gKey.wasPressedThisFrame && Phase != DayPhase.Closing)
                cleaning.ToggleBroom();
            MoveAndLook(keys, mouse, Time.deltaTime);
            bool interact = keys != null && keys.eKey.wasPressedThisFrame;
            bool admit = keys != null && keys.fKey.wasPressedThisFrame;
            if (!TryAimedInteraction(interact, admit, out var interaction) && Phase != DayPhase.Closing)
            {
                var forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                interaction = cleaning.NearbyWork(player.transform.position, forward, interact);
            }
            RefreshHud(interaction);
        }

        private bool TryAimedInteraction(bool interact, bool admit, out string interaction)
        {
            interaction = null;
            var ray = new Ray(worldCamera.transform.position, worldCamera.transform.forward);
            bool hitTarget = Physics.Raycast(ray, out var hit, interactionDistance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide);
            // A ray starting inside the gate trigger cannot hit its own collider.
            if (hit.collider == gateTarget || gateTarget.ClosestPoint(ray.origin) == ray.origin)
            {
                if (hitTarget && hit.collider != gateTarget && TryFieldInteraction(hit.collider, interact, out interaction))
                    return true;
                if (admit) AdmitVisitor();
                else if (interact) InteractWithGate();
                interaction = GatePrompt();
                return true;
            }

            const float doorSurfaceTolerance = .01f;
            if (TycoonPalaceDoor.TryFromRay(ray, interactionDistance, out var door, out float distance) &&
                (!hitTarget || distance <= hit.distance + doorSurfaceTolerance))
            {
                interaction = InteractWithDoor(door, interact);
                return true;
            }
            return hitTarget && TryFieldInteraction(hit.collider, interact, out interaction);
        }

        private string InteractWithDoor(TycoonPalaceDoor door, bool interact)
        {
            if (door == tourEntrance && (Phase == DayPhase.Open || Phase == DayPhase.Closing))
                return $"{door.BuildingName} 관람 중 · 출입문 개방";
            if (door.IsOpen && door.IsObstructed)
                return $"{door.BuildingName} 문에서 비켜서면 닫을 수 있습니다.";

            if (interact) door.TrySetOpen(!door.IsOpen);
            return door.IsOpen ? $"E  {door.BuildingName} 문 닫기" : $"E  {door.BuildingName} 문 열기";
        }

        private bool TryFieldInteraction(Collider target, bool interact, out string interaction)
        {
            if (delivery.TryInteract(target, interact, out interaction) ||
                visitors.TryInteract(target, interact, out interaction)) return true;
            if (cleaning.TryInteract(target, interact, out interaction))
            {
                if (interact) interaction = null;
                return true;
            }
            if (CanEnterPlacement && target.GetComponentInParent<FurnitureInstance>() is FurnitureInstance furniture)
            {
                if (interact && TryEnterPlacement()) furnitureToMove = furniture;
                else interaction = "E  가구 이동";
                return true;
            }
            return false;
        }

        private void LateUpdate()
        {
            if (paused) return;
            // Start the preview after the planner's Update, so the interaction key does not rotate it.
            if (IsInPlacement && furnitureToMove != null) placement.BeginMove(furnitureToMove);
            furnitureToMove = null;
            visitors.ApplyPoses();
            staff.ApplyPoses();
            UpdatePlacementGuides();
        }

        private void MoveAndLook(Keyboard keys, Mouse mouse, float deltaTime)
        {
            if (mouse != null && !skipMouseDelta)
            {
                var look = mouse.delta.ReadValue() * lookSensitivity;
                yaw = Mathf.Repeat(yaw + look.x, 360f);
                pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
            }
            skipMouseDelta = false;

            Vector2 move = Vector2.zero;
            if (keys != null)
            {
                move.x = (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1 : 0)
                       - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1 : 0);
                move.y = (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1 : 0)
                       - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1 : 0);
            }
            move = Vector2.ClampMagnitude(move, 1f);
            float speed = keys != null && keys.shiftKey.isPressed ? walkSpeed * sprintMultiplier : walkSpeed;
            Vector3 horizontalVelocity = Quaternion.Euler(0f, yaw, 0f) * new Vector3(move.x, 0f, move.y) * speed;
            MovePlayer(horizontalVelocity, keys != null && keys.spaceKey.wasPressedThisFrame, deltaTime);
            if (player.transform.position.y < playerStart.y - 4f) ReturnToGate();
            ApplyFirstPersonView();
        }

        private void MovePlayer(Vector3 horizontalVelocity, bool jumpPressed, float deltaTime)
        {
            float height = TycoonPalaceDoor.WalkHeightAt(player.transform.position, player.radius, StandingHeight);
            float undercroftHeight = iroPassage.WalkHeightAt(player.transform.position, player.radius, StandingHeight);
            height = Mathf.Min(height, undercroftHeight);
            if (height > player.height)
            {
                // Stand up only after the head has cleared the lintel on either side.
                var head = player.transform.position + Vector3.up * (player.height - player.radius);
                if (Physics.SphereCast(head, player.radius, Vector3.up, out _, height - player.height,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    height = player.height;
            }
            if (!Mathf.Approximately(height, player.height))
            {
                player.height = height;
                player.center = Vector3.up * (height * .5f);
            }
            eyeHeight = Mathf.MoveTowards(eyeHeight, height - EyeToCrown, deltaTime * 3f);
            bool grounded = player.isGrounded && verticalSpeed <= 0f;
            bool jumping = grounded && jumpPressed && undercroftHeight >= StandingHeight;
            // The gallery has a five-centimetre stone sill. A normal stair step would lift
            // the capsule into the low lintel, while disabling steps strands it at the sill.
            float availableStep = undercroftHeight < StandingHeight ? Mathf.Min(stepHeight, .085f) : stepHeight;
            player.stepOffset = grounded && !jumping ? availableStep : 0f;

            if (jumping) verticalSpeed = Mathf.Sqrt(2f * Gravity * jumpHeight);
            else if (grounded) verticalSpeed = -GroundStickSpeed;

            float nextSpeed = Mathf.Max(-TerminalFallSpeed, verticalSpeed - Gravity * deltaTime);
            float rise = (verticalSpeed + nextSpeed) * (0.5f * deltaTime);
            var collisions = player.Move(horizontalVelocity * deltaTime + Vector3.up * rise);
            verticalSpeed = nextSpeed;
            if (((collisions & CollisionFlags.Above) != 0 && verticalSpeed > 0f) ||
                ((collisions & CollisionFlags.Below) != 0 && verticalSpeed < 0f))
                verticalSpeed = 0f;
        }

        private void AdvanceClock(float deltaTime)
        {
            if (Phase != DayPhase.Open) return;
            RemainingOpenSeconds = Mathf.Max(0f, RemainingOpenSeconds - deltaTime);
            if (RemainingOpenSeconds == 0f) BeginClosing();
        }

        private string GatePrompt() => Phase switch
        {
            DayPhase.BeforeOpening => operations.CanOpen(Day) ? "E  정문에서 개장" : operations.MissingBasicsPrompt(),
            DayPhase.Open when staff.HasTicketClerk => $"직원 자동 발권 중 ({operations.TicketPrice:N0}원)   ·   F  직접 발권   ·   E  폐장",
            DayPhase.Open => visitors.CanAdmit ? $"F  입장 처리 ({operations.TicketPrice:N0}원)   ·   E  폐장" : "대기 손님이 도착하면 F로 입장   ·   E  폐장",
            DayPhase.Closing => "관람객이 퇴장 중입니다.",
            DayPhase.AfterClosing when delivery.IsCarrying => "인수 구역에 상자를 먼저 내려놓으세요.",
            _ => "E  퇴근하고 다음 날 시작"
        };

        private void InteractWithGate()
        {
            switch (Phase)
            {
                case DayPhase.BeforeOpening:
                    if (!operations.CanOpen(Day)) return;
                    operations.Open(Day);
                    tourEntranceClosePending = false;
                    tourEntrance?.TrySetOpen(true);
                    visitors.Open(operations.OpeningDemand);
                    staff.StartShift();
                    RemainingOpenSeconds = openingSeconds;
                    Phase = DayPhase.Open;
                    break;
                case DayPhase.Open:
                    operationsUI.ShowCloseConfirmation(Mathf.CeilToInt(RemainingOpenSeconds), visitors.QueueCount);
                    SetCursorLocked(false);
                    break;
                case DayPhase.AfterClosing:
                    if (operations.Report == null || delivery.IsCarrying) return;
                    ++Day;
                    operations.StartNextDay();
                    delivery.StartNextDay();
                    PrepareWeather();
                    Phase = DayPhase.BeforeOpening;
                    ReturnToGate();
                    ApplyFirstPersonView();
                    break;
            }
        }

        public bool TryEnterPlacement()
        {
            if (!isActiveAndEnabled || player == null || !CanEnterPlacement || IsInPlacement) return false;
            IsInPlacement = true;
            placement.ShowTargets = placementTargets;
            placement.RefreshEvaluation();
            visibility.SetRoofVisible(placementRoof);
            visibility.SetWallsVisible(placementWalls);
            orbit.SetView(orbit.FocusPoint, orbit.Distance, orbit.Yaw, orbit.Pitch, saveAsHome: false);
            orbit.enabled = true;
            placement.enabled = true;
            planner.enabled = true;
            SetCursorLocked(false);
            return true;
        }

        public void ExitPlacement()
        {
            if (!IsInPlacement) return;
            IsInPlacement = false;
            planner.SetFullCatalogueOpen(false);
            planner.SetStageSelectOpen(false);
            planner.enabled = false;
            placement.enabled = false;
            orbit.enabled = false;
            placementTargets = placement.ShowTargets;
            placementRoof = visibility.RoofVisible;
            placementWalls = visibility.WallsVisible;
            placement.ShowTargets = false;
            placement.Cancel();
            visibility.SetRoofVisible(true);
            visibility.SetWallsVisible(true);
            ApplyFirstPersonView();
            SetCursorLocked(true);
        }

        private void ReturnToGate()
        {
            player.enabled = false;
            player.transform.position = playerStart;
            player.enabled = true;
            verticalSpeed = 0f;
            yaw = startYaw;
            pitch = 0f;
        }

        private void ApplyFirstPersonView() => worldCamera.transform.SetPositionAndRotation(
            player.transform.position + Vector3.up * eyeHeight, Quaternion.Euler(pitch, yaw, 0f));

        private void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
            skipMouseDelta = locked;
        }

        private void RefreshHud(string interaction = null)
        {
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            bool modal = operationsUI.Visible;
            hud.Show(Day, Phase, Mathf.CeilToInt(RemainingOpenSeconds), IsInPlacement, locked,
                modal, OperationSummary(), delivery.Status(Day), cleaning.MorningBriefing, interaction, cleaning.IsSnowing);

            if (locked && !modal && !IsInPlacement && Phase != DayPhase.Closing)
                cleaning.CollectGuidanceTargets(guidanceTargets);
            else
                guidanceTargets.Clear();
            hud.ShowGuidance(guidanceTargets, player.transform.position, yaw, worldCamera);
        }

        private void OnDisable()
        {
            RestorePauseClock();
            if (player != null) SetCursorLocked(false);
        }
    }
}
