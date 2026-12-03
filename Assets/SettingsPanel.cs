using UnityEngine;
using UnityEngine.InputSystem;

// The game's frame-rate cap: MAX FPS in SETTINGS, kept in PlayerPrefs (under the pause menu's old
// key) and applied at once. Unlimited is Application.targetFrameRate's "no cap".
public static class FrameRateSetting
{
    public const string PrefsKey = "PauseMenu.MaxFps";
    public const int Unlimited = -1;
    public static readonly int[] Stops = { 30, 45, 60, 75, 90, 120, 144, 165, 240, Unlimited };

    public static int Stop { get; private set; } = Stops.Length - 1;
    public static int Value => Stops[Stop];
    public static string Text => Value > 0 ? Value.ToString() : "UNLIMITED";

    public static void Load()
    {
        Stop = NearestStop(PlayerPrefs.GetInt(PrefsKey, Unlimited));
        Apply();
    }

    public static void SetStop(int stop)
    {
        stop = Mathf.Clamp(stop, 0, Stops.Length - 1);
        if (stop == Stop) return;
        Stop = stop;
        PlayerPrefs.SetInt(PrefsKey, Stops[stop]);
        Apply();
    }

    private static void Apply()
    {
        // Any vsync count overrides targetFrameRate, so the cap only holds with vsync off.
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = Value;
    }

    // Saved rates that are no longer a stop snap to the closest one.
    public static int NearestStop(int frameRate)
    {
        if (frameRate <= 0) return Stops.Length - 1;
        int nearest = 0;
        for (int i = 1; i < Stops.Length; i++)
        {
            int stop = Stops[i];
            if (stop > 0 && Mathf.Abs(stop - frameRate) < Mathf.Abs(Stops[nearest] - frameRate)) nearest = i;
        }
        return nearest;
    }
}

// The SETTINGS page, shared by the title screen and the pause menu: MAX FPS, BRIGHTNESS, CONTROLS,
// MOUSE SENSITIVITY, TURN SPEED and MUSIC (MusicSetting), then BACK, on a dark wooden board under a parchment banner,
// drawn with the pause menu's pixel art and PixelFont. Every row but CONTROLS is a slider; CONTROLS
// is a pair of buttons, KEYBOARD and MOUSE+KEYS, the chosen one lit (ControlSettings).
//
// Keys: W/S (arrows) pick a row, A/D change it (on CONTROLS: KEYBOARD / MOUSE+KEYS), Enter flips
// CONTROLS or presses BACK. Mouse (with the mouse controls): click or drag a slider, click a
// CONTROLS button or BACK. Changes apply and save at once. The owner closes it on Esc or when
// Update says BACK was pressed.
//
// It sits in the middle of the screen, as big a whole-number pixel scale as fits (up to the
// owner's).
public sealed class SettingsPanel
{
    public enum Row { MaxFps, Brightness, Controls, Sensitivity, TurnSpeed, Music, Back }
    public const int RowCount = 7;

    // Layout in art pixels, from the board's top-left.
    public const int Pad = 8;
    public const int ContentWidth = 120;
    public const int Width = ContentWidth + Pad * 2;
    private const int BannerHeight = 14;
    private const int SectionGap = 6;
    private const int LabelGap = 3;
    private const int RowGap = 5;
    private const int TrackHeight = 6;
    private const int KnobWidth = 7;
    private const int KnobHeight = 10;
    private const int ToggleHeight = 17;
    private const int ToggleGap = 4;
    private const int FirstRow = Pad + BannerHeight + SectionGap;
    private const int SliderPitch = PixelFont.CapHeight + LabelGap + KnobHeight + RowGap;
    private const int TogglePitch = PixelFont.CapHeight + LabelGap + ToggleHeight + RowGap;
    private const int BackTop = FirstRow + SliderPitch * 5 + TogglePitch + 1;
    private const int HelpTop = BackTop + PixelButton.Height + SectionGap;
    public const int Height = HelpTop + PixelFont.CapHeight + Pad;

    public const string Title = "SETTINGS";
    private static readonly string[] Titles = { "MAX FPS", "BRIGHTNESS", "CONTROLS", "MOUSE SENSITIVITY", "TURN SPEED", "MUSIC" };
    private const string KeysHelp = "[W/S] [A/D] CHANGE    [ESC] BACK";

    private static readonly Color Ink = new Color32(59, 36, 22, 255);
    private static readonly Color InkShadow = new Color32(200, 168, 114, 140);
    private static readonly Color Parchment = new Color32(233, 214, 168, 255);
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color Muted = new Color32(160, 138, 104, 255);
    private static readonly Color Outline = new Color32(26, 15, 10, 220);
    private static readonly Color Frame = new Color32(26, 15, 10, 245);
    private static readonly Color Wood = new Color32(92, 58, 33, 245);
    private static readonly Color Well = new Color32(36, 25, 19, 235);

    // The row W/S are on (Row), the one under the mouse, the slider being dragged, the button
    // pressed with the mouse and not yet let go (-1 for none).
    public int Focus { get; private set; }
    private int hovered = -1;
    private int dragging = -1;
    private int pressed = -1;
    private GUIStyle bannerStyle, trackStyle, fillStyle, boxStyle, litBoxStyle;

    // Freshly opened: on the first row, nothing held.
    public void Open()
    {
        Focus = 0;
        hovered = dragging = pressed = -1;
    }

    // The scale it draws at: the owner's, or less so the whole board fits the screen.
    public static int PixelScale(int wanted) =>
        Mathf.Max(1, Mathf.Min(wanted, Mathf.FloorToInt(Screen.height * 0.94f / Height), Screen.width / Width));

    // The board's top-left on screen (IMGUI, top-left origin), snapped to whole pixels.
    public static Vector2 Origin(int p) =>
        new Vector2(Mathf.Round((Screen.width - Width * p) * 0.5f), Mathf.Round((Screen.height - Height * p) * 0.5f));

    // Each row's top, in art pixels.
    public static int RowTop(int row)
    {
        if (row >= (int)Row.Back) return BackTop;
        int top = FirstRow;
        for (int i = 0; i < row; i++) top += i == (int)Row.Controls ? TogglePitch : SliderPitch;
        return top;
    }

    private static int ControlTop(int row) => RowTop(row) + PixelFont.CapHeight + LabelGap;
    private static Rect SliderArt(int row) => new Rect(Pad, ControlTop(row), ContentWidth, KnobHeight);
    // The CONTROLS buttons: 0 KEYBOARD, 1 MOUSE+KEYS.
    private static Rect ToggleArt(int option)
    {
        float width = (ContentWidth - ToggleGap) * 0.5f;
        return new Rect(Pad + option * (width + ToggleGap), ControlTop((int)Row.Controls), Mathf.Floor(width), ToggleHeight);
    }
    private static Rect BackArt => new Rect(Mathf.Floor((Width - PixelButton.Width) * 0.5f), BackTop, PixelButton.Width, PixelButton.Height);

    private static Rect ToScreen(Rect art, int p)
    {
        Vector2 o = Origin(p);
        return new Rect(o.x + art.x * p, o.y + art.y * p, art.width * p, art.height * p);
    }

    // Where a row's control sits on screen (tests click there): a slider's track, a CONTROLS
    // button (option 0 KEYBOARD, 1 MOUSE+KEYS), BACK.
    public static Rect SliderRect(Row row, int p) => ToScreen(SliderArt((int)row), p);
    public static Rect ToggleRect(int option, int p) => ToScreen(ToggleArt(option), p);
    public static Rect BackRect(int p) => ToScreen(BackArt, p);

    // ---- Values -------------------------------------------------------------------------------

    public static int StopCount(Row row)
    {
        switch (row)
        {
            case Row.MaxFps: return FrameRateSetting.Stops.Length;
            case Row.Brightness: return BrightnessSetting.StopCount;
            case Row.Sensitivity: return ControlSettings.SensitivityStops.Length;
            case Row.TurnSpeed: return ControlSettings.TurnSpeedStops.Length;
            case Row.Music: return MusicSetting.StopCount;
            default: return 2;
        }
    }

    public static int CurrentStop(Row row)
    {
        switch (row)
        {
            case Row.MaxFps: return FrameRateSetting.Stop;
            case Row.Brightness: return BrightnessSetting.NearestStop(BrightnessSetting.Value);
            case Row.Sensitivity: return ControlSettings.NearestStop(ControlSettings.SensitivityStops, ControlSettings.Sensitivity);
            case Row.TurnSpeed: return ControlSettings.NearestStop(ControlSettings.TurnSpeedStops, ControlSettings.TurnSpeed);
            case Row.Music: return MusicSetting.Stop;
            default: return ControlSettings.UsesMouse ? 1 : 0;
        }
    }

    public static void SetStop(Row row, int stop)
    {
        stop = Mathf.Clamp(stop, 0, StopCount(row) - 1);
        if (stop == CurrentStop(row)) return;
        switch (row)
        {
            case Row.MaxFps: FrameRateSetting.SetStop(stop); break;
            case Row.Brightness: BrightnessSetting.Set(BrightnessSetting.StopValue(stop)); break;
            case Row.Sensitivity: ControlSettings.SetSensitivity(ControlSettings.SensitivityStops[stop]); break;
            case Row.TurnSpeed: ControlSettings.SetTurnSpeed(ControlSettings.TurnSpeedStops[stop]); break;
            case Row.Music: MusicSetting.SetStop(stop); break;
            case Row.Controls: ControlSettings.Set(stop == 0 ? ControlMode.KeyboardOnly : ControlMode.MouseAndKeyboard); break;
        }
    }

    public static string ValueText(Row row)
    {
        switch (row)
        {
            case Row.MaxFps: return FrameRateSetting.Text;
            case Row.Brightness: return Percent(BrightnessSetting.Value);
            case Row.Sensitivity: return Percent(ControlSettings.Sensitivity);
            case Row.TurnSpeed: return Percent(ControlSettings.TurnSpeed);
            case Row.Music: return Percent(MusicSetting.Volume);
            default: return "";
        }
    }

    private static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";

    // ---- Input --------------------------------------------------------------------------------

    // One frame of keys and mouse (either may be null) at scale p. True when BACK was pressed.
    public bool Update(Keyboard keyboard, Mouse mouse, int p)
    {
        if (keyboard != null && HandleKeys(
                keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame ? -1 :
                keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame ? 1 : 0,
                keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame ? -1 :
                keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame ? 1 : 0,
                keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
            return true;
        if (mouse == null)
        {
            hovered = dragging = pressed = -1;
            return false;
        }
        Vector2 position = mouse.position.ReadValue();
        return HandlePointer(new Vector2(position.x, Screen.height - position.y), p,
            mouse.delta.ReadValue().sqrMagnitude > 0f, mouse.leftButton.wasPressedThisFrame,
            mouse.leftButton.isPressed, mouse.leftButton.wasReleasedThisFrame);
    }

    // Keys: move -1 up / +1 down a row, change -1 left / +1 right, confirm (Enter). True on BACK.
    public bool HandleKeys(int move, int change, bool confirm)
    {
        if (move != 0) Focus = Mathf.Clamp(Focus + move, 0, RowCount - 1);
        Row row = (Row)Focus;
        if (change != 0 && row != Row.Back)
            SetStop(row, row == Row.Controls ? (change < 0 ? 0 : 1) : CurrentStop(row) + change);
        if (!confirm) return false;
        if (row == Row.Back) return true;
        if (row == Row.Controls) SetStop(row, 1 - CurrentStop(row));
        return false;
    }

    // The mouse at a GUI point (top-left origin). True when BACK was clicked (released on it).
    public bool HandlePointer(Vector2 pointer, int p, bool moved, bool down, bool held, bool released)
    {
        hovered = -1;
        for (int row = 0; row < RowCount; row++)
        {
            Rect hit = row == (int)Row.Back ? BackRect(p) :
                row == (int)Row.Controls ? Rect.MinMaxRect(ToggleRect(0, p).xMin, ToggleRect(0, p).yMin, ToggleRect(1, p).xMax, ToggleRect(1, p).yMax) :
                SliderRect((Row)row, p);
            if (hit.Contains(pointer)) hovered = row;
        }
        // Only a moving or clicking mouse takes the focus, so a parked cursor never fights the keys.
        if (hovered >= 0 && (moved || down)) Focus = hovered;
        if (down)
        {
            pressed = hovered;
            dragging = hovered >= 0 && hovered != (int)Row.Back && hovered != (int)Row.Controls ? hovered : -1;
            if (hovered == (int)Row.Controls)
                SetStop(Row.Controls, ToggleRect(0, p).Contains(pointer) ? 0 : ToggleRect(1, p).Contains(pointer) ? 1 : CurrentStop(Row.Controls));
        }
        if (dragging >= 0)
        {
            // Clicking the track jumps to the nearest stop; holding drags the knob between stops.
            Rect track = SliderRect((Row)dragging, p);
            float t = (pointer.x - track.x - KnobWidth * p * 0.5f) / (track.width - KnobWidth * p);
            SetStop((Row)dragging, Mathf.RoundToInt(Mathf.Clamp01(t) * (StopCount((Row)dragging) - 1)));
            if (!held) dragging = -1;
        }
        if (!released) return false;
        bool back = pressed == (int)Row.Back && hovered == (int)Row.Back;
        pressed = -1;
        return back;
    }

    // ---- Drawing ------------------------------------------------------------------------------

    // The board at scale p, faded by alpha (call from OnGUI on Repaint).
    public void Draw(int p, float alpha)
    {
        if (Event.current != null && Event.current.type != EventType.Repaint) return;
        BuildStyles();
        Color previousColor = GUI.color;
        Matrix4x4 previousMatrix = GUI.matrix;
        Vector2 origin = Origin(p);
        GUI.matrix = Matrix4x4.TRS(new Vector3(origin.x, origin.y, 0f), Quaternion.identity, new Vector3(p, p, 1f));
        Fill(new Rect(0, 0, Width, Height), Frame, alpha);
        Fill(new Rect(1, 1, Width - 2, Height - 2), Wood, alpha);
        Fill(new Rect(3, 3, Width - 6, Height - 6), Well, alpha);
        GUI.color = new Color(1f, 1f, 1f, alpha);

        int titleWidth = PixelFont.Measure(Title);
        int bannerWidth = InventoryPixelArt.BannerBorder.horizontal + titleWidth + 6;
        float bannerX = Mathf.Floor((Width - bannerWidth) * 0.5f);
        bannerStyle.Draw(new Rect(bannerX, Pad, bannerWidth, BannerHeight), false, false, false, false);
        PixelFont.Draw(bannerX + InventoryPixelArt.BannerBorder.left + 3, Pad + 4f, Title, Fade(Ink, alpha), Fade(InkShadow, alpha));

        for (int row = 0; row < (int)Row.Back; row++)
        {
            bool focused = Focus == row;
            float top = RowTop(row);
            if (focused) PixelFont.Draw(Pad - PixelFont.Measure(">") - 2, top, ">", Fade(Gold, alpha), Fade(Outline, alpha));
            PixelFont.Draw(Pad, top, Titles[row], Fade(focused ? Gold : Parchment, alpha), Fade(Outline, alpha));
            string value = ValueText((Row)row);
            if (value.Length > 0) PixelFont.Draw(Pad + ContentWidth - PixelFont.Measure(value), top, value, Fade(Gold, alpha), Fade(Outline, alpha));
            if (row == (int)Row.Controls) DrawToggle(focused, alpha);
            else DrawSlider(row, focused, alpha);
        }

        bool held = pressed == (int)Row.Back && hovered == (int)Row.Back;
        Rect back = BackArt;
        PixelButton.Draw(back.x, back.y, "BACK", Focus == (int)Row.Back, held);
        if (Focus == (int)Row.Back) PixelButton.DrawSelection(back.x, back.y);
        PixelFont.Draw(Mathf.Floor((Width - PixelFont.Measure(KeysHelp)) * 0.5f), HelpTop, KeysHelp, Fade(Muted, alpha), Fade(Outline, alpha));

        GUI.color = previousColor;
        GUI.matrix = previousMatrix;
    }

    // A groove, gold up to the knob; the knob lit while picked, hovered or dragged.
    private void DrawSlider(int row, bool focused, float alpha)
    {
        Rect slider = SliderArt(row);
        float trackTop = slider.y + (KnobHeight - TrackHeight) / 2;
        trackStyle.Draw(new Rect(slider.x, trackTop, slider.width, TrackHeight), false, false, false, false);
        int stops = StopCount((Row)row);
        float knobX = slider.x + Mathf.Round(CurrentStop((Row)row) * (slider.width - KnobWidth) / Mathf.Max(1f, stops - 1));
        float fillWidth = knobX - slider.x + Mathf.Ceil(KnobWidth * 0.5f);
        // At the first stop the fill is narrower than its own end caps and hides under the knob.
        if (fillWidth >= InventoryPixelArt.SliderBorder.horizontal)
            fillStyle.Draw(new Rect(slider.x, trackTop, fillWidth, TrackHeight), false, false, false, false);
        bool lit = focused || hovered == row || dragging == row;
        GUI.DrawTexture(new Rect(knobX, slider.y, KnobWidth, KnobHeight),
            lit ? InventoryPixelArt.SliderKnobLitTexture : InventoryPixelArt.SliderKnobTexture);
    }

    // KEYBOARD and MOUSE+KEYS side by side, the chosen one studded and gold.
    private void DrawToggle(bool focused, float alpha)
    {
        int chosen = CurrentStop(Row.Controls);
        for (int option = 0; option < 2; option++)
        {
            Rect box = ToggleArt(option);
            bool on = option == chosen;
            (on ? litBoxStyle : boxStyle).Draw(box, false, false, false, false);
            string label = ControlSettings.Label(option == 0 ? ControlMode.KeyboardOnly : ControlMode.MouseAndKeyboard);
            RectOffset border = InventoryPixelArt.SlotBorder;
            float x = box.x + border.left + Mathf.Floor((box.width - border.horizontal - PixelFont.Measure(label)) * 0.5f);
            float y = box.y + border.top + Mathf.Floor((box.height - border.vertical - PixelFont.CapHeight) * 0.5f);
            PixelFont.Draw(x, y, label, Fade(on ? Gold : Muted, alpha), Fade(Outline, alpha));
            if (on && focused)
            {
                // A gold underline under the chosen one while the row is picked.
                Fill(new Rect(box.x + 3, box.yMax + 1, box.width - 6, 1), Gold, alpha);
            }
        }
    }

    private void BuildStyles()
    {
        if (bannerStyle != null && bannerStyle.normal.background != null) return;
        bannerStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.BannerTexture, InventoryPixelArt.BannerBorder);
        trackStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.SliderTrackTexture, InventoryPixelArt.SliderBorder);
        fillStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.SliderFillTexture, InventoryPixelArt.SliderBorder);
        boxStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.SlotTexture, InventoryPixelArt.SlotBorder);
        litBoxStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.SlotFilledTexture, InventoryPixelArt.SlotBorder);
    }

    private static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, color.a * alpha);

    private static void Fill(Rect rect, Color color, float alpha)
    {
        Color previous = GUI.color;
        GUI.color = Fade(color, alpha);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
