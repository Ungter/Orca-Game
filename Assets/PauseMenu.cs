using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Esc pauses the game: the scene dims behind a parchment "PAUSED" banner and wooden RESUME,
// SETTINGS, KEYBINDS and HOME buttons, drawn with the inventory HUD's pixel art and PixelFont.
// W/S (arrows) pick a button and Enter presses it; the mouse (with the mouse controls) clicks one.
// SETTINGS opens the settings page shared with the title screen (SettingsPanel: MAX FPS,
// BRIGHTNESS, CONTROLS, MOUSE SENSITIVITY, TURN SPEED); KEYBINDS swaps the menu for a list of every
// control (for the controls chosen); Esc or BACK goes back from either. HOME reloads the scene onto
// the title screen. Runs before InventoryInspection so Esc closes an open inspection instead of
// pausing.
[DefaultExecutionOrder(-200)]
public class PauseMenu : MonoBehaviour
{
    public static bool IsPaused { get; private set; }

    // Screen pixels per art pixel at 1280x720; rounded to a whole number at any resolution.
    [SerializeField]
    private int pixelSize = 4;

    [SerializeField, Range(0f, 1f)]
    private float dimAlpha = 0.65f;

    public enum View { Main, Settings, Keybinds }

    private const float FadeDuration = 0.15f;
    private const string Title = "PAUSED";
    private const string KeybindsTitle = "KEYBINDS";
    private const string BackLabel = "BACK";
    private static readonly string[] MainButtons = { "RESUME", "SETTINGS", "KEYBINDS", "HOME" };
    private const int ResumeButton = 0;
    private const int SettingsButton = 1;
    private const int KeybindsButton = 2;
    private const int HomeButton = 3;

    private static string[,] Keybinds
    {
        get
        {
            bool mouse = ControlSettings.UsesMouse;
            var rows = new System.Collections.Generic.List<(string key, string action)>
            {
                ("[WASD]", "MOVE"),
                ("[SPACE]", "JUMP / STACK LIGHTHOUSE"),
                mouse ? ("[MOUSE] [J] [L]", "LOOK AROUND / TURN CAMERA") : ("[J] [L]", "TURN CAMERA"),
                ("[I]", "SHOW INVENTORY"),
                ("[E]", "INTERACT / TALK"),
                ("[ENTER]", "CONTINUE TALKING"),
                (mouse ? "[DRAG] [A-Z]" : "[ARROWS] [A-Z]", "ARRANGE STATUE LETTERS"),
                ("[1-5]", "OPEN ITEM"),
                (mouse ? "[WHEEL] [Z] [X]" : "[Z] [X]", "ZOOM FROM THE LIGHTHOUSE"),
            };
            if (mouse)
            {
                rows.Add(("[CLICK]", "PICK HATS / BUTTONS / CHOICES"));
                rows.Add(("[ALT]", "FREE THE CURSOR"));
            }
            rows.Add(("[H]", "SHOW CONTROLS"));
            rows.Add(("[ESC]", "PAUSE"));
            rows.Add(("[`]", "DEBUG TOOLS"));
            var binds = new string[rows.Count, 2];
            for (int i = 0; i < rows.Count; i++) { binds[i, 0] = rows[i].key; binds[i, 1] = rows[i].action; }
            return binds;
        }
    }

    // Layout in art pixels, measured down from the menu origin.
    private const int BannerHeight = 14;
    private const int SectionGap = 6;
    private const int ButtonWidth = PixelButton.Width;
    private const int ButtonHeight = PixelButton.Height;
    private const int ButtonGap = 3;
    private const int ButtonsTop = BannerHeight + SectionGap;
    private const int ListTop = BannerHeight + SectionGap;
    private const int RowHeight = PixelFont.CapHeight + 4;
    private const int ColumnGap = 6;

    private static readonly Color Ink = new Color32(59, 36, 22, 255);
    private static readonly Color InkShadow = new Color32(200, 168, 114, 140);
    private static readonly Color Parchment = new Color32(233, 214, 168, 255);
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color Outline = new Color32(26, 15, 10, 220);

    private readonly SettingsPanel settings = new SettingsPanel();
    private float previousTimeScale = 1f;
    private float opacity;
    // Index into the current view's buttons; arrows/W/S or the mouse move it, Enter presses it.
    private int selectedButton;
    // Index into the current view's buttons, or -1.
    private int hoveredButton = -1;
    // The button the mouse went down on and has not been released yet, or -1.
    private int pressedButton = -1;
    private GUIStyle bannerStyle;

    public View CurrentView { get; private set; }

    // Every scene gets a pause menu without having to place one by hand.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<PauseMenu>() == null)
        {
            DontDestroyOnLoad(new GameObject("Pause menu", typeof(PauseMenu)));
        }
    }

    private void Awake()
    {
        FrameRateSetting.Load();
        BrightnessSetting.Load();
        ControlSettings.Load();
    }

    private void OnDisable()
    {
        Resume();
        opacity = 0f;
    }

    private void Update()
    {
        if (GameplayDebugMenu.BlocksInput) return;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (IsPaused && CurrentView != View.Main)
            {
                ShowView(View.Main);
            }
            else if (IsPaused)
            {
                Resume();
            }
            else if (!InventoryInspection.IsOpen && !TitleScreen.IsOpen &&
                     !DolphinWordPuzzle.IsOpen && !MagicianEncounter.IsOpen && !AlchemistEncounter.IsOpen &&
                     !CachudCallout.IsOpen && !TwentyOneGame.IsOpen &&
                     !LighthouseFerry.IsSailing && !TalkInteractable.IsTalking &&
                     !StoryDirector.IsTalking && !WandSpell.IsCasting)
            {
                Pause();
            }
            return;
        }

        opacity = Mathf.MoveTowards(opacity, IsPaused ? 1f : 0f, Time.unscaledDeltaTime / FadeDuration);

        Mouse mouse = ControlSettings.Mouse;
        if (!IsPaused)
        {
            hoveredButton = -1;
            pressedButton = -1;
            return;
        }

        if (CurrentView == View.Settings)
        {
            if (settings.Update(keyboard, mouse, SettingsPanel.PixelScale(PixelScale()))) ShowView(View.Main);
            return;
        }

        if (keyboard != null)
        {
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
                selectedButton = Mathf.Max(0, selectedButton - 1);
            if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
                selectedButton = Mathf.Min(ButtonCount() - 1, selectedButton + 1);
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                Click(selectedButton);
                return;
            }
        }

        if (mouse == null)
        {
            hoveredButton = -1;
            pressedButton = -1;
            return;
        }

        Vector2 position = mouse.position.ReadValue();
        var pointer = new Vector2(position.x, Screen.height - position.y);
        hoveredButton = -1;
        for (int i = 0; i < ButtonCount(); i++)
        {
            if (ArtToScreen(new Rect(ButtonX(), ButtonTop(i), ButtonWidth, ButtonHeight)).Contains(pointer))
                hoveredButton = i;
        }
        // Only a moving or clicking mouse takes the selection, so a parked cursor never fights the keys.
        if (hoveredButton >= 0 && (mouse.delta.ReadValue().sqrMagnitude > 0f || mouse.leftButton.wasPressedThisFrame))
            selectedButton = hoveredButton;
        if (mouse.leftButton.wasPressedThisFrame) pressedButton = hoveredButton;
        if (mouse.leftButton.wasReleasedThisFrame)
        {
            // Like any button, it fires on release and only if the press started on it.
            int clicked = pressedButton >= 0 && pressedButton == hoveredButton ? pressedButton : -1;
            pressedButton = -1;
            if (clicked >= 0) Click(clicked);
        }
    }

    // Presses a button of the view showing (tests press them too).
    public void Click(int button)
    {
        if (CurrentView == View.Keybinds)
        {
            ShowView(View.Main);
            return;
        }
        switch (button)
        {
            case ResumeButton: Resume(); break;
            case SettingsButton: ShowView(View.Settings); break;
            case KeybindsButton: ShowView(View.Keybinds); break;
            case HomeButton: GoHome(); break;
        }
    }

    private void ShowView(View next)
    {
        int from = (int)CurrentView;
        CurrentView = next;
        // Back on the main menu, the button that led away stays picked.
        selectedButton = next != View.Main ? 0 : from == (int)View.Settings ? SettingsButton : from == (int)View.Keybinds ? KeybindsButton : 0;
        hoveredButton = -1;
        pressedButton = -1;
        if (next == View.Settings) settings.Open();
    }

    private void Pause()
    {
        IsPaused = true;
        CurrentView = View.Main;
        ShowView(View.Main);
        selectedButton = ResumeButton;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        AudioListener.pause = true;
    }

    private void Resume()
    {
        if (!IsPaused)
        {
            return;
        }
        IsPaused = false;
        Time.timeScale = previousTimeScale;
        AudioListener.pause = false;
        PlayerPrefs.Save();
    }

    // Reloading the scene drops all progress; the title screen opens on the fresh scene.
    private void GoHome()
    {
        Resume();
        opacity = 0f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private static float UIScale()
    {
        return Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
    }

    private int PixelScale()
    {
        return Mathf.Max(1, Mathf.RoundToInt(pixelSize * UIScale()));
    }

    private static int BackButtonTop()
    {
        return ListTop + Keybinds.GetLength(0) * RowHeight - 4 + SectionGap;
    }

    private int ViewHeight()
    {
        return CurrentView == View.Keybinds ? BackButtonTop() + ButtonHeight :
            ButtonsTop + MainButtons.Length * (ButtonHeight + ButtonGap) - ButtonGap;
    }

    private int ButtonCount()
    {
        return CurrentView == View.Main ? MainButtons.Length : CurrentView == View.Keybinds ? 1 : 0;
    }

    private float ButtonTop(int button)
    {
        return CurrentView == View.Keybinds ? BackButtonTop() : ButtonsTop + button * (ButtonHeight + ButtonGap);
    }

    private string ButtonLabel(int button)
    {
        return CurrentView == View.Keybinds ? BackLabel : MainButtons[button];
    }

    // Top-centre of the menu in screen pixels (IMGUI top-left origin), snapped to whole pixels.
    private Vector2 MenuOrigin()
    {
        Rect safeArea = Screen.safeArea;
        // Screen.safeArea uses a bottom-left origin.
        float centreY = Screen.height - safeArea.center.y;
        return new Vector2(Mathf.Round(safeArea.center.x), Mathf.Round(centreY - ViewHeight() * PixelScale() * 0.5f));
    }

    private static float ButtonX()
    {
        return Mathf.Floor(-ButtonWidth * 0.5f);
    }

    private Rect ArtToScreen(Rect art)
    {
        int p = PixelScale();
        Vector2 origin = MenuOrigin();
        return new Rect(origin.x + art.x * p, origin.y + art.y * p, art.width * p, art.height * p);
    }

    private void OnGUI()
    {
        // Lower depth draws on top: stay above the inventory HUD and pickup prompts.
        GUI.depth = -1000;
        if (opacity <= 0f || Event.current.type != EventType.Repaint)
        {
            return;
        }

        BuildStyles();
        Color previousColor = GUI.color;
        Matrix4x4 previousMatrix = GUI.matrix;

        GUI.color = new Color(0f, 0f, 0f, dimAlpha * opacity);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previousColor;

        if (CurrentView == View.Settings)
        {
            settings.Draw(SettingsPanel.PixelScale(PixelScale()), previousColor.a * opacity);
            GUI.color = previousColor;
            return;
        }

        int p = PixelScale();
        Vector2 origin = MenuOrigin();
        // Draw in art pixels: one GUI unit is one art pixel, an exact p x p block on screen.
        GUI.matrix = Matrix4x4.TRS(new Vector3(origin.x, origin.y, 0f), Quaternion.identity, new Vector3(p, p, 1f));
        GUI.color = new Color(1f, 1f, 1f, previousColor.a * opacity);

        if (CurrentView == View.Main) DrawBanner(Title);
        else
        {
            DrawBanner(KeybindsTitle);
            DrawKeybinds();
        }

        for (int i = 0; i < ButtonCount(); i++)
        {
            bool held = pressedButton == i && hoveredButton == i;
            PixelButton.Draw(ButtonX(), ButtonTop(i), ButtonLabel(i), selectedButton == i, held);
        }
        PixelButton.DrawSelection(ButtonX(), ButtonTop(selectedButton));

        GUI.color = previousColor;
        GUI.matrix = previousMatrix;
    }

    private void DrawBanner(string title)
    {
        int titleWidth = PixelFont.Measure(title);
        int bannerWidth = InventoryPixelArt.BannerBorder.horizontal + titleWidth + 6;
        float x = Mathf.Floor(-bannerWidth * 0.5f);
        bannerStyle.Draw(new Rect(x, 0f, bannerWidth, BannerHeight), false, false, false, false);
        PixelFont.Draw(x + InventoryPixelArt.BannerBorder.left + 3, 4f, title, Ink, InkShadow);
    }

    // Two columns centred as a block: gold keys right-aligned against parchment actions.
    private static void DrawKeybinds()
    {
        string[,] binds = Keybinds;
        int rows = binds.GetLength(0);
        int keyWidth = 0;
        int actionWidth = 0;
        for (int i = 0; i < rows; i++)
        {
            keyWidth = Mathf.Max(keyWidth, PixelFont.Measure(binds[i, 0]));
            actionWidth = Mathf.Max(actionWidth, PixelFont.Measure(binds[i, 1]));
        }

        float left = Mathf.Floor(-(keyWidth + ColumnGap + actionWidth) * 0.5f);
        float actionX = left + keyWidth + ColumnGap;
        for (int i = 0; i < rows; i++)
        {
            float y = ListTop + i * RowHeight;
            string key = binds[i, 0];
            PixelFont.Draw(left + keyWidth - PixelFont.Measure(key), y, key, Gold, Outline);
            PixelFont.Draw(actionX, y, binds[i, 1], Parchment, Outline);
        }
    }

    private void BuildStyles()
    {
        if (bannerStyle != null && bannerStyle.normal.background != null)
        {
            return;
        }

        bannerStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.BannerTexture, InventoryPixelArt.BannerBorder);
    }
}
