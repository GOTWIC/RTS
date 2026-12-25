using UnityEngine;
using UnityEngine.InputSystem;

namespace Rts.Client
{
    /// <summary>
    /// Perspective strategy camera. Moves a focus point over the map plane and looks at it from a
    /// distance; zooming in also lowers the angle. All motion is smoothed and frame-rate independent.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class RtsCamera : MonoBehaviour
    {
        [Header("Movement")]
        [Tooltip("Screen heights per second")]
        [SerializeField] private float panSpeed = 0.9f;
        [SerializeField] private float fastMultiplier = 2.5f;
        [SerializeField] private bool edgeScroll = true;
        [SerializeField] private int edgePixels = 6;
        [SerializeField] private float moveSharpness = 14f;

        [Header("Zoom")]
        [SerializeField] private float minDistance = 20f;
        [SerializeField] private float maxDistance = 1500f;
        [SerializeField] private float startDistance = 125f;
        [SerializeField] private float zoomStep = 0.18f;
        [SerializeField] private float zoomSharpness = 11f;
        [SerializeField] private float nearPitch = 48f;
        [SerializeField] private float farPitch = 72f;

        [Header("Map")]
        [SerializeField] private float mapHalfSize = 3600f;

        private Camera cam;
        private Vector3 focus, targetFocus;
        private float distance, targetDistance;
        private float yaw, targetYaw;
        private bool dragging;
        private Vector3 dragAnchor;

        public Vector3 Focus => focus;
        /// <summary>Zooms to a distance between the closest and the farthest.</summary>
        public void SetDistance(float value, bool instant = false)
        {
            targetDistance = Mathf.Clamp(value, minDistance, maxDistance);
            if (instant) { distance = targetDistance; Apply(); }
        }

        public float ZoomFraction => Mathf.InverseLerp(minDistance, maxDistance, distance);

        /// <summary>Set by the interface while the pointer is over it, so the wheel scrolls lists instead.</summary>
        public bool PointerOverUi { get; set; }
        /// <summary>Set while the player writes: arrow keys move the text cursor then.</summary>
        public bool KeysBlocked { get; set; }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            distance = targetDistance = startDistance;
            Apply();
        }

        public void SetMapHalfSize(float halfSize)
        {
            mapHalfSize = halfSize;
            targetFocus = Clamp(targetFocus);
        }

        public void FocusOn(Vector3 position, bool instant = false)
        {
            targetFocus = Clamp(position);
            if (!instant) { return; }
            focus = targetFocus;
            Apply();
        }

        /// <summary>Where a screen position hits the map plane.</summary>
        public bool TryGetGroundPoint(Vector2 screen, out Vector3 point)
        {
            Ray ray = cam.ScreenPointToRay(screen);
            point = default;
            if (ray.direction.y > -1e-4f) { return false; }
            point = ray.origin - ray.direction * (ray.origin.y / ray.direction.y);
            return true;
        }

        private void LateUpdate()
        {
            // Unscaled, so the camera keeps working while a solo game is paused
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (Application.isFocused)
            {
                Zoom();
                Pan(dt);
            }

            float move = 1f - Mathf.Exp(-moveSharpness * dt);
            focus = dragging ? targetFocus : Vector3.Lerp(focus, targetFocus, move);
            distance = Mathf.Lerp(distance, targetDistance, 1f - Mathf.Exp(-zoomSharpness * dt));
            yaw = Mathf.LerpAngle(yaw, targetYaw, move);
            Apply();
        }

        private void Pan(float dt)
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            Vector2 input = Vector2.zero;

            if (keys != null && !KeysBlocked)
            {
                if (keys.upArrowKey.isPressed) { input.y += 1; }
                if (keys.downArrowKey.isPressed) { input.y -= 1; }
                if (keys.rightArrowKey.isPressed) { input.x += 1; }
                if (keys.leftArrowKey.isPressed) { input.x -= 1; }
                if (keys.homeKey.wasPressedThisFrame) { targetYaw = 0; }
                if (keys.insertKey.isPressed) { targetYaw += 90f * dt; }
                if (keys.deleteKey.isPressed) { targetYaw -= 90f * dt; }
            }

            if (mouse != null)
            {
                Vector2 pointer = mouse.position.ReadValue();
                bool onScreen = pointer.x >= 0 && pointer.y >= 0 && pointer.x <= Screen.width && pointer.y <= Screen.height;

                if (mouse.middleButton.wasPressedThisFrame && !PointerOverUi)
                {
                    dragging = TryGetGroundPoint(pointer, out dragAnchor);
                }
                if (!mouse.middleButton.isPressed) { dragging = false; }

                if (dragging)
                {
                    // Keep the grabbed point of the map under the pointer
                    if (TryGetGroundPoint(pointer, out Vector3 now)) { targetFocus = Clamp(focus + dragAnchor - now); }
                    return;
                }

                if (edgeScroll && GameSettings.EdgeScroll && onScreen)
                {
                    if (pointer.x >= Screen.width - edgePixels) { input.x += 1; }
                    if (pointer.x <= edgePixels) { input.x -= 1; }
                    if (pointer.y >= Screen.height - edgePixels) { input.y += 1; }
                    if (pointer.y <= edgePixels) { input.y -= 1; }
                }
            }

            if (input == Vector2.zero) { return; }

            // Speed follows the visible area, so panning feels the same at every zoom level
            float visibleHeight = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float speed = visibleHeight * panSpeed * GameSettings.CameraSpeed * (keys != null && keys.shiftKey.isPressed ? fastMultiplier : 1f);
            Vector3 direction = Quaternion.Euler(0, yaw, 0) * new Vector3(input.x, 0, input.y).normalized;
            targetFocus = Clamp(targetFocus + direction * (speed * dt));
        }

        private void Zoom()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || PointerOverUi) { return; }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Approximately(scroll, 0f)) { return; }

            // The wheel reports 1 or 120 per notch depending on platform and version
            float notches = Mathf.Clamp(Mathf.Abs(scroll) >= 20f ? scroll / 120f : scroll, -4f, 4f);
            float next = Mathf.Clamp(targetDistance * Mathf.Exp(-notches * zoomStep), minDistance, maxDistance);

            // Zoom in towards the pointer
            if (next < targetDistance && TryGetGroundPoint(mouse.position.ReadValue(), out Vector3 point))
            {
                targetFocus = Clamp(Vector3.Lerp(targetFocus, point, 1f - next / targetDistance));
            }
            targetDistance = next;
        }

        private Vector3 Clamp(Vector3 position)
        {
            return new Vector3(Mathf.Clamp(position.x, -mapHalfSize, mapHalfSize), 0, Mathf.Clamp(position.z, -mapHalfSize, mapHalfSize));
        }

        private void Apply()
        {
            Quaternion rotation = Quaternion.Euler(Mathf.Lerp(nearPitch, farPitch, Mathf.InverseLerp(30f, 480f, distance)), yaw, 0);
            transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
        }
    }
}
