using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Esc pauses the game: the scene dims behind a parchment "PAUSED" banner, MAX FPS and BRIGHTNESS
// sliders and wooden KEYBINDS and HOME buttons, drawn with the inventory HUD's pixel art and
// PixelFont. W/S (arrows) walk the selection up through the buttons into the sliders and A/D
// move the selected slider (MAX FPS when a button is selected); the mouse clicks or drags either.
// BRIGHTNESS applies live while it moves (BrightnessSetting). KEYBINDS swaps the menu for a list
// of every control; HOME reloads the scene onto the title screen.
// Runs before InventoryInspection so Esc closes an open inspection instead of pausing.
[DefaultExecutionOrder(-200)]
public class PauseMenu : MonoBehaviour
{
    public static bool IsPaused { get; private set; }

    // Screen pixels per art pixel at 1280x720; rounded to a whole number at any resolution.
    [SerializeField]
    private int pixelSize = 4;

    [SerializeField, Range(0f, 1f)]
    private float dimAlpha = 0.65f;

    private enum View { Main, Keybinds }

    private const float FadeDuration = 0.15f;
    private const string Title = "PAUSED";
    private const string KeybindsTitle = "KEYBINDS";
    private const string KeybindsLabel = "KEYBINDS";
    private const string HomeLabel = "HOME";
    private const string BackLabel = "BACK";
    private const string FrameRateTitle = "MAX FPS";
    private const string BrightnessTitle = "BRIGHTNESS";
    private const int FrameRateSlider = 0;
    private const int BrightnessSlider = 1;
    private const int SliderCount = 2;
    private const string FrameRateKey = "PauseMenu.MaxFps";
    private const int Unlimited = -1;

    // Slider stops, lowest first. Unlimited matches Application.targetFrameRate's "no cap".
    private static readonly int[] FrameRateStops = { 30, 45, 60, 75, 90, 120, 144, 165, 240, Unlimited };

    // Every control in the game: key on the left, what it does on the right.
    private static readonly string[,] Keybinds =
    {
        { "[WASD]", "MOVE" },
        { "[SPACE]", "JUMP / STACK LIGHTHOUSE" },
        { "[J] [L]", "TURN CAMERA" },
        { "[I]", "SHOW INVENTORY" },
        { "[E]", "INTERACT / TALK" },
        { "[ENTER]", "CONTINUE TALKING" },
        { "[DRAG]", "ARRANGE DOLPHIN LETTERS" },
        { "[1-5]", "OPEN ITEM" },
        { "[H]", "SHOW CONTROLS" },
        { "[ESC]", "PAUSE" },
        { "[`]", "DEBUG TOOLS" },
    };

    // Layout in art pixels, measured down from the menu origin. Track and knob sizes
    // match InventoryPixelArt.SliderTrack and SliderKnob.
    private const int BannerHeight = 14;
    private const int SectionGap = 6;
    private const int SliderWidth = 79;
    private const int TrackHeight = 6;
    private const int KnobWidth = 7;
    private const int KnobHeight = 10;
    private const int ButtonWidth = PixelButton.Width;
    private const int ButtonHeight = PixelButton.Height;
    private const int ButtonGap = 3;
    private const int SliderTop = BannerHeight + SectionGap;
    // Sliders stack this far apart: label, knob, then a small gap before the next label.
    private const int SliderGap = 4;
    private const int SliderPitch = PixelFont.CapHeight + 3 + KnobHeight + SliderGap;
    private const int KeybindsButtonTop = SliderTop + SliderCount * SliderPitch - SliderGap + SectionGap;
    private const int HomeButtonTop = KeybindsButtonTop + ButtonHeight + ButtonGap;
    private const int MenuHeight = HomeButtonTop + ButtonHeight;

    private const int ListTop = BannerHeight + SectionGap;
    private const int RowHeight = PixelFont.CapHeight + 4;
    private const int ColumnGap = 6;

    private static readonly Color Ink = new Color32(59, 36, 22, 255);
    private static readonly Color InkShadow = new Color32(200, 168, 114, 140);
    private static readonly Color Parchment = new Color32(233, 214, 168, 255);
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color Outline = new Color32(26, 15, 10, 220);

    private float previousTimeScale = 1f;
    private float opacity;
    private View view;
    // Index into the current view's buttons; arrows/W/S or the mouse move it, Enter presses it.
    private int selectedButton;
    // Index into the current view's buttons, or -1.
    private int hoveredButton = -1;
    // The button the mouse went down on and has not been released yet, or -1.
    private int pressedButton = -1;
    // Slider under the mouse, being dragged, or holding the keyboard selection; -1 for none.
    private int hoveredSlider = -1;
    private int draggingSlider = -1;
    private int focusedSlider = -1;
    private int frameRateStop;
    private int brightnessStop;
    private GUIStyle bannerStyle;
    private GUIStyle trackStyle;
    private GUIStyle fillStyle;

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
        frameRateStop = NearestStop(PlayerPrefs.GetInt(FrameRateKey, Unlimited));
        ApplyFrameRate();
        BrightnessSetting.Load();
        brightnessStop = BrightnessSetting.NearestStop(BrightnessSetting.Value);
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
            if (IsPaused && view == View.Keybinds)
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
        }

        opacity = Mathf.MoveTowards(opacity, IsPaused ? 1f : 0f, Time.unscaledDeltaTime / FadeDuration);

        Mouse mouse = Mouse.current;
        if (!IsPaused)
        {
            hoveredButton = -1;
            pressedButton = -1;
            hoveredSlider = -1;
            draggingSlider = -1;
            return;
        }

        if (keyboard != null && view == View.Main)
        {
            // A/D move the selected slider, or MAX FPS while a button holds the selection.
            int slider = focusedSlider >= 0 ? focusedSlider : FrameRateSlider;
            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
            {
                SetSliderStop(slider, CurrentStop(slider) - 1);
            }
            if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
            {
                SetSliderStop(slider, CurrentStop(slider) + 1);
            }
        }

        if (keyboard != null)
        {
            // Up from the first button climbs into the sliders; down from the last slider drops back.
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
            {
                if (focusedSlider >= 0) focusedSlider = Mathf.Max(0, focusedSlider - 1);
                else if (view == View.Main && selectedButton == 0) focusedSlider = SliderCount - 1;
                else selectedButton = Mathf.Max(0, selectedButton - 1);
            }
            if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
            {
                if (focusedSlider >= 0)
                {
                    focusedSlider++;
                    if (focusedSlider >= SliderCount)
                    {
                        focusedSlider = -1;
                        selectedButton = 0;
                    }
                }
                else selectedButton = Mathf.Min(ButtonCount() - 1, selectedButton + 1);
            }
            if (focusedSlider < 0 && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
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
        int buttons = ButtonCount();
        for (int i = 0; i < buttons; i++)
        {
            if (ArtToScreen(new Rect(ButtonX(), ButtonTop(i), ButtonWidth, ButtonHeight)).Contains(pointer))
            {
                hoveredButton = i;
            }
        }
        // Only a moving or clicking mouse takes the selection, so a parked cursor never fights the keys.
        if (hoveredButton >= 0 && (mouse.delta.ReadValue().sqrMagnitude > 0f || mouse.leftButton.wasPressedThisFrame))
        {
            selectedButton = hoveredButton;
            focusedSlider = -1;
        }
        hoveredSlider = -1;
        for (int i = 0; view == View.Main && i < SliderCount; i++)
        {
            if (SliderRect(i).Contains(pointer))
            {
                hoveredSlider = i;
            }
        }
        if (mouse.leftButton.wasPressedThisFrame)
        {
            pressedButton = hoveredButton;
            draggingSlider = hoveredSlider;
            if (hoveredSlider >= 0) focusedSlider = hoveredSlider;
        }

        if (draggingSlider >= 0)
        {
            // Clicking the track jumps to the nearest stop; holding drags the knob between stops.
            SetSliderStop(draggingSlider, StopAt(draggingSlider, pointer.x));
            if (!mouse.leftButton.isPressed) draggingSlider = -1;
        }

        if (mouse.leftButton.wasReleasedThisFrame)
        {
            // Like any button, it fires on release and only if the press started on it.
            int clicked = pressedButton >= 0 && pressedButton == hoveredButton ? pressedButton : -1;
            pressedButton = -1;
            if (clicked >= 0)
            {
                Click(clicked);
            }
        }
    }

    private void Click(int button)
    {
        if (view == View.Keybinds)
        {
            ShowView(View.Main);
        }
        else if (button == 0)
        {
            ShowView(View.Keybinds);
        }
        else
        {
            GoHome();
        }
    }

    private void ShowView(View next)
    {
        view = next;
        selectedButton = 0;
        hoveredButton = -1;
        pressedButton = -1;
        hoveredSlider = -1;
        draggingSlider = -1;
        focusedSlider = -1;
    }

    private void Pause()
    {
        IsPaused = true;
        ShowView(View.Main);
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

    private void SetFrameRateStop(int stop)
    {
        stop = Mathf.Clamp(stop, 0, FrameRateStops.Length - 1);
        if (stop == frameRateStop)
        {
            return;
        }
        frameRateStop = stop;
        PlayerPrefs.SetInt(FrameRateKey, FrameRateStops[stop]);
        ApplyFrameRate();
    }

    private void SetBrightnessStop(int stop)
    {
        stop = Mathf.Clamp(stop, 0, BrightnessSetting.StopCount - 1);
        if (stop == brightnessStop)
        {
            return;
        }
        brightnessStop = stop;
        // Saved and applied straight away, so dragging previews the brightness live.
        BrightnessSetting.Set(BrightnessSetting.StopValue(stop));
    }

    private void SetSliderStop(int slider, int stop)
    {
        if (slider == BrightnessSlider) SetBrightnessStop(stop);
        else SetFrameRateStop(stop);
    }

    private int CurrentStop(int slider)
    {
        return slider == BrightnessSlider ? brightnessStop : frameRateStop;
    }

    private static int StopCount(int slider)
    {
        return slider == BrightnessSlider ? BrightnessSetting.StopCount : FrameRateStops.Length;
    }

    private static string BrightnessText(float brightness)
    {
        return Mathf.RoundToInt(brightness * 100f) + "%";
    }

    private void ApplyFrameRate()
    {
        // Any vsync count overrides targetFrameRate, so the cap only holds with vsync off.
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = FrameRateStops[frameRateStop];
    }

    // Saved rates that are no longer a stop snap to the closest one.
    private static int NearestStop(int frameRate)
    {
        if (frameRate <= 0)
        {
            return FrameRateStops.Length - 1;
        }

        int nearest = 0;
        for (int i = 1; i < FrameRateStops.Length; i++)
        {
            int stop = FrameRateStops[i];
            if (stop > 0 && Mathf.Abs(stop - frameRate) < Mathf.Abs(FrameRateStops[nearest] - frameRate))
            {
                nearest = i;
            }
        }
        return nearest;
    }

    private static string FrameRateText(int frameRate)
    {
        return frameRate > 0 ? frameRate.ToString() : "UNLIMITED";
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
        return view == View.Main ? MenuHeight : BackButtonTop() + ButtonHeight;
    }

    private int ButtonCount()
    {
        return view == View.Main ? 2 : 1;
    }

    private float ButtonTop(int button)
    {
        if (view == View.Keybinds)
        {
            return BackButtonTop();
        }
        return button == 0 ? KeybindsButtonTop : HomeButtonTop;
    }

    private string ButtonLabel(int button)
    {
        if (view == View.Keybinds)
        {
            return BackLabel;
        }
        return button == 0 ? KeybindsLabel : HomeLabel;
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

    private static float SliderX()
    {
        return Mathf.Floor(-SliderWidth * 0.5f);
    }

    // Top of a slider's label, knob and groove, in art pixels.
    private static float SliderLabelTop(int slider)
    {
        return SliderTop + slider * SliderPitch;
    }

    private static float KnobTop(int slider)
    {
        return SliderLabelTop(slider) + PixelFont.CapHeight + 3;
    }

    private static float TrackTop(int slider)
    {
        return KnobTop(slider) + (KnobHeight - TrackHeight) / 2;
    }

    // Left edge of the knob at a stop, in art pixels.
    private static float KnobX(int slider, int stop)
    {
        return SliderX() + Mathf.Round(stop * (SliderWidth - KnobWidth) / (float)(StopCount(slider) - 1));
    }

    // Nearest stop to a screen x position.
    private int StopAt(int slider, float screenX)
    {
        float artX = (screenX - MenuOrigin().x) / PixelScale();
        float t = (artX - SliderX() - KnobWidth * 0.5f) / (SliderWidth - KnobWidth);
        return Mathf.RoundToInt(Mathf.Clamp01(t) * (StopCount(slider) - 1));
    }

    // Hit areas in screen pixels, matching where OnGUI draws them.
    private Rect SliderRect(int slider)
    {
        return ArtToScreen(new Rect(SliderX(), KnobTop(slider), SliderWidth, KnobHeight));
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

        int p = PixelScale();
        Vector2 origin = MenuOrigin();
        // Draw in art pixels: one GUI unit is one art pixel, an exact p x p block on screen.
        GUI.matrix = Matrix4x4.TRS(new Vector3(origin.x, origin.y, 0f), Quaternion.identity, new Vector3(p, p, 1f));
        GUI.color = new Color(1f, 1f, 1f, previousColor.a * opacity);

        if (view == View.Main)
        {
            DrawBanner(Title);
            DrawSlider(FrameRateSlider, FrameRateTitle, FrameRateText(FrameRateStops[frameRateStop]));
            DrawSlider(BrightnessSlider, BrightnessTitle, BrightnessText(BrightnessSetting.StopValue(brightnessStop)));
        }
        else
        {
            DrawBanner(KeybindsTitle);
            DrawKeybinds();
        }

        for (int i = 0; i < ButtonCount(); i++)
        {
            bool held = pressedButton == i && hoveredButton == i;
            PixelButton.Draw(ButtonX(), ButtonTop(i), ButtonLabel(i), focusedSlider < 0 && selectedButton == i, held);
        }
        if (focusedSlider < 0)
        {
            PixelButton.DrawSelection(ButtonX(), ButtonTop(selectedButton));
        }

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

    // A title ("MAX FPS", "BRIGHTNESS") and its value over a groove; gold fills it up to the knob.
    // The keyboard-selected slider gets a gold title, a ">" marker and a lit knob.
    private void DrawSlider(int slider, string title, string value)
    {
        float x = SliderX();
        float top = SliderLabelTop(slider);
        bool focused = focusedSlider == slider;
        if (focused)
        {
            PixelFont.Draw(x - PixelFont.Measure(">") - 2, top, ">", Gold, Outline);
        }
        PixelFont.Draw(x, top, title, focused ? Gold : Parchment, Outline);
        PixelFont.Draw(x + SliderWidth - PixelFont.Measure(value), top, value, Gold, Outline);

        float trackTop = TrackTop(slider);
        trackStyle.Draw(new Rect(x, trackTop, SliderWidth, TrackHeight), false, false, false, false);
        float knobX = KnobX(slider, CurrentStop(slider));
        float fillWidth = knobX - x + Mathf.Ceil(KnobWidth * 0.5f);
        // At the first stop the fill is narrower than its own end caps and hides under the knob.
        if (fillWidth >= InventoryPixelArt.SliderBorder.horizontal)
        {
            fillStyle.Draw(new Rect(x, trackTop, fillWidth, TrackHeight), false, false, false, false);
        }

        bool lit = focused || hoveredSlider == slider || draggingSlider == slider;
        Texture2D knob = lit ? InventoryPixelArt.SliderKnobLitTexture : InventoryPixelArt.SliderKnobTexture;
        GUI.DrawTexture(new Rect(knobX, KnobTop(slider), KnobWidth, KnobHeight), knob);
    }

    // Two columns centred as a block: gold keys right-aligned against parchment actions.
    private static void DrawKeybinds()
    {
        int rows = Keybinds.GetLength(0);
        int keyWidth = 0;
        int actionWidth = 0;
        for (int i = 0; i < rows; i++)
        {
            keyWidth = Mathf.Max(keyWidth, PixelFont.Measure(Keybinds[i, 0]));
            actionWidth = Mathf.Max(actionWidth, PixelFont.Measure(Keybinds[i, 1]));
        }

        float left = Mathf.Floor(-(keyWidth + ColumnGap + actionWidth) * 0.5f);
        float actionX = left + keyWidth + ColumnGap;
        for (int i = 0; i < rows; i++)
        {
            float y = ListTop + i * RowHeight;
            string key = Keybinds[i, 0];
            PixelFont.Draw(left + keyWidth - PixelFont.Measure(key), y, key, Gold, Outline);
            PixelFont.Draw(actionX, y, Keybinds[i, 1], Parchment, Outline);
        }
    }

    private void BuildStyles()
    {
        if (bannerStyle != null && bannerStyle.normal.background != null)
        {
            return;
        }

        bannerStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.BannerTexture, InventoryPixelArt.BannerBorder);
        trackStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.SliderTrackTexture, InventoryPixelArt.SliderBorder);
        fillStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.SliderFillTexture, InventoryPixelArt.SliderBorder);
    }
}
