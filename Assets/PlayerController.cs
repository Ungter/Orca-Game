using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [Tooltip("Take-off speed before JumpHeightBoost; the jump peaks (speed * sqrt(boost))^2 / -2g up.")]
    [SerializeField] private float jumpSpeed = 6f;
    [SerializeField] private float gravity = -9.81f;

    [Header("Sprites")]
    [SerializeField] private Sprite frontIdle;
    [SerializeField] private Sprite backIdle;
    [SerializeField] private Sprite[] frontWalk;
    [SerializeField] private Sprite[] backWalk;
    [SerializeField] private Sprite[] leftWalk;
    [SerializeField] private Sprite[] rightWalk;
    [SerializeField] private float walkFrameRate = 6f;

    // Shown while PlayerLantern is equipped. There is no back view with the lantern: from
    // behind the body hides it, so the normal back sprites are used.
    [Header("Holding the lantern")]
    [SerializeField] private Sprite lanternFrontIdle;
    [SerializeField] private Sprite[] lanternFrontWalk;
    [SerializeField] private Sprite[] lanternLeftWalk;
    [SerializeField] private Sprite[] lanternRightWalk;

    [SerializeField] private Renderer shadowCaster;
    [SerializeField] private Light shadowLight;
    [Tooltip("Narrows the shadow; a flat billboard casts its full front width even when lit from the side.")]
    [SerializeField, Range(0.1f, 1f)] private float shadowWidthScale = 0.1f;
    [Tooltip("Raises the shadow quad so shadow bias doesn't push the feet into the ground.")]
    [SerializeField] private float shadowLift = 0.25f;

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int MainTexStId = Shader.PropertyToID("_MainTex_ST");

    private CharacterController characterController;
    private PlayerLantern lantern;
    private float verticalVelocity;
    private SpriteRenderer spriteRenderer;
    private bool facingBack;
    private float walkTimer;
    private MaterialPropertyBlock shadowBlock;
    private Vector3 shadowBaseScale;
    private Vector3 shadowBasePosition;
    private bool shadowBaseCaptured;
    // Set while something else owns the keyboard; Space must be released before it jumps again,
    // so the press that ends a skill check or a conversation never also jumps.
    private bool jumpLocked;
    // Debug fly/noclip is an option in the backquote debug window.
    private bool debugFly;
    private bool controllerWasEnabledBeforeFly;
    private const float DebugSpeedMultiplier = 5f;
    // The jump peaks this many times as high as jumpSpeed alone would carry it (the scene's
    // jumpSpeed of 6 alone tops out about 1.8 m up; boosted, about 3.3 m).
    public const float JumpHeightBoost = 1.8f;
    // Gravity pulls this many times as hard as the scene's, so a jump is quick and doesn't hang
    // (it peaks about 1.65 m up); during the potion hunt (HuntJump) it is the scene's own, the
    // long floaty jump (about 3.3 m) that clears the fences.
    public const float GravityBoost = 2f;
    // The way the player last walked, flat in the world; before any walk, the way the sprite
    // faces (away from the camera or towards it). The clue letter's map points its marker this way.
    private Vector3 facing;
    private bool hasFacing;
    public bool DebugFlyEnabled => debugFly;
    // The standing front view, for the dialogue box's portrait.
    public Sprite FrontIdle => frontIdle;

    // Scales walking speed; the clue letter's potion hunt sets it while a hunt is on.
    public float SpeedMultiplier { get; set; } = 1f;
    // The potion hunt's high, floaty jump instead of the usual quick one (GravityBoost).
    public bool HuntJump { get; set; }
    private float Gravity => gravity * (HuntJump ? 1f : GravityBoost);
    // How fast the player walks right now (Orca keeps pace with it).
    public float WalkSpeed => moveSpeed * SpeedMultiplier;
    // The speed a jump takes off at.
    public float JumpTakeOffSpeed => jumpSpeed * Mathf.Sqrt(JumpHeightBoost);
    // How high above its take-off the highest jump (the potion hunt's) peaks.
    public float JumpApexHeight => JumpTakeOffSpeed * JumpTakeOffSpeed / (-2f * Mathf.Min(gravity, -0.01f));
    // Which way the player faces, flat and of unit length.
    public Vector3 Facing => hasFacing ? facing : facingBack ? CameraForward() : -CameraForward();

    // Turns the player to face a flat world direction (walks, scripted shots); ignored when zero.
    public void Face(Vector3 worldDirection)
    {
        worldDirection.y = 0f;
        if (worldDirection.sqrMagnitude < 0.0001f) return;
        facing = worldDirection.normalized;
        hasFacing = true;
    }

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        if (Application.isPlaying && GetComponent<GameplayDebugMenu>() == null)
            gameObject.AddComponent<GameplayDebugMenu>();
        // The sea is lethal: in it, the player is brought back to land.
        if (Application.isPlaying && GetComponent<SeaRescue>() == null)
            gameObject.AddComponent<SeaRescue>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        lantern = GetComponent<PlayerLantern>();
        if (lantern == null)
        {
            lantern = gameObject.AddComponent<PlayerLantern>();
        }
        if (shadowLight == null)
        {
            shadowLight = FindDirectionalLight();
        }

        // Measured once: FitShadow narrows and lifts the quad from these.
        if (shadowCaster != null && !shadowBaseCaptured)
        {
            shadowBaseScale = shadowCaster.transform.localScale;
            shadowBasePosition = shadowCaster.transform.localPosition;
            shadowBaseCaptured = true;
        }

        if (spriteRenderer != null && spriteRenderer.sprite != null)
        {
            UpdateShadowCaster(spriteRenderer.sprite);
        }
        FitShadow();
    }

    public void PlaceOnGround(Vector3 groundPosition)
    {
        if (characterController == null) characterController = GetComponent<CharacterController>();
        bool wasEnabled = characterController.enabled;
        characterController.enabled = false;
        float footOffset = (characterController.height * 0.5f - characterController.center.y) * transform.lossyScale.y;
        transform.position = groundPosition + Vector3.up * (footOffset + 0.02f);
        characterController.enabled = wasEnabled;
        verticalVelocity = 0f;
        jumpLocked = true;
    }

    private void Update()
    {
        // Freeze in place; a jump pressed while paused must not fire on resume.
        if (PauseMenu.IsPaused)
        {
            return;
        }

        if (InventoryInspection.IsOpen || Interactables.BlocksMovement)
        {
            jumpLocked = true;
            UpdateSprite(Vector2.zero);
            return;
        }

        if (Camera.main != null)
        {
            // Rotates the object to face the main camera continuously
            transform.LookAt(Camera.main.transform);
            transform.rotation = Quaternion.Euler(0, Camera.main.transform.eulerAngles.y, 0);
        }
        if (debugFly)
        {
            UpdateDebugFly();
            return;
        }

        bool grounded = characterController.isGrounded;
        if (grounded && verticalVelocity < 0f)
        {
            verticalVelocity = -1f;
        }

        if (jumpLocked && !IsJumpHeld())
        {
            jumpLocked = false;
        }

        if (grounded && !jumpLocked && IsJumpPressed())
        {
            verticalVelocity = JumpTakeOffSpeed;
        }

        verticalVelocity += Gravity * Time.deltaTime;

        Vector2 input = GetMovementInput();
        Vector3 heading = CameraRight() * input.x + CameraForward() * input.y;
        Face(heading);
        Vector3 motion = heading * (moveSpeed * SpeedMultiplier);
        motion.y = verticalVelocity;

        characterController.Move(motion * Time.deltaTime);
        UpdateSprite(input);
    }

    // Noclip flight: WASD follows the camera, Shift rises, Ctrl descends.
    private void UpdateDebugFly()
    {
        Vector2 input = GetMovementInput();
        Vector3 motion = CameraRight() * input.x + CameraForward() * input.y;
        Face(motion);
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.shiftKey.isPressed) motion.y += 1f;
            if (keyboard.ctrlKey.isPressed) motion.y -= 1f;
        }

        transform.position += motion * (moveSpeed * DebugSpeedMultiplier * Time.deltaTime);
        UpdateSprite(input);
    }

    // The CharacterController is disabled while flying so nothing collides; turning it
    // back on with zero vertical velocity lets gravity drop the player to the ground.
    public void SetDebugFly(bool on)
    {
        if (debugFly == on) return;
        if (characterController == null) characterController = GetComponent<CharacterController>();
        if (on) controllerWasEnabledBeforeFly = characterController.enabled;
        debugFly = on;
        characterController.enabled = on ? false : controllerWasEnabledBeforeFly;
        verticalVelocity = 0f;
        jumpLocked = true;
    }

    // W/S (including diagonals) use back/front walks. A/D alone use side walks.
    // Standing still shows the last front/back facing's idle sprite.
    private void UpdateSprite(Vector2 input)
    {
        AnimateSprite(input, Time.deltaTime);
    }

    // Scripted shots: the player's back is to the camera until they next walk towards it.
    public void FaceAway()
    {
        facingBack = true;
        Face(CameraForward());
    }

    // A scripted walk uses the same sprites, lantern hand and shadow as normal movement,
    // but never reads input. The title owns the player until the camera has settled.
    public void AnimateCinematicWalk(Vector3 worldDirection, float deltaTime)
    {
        if (Camera.main != null)
            transform.rotation = Quaternion.Euler(0f, Camera.main.transform.eulerAngles.y, 0f);
        Vector2 input = new Vector2(Vector3.Dot(worldDirection, CameraRight()),
            Vector3.Dot(worldDirection, CameraForward()));
        if (Mathf.Abs(input.y) < 0.35f) input.y = 0f;
        Face(worldDirection);
        AnimateSprite(input, deltaTime);
        FitShadow();
    }

    private void AnimateSprite(Vector2 input, float deltaTime)
    {
        if (spriteRenderer == null)
        {
            return;
        }

        if (input.y > 0f) facingBack = true;
        else if (input.y < 0f) facingBack = false;

        bool holding = lantern != null && lantern.Equipped;
        Sprite[] walk = input.y > 0f ? backWalk :
                        input.y < 0f ? Pick(holding, lanternFrontWalk, frontWalk) :
                        input.x < 0f ? Pick(holding, lanternLeftWalk, leftWalk) : Pick(holding, lanternRightWalk, rightWalk);
        Sprite next;
        bool moving = input != Vector2.zero && walk != null && walk.Length > 0;
        if (moving)
        {
            int stride = (int)walkTimer;
            walkTimer += deltaTime * walkFrameRate;
            next = walk[(int)walkTimer % walk.Length];
            // Every other walk frame puts a foot down.
            if ((int)walkTimer / 2 != stride / 2) Footstep();
        }
        else
        {
            walkTimer = 0f;
            next = facingBack ? backIdle : holding && lanternFrontIdle != null ? lanternFrontIdle : frontIdle;
        }

        // The lantern hangs on the sprite's left in the front and left-walk art and on its
        // right walking right; from behind it is in the hidden hand, on the other side.
        if (lantern != null)
        {
            bool away = moving ? input.y > 0f : facingBack;
            bool right = moving && input.y == 0f && input.x > 0f;
            lantern.SetHand(away || right ? 1f : -1f, away);
        }

        if (next == null || next == spriteRenderer.sprite)
        {
            return;
        }

        spriteRenderer.sprite = next;
        UpdateShadowCaster(next);
    }

    // A footstep on whatever is underfoot (GameSfx: grass or cobbles; nothing mid-jump or flying).
    private void Footstep()
    {
        if (debugFly) return;
        if (characterController == null) characterController = GetComponent<CharacterController>();
        if (characterController == null) return;
        Vector3 centre = transform.TransformPoint(characterController.center);
        GameSfx.Footstep(centre, characterController.height * 0.5f * transform.lossyScale.y + 0.4f);
    }

    private static Sprite[] Pick(bool holding, Sprite[] withLantern, Sprite[] normal)
    {
        return holding && withLantern != null && withLantern.Length > 0 ? withLantern : normal;
    }

    // The shadow quad is shadows-only; point its texture at the current sprite's
    // frame so the cast shadow matches the animation.
    private void UpdateShadowCaster(Sprite sprite)
    {
        if (shadowCaster == null)
        {
            return;
        }

        Texture2D tex = sprite.texture;
        Rect r = sprite.textureRect;
        Vector4 st = new Vector4(r.width / tex.width, r.height / tex.height, r.x / tex.width, r.y / tex.height);

        shadowBlock ??= new MaterialPropertyBlock();
        shadowCaster.GetPropertyBlock(shadowBlock);
        shadowBlock.SetTexture(BaseMapId, tex);
        shadowBlock.SetVector(BaseMapStId, st);
        shadowBlock.SetTexture(MainTexId, tex);
        shadowBlock.SetVector(MainTexStId, st);
        shadowCaster.SetPropertyBlock(shadowBlock);
    }

    private void LateUpdate()
    {
        FitShadow();
    }

    // The sprite billboards toward the camera, but the shadow quad faces the light
    // so its shadow keeps the sprite's true width from every camera angle. Also run by
    // Awake and AnimateCinematicWalk: the title disables this component for the opening,
    // and a quad left facing the camera at full width casts a shadow far too wide.
    private void FitShadow()
    {
        if (shadowCaster == null)
        {
            return;
        }

        Transform quad = shadowCaster.transform;
        quad.localScale = new Vector3(shadowBaseScale.x * shadowWidthScale, shadowBaseScale.y, shadowBaseScale.z);
        quad.localPosition = shadowBasePosition + Vector3.up * shadowLift;

        if (shadowLight == null)
        {
            return;
        }

        Vector3 lightDir = shadowLight.transform.forward;
        lightDir.y = 0f;
        if (lightDir.sqrMagnitude > 0.0001f)
        {
            quad.rotation = Quaternion.LookRotation(lightDir.normalized, Vector3.up);
        }
    }

    private static Light FindDirectionalLight()
    {
        if (RenderSettings.sun != null)
        {
            return RenderSettings.sun;
        }

        foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (light.type == LightType.Directional)
            {
                return light;
            }
        }

        return null;
    }

    // Space makes the player jump, but only when standing on the ground.
    private static bool IsJumpPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
    }

    private static bool IsJumpHeld()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && keyboard.spaceKey.isPressed;
    }

    // W always moves the player away from the camera, A/S/D are relative to the
    // camera's facing, so movement follows where the camera is looking.
    private static Vector3 CameraForward()
    {
        if (Camera.main != null)
        {
            Vector3 forward = Camera.main.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f)
            {
                return forward.normalized;
            }
        }

        return Vector3.forward;
    }

    private static Vector3 CameraRight()
    {
        if (Camera.main != null)
        {
            Vector3 right = Camera.main.transform.right;
            right.y = 0f;
            if (right.sqrMagnitude > 0.0001f)
            {
                return right.normalized;
            }
        }

        return Vector3.right;
    }

    private static Vector2 GetMovementInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return Vector2.zero;
        }

        Vector2 input = Vector2.zero;
        if (keyboard.wKey.isPressed) input.y += 1f;
        if (keyboard.sKey.isPressed) input.y -= 1f;
        if (keyboard.aKey.isPressed) input.x -= 1f;
        if (keyboard.dKey.isPressed) input.x += 1f;
        return input;
    }
}
