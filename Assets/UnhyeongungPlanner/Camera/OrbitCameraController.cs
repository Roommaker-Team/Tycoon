using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Unhyeongung.Placement
{
    /// <summary>
    /// Building-centred editor camera. Right drag orbits, middle drag pans and the
    /// wheel zooms. Assign this to the viewing Camera, then call Frame once the
    /// imported building's world-space bounds are known. Frame also establishes
    /// the ResetView pose. No building or furniture transform is moved.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class OrbitCameraController : MonoBehaviour
    {
        [Tooltip("Optional moving orbit anchor. Camera panning adds an offset without moving it.")]
        public Transform Focus;

        [Tooltip("World-space orbit centre when Focus is not assigned.")]
        public Vector3 FocusPoint;

        [Min(0.1f)] public float Distance = 14f;
        public float Yaw = -35f;
        public float Pitch = 35f;
        public Vector2 DistanceLimits = new Vector2(1f, 120f);
        public Vector2 PitchLimits = new Vector2(8f, 82f);
        [Min(0f)] public float OrbitSensitivity = 0.2f;
        [Min(0f)] public float PanSensitivity = 1f;
        [Min(0f)] public float ZoomSensitivity = 0.18f;
        public bool EnableKeyboardPan = true;
        [Min(0f)] public float KeyboardPanSpeed = 8f;

        private Camera _camera;
        private Vector3 _panOffset;
        private bool _orbitDrag;
        private bool _panDrag;
        private bool _homeCaptured;
        private Vector3 _homePoint;
        private Vector3 _homeOffset;
        private float _homeDistance;
        private float _homeYaw;
        private float _homePitch;
        private float _homeOrthographicSize;
        private Transform _previousFocus;

        public Vector3 Centre => Focus != null ? Focus.position + _panOffset : FocusPoint;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _previousFocus = Focus;
        }

        private void Start()
        {
            ClampPose();
            if (!_homeCaptured) CaptureHome();
            ApplyPose();
        }

        private void OnDisable()
        {
            _orbitDrag = false;
            _panDrag = false;
        }

        private void LateUpdate()
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_previousFocus != Focus)
            {
                _panOffset = Vector3.zero;
                _previousFocus = Focus;
            }

            bool pointerOverUi = EventSystem.current != null &&
                                 EventSystem.current.IsPointerOverGameObject();
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.wasPressedThisFrame) _orbitDrag = !pointerOverUi;
                if (mouse.middleButton.wasPressedThisFrame) _panDrag = !pointerOverUi;
                if (!mouse.rightButton.isPressed) _orbitDrag = false;
                if (!mouse.middleButton.isPressed) _panDrag = false;

                if (!pointerOverUi && !TextInputHasFocus())
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    if (_orbitDrag)
                    {
                        Yaw += delta.x * OrbitSensitivity;
                        Pitch -= delta.y * OrbitSensitivity;
                    }
                    if (_panDrag)
                    {
                        float viewHeight = _camera.orthographic
                            ? 2f * _camera.orthographicSize
                            : 2f * Distance * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                        float unitsPerPixel = viewHeight / Mathf.Max(1f, _camera.pixelHeight);
                        Quaternion rotation = Quaternion.Euler(Pitch, Yaw, 0f);
                        Pan(-(rotation * Vector3.right * delta.x + rotation * Vector3.up * delta.y)
                            * unitsPerPixel * PanSensitivity);
                    }

                    float wheelSteps = NormalizeScrollSteps(mouse.scroll.ReadValue().y,
                        InputSystem.settings.scrollDeltaBehavior, Application.platform);
                    if (!Mathf.Approximately(wheelSteps, 0f))
                    {
                        Distance = ApplyZoom(Distance, wheelSteps, ZoomSensitivity, DistanceLimits);
                        if (_camera.orthographic)
                            _camera.orthographicSize = ApplyZoom(_camera.orthographicSize,
                                wheelSteps, ZoomSensitivity, DistanceLimits);
                    }
                }
            }

            Keyboard keyboard = Keyboard.current;
            if (EnableKeyboardPan && keyboard != null && !TextInputHasFocus())
            {
                float x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
                float z = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
                Vector3 direction = Quaternion.Euler(0f, Yaw, 0f) * new Vector3(x, 0f, z);
                if (direction.sqrMagnitude > 1f) direction.Normalize();
                Pan(direction * KeyboardPanSpeed * Time.unscaledDeltaTime);
            }

            ClampPose();
            ApplyPose();
        }

        public static float NormalizeScrollSteps(float delta, InputSettings.ScrollDeltaBehavior behavior,
            RuntimePlatform platform)
        {
            bool nativeWindows = behavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
                (platform == RuntimePlatform.WindowsEditor || platform == RuntimePlatform.WindowsPlayer);
            return nativeWindows ? delta / 120f : delta;
        }

        public static float ApplyZoom(float distance, float wheelSteps, float sensitivity, Vector2 limits)
        {
            float minimum = Mathf.Max(0.1f, limits.x);
            float maximum = Mathf.Max(minimum, limits.y);
            float current = Mathf.Clamp(distance, minimum, maximum);
            return Mathf.Clamp(current * Mathf.Exp(-wheelSteps * Mathf.Max(0f, sensitivity)), minimum, maximum);
        }

        private void Pan(Vector3 delta)
        {
            if (Focus != null) _panOffset += delta;
            else FocusPoint += delta;
        }

        private static bool TextInputHasFocus()
        {
            GameObject selected = EventSystem.current != null
                ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null) return false;
            TMP_InputField tmp = selected.GetComponentInParent<TMP_InputField>();
            if (tmp != null && tmp.isFocused) return true;
            UnityEngine.UI.InputField legacy = selected.GetComponentInParent<UnityEngine.UI.InputField>();
            return legacy != null && legacy.isFocused;
        }

        private void ClampPose()
        {
            float minimum = Mathf.Max(0.1f, DistanceLimits.x);
            float maximum = Mathf.Max(minimum, DistanceLimits.y);
            Distance = Mathf.Clamp(Distance, minimum, maximum);
            Pitch = Mathf.Clamp(Pitch, Mathf.Clamp(PitchLimits.x, -89f, 89f),
                Mathf.Clamp(Mathf.Max(PitchLimits.x, PitchLimits.y), -89f, 89f));
            Yaw = Mathf.Repeat(Yaw, 360f);
            if (_camera != null && _camera.orthographic)
                _camera.orthographicSize = Mathf.Clamp(_camera.orthographicSize, minimum, maximum);
        }

        private void ApplyPose()
        {
            Quaternion rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            transform.SetPositionAndRotation(Centre - rotation * Vector3.forward * Distance, rotation);
        }

        /// <summary>Moves the camera to a specific stage view and optionally updates the ResetView pose.</summary>
        public void SetView(Vector3 focusPoint, float distance, float yaw, float pitch, bool saveAsHome = true)
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            Focus = null;
            _previousFocus = null;
            _panOffset = Vector3.zero;
            FocusPoint = focusPoint;
            Distance = distance;
            Yaw = yaw;
            Pitch = pitch;
            ClampPose();
            if (saveAsHome) CaptureHome();
            ApplyPose();
        }

        /// <summary>Frames the building, preserving the current view angle, and saves the reset pose.</summary>
        public void Frame(Bounds bounds)
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            FocusPoint = bounds.center;
            _panOffset = Focus != null ? bounds.center - Focus.position : Vector3.zero;
            _previousFocus = Focus;
            float radius = Mathf.Max(0.1f, bounds.extents.magnitude);
            float aspect = Mathf.Max(0.1f, _camera.aspect);
            float vertical = _camera.fieldOfView * Mathf.Deg2Rad * 0.5f;
            float horizontal = Mathf.Atan(Mathf.Tan(vertical) * aspect);
            Distance = radius / Mathf.Sin(Mathf.Max(0.01f, Mathf.Min(vertical, horizontal))) * 1.12f;
            if (_camera.orthographic) _camera.orthographicSize = radius / Mathf.Min(1f, aspect) * 1.12f;
            ClampPose();
            CaptureHome();
            ApplyPose();
        }

        private void CaptureHome()
        {
            _homePoint = FocusPoint;
            _homeOffset = _panOffset;
            _homeDistance = Distance;
            _homeYaw = Yaw;
            _homePitch = Pitch;
            _homeOrthographicSize = _camera != null ? _camera.orthographicSize : 5f;
            _homeCaptured = true;
        }

        public void ResetView()
        {
            if (!_homeCaptured) CaptureHome();
            FocusPoint = _homePoint;
            _panOffset = _homeOffset;
            Distance = _homeDistance;
            Yaw = _homeYaw;
            Pitch = _homePitch;
            if (_camera != null) _camera.orthographicSize = _homeOrthographicSize;
            ClampPose();
            ApplyPose();
        }

        [ContextMenu("현재 카메라 설정값 콘솔에 출력")]
        private void LogCurrentCameraPose()
        {
            Debug.Log($"[OrbitCamera] FocusPoint: ({Centre.x:F2}, {Centre.y:F2}, {Centre.z:F2}) | Distance: {Distance:F2} | Yaw: {Yaw:F1} | Pitch: {Pitch:F1}");
        }
    }
}