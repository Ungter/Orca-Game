using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// The game plays with the mouse and keys. This keeps how fast the mouse turns the camera (MOUSE
// SENSITIVITY in SETTINGS, SettingsPanel, on the title screen and the pause menu, kept in
// PlayerPrefs) and owns the cursor: while the player roams free it is locked and hidden and the
// mouse turns the camera (CameraFollow: left/right orbits, up/down tilts). Whenever something wants
// the pointer (the title, the pause menu, a conversation, a minigame, an inspected item: anything
// that makes Interactables.Busy) the cursor comes back so it can click, and holding Alt frees it
// meanwhile too (for the inventory's backpack).
//
// The debug menu keeps its own cursor. Installs itself when the game starts and survives reloads;
// runs after everything else so it has the last word on the cursor each frame.
[DefaultExecutionOrder(1000)]
public class ControlSettings : MonoBehaviour
{
    public const string SensitivityKey = "Settings.MouseSensitivity";
    // The settings' stops, as multiples of the camera's own speed (1 = as it was made).
    public static readonly float[] SensitivityStops = { 0.25f, 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f, 2.5f, 3f };

    public static float Sensitivity { get; private set; } = 1f;

    // The mouse every handler reads (null without one).
    public static Mouse Mouse => UnityEngine.InputSystem.Mouse.current;

    // The mouse is turning the camera this frame: roaming free, and the cursor already locked since
    // an earlier frame (the frame it locks, its jump to the middle is no movement).
    public static bool IsLooking => lockedSince >= 0 && Time.frameCount > lockedSince && WantsLook();

    private static ControlSettings instance;
    private static bool loaded;
    private static int lockedSince = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Sensitivity = 1f;
        instance = null;
        loaded = false;
        lockedSince = -1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!loaded) Load();
        if (instance == null && FindAnyObjectByType<ControlSettings>() == null)
            DontDestroyOnLoad(new GameObject("Control settings", typeof(ControlSettings)));
    }

    // Reads the saved sensitivity, snapped to its nearest stop.
    public static void Load()
    {
        Sensitivity = SensitivityStops[NearestStop(SensitivityStops, PlayerPrefs.GetFloat(SensitivityKey, 1f))];
        loaded = true;
    }

    // The stop nearest a value (anything unreadable counts as 1).
    public static int NearestStop(float[] stops, float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value)) value = 1f;
        int nearest = 0;
        for (int i = 1; i < stops.Length; i++)
            if (Mathf.Abs(stops[i] - value) < Mathf.Abs(stops[nearest] - value)) nearest = i;
        return nearest;
    }

    public static void SetSensitivity(float value, bool save = true)
    {
        Sensitivity = SensitivityStops[NearestStop(SensitivityStops, value)];
        loaded = true;
        if (save) PlayerPrefs.SetFloat(SensitivityKey, Sensitivity);
    }

    // Nothing on screen wants the pointer: the player is walking about.
    public static bool Roaming => !TitleScreen.IsOpen && !PauseMenu.IsPaused && !Interactables.Busy &&
        !InventoryInspection.IsOpen && !GameplayDebugMenu.IsOpen && !EndCredits.IsShowing;

    // Roaming free, the game window focused and Alt not held.
    public static bool WantsLook()
    {
        if (!Roaming || !Application.isFocused) return false;
        Keyboard keyboard = Keyboard.current;
        return keyboard == null || !(keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        if (!loaded) Load();
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        instance = null;
        lockedSince = -1;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void LateUpdate()
    {
        if (GameplayDebugMenu.IsOpen)
        {
            lockedSince = -1;
            return;
        }
        bool hide = WantsLook();
        bool locked = hide && Application.isFocused;
        if (locked && lockedSince < 0) lockedSince = Time.frameCount;
        if (!locked) lockedSince = -1;
        CursorLockMode wanted = locked ? CursorLockMode.Locked : CursorLockMode.None;
        if (Cursor.lockState != wanted) Cursor.lockState = wanted;
        if (Cursor.visible == hide) Cursor.visible = !hide;
    }
}
