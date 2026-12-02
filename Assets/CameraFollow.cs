using UnityEngine;
using UnityEngine.InputSystem;

// The follow camera: it orbits the player at the offset's distance, looking at their head, and
// pulls in when a wall is in the way. J and L turn it round the player (times the settings' TURN
// SPEED); with the mouse controls (ControlSettings.IsLooking) moving the mouse turns it too (times
// MOUSE SENSITIVITY), left/right round the player and up/down within limits: never steeply down on
// the player (MaxPitch), where the sprites would look flat, and only somewhat up (MinPitch). Below
// CameraFloor the camera itself stays put, just over the player's head height, and the view tilts
// up from there instead, so looking up never drags the camera through the ground.
public class CameraFollow : MonoBehaviour
{
    // Degrees the view turns per pixel of mouse movement (at sensitivity 1), and how far the mouse
    // may tilt it: Pitch is the view's angle below level (negative looks up).
    public const float MouseSensitivity = 0.12f;
    public const float MinPitch = -8f;
    public const float MaxPitch = 35f;
    // The lowest the camera goes, in degrees above the player's head seen from it.
    public const float CameraFloor = 3f;

    [SerializeField] private Transform target;
    [SerializeField] private Vector3 offset = new Vector3(0f, 4f, -6f);
    [SerializeField] private Vector3 lookAtHeight = new Vector3(0f, 1f, 0f);
    [SerializeField] private float rotationSpeed = 90f;
    [SerializeField] private float collisionRadius = 0.2f;
    [SerializeField] private float wallPadding = 0.1f;
    [SerializeField] private float zoomOutSpeed = 8f;

    // Distance around the player in the horizontal plane, derived from the offset.
    private float radius;
    // Current horizontal angle in degrees around the player. 0 = +Z, 90 = +X.
    private float cameraAngle;
    // Degrees above level from the player's head to the camera, and the distance between them.
    private float pitch;
    private float orbitDistance;
    private float currentDistance;
    private bool framingTrick;
    private readonly RaycastHit[] hits = new RaycastHit[32];

    private void Awake()
    {
        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                player = GameObject.Find("Player");
            }

            if (player != null)
            {
                target = player.transform;
            }
        }

        radius = new Vector2(offset.x, offset.z).magnitude;
        cameraAngle = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
        currentDistance = (offset - lookAtHeight).magnitude;
        pitch = Mathf.Clamp(Mathf.Atan2(offset.y - lookAtHeight.y, radius) * Mathf.Rad2Deg, MinPitch, MaxPitch);
        orbitDistance = currentDistance;
    }

    public float Angle => cameraAngle;
    public float Pitch => pitch;

    // Turns the view by a mouse movement in pixels: right turns it right, up tilts it up.
    public void Look(Vector2 delta)
    {
        float degrees = MouseSensitivity * ControlSettings.Sensitivity;
        cameraAngle += delta.x * degrees;
        pitch = Mathf.Clamp(pitch - delta.y * degrees, MinPitch, MaxPitch);
    }

    public void LookTowards(Vector3 point)
    {
        if (target == null) return;
        Vector3 outward = target.position - point;
        if (new Vector2(outward.x, outward.z).sqrMagnitude < 0.001f) return;
        cameraAngle = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg;
        framingTrick = false;
    }

    // Whether the follow view of the player standing at targetPosition and facing towards a
    // point (as LookTowards turns it) is clear, so the camera would keep its full distance
    // rather than be pulled in close by a wall or post.
    public bool HasClearView(Vector3 targetPosition, Vector3 towards)
    {
        Vector3 away = targetPosition - towards;
        away.y = 0f;
        if (away.sqrMagnitude < 0.001f) return true;
        Vector3 focus = targetPosition + lookAtHeight;
        Vector3 desiredPosition = targetPosition + away.normalized * new Vector2(offset.x, offset.z).magnitude +
            Vector3.up * offset.y;
        Vector3 toCamera = desiredPosition - focus;
        int count = Physics.SphereCastNonAlloc(focus, collisionRadius, toCamera.normalized, hits, toCamera.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (target == null || !hits[i].collider.transform.IsChildOf(target)) return false;
        }
        return true;
    }

    private void LateUpdate()
    {
        if (GameplayDebugMenu.BlocksInput) return;
        bool hasTrick = MagicianEncounter.TryGetGameBounds(out Bounds trickBounds);
        if (target == null || InventoryInspection.IsOpen || (MagicianEncounter.IsOpen && !hasTrick) || AlchemistEncounter.IsOpen)
        {
            return;
        }

        // J rotates the camera clockwise around the player, L counter-clockwise.
        // Viewed from above, decreasing the angle moves clockwise.
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && !TitleScreen.IsOpen && !CachudCallout.IsOpen)
        {
            float turn = rotationSpeed * ControlSettings.TurnSpeed * Time.deltaTime;
            if (keyboard.jKey.isPressed) cameraAngle -= turn;
            if (keyboard.lKey.isPressed) cameraAngle += turn;
        }
        Mouse mouse = ControlSettings.Mouse;
        if (mouse != null && !hasTrick && ControlSettings.IsLooking) Look(mouse.delta.ReadValue());

        float radians = cameraAngle * Mathf.Deg2Rad;
        float tilt = Mathf.Max(pitch, CameraFloor) * Mathf.Deg2Rad;
        Vector3 horizontal = new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians)) * (Mathf.Cos(tilt) * orbitDistance);
        Vector3 focus = target.position + lookAtHeight;
        Vector3 desiredPosition = focus + horizontal + Vector3.up * (Mathf.Sin(tilt) * orbitDistance);
        Vector3 toCamera = desiredPosition - focus;
        float desiredDistance = toCamera.magnitude;
        if (desiredDistance <= 0f)
        {
            return;
        }

        Vector3 direction = toCamera / desiredDistance;
        if (hasTrick)
        {
            // Keep both the moving player and the hats in view, without owning the camera's orbit.
            Vector3 playerFocus = focus;
            focus = (playerFocus + trickBounds.center) * 0.5f;
            Vector3 delta = trickBounds.center - focus;
            Vector3 farCorner = trickBounds.extents +
                new Vector3(Mathf.Abs(delta.x), Mathf.Abs(delta.y), Mathf.Abs(delta.z));
            float framingRadius = Mathf.Max(farCorner.magnitude, Vector3.Distance(focus, playerFocus) + 1f);
            Camera view = GetComponent<Camera>();
            if (view != null && !view.orthographic)
            {
                float halfAngle = view.fieldOfView * 0.5f * Mathf.Deg2Rad;
                halfAngle = Mathf.Min(halfAngle, Mathf.Atan(Mathf.Tan(halfAngle) * view.aspect));
                desiredDistance = Mathf.Max(desiredDistance, framingRadius / Mathf.Sin(halfAngle) * 1.08f);
            }
            // Frame behind the entrance fade, rather than crop the first reveal while zooming out.
            if (!framingTrick) currentDistance = desiredDistance;
        }
        framingTrick = hasTrick;
        float clearDistance = desiredDistance;
        int count = Physics.SphereCastNonAlloc(
            focus, collisionRadius, direction, hits, desiredDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.collider.transform.IsChildOf(target))
            {
                continue;
            }

            clearDistance = Mathf.Min(clearDistance, Mathf.Max(0.01f, hit.distance - wallPadding));
        }

        // Move in immediately when a wall blocks the view; ease back out once clear.
        currentDistance = clearDistance < currentDistance
            ? clearDistance
            : Mathf.MoveTowards(currentDistance, clearDistance, zoomOutSpeed * Time.deltaTime);
        transform.position = focus + direction * currentDistance;
        transform.LookAt(focus);
        // Looking up past the floor: the camera stays, the view tilts.
        if (pitch < CameraFloor && !hasTrick)
            transform.rotation = Quaternion.AngleAxis(pitch - CameraFloor, transform.right) * transform.rotation;
    }
}
