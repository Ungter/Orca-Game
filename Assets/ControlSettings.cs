using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum ControlMode { KeyboardOnly, MouseAndKeyboard }

// The player's controls choice, MOUSE + KEYS (the default) or KEYBOARD ONLY, with how fast the mouse
// (Sensitivity) and J/L (TurnSpeed) turn the camera, all picked in SETTINGS (SettingsPanel, on the
// title screen and the pause menu) and kept in PlayerPrefs.
//
// - Mouse + keys: while the player roams free the cursor is locked and hidden and the mouse turns
//   the camera (CameraFollow: left/right orbits, up/down tilts). Whenever something wants the
//   pointer (the title, the pause menu, a conversation, a minigame, an inspected item: anything
//   that makes Interactables.Busy) the cursor comes back so it can click, and holding Alt frees it
//   meanwhile too (for the inventory's backpack). Hats, statue letters, dialogue choices and menu
//   buttons all take clicks as well as keys.
// - Keyboard only: the cursor stays hidden and every mouse handler is handed no mouse (Mouse below
//   is null), so nothing reacts to it; every screen has keys for everything.
//
// The debug menu keeps its own cursor. Installs itself when the game starts and survives reloads;
// runs after everything else so it has the last word on the cursor each frame.
[DefaultExecutionOrder(1000)]
public class ControlSettings : MonoBehaviour
{
    public const string PrefsKey = "Settings.Controls";
    public const ControlMode Default = ControlMode.MouseAndKeyboard;
    public const string MouseLabel = "MOUSE+KEYS";
    public const string KeyboardLabel = "KEYBOARD";
    public const string SensitivityKey = "Settings.MouseSensitivity";
    public const string TurnSpeedKey = "Settings.TurnSpeed";
    // The settings' stops for each, as multiples of the camera's own speed (1 = as it was made).
    public static readonly float[] SensitivityStops = { 0.25f, 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f, 2.5f, 3f };
    public static readonly float[] TurnSpeedStops = { 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f };

    public static ControlMode Mode { get; private set; } = Default;
    public static float Sensitivity { get; private set; } = 1f;
    public static float TurnSpeed { get; private set; } = 1f;
    public static bool UsesMouse => Mode == ControlMode.MouseAndKeyboard;

    // The mouse while the player plays with it; null when keyboard only, so every handler (they
    // all already cope with no mouse) leaves it alone.
    public static Mouse Mouse => UsesMouse ? UnityEngine.InputSystem.Mouse.current : null;

    // The mouse is turning the camera this frame: mouse mode, roaming free, and the cursor already
    // locked since an earlier frame (the frame it locks, its jump to the middle is no movement).
    public static bool IsLooking => lockedSince >= 0 && Time.frameCount > lockedSince && WantsLook();

    private static ControlSettings instance;
    private static bool loaded;
    private static int lockedSince = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Mode = Default;
        Sensitivity = 1f;
        TurnSpeed = 1f;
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

    public static string Label(ControlMode mode) => mode == ControlMode.KeyboardOnly ? KeyboardLabel : MouseLabel;

    // Reads the saved choices; anything unknown falls back to the default, speeds to their nearest stop.
    public static void Load()
    {
        int saved = PlayerPrefs.GetInt(PrefsKey, (int)Default);
        Mode = saved == (int)ControlMode.KeyboardOnly ? ControlMode.KeyboardOnly : ControlMode.MouseAndKeyboard;
        Sensitivity = SensitivityStops[NearestStop(SensitivityStops, PlayerPrefs.GetFloat(SensitivityKey, 1f))];
        TurnSpeed = TurnSpeedStops[NearestStop(TurnSpeedStops, PlayerPrefs.GetFloat(TurnSpeedKey, 1f))];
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
        if (save) PlayerPrefs.SetFloat(SensitivityKey, Sensitivity);
    }

    public static void SetTurnSpeed(float value, bool save = true)
    {
        TurnSpeed = TurnSpeedStops[NearestStop(TurnSpeedStops, value)];
        if (save) PlayerPrefs.SetFloat(TurnSpeedKey, TurnSpeed);
    }

    // Switches at once (and saves it unless told not to: tests).
    public static void Set(ControlMode mode, bool save = true)
    {
        Mode = mode;
        loaded = true;
        if (save) PlayerPrefs.SetInt(PrefsKey, (int)mode);
    }

    public static void Toggle() => Set(UsesMouse ? ControlMode.KeyboardOnly : ControlMode.MouseAndKeyboard);

    // Nothing on screen wants the pointer: the player is walking about.
    public static bool Roaming => !TitleScreen.IsOpen && !PauseMenu.IsPaused && !Interactables.Busy &&
        !InventoryInspection.IsOpen && !GameplayDebugMenu.IsOpen && !EndCredits.IsShowing;

    // Mouse mode, roaming free, the game window focused and Alt not held.
    public static bool WantsLook()
    {
        if (!UsesMouse || !Roaming || !Application.isFocused) return false;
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
        bool hide = !UsesMouse || WantsLook();
        bool locked = hide && Application.isFocused;
        if (locked && lockedSince < 0) lockedSince = Time.frameCount;
        if (!locked) lockedSince = -1;
        CursorLockMode wanted = locked ? CursorLockMode.Locked : CursorLockMode.None;
        if (Cursor.lockState != wanted) Cursor.lockState = wanted;
        if (Cursor.visible == hide) Cursor.visible = !hide;
    }
}
