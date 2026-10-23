#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace Unhyeongung.Placement
{
    /// <summary>
    /// Play-mode input verification for the disposable InteractionVerification scene only.
    /// Adds a synthetic mouse and sends real queued Input System events over real frames.
    /// Does not invoke Button.onClick, camera controls, or placement APIs as substitutes for the tested gestures.
    /// Attach at runtime, call Begin(), and poll Finished / Result. Remove this component after inspection.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlannerInputVerification : MonoBehaviour
    {
        public RoomPlannerUI UI;
        public string Result = "NOT STARTED";
        public bool Finished;
        public bool InputSettingsRestored;
        public List<string> Checks = new List<string>();

        Mouse syntheticMouse;
        Mouse originalMouse;
        InputSettings originalInputSettings;
        InputSettings.BackgroundBehavior originalBackgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode originalEditorInputBehavior;
        InputSettings.ScrollDeltaBehavior originalScrollDeltaBehavior;
        bool capturedInputSettings;
        GameObject originalSelectedObject;
        PlacementController controller;
        BuildingVisibility visibility;
        OrbitCameraController orbit;
        readonly HashSet<FurnitureInstance> initialInstances = new HashSet<FurnitureInstance>();
        bool originalRoofVisible;
        bool originalWallsVisible;
        bool capturedState;
        bool started;
        bool cleaned;
        bool failed;
        Vector2 pointerPosition;
        Vector3 homePosition;
        Quaternion homeRotation;
        Vector3 homeCentre;
        float homeDistance;
        int firstFrame;

        public void Begin()
        {
            if (started) return;
            started = true;
            Finished = false;
            InputSettingsRestored = false;
            Checks.Clear();
            if (!Application.isPlaying || SceneManager.GetActiveScene().name != "InteractionVerification")
            {
                Result = "REFUSED: Run only in Play mode in the synthetic InteractionVerification scene.";
                Finished = true;
                return;
            }
            Result = "RUNNING: Waiting for UI layout and input processing.";
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            // Flatten nested iterators so an exception in a click/drag helper is recorded and cleanup still runs.
            var steps = new Stack<IEnumerator>();
            steps.Push(TestSteps());
            try
            {
                while (steps.Count > 0)
                {
                    object yielded = null;
                    bool hasNext = false;
                    Exception error = null;
                    try
                    {
                        hasNext = steps.Peek().MoveNext();
                        if (hasNext) yielded = steps.Peek().Current;
                    }
                    catch (Exception exception) { error = exception; }
                    if (error != null)
                    {
                        failed = true;
                        Checks.Add("FAIL: " + error.GetType().Name + ": " + error.Message);
                        break;
                    }
                    if (!hasNext)
                    {
                        (steps.Pop() as IDisposable)?.Dispose();
                        continue;
                    }
                    if (yielded is IEnumerator nested) steps.Push(nested);
                    else yield return yielded;
                }
            }
            finally
            {
                while (steps.Count > 0) (steps.Pop() as IDisposable)?.Dispose();
                Cleanup();
                Result = (failed ? "FAILED" : "PASSED") + "\n" + string.Join("\n", Checks);
                Finished = true;
            }
        }

        IEnumerator TestSteps()
        {
            firstFrame = Time.frameCount;
            yield return null;
            yield return null;
            if (UI == null) UI = FindAnyObjectByType<RoomPlannerUI>();
            Require(UI != null, "RoomPlannerUI exists");
            controller = UI.Controller;
            visibility = UI.Visibility;
            orbit = UI.Orbit;
            Require(controller != null && controller.isActiveAndEnabled && controller.WorldCamera != null,
                "Placement controller and its world camera are active");
            Require(visibility != null && visibility.isActiveAndEnabled && orbit != null && orbit.isActiveAndEnabled,
                "Visibility and orbit services are active");
            Require(EventSystem.current != null && EventSystem.current.isActiveAndEnabled,
                "An active EventSystem is available");
            Require(controller.Preview == null, "Fixture starts without an unfinished placement");
            foreach (var instance in controller.PlacedInstances) if (instance != null) initialInstances.Add(instance);
            originalRoofVisible = visibility.RoofVisible;
            originalWallsVisible = visibility.WallsVisible;
            capturedState = true;
            originalSelectedObject = EventSystem.current.currentSelectedGameObject;
            originalMouse = Mouse.current;
            // An unfocused Game view otherwise routes Mouse events to Editor updates or disables
            // the device. Do not swap settings: InputManager destroys the prior default temporary
            // settings object when it has HideAndDontSave. Change these values in memory only,
            // then explicitly restore and verify the same instance in Cleanup. Never save it.
            originalInputSettings = InputSystem.settings;
            originalBackgroundBehavior = originalInputSettings.backgroundBehavior;
            originalEditorInputBehavior = originalInputSettings.editorInputBehaviorInPlayMode;
            originalScrollDeltaBehavior = originalInputSettings.scrollDeltaBehavior;
            capturedInputSettings = true;
            originalInputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            originalInputSettings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            originalInputSettings.scrollDeltaBehavior = InputSettings.ScrollDeltaBehavior.UniformAcrossAllPlatforms;
            syntheticMouse = InputSystem.AddDevice<Mouse>("PlannerInputVerificationMouse");
            syntheticMouse.MakeCurrent();
            Canvas.ForceUpdateCanvases();
            yield return null;

            var resetButton = FindButton("시점 초기화");
            yield return ClickButton(resetButton);
            homePosition = orbit.transform.position;
            homeRotation = orbit.transform.rotation;
            homeCentre = orbit.Centre;
            homeDistance = orbit.Distance;

            var roofButton = FindButton("지붕 표시");
            bool roofBefore = visibility.RoofVisible;
            bool wallBefore = visibility.WallsVisible;
            yield return ClickButton(roofButton);
            Require(visibility.RoofVisible != roofBefore && visibility.WallsVisible == wallBefore,
                "Actual roof button click toggles roof independently of walls");
            Require(RenderersMatch(visibility.RoofRenderers, visibility.RoofVisible),
                "Roof button changes the fixture's renderer visibility");

            var wallButton = FindButton("벽 표시");
            roofBefore = visibility.RoofVisible;
            wallBefore = visibility.WallsVisible;
            yield return ClickButton(wallButton);
            Require(visibility.WallsVisible != wallBefore && visibility.RoofVisible == roofBefore,
                "Actual wall button click toggles walls independently of roof");
            Require(RenderersMatch(visibility.WallRenderers, visibility.WallsVisible),
                "Wall button changes the fixture's renderer visibility");
            // Hide the roof via the actual button before placing; the floor ray still uses the real controller.
            if (visibility.RoofVisible) yield return ClickButton(roofButton);

            int originalCount = controller.PlacedInstances.Count;
            var card = FindButton("FurnitureCard");
            yield return ClickButton(card);
            Require(controller.Preview != null && controller.SelectedDefinition != null,
                "Actual catalogue card click creates a furniture preview");
            Require(controller.PlacedInstances.Count == originalCount,
                "Catalogue UI click does not accidentally commit an instance");

            bool validFloor = false;
            var candidatePoints = new[]
            {
                new Vector3(-2, 0.02f, -2), new Vector3(0, 0.02f, -2),
                new Vector3(2, 0.02f, -2), new Vector3(-2, 0.02f, 0),
                new Vector3(0, 0.02f, 0), new Vector3(2, 0.02f, 0),
                new Vector3(-3, 0.02f, -2.5f), new Vector3(3, 0.02f, -2.5f)
            };
            foreach (var candidate in candidatePoints)
            {
                Vector3 projected = controller.WorldCamera.WorldToScreenPoint(candidate);
                if (projected.z <= 0 || !InsideScreen(projected) || HasUIAt(projected)) continue;
                SendMouse(projected);
                yield return null;
                yield return null;
                yield return null;
                if (controller.Preview != null && controller.CanPlace)
                {
                    validFloor = true;
                    break;
                }
            }
            Require(validFloor, "Mouse movement over an unobstructed visible floor makes the preview placeable");
            Vector3 previewPosition = controller.Preview.transform.position;
            yield return ClickAt(pointerPosition);
            Require(controller.Preview == null && controller.PlacedInstances.Count == originalCount + 1,
                "Actual world click commits exactly one furniture instance");
            FurnitureInstance placed = null;
            foreach (var instance in controller.PlacedInstances)
                if (instance != null && !initialInstances.Contains(instance)) { placed = instance; break; }
            Require(placed != null && Vector3.Distance(placed.transform.position, previewPosition) < 0.02f,
                "Committed furniture stays at the mouse preview position");

            // Stay in the central world region, outside every UI raycast target.
            Vector2 gesturePoint = FindWorldScreenPoint();
            SendMouse(gesturePoint);
            yield return null;
            yield return null;
            Quaternion rotationBefore = orbit.transform.rotation;
            float yawBefore = orbit.Yaw;
            yield return Drag(MouseButton.Right, new Vector2(18, -8), 4);
            Require(Quaternion.Angle(rotationBefore, orbit.transform.rotation) > 0.1f &&
                    Mathf.Abs(Mathf.DeltaAngle(yawBefore, orbit.Yaw)) > 0.1f,
                "Queued right-button drag rotates the real camera across frames");

            Require(OrbitCameraController.NormalizeScrollSteps(1f,
                    InputSettings.ScrollDeltaBehavior.UniformAcrossAllPlatforms, RuntimePlatform.WindowsPlayer) == 1f &&
                    OrbitCameraController.NormalizeScrollSteps(120f,
                    InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange, RuntimePlatform.WindowsPlayer) == 1f &&
                    OrbitCameraController.NormalizeScrollSteps(-120f,
                    InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange, RuntimePlatform.WindowsEditor) == -1f &&
                    OrbitCameraController.NormalizeScrollSteps(1f,
                    InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange, RuntimePlatform.OSXPlayer) == 1f &&
                    OrbitCameraController.NormalizeScrollSteps(1f,
                    InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange, RuntimePlatform.LinuxPlayer) == 1f,
                "Wheel units match uniform input and native Windows/macOS/Linux ranges");
            float tinySteps = OrbitCameraController.NormalizeScrollSteps(0.01f,
                InputSettings.ScrollDeltaBehavior.UniformAcrossAllPlatforms, RuntimePlatform.WindowsEditor);
            float tinyDistance = OrbitCameraController.ApplyZoom(10f, tinySteps, 0.18f, new Vector2(1f, 120f));
            Require(tinySteps == 0.01f && tinyDistance < 10f && tinyDistance > 9.98f,
                "Fractional wheel input remains smooth and is not rounded to a full notch");
            Require(OrbitCameraController.ApplyZoom(10f, 1000f, 0.18f, new Vector2(1f, 120f)) == 1f &&
                    OrbitCameraController.ApplyZoom(10f, -1000f, 0.18f, new Vector2(1f, 120f)) == 120f &&
                    OrbitCameraController.ApplyZoom(10f, 0f, 0.18f, new Vector2(1f, 120f)) == 10f,
                "Zoom respects both distance limits and ignores zero wheel movement");

            float distanceBefore = orbit.Distance;
            float expectedRatio = 1f - Mathf.Exp(-orbit.ZoomSensitivity);
            Require(expectedRatio > 0.05f && expectedRatio < 0.5f &&
                    distanceBefore * (1f - expectedRatio) > Mathf.Max(0.1f, orbit.DistanceLimits.x) + 0.001f,
                "One wheel notch has useful sensitivity and remains clear of the distance clamp");
            Vector3 positionBefore = orbit.transform.position;
            syntheticMouse.MakeCurrent();
            InputSystem.QueueDeltaStateEvent(syntheticMouse.scroll, new Vector2(0, 1));
            yield return null;
            yield return null;
            yield return null;
            float actualRatio = 1f - orbit.Distance / distanceBefore;
            Require(Mathf.Abs(actualRatio - expectedRatio) < 0.002f && actualRatio > 0.05f && actualRatio < 0.5f &&
                    Vector3.Distance(positionBefore, orbit.transform.position) > 0.001f,
                "One normalized wheel notch changes real camera distance by 1 - exp(-ZoomSensitivity) (actual " +
                actualRatio.ToString("P2") + ", expected " + expectedRatio.ToString("P2") + ")");

            Vector3 centreBefore = orbit.Centre;
            positionBefore = orbit.transform.position;
            yield return Drag(MouseButton.Middle, new Vector2(13, 7), 4);
            Require(Vector3.Distance(centreBefore, orbit.Centre) > 0.001f &&
                    Vector3.Distance(positionBefore, orbit.transform.position) > 0.001f,
                "Queued middle-button drag pans the real camera centre and transform");

            yield return ClickButton(resetButton);
            Require(Vector3.Distance(homePosition, orbit.transform.position) < 0.002f &&
                    Quaternion.Angle(homeRotation, orbit.transform.rotation) < 0.02f &&
                    Vector3.Distance(homeCentre, orbit.Centre) < 0.002f &&
                    Mathf.Abs(homeDistance - orbit.Distance) < 0.002f,
                "Actual reset button restores the home position, rotation, centre, and distance");
            Require(Time.frameCount > firstFrame + 20,
                "Tests ran across advancing game frames (" + (Time.frameCount - firstFrame) + " frames)");
        }

        IEnumerator ClickButton(UnityEngine.UI.Button button)
        {
            Require(button != null && button.isActiveAndEnabled && button.interactable,
                "Input target is an active, interactable button: " + (button != null ? button.name : "missing"));
            Canvas.ForceUpdateCanvases();
            var rect = button.GetComponent<RectTransform>();
            Vector2 position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            Require(InsideScreen(position), "Button is inside the rendered viewport: " + button.name);
            var hit = FirstUIAt(position);
            Require(hit != null && (hit.transform == button.transform || hit.transform.IsChildOf(button.transform)),
                "Button centre is not blocked by another UI element: " + button.name);
            yield return ClickAt(position);
        }

        IEnumerator ClickAt(Vector2 position)
        {
            SendMouse(position);
            yield return null;
            yield return null;
            SendMouse(position, MouseButton.Left);
            yield return null;
            yield return null;
            SendMouse(position);
            yield return null;
            yield return null;
        }

        IEnumerator Drag(MouseButton button, Vector2 delta, int frames)
        {
            SendMouse(pointerPosition, button);
            yield return null;
            yield return null;
            for (int i = 0; i < frames; ++i)
            {
                syntheticMouse.MakeCurrent();
                InputSystem.QueueDeltaStateEvent(syntheticMouse.delta, delta);
                yield return null;
            }
            yield return null;
            SendMouse(pointerPosition);
            yield return null;
            yield return null;
        }

        void SendMouse(Vector2 position, MouseButton? button = null)
        {
            pointerPosition = position;
            syntheticMouse.MakeCurrent();
            var state = new MouseState { position = position };
            if (button.HasValue) state = state.WithButton(button.Value);
            InputSystem.QueueStateEvent(syntheticMouse, state);
        }

        UnityEngine.UI.Button FindButton(string name)
        {
            foreach (var button in UI.GetComponentsInChildren<UnityEngine.UI.Button>())
                if (button.name == name && button.gameObject.activeInHierarchy) return button;
            throw new InvalidOperationException("UI button not found: " + name);
        }

        Vector2 FindWorldScreenPoint()
        {
            foreach (var ratio in new[] { new Vector2(0.5f, 0.5f), new Vector2(0.55f, 0.45f), new Vector2(0.6f, 0.55f) })
            {
                var point = new Vector2(Screen.width * ratio.x, Screen.height * ratio.y);
                if (!HasUIAt(point)) return point;
            }
            throw new InvalidOperationException("No central world screen region is free of UI.");
        }

        static bool InsideScreen(Vector2 point) => point.x >= 0 && point.y >= 0 && point.x < Screen.width && point.y < Screen.height;
        static bool HasUIAt(Vector2 point) => FirstUIAt(point) != null;

        static GameObject FirstUIAt(Vector2 point)
        {
            if (EventSystem.current == null) return null;
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
            foreach (var hit in hits)
                if (hit.module is UnityEngine.UI.GraphicRaycaster) return hit.gameObject;
            return null;
        }

        static bool RenderersMatch(Renderer[] renderers, bool expected)
        {
            if (renderers == null || renderers.Length == 0) return false;
            foreach (var renderer in renderers) if (renderer != null && renderer.enabled != expected) return false;
            return true;
        }

        void Require(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
            Checks.Add("PASS: " + description);
            Result = "RUNNING\n" + string.Join("\n", Checks);
        }

        void Cleanup()
        {
            if (cleaned) return;
            cleaned = true;
            try
            {
                if (capturedState && controller != null)
                {
                    controller.Cancel();
                    var added = new List<FurnitureInstance>(controller.PlacedInstances);
                    foreach (var instance in added)
                    {
                        if (instance == null || initialInstances.Contains(instance)) continue;
                        controller.BeginMove(instance);
                        controller.DeleteSelected();
                    }
                }
                if (capturedState && visibility != null)
                {
                    visibility.SetRoofVisible(originalRoofVisible);
                    visibility.SetWallsVisible(originalWallsVisible);
                }
                if (capturedState && orbit != null) orbit.ResetView();
                if (capturedState && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(originalSelectedObject);
            }
            catch (Exception exception)
            {
                failed = true;
                Checks.Add("FAIL: Fixture cleanup: " + exception.Message);
            }
            finally
            {
                TryCleanup(() =>
                {
                    if (syntheticMouse != null && syntheticMouse.added) InputSystem.RemoveDevice(syntheticMouse);
                }, "Synthetic mouse removal");
                syntheticMouse = null;
                TryCleanup(() =>
                {
                    if (!capturedInputSettings) return;
                    if (originalInputSettings == null)
                        throw new InvalidOperationException("The original input settings instance was destroyed during verification.");
                    originalInputSettings.backgroundBehavior = originalBackgroundBehavior;
                    originalInputSettings.editorInputBehaviorInPlayMode = originalEditorInputBehavior;
                    originalInputSettings.scrollDeltaBehavior = originalScrollDeltaBehavior;
                    InputSettingsRestored = InputSystem.settings == originalInputSettings &&
                        InputSystem.settings.backgroundBehavior == originalBackgroundBehavior &&
                        InputSystem.settings.editorInputBehaviorInPlayMode == originalEditorInputBehavior &&
                        InputSystem.settings.scrollDeltaBehavior == originalScrollDeltaBehavior;
                    Require(InputSettingsRestored,
                        "Original input settings instance, focus routing and scroll units restored (" +
                        originalBackgroundBehavior + ", " + originalEditorInputBehavior + ", " + originalScrollDeltaBehavior + ")");
                }, "Original input settings restoration");
                TryCleanup(() =>
                {
                    if (originalMouse != null && originalMouse.added) originalMouse.MakeCurrent();
                }, "Original mouse restoration");
            }
        }

        void TryCleanup(Action operation, string description)
        {
            try { operation(); }
            catch (Exception exception)
            {
                failed = true;
                Checks.Add("FAIL: " + description + ": " + exception.Message);
            }
        }

        void OnDestroy()
        {
            if (!started || Finished) return;
            failed = true;
            Checks.Add("FAIL: Verification was interrupted before finishing.");
            Cleanup();
            Result = "INTERRUPTED\n" + string.Join("\n", Checks);
            Finished = true;
        }
    }
}
#endif
