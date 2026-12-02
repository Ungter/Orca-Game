using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// A pixel-art CONTROLS panel for the first moments ashore. TitleScreen arms it when the opening
// hands the player control on the dock (Arm). Orca's greeting starts right then, so the panel
// waits until that conversation is over (and nothing else holds the player: dialogue, a
// minigame, the pause menu, an inspection) before it slides in on the right edge of the screen,
// clear of the dialogue box. It lists the real bindings (the pause menu's KEYBINDS) and stays
// until the player has both moved and pressed an action key (after a short minimum), or
// AutoHideSeconds of unblocked time pass; then a "PRESS H TO SHOW CONTROLS AGAIN" reminder fades
// out. H shows or hides it at any time after that. Anything that blocks the player hides it
// for as long as it lasts. Installs itself when the game starts and survives scene reloads.
public class ControlsHint : MonoBehaviour
{
    public enum Mode { Idle, Waiting, Showing, Reminder }

    public const float AutoHideSeconds = 15f;
    // The panel stays at least this long even if the player moves and acts at once.
    public const float MinShowSeconds = 3f;
    // Seconds after Arm before it may appear, and of unblocked calm needed first.
    private const float FirstDelay = 1f;
    private const float SettleSeconds = 0.75f;
    private const float ReminderSeconds = 6f;
    private const float FadeDuration = 0.25f;
    // World units the player has to walk to count as having moved.
    private const float MoveDistance = 1.5f;

    // Screen pixels per art pixel at 1280x720; rounded to a whole number at any resolution.
    private const int PixelSize = 3;
    private const int Pad = 6;
    private const int Margin = 4;
    private const int RowHeight = PixelFont.CapHeight + 4;
    private const int ColumnGap = 6;
    private const int SlideDistance = 10;
    private const string Title = "CONTROLS";
    private const string HideHint = "[H] HIDE";
    private const string ReminderText = "PRESS H TO SHOW CONTROLS AGAIN";

    // Key on the left, what it does on the right; the same bindings as PauseMenu's KEYBINDS, for the
    // controls chosen (ControlSettings).
    private static readonly string[,] MouseControls =
    {
        { "[WASD]", "MOVE" },
        { "[MOUSE]", "LOOK AROUND" },
        { "[SPACE]", "JUMP" },
        { "[E]", "INTERACT / TALK" },
        { "[ENTER]", "CONTINUE TALKING" },
        { "[I]", "INVENTORY" },
        { "[1-5]", "OPEN ITEM" },
        { "[CLICK]", "CHOOSE / DRAG" },
        { "[ESC]", "PAUSE / KEYBINDS" },
    };

    private static readonly string[,] KeyboardControls =
    {
        { "[WASD]", "MOVE" },
        { "[SPACE]", "JUMP" },
        { "[E]", "INTERACT / TALK" },
        { "[ENTER]", "CONTINUE TALKING" },
        { "[J] [L]", "TURN CAMERA" },
        { "[I]", "INVENTORY" },
        { "[1-5]", "OPEN ITEM" },
        { "[ESC]", "PAUSE / KEYBINDS" },
    };

    private static string[,] Controls => ControlSettings.UsesMouse ? MouseControls : KeyboardControls;

    private static readonly Color Ink = new Color32(59, 36, 22, 255);
    private static readonly Color InkShadow = new Color32(200, 168, 114, 140);
    private static readonly Color Parchment = new Color32(233, 214, 168, 255);
    private static readonly Color Muted = new Color32(190, 168, 124, 255);
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color Outline = new Color32(26, 15, 10, 220);

    private static ControlsHint instance;

    public static Mode CurrentMode => instance != null ? instance.mode : Mode.Idle;
    public static bool IsShowing => instance != null && instance.mode == Mode.Showing && instance.panelOpacity > 0f;

    private Mode mode;
    // True once a game has started, so H works from then on.
    private bool started;
    // Shown by the opening (hides itself) rather than by H (stays until H again).
    private bool automatic;
    private float sinceArm;
    private float settled;
    private float shownTime;
    private float reminderTime;
    private bool moved;
    private bool acted;
    private Vector3 shownAt;
    private bool hasShownAt;
    private float panelOpacity;
    private float reminderOpacity;
    private GUIStyle frameStyle;
    private GUIStyle bannerStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Ensure();
    }

    private static ControlsHint Ensure()
    {
        if (instance == null) instance = FindAnyObjectByType<ControlsHint>();
        if (instance == null)
        {
            var holder = new GameObject("Controls hint");
            DontDestroyOnLoad(holder);
            instance = holder.AddComponent<ControlsHint>();
        }
        return instance;
    }

    // A reload (the pause menu's HOME) goes back to the title; the panel waits for the next Arm.
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (instance == null) return;
        instance.mode = Mode.Idle;
        instance.panelOpacity = 0f;
        instance.reminderOpacity = 0f;
    }

    // Called when the opening ends and the player has control on the dock.
    public static void Arm()
    {
        ControlsHint hint = Ensure();
        hint.started = true;
        hint.mode = Mode.Waiting;
        hint.sinceArm = 0f;
        hint.settled = 0f;
    }

    // H: shows the panel (until H again) or hides it.
    public static void Toggle()
    {
        ControlsHint hint = Ensure();
        hint.started = true;
        if (hint.mode == Mode.Showing) hint.mode = Mode.Idle;
        else hint.Show(false);
    }

    // Something else owns the screen or the player's input right now.
    public static bool Blocked()
    {
        return TitleScreen.IsOpen || PauseMenu.IsPaused || Interactables.Busy || InventoryInspection.IsOpen;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Show(bool auto)
    {
        mode = Mode.Showing;
        automatic = auto;
        shownTime = 0f;
        moved = false;
        acted = false;
        hasShownAt = false;
        reminderOpacity = 0f;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        bool blocked = Blocked();
        Keyboard keyboard = Keyboard.current;

        if (started && !blocked && mode != Mode.Waiting && keyboard != null && keyboard.hKey.wasPressedThisFrame)
        {
            Toggle();
        }

        switch (mode)
        {
            case Mode.Waiting:
                sinceArm += dt;
                // Orca greets the player as soon as they are ashore; wait for that to begin and end.
                StoryDirector story = StoryDirector.Current;
                bool greeted = story == null || story.HasArrived;
                settled = blocked || !greeted ? 0f : settled + dt;
                if (sinceArm >= FirstDelay && settled >= SettleSeconds) Show(true);
                break;
            case Mode.Showing:
                if (!blocked)
                {
                    shownTime += dt;
                    TrackPlayer(keyboard);
                    if (automatic && ((shownTime >= MinShowSeconds && moved && acted) || shownTime >= AutoHideSeconds))
                    {
                        mode = Mode.Reminder;
                        reminderTime = 0f;
                    }
                }
                break;
            case Mode.Reminder:
                if (!blocked) reminderTime += dt;
                if (reminderTime >= ReminderSeconds) mode = Mode.Idle;
                break;
        }

        float step = dt / FadeDuration;
        panelOpacity = Mathf.MoveTowards(panelOpacity, mode == Mode.Showing && !blocked ? 1f : 0f, step);
        float reminderTarget = mode == Mode.Reminder && !blocked && panelOpacity <= 0f
            ? Mathf.Clamp01(ReminderSeconds - reminderTime) : 0f;
        reminderOpacity = Mathf.MoveTowards(reminderOpacity, reminderTarget, step);
    }

    // Movement counts by walking keys or by distance; action by any of the other controls.
    private void TrackPlayer(Keyboard keyboard)
    {
        Transform player = Interactables.FindPlayer();
        if (player != null)
        {
            if (!hasShownAt)
            {
                shownAt = player.position;
                hasShownAt = true;
            }
            Vector3 offset = player.position - shownAt;
            offset.y = 0f;
            if (offset.sqrMagnitude >= MoveDistance * MoveDistance) moved = true;
        }

        if (keyboard != null)
        {
            if (keyboard.wKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame ||
                keyboard.sKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame ||
                keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame ||
                keyboard.leftArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
                moved = true;
            if (keyboard.spaceKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame ||
                keyboard.iKey.wasPressedThisFrame || keyboard.jKey.wasPressedThisFrame ||
                keyboard.lKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame ||
                keyboard.digit1Key.wasPressedThisFrame || keyboard.digit2Key.wasPressedThisFrame ||
                keyboard.digit3Key.wasPressedThisFrame || keyboard.digit4Key.wasPressedThisFrame ||
                keyboard.digit5Key.wasPressedThisFrame)
                acted = true;
        }
        Mouse mouse = ControlSettings.Mouse;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame) acted = true;
    }

    private static int ArtPixel()
    {
        float uiScale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        return Mathf.Max(1, Mathf.RoundToInt(PixelSize * uiScale));
    }

    private void OnGUI()
    {
        // Lower depth draws on top: over the HUD, under the title screen and pause menu.
        GUI.depth = -100;
        if (Event.current.type != EventType.Repaint || (panelOpacity <= 0f && reminderOpacity <= 0f))
        {
            return;
        }

        Color previousColor = GUI.color;
        Matrix4x4 previousMatrix = GUI.matrix;
        if (panelOpacity > 0f) DrawPanel(panelOpacity, previousColor.a);
        if (reminderOpacity > 0f) DrawReminder(reminderOpacity, previousColor.a);
        GUI.color = previousColor;
        GUI.matrix = previousMatrix;
    }

    // A wooden frame on the right edge, a parchment CONTROLS banner, then gold keys against
    // parchment actions and the H hint underneath.
    private void DrawPanel(float opacity, float baseAlpha)
    {
        BuildStyles();
        int rows = Controls.GetLength(0);
        int keyWidth = 0;
        int actionWidth = 0;
        for (int i = 0; i < rows; i++)
        {
            keyWidth = Mathf.Max(keyWidth, PixelFont.Measure(Controls[i, 0]));
            actionWidth = Mathf.Max(actionWidth, PixelFont.Measure(Controls[i, 1]));
        }

        int bannerHeight = InventoryPixelArt.Banner.Length;
        int bannerWidth = InventoryPixelArt.BannerBorder.horizontal + PixelFont.Measure(Title) + 6;
        int contentWidth = Mathf.Max(keyWidth + ColumnGap + actionWidth, Mathf.Max(bannerWidth, PixelFont.Measure(HideHint)));
        int width = contentWidth + Pad * 2;
        int listTop = Pad + bannerHeight + 4;
        int footerTop = listTop + rows * RowHeight + 2;
        int height = footerTop + PixelFont.CapHeight + Pad;

        int p = ArtPixel();
        float slide = Mathf.Round((1f - Mathf.SmoothStep(0f, 1f, opacity)) * SlideDistance);
        float x = Mathf.Round(Screen.width - (width + Margin - slide) * p);
        float y = Mathf.Round((Screen.height - height * p) * 0.5f);
        GUI.matrix = Matrix4x4.TRS(new Vector3(x, y, 0f), Quaternion.identity, new Vector3(p, p, 1f));
        GUI.color = new Color(1f, 1f, 1f, baseAlpha * opacity);

        frameStyle.Draw(new Rect(0f, 0f, width, height), false, false, false, false);
        float bannerX = Mathf.Floor((width - bannerWidth) * 0.5f);
        bannerStyle.Draw(new Rect(bannerX, Pad, bannerWidth, bannerHeight), false, false, false, false);
        PixelFont.Draw(bannerX + InventoryPixelArt.BannerBorder.left + 3, Pad + 4, Title, Ink, InkShadow);

        float left = Pad + Mathf.Floor((contentWidth - (keyWidth + ColumnGap + actionWidth)) * 0.5f);
        float actionX = left + keyWidth + ColumnGap;
        for (int i = 0; i < rows; i++)
        {
            float rowY = listTop + i * RowHeight;
            string key = Controls[i, 0];
            PixelFont.Draw(left + keyWidth - PixelFont.Measure(key), rowY, key, Gold, Outline);
            PixelFont.Draw(actionX, rowY, Controls[i, 1], Parchment, Outline);
        }
        PixelFont.Draw(Mathf.Floor((width - PixelFont.Measure(HideHint)) * 0.5f), footerTop, HideHint, Muted, Outline);
    }

    // One line where the panel was, fading out.
    private static void DrawReminder(float opacity, float baseAlpha)
    {
        int p = ArtPixel();
        int width = PixelFont.Measure(ReminderText);
        float x = Mathf.Round(Screen.width - (width + Margin + 1) * p);
        float y = Mathf.Round((Screen.height - PixelFont.CapHeight * p) * 0.5f);
        GUI.matrix = Matrix4x4.TRS(new Vector3(x, y, 0f), Quaternion.identity, new Vector3(p, p, 1f));
        GUI.color = new Color(1f, 1f, 1f, baseAlpha * opacity);
        PixelFont.Draw(0f, 0f, ReminderText, Parchment, Outline);
    }

    private void BuildStyles()
    {
        if (frameStyle != null && frameStyle.normal.background != null)
        {
            return;
        }
        frameStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.SkillBarTexture, InventoryPixelArt.SkillBarBorder);
        bannerStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.BannerTexture, InventoryPixelArt.BannerBorder);
    }
}
