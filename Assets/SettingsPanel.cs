using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// The game's frame-rate cap and vsync: MAX FPS and VSYNC on the settings' GRAPHICS page, kept in
// PlayerPrefs (the cap under the pause menu's old key) and applied at once. Unlimited is
// Application.targetFrameRate's "no cap". With vsync on the screen's refresh sets the pace and the
// cap waits, saved, for it to be turned off.
public static class FrameRateSetting
{
    public const string PrefsKey = "PauseMenu.MaxFps";
    public const string VSyncKey = "Settings.VSync";
    public const int Unlimited = -1;
    public static readonly int[] Stops = { 30, 45, 60, 75, 90, 120, 144, 165, 240, Unlimited };

    public static int Stop { get; private set; } = Stops.Length - 1;
    public static bool VSync { get; private set; }
    public static int Value => Stops[Stop];
    public static string Text => Value > 0 ? Value.ToString() : "UNLIMITED";

    public static void Load()
    {
        Stop = NearestStop(PlayerPrefs.GetInt(PrefsKey, Unlimited));
        VSync = PlayerPrefs.GetInt(VSyncKey, 0) != 0;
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

    public static void SetVSync(bool on)
    {
        if (on == VSync) return;
        VSync = on;
        PlayerPrefs.SetInt(VSyncKey, on ? 1 : 0);
        Apply();
    }

    private static void Apply()
    {
        // Any vsync count overrides targetFrameRate, so the cap only holds with vsync off.
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        Application.targetFrameRate = VSync ? Unlimited : Value;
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

// The SETTINGS page, shared by the title screen and the pause menu, with two pages of its own that
// slide in from its buttons: GRAPHICS (MAX FPS, VSYNC, BRIGHTNESS) and SOUND (SFX, AMBIENCE, MUSIC).
// The main page has the GRAPHICS and SOUND buttons and MOUSE SENSITIVITY, then BACK. Every board is
// dark wood under a parchment banner with its page's name, drawn with the pause menu's pixel art and
// PixelFont; every other row is a slider (VSYNC is a pair: OFF and ON).
//
// Mouse: click or drag a slider, click a button. The keys work too, unannounced: W/S (arrows) pick
// a row, A/D change it (on a pair: pick one; on GRAPHICS or SOUND, D opens it), Enter flips a pair,
// opens a page or presses BACK. BACK (or Escape, the owner's Esc) on GRAPHICS or SOUND slides back
// to the main page; BACK on the main page makes Update say so and the owner closes it, as on Esc.
// Changes apply and save at once.
//
// It sits in the middle of the screen, as big a whole-number pixel scale as fits (up to the
// owner's). Changing page, the board slides off to one side as the next comes in from the other,
// fading across (SlideSeconds).
public sealed class SettingsPanel
{
    public enum Page { Main, Graphics, Sound }
    public enum Row { Graphics, Sound, Sensitivity, MaxFps, VSync, Brightness, Sfx, Ambience, Music, Back }
    private enum Kind { Slider, Pair, Link, Back }

    // Each page's rows, top to bottom; BACK ends every page.
    private static readonly Row[][] PageRows =
    {
        new[] { Row.Graphics, Row.Sound, Row.Sensitivity, Row.Back },
        new[] { Row.MaxFps, Row.VSync, Row.Brightness, Row.Back },
        new[] { Row.Sfx, Row.Ambience, Row.Music, Row.Back },
    };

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
    private const int LinkPitch = ToggleHeight + RowGap;
    // The GRAPHICS page is the tallest; every board is that tall, BACK at the same place on each.
    public const int ContentHeight = SliderPitch * 2 + TogglePitch;
    private const int BackTop = FirstRow + ContentHeight + 1;
    public const int Height = BackTop + PixelButton.Height + Pad;
    // Changing page: how long the slide takes and how far (a share of the board's width) it goes.
    public const float SlideSeconds = 0.25f;
    private const float SlideTravel = 0.6f;

    public const string Title = "SETTINGS";
    public static readonly string[] PageTitles = { Title, "GRAPHICS", "SOUND" };
    private static readonly string[] RowTitles =
        { "GRAPHICS", "SOUND", "MOUSE SENSITIVITY", "MAX FPS", "VSYNC", "BRIGHTNESS", "SFX", "AMBIENCE", "MUSIC", "BACK" };

    private static readonly Color Ink = new Color32(59, 36, 22, 255);
    private static readonly Color InkShadow = new Color32(200, 168, 114, 140);
    private static readonly Color Parchment = new Color32(233, 214, 168, 255);
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color Muted = new Color32(160, 138, 104, 255);
    private static readonly Color Outline = new Color32(26, 15, 10, 220);
    private static readonly Color Frame = new Color32(26, 15, 10, 245);
    private static readonly Color Wood = new Color32(92, 58, 33, 245);
    private static readonly Color Well = new Color32(36, 25, 19, 235);

    // The page showing, the row W/S are on (an index into its rows), the one under the mouse, the
    // slider being dragged and the button pressed with the mouse and not yet let go (-1 for none).
    public Page CurrentPage { get; private set; }
    public int Focus { get; private set; }
    public Row Focused => PageRows[(int)CurrentPage][Focus];
    private int hovered = -1;
    private int dragging = -1;
    private int pressed = -1;
    // The page sliding away, when the slide started (-1 for none) and which way (+1 deeper in).
    private Page slideFrom;
    private float slideStart = -1f;
    private int slideDirection = 1;
    private GUIStyle bannerStyle, trackStyle, fillStyle, boxStyle, litBoxStyle;

    public static IReadOnlyList<Row> RowsOf(Page page) => PageRows[(int)page];

    // Freshly opened: the main page, on its first row, nothing held.
    public void Open()
    {
        CurrentPage = Page.Main;
        Focus = 0;
        hovered = dragging = pressed = -1;
        slideStart = -1f;
    }

    // Slides to page; back on the main page, the button that led away stays picked.
    public void ShowPage(Page page)
    {
        if (page == CurrentPage) return;
        slideFrom = CurrentPage;
        slideDirection = page == Page.Main ? -1 : 1;
        slideStart = Time.unscaledTime;
        CurrentPage = page;
        Focus = page != Page.Main ? 0 : Mathf.Max(0, Array.IndexOf(PageRows[0], slideFrom == Page.Graphics ? Row.Graphics : Row.Sound));
        hovered = dragging = pressed = -1;
    }

    // The owner's Esc: from GRAPHICS or SOUND back to the main page (true); false on the main page,
    // where the owner closes the settings.
    public bool Escape()
    {
        if (CurrentPage == Page.Main) return false;
        ShowPage(Page.Main);
        return true;
    }

    // The scale it draws at: the owner's, or less so the whole board fits the screen.
    public static int PixelScale(int wanted) =>
        Mathf.Max(1, Mathf.Min(wanted, Mathf.FloorToInt(Screen.height * 0.94f / Height), Screen.width / Width));

    // The board's top-left on screen (IMGUI, top-left origin), snapped to whole pixels.
    public static Vector2 Origin(int p) =>
        new Vector2(Mathf.Round((Screen.width - Width * p) * 0.5f), Mathf.Round((Screen.height - Height * p) * 0.5f));

    private static Kind KindOf(Row row)
    {
        switch (row)
        {
            case Row.Graphics:
            case Row.Sound: return Kind.Link;
            case Row.VSync: return Kind.Pair;
            case Row.Back: return Kind.Back;
            default: return Kind.Slider;
        }
    }

    private static int Pitch(Row row)
    {
        switch (KindOf(row))
        {
            case Kind.Slider: return SliderPitch;
            case Kind.Pair: return TogglePitch;
            case Kind.Link: return LinkPitch;
            default: return 0;
        }
    }

    // The page a row is on (BACK: every page; the main one).
    public static Page PageOf(Row row)
    {
        for (int page = 0; page < PageRows.Length; page++)
            if (row != Row.Back && Array.IndexOf(PageRows[page], row) >= 0) return (Page)page;
        return Page.Main;
    }

    // A row's top on its page, in art pixels.
    public static int RowTop(Row row)
    {
        if (row == Row.Back) return BackTop;
        int top = FirstRow;
        foreach (Row above in PageRows[(int)PageOf(row)])
        {
            if (above == row) break;
            top += Pitch(above);
        }
        return top;
    }

    private static int ControlTop(Row row) => RowTop(row) + PixelFont.CapHeight + LabelGap;
    private static Rect SliderArt(Row row) => new Rect(Pad, ControlTop(row), ContentWidth, KnobHeight);
    // A pair's buttons: 0 the left one (KEYBOARD, OFF), 1 the right (MOUSE+KEYS, ON).
    private static Rect PairArt(Row row, int option)
    {
        float width = (ContentWidth - ToggleGap) * 0.5f;
        return new Rect(Pad + option * (width + ToggleGap), ControlTop(row), Mathf.Floor(width), ToggleHeight);
    }
    private static Rect LinkArt(Row row) => new Rect(Pad, RowTop(row), ContentWidth, ToggleHeight);
    private static Rect BackArt => new Rect(Mathf.Floor((Width - PixelButton.Width) * 0.5f), BackTop, PixelButton.Width, PixelButton.Height);

    // Where pointing at a row counts.
    private static Rect HitArt(Row row)
    {
        switch (KindOf(row))
        {
            case Kind.Pair: return Rect.MinMaxRect(PairArt(row, 0).xMin, PairArt(row, 0).yMin, PairArt(row, 1).xMax, PairArt(row, 1).yMax);
            case Kind.Link: return LinkArt(row);
            case Kind.Back: return BackArt;
            default: return SliderArt(row);
        }
    }

    private static Rect ToScreen(Rect art, int p)
    {
        Vector2 o = Origin(p);
        return new Rect(o.x + art.x * p, o.y + art.y * p, art.width * p, art.height * p);
    }

    // Where a row's control sits on screen (tests click there): a slider's track, a pair's button,
    // a page button, BACK.
    public static Rect SliderRect(Row row, int p) => ToScreen(SliderArt(row), p);
    public static Rect PairRect(Row row, int option, int p) => ToScreen(PairArt(row, option), p);
    public static Rect LinkRect(Row row, int p) => ToScreen(LinkArt(row), p);
    public static Rect BackRect(int p) => ToScreen(BackArt, p);

    // ---- Values -------------------------------------------------------------------------------

    private static VolumeSetting VolumeOf(Row row) =>
        row == Row.Music ? MusicSetting.Setting : row == Row.Sfx ? SfxSetting.Setting : row == Row.Ambience ? AmbienceSetting.Setting : null;

    public static int StopCount(Row row)
    {
        if (VolumeOf(row) != null) return VolumeSetting.StopCount;
        switch (row)
        {
            case Row.MaxFps: return FrameRateSetting.Stops.Length;
            case Row.Brightness: return BrightnessSetting.StopCount;
            case Row.Sensitivity: return ControlSettings.SensitivityStops.Length;
            default: return 2;
        }
    }

    public static int CurrentStop(Row row)
    {
        VolumeSetting volume = VolumeOf(row);
        if (volume != null) return volume.Stop;
        switch (row)
        {
            case Row.MaxFps: return FrameRateSetting.Stop;
            case Row.Brightness: return BrightnessSetting.NearestStop(BrightnessSetting.Value);
            case Row.Sensitivity: return ControlSettings.NearestStop(ControlSettings.SensitivityStops, ControlSettings.Sensitivity);
            case Row.VSync: return FrameRateSetting.VSync ? 1 : 0;
            default: return 0;
        }
    }

    public static void SetStop(Row row, int stop)
    {
        stop = Mathf.Clamp(stop, 0, StopCount(row) - 1);
        if (stop == CurrentStop(row)) return;
        VolumeSetting volume = VolumeOf(row);
        if (volume != null)
        {
            volume.SetStop(stop);
            // A sound at the new SFX volume, so the change can be heard.
            if (row == Row.Sfx) GameSfx.Play(GameSfx.Cue.HouseFound);
            return;
        }
        switch (row)
        {
            case Row.MaxFps: FrameRateSetting.SetStop(stop); break;
            case Row.Brightness: BrightnessSetting.Set(BrightnessSetting.StopValue(stop)); break;
            case Row.Sensitivity: ControlSettings.SetSensitivity(ControlSettings.SensitivityStops[stop]); break;
            case Row.VSync: FrameRateSetting.SetVSync(stop == 1); break;
        }
    }

    public static string ValueText(Row row)
    {
        VolumeSetting volume = VolumeOf(row);
        if (volume != null) return Percent(volume.Volume);
        switch (row)
        {
            // With vsync on the cap waits; the screen sets the pace.
            case Row.MaxFps: return FrameRateSetting.VSync ? "VSYNC" : FrameRateSetting.Text;
            case Row.Brightness: return Percent(BrightnessSetting.Value);
            case Row.Sensitivity: return Percent(ControlSettings.Sensitivity);
            default: return "";
        }
    }

    // What a pair's buttons say, left (0) and right (1): VSYNC's OFF and ON.
    public static string PairLabel(Row row, int option) => option == 0 ? "OFF" : "ON";

    private static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";

    // ---- Input --------------------------------------------------------------------------------

    // One frame of keys and mouse (either may be null) at scale p. True when BACK was pressed on
    // the main page.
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

    // Keys: move -1 up / +1 down a row, change -1 left / +1 right, confirm (Enter). True on BACK on
    // the main page.
    public bool HandleKeys(int move, int change, bool confirm)
    {
        Row[] rows = PageRows[(int)CurrentPage];
        if (move != 0) Focus = Mathf.Clamp(Focus + move, 0, rows.Length - 1);
        Row row = rows[Focus];
        switch (KindOf(row))
        {
            case Kind.Slider:
                if (change != 0) SetStop(row, CurrentStop(row) + change);
                break;
            case Kind.Pair:
                if (change != 0) SetStop(row, change < 0 ? 0 : 1);
                break;
            case Kind.Link:
                if (change > 0) return Press(row);
                break;
        }
        return confirm && Press(row);
    }

    // The mouse at a GUI point (top-left origin). True when BACK on the main page was clicked
    // (released on it).
    public bool HandlePointer(Vector2 pointer, int p, bool moved, bool down, bool held, bool released)
    {
        Row[] rows = PageRows[(int)CurrentPage];
        hovered = -1;
        for (int i = 0; i < rows.Length; i++)
            if (ToScreen(HitArt(rows[i]), p).Contains(pointer)) hovered = i;
        // Only a moving or clicking mouse takes the focus, so a parked cursor never fights the keys.
        if (hovered >= 0 && (moved || down)) Focus = hovered;
        if (down)
        {
            pressed = hovered;
            Kind kind = hovered >= 0 ? KindOf(rows[hovered]) : Kind.Back;
            dragging = hovered >= 0 && kind == Kind.Slider ? hovered : -1;
            if (hovered >= 0 && kind == Kind.Pair)
            {
                Row pair = rows[hovered];
                SetStop(pair, PairRect(pair, 0, p).Contains(pointer) ? 0 : PairRect(pair, 1, p).Contains(pointer) ? 1 : CurrentStop(pair));
            }
        }
        if (dragging >= 0)
        {
            // Clicking the track jumps to the nearest stop; holding drags the knob between stops.
            Row slider = rows[dragging];
            Rect track = SliderRect(slider, p);
            float t = (pointer.x - track.x - KnobWidth * p * 0.5f) / (track.width - KnobWidth * p);
            SetStop(slider, Mathf.RoundToInt(Mathf.Clamp01(t) * (StopCount(slider) - 1)));
            if (!held) dragging = -1;
        }
        if (!released) return false;
        int clicked = pressed >= 0 && pressed == hovered ? pressed : -1;
        pressed = -1;
        if (clicked < 0) return false;
        Kind clickedKind = KindOf(rows[clicked]);
        return (clickedKind == Kind.Link || clickedKind == Kind.Back) && Press(rows[clicked]);
    }

    // Enter on a row, or a click let go on its button: a page button opens its page, BACK goes back
    // (true from the main page), a pair flips.
    private bool Press(Row row)
    {
        switch (KindOf(row))
        {
            case Kind.Link:
                ShowPage(row == Row.Graphics ? Page.Graphics : Page.Sound);
                return false;
            case Kind.Back:
                if (CurrentPage == Page.Main) return true;
                ShowPage(Page.Main);
                return false;
            case Kind.Pair:
                SetStop(row, 1 - CurrentStop(row));
                return false;
            default:
                return false;
        }
    }

    // ---- Drawing ------------------------------------------------------------------------------

    // The board at scale p, faded by alpha (call from OnGUI on Repaint); while the page changes, the
    // old board and the new one sliding across.
    public void Draw(int p, float alpha)
    {
        if (Event.current != null && Event.current.type != EventType.Repaint) return;
        BuildStyles();
        Color previousColor = GUI.color;
        Matrix4x4 previousMatrix = GUI.matrix;
        float slide = slideStart < 0f ? 1f : Mathf.Clamp01((Time.unscaledTime - slideStart) / SlideSeconds);
        if (slide < 1f)
        {
            float eased = Mathf.SmoothStep(0f, 1f, slide);
            float travel = Width * SlideTravel * slideDirection;
            DrawBoard(slideFrom, p, -eased * travel, alpha * (1f - eased));
            DrawBoard(CurrentPage, p, (1f - eased) * travel, alpha * eased);
        }
        else DrawBoard(CurrentPage, p, 0f, alpha);
        GUI.color = previousColor;
        GUI.matrix = previousMatrix;
    }

    // One page's board, shift art pixels to the side; only the live page shows focus and hover.
    private void DrawBoard(Page page, int p, float shift, float alpha)
    {
        if (alpha <= 0f) return;
        Vector2 origin = Origin(p);
        GUI.matrix = Matrix4x4.TRS(new Vector3(origin.x + Mathf.Round(shift) * p, origin.y, 0f), Quaternion.identity, new Vector3(p, p, 1f));
        Fill(new Rect(0, 0, Width, Height), Frame, alpha);
        Fill(new Rect(1, 1, Width - 2, Height - 2), Wood, alpha);
        Fill(new Rect(3, 3, Width - 6, Height - 6), Well, alpha);
        GUI.color = new Color(1f, 1f, 1f, alpha);

        string title = PageTitles[(int)page];
        int titleWidth = PixelFont.Measure(title);
        int bannerWidth = InventoryPixelArt.BannerBorder.horizontal + titleWidth + 6;
        float bannerX = Mathf.Floor((Width - bannerWidth) * 0.5f);
        bannerStyle.Draw(new Rect(bannerX, Pad, bannerWidth, BannerHeight), false, false, false, false);
        PixelFont.Draw(bannerX + InventoryPixelArt.BannerBorder.left + 3, Pad + 4f, title, Fade(Ink, alpha), Fade(InkShadow, alpha));

        bool live = page == CurrentPage;
        Row[] rows = PageRows[(int)page];
        for (int i = 0; i < rows.Length; i++)
        {
            Row row = rows[i];
            bool focused = live && Focus == i;
            bool hover = live && hovered == i;
            Kind kind = KindOf(row);
            if (kind == Kind.Back)
            {
                Rect back = BackArt;
                PixelButton.Draw(back.x, back.y, "BACK", focused, live && pressed == i && hover);
                if (focused) PixelButton.DrawSelection(back.x, back.y);
                continue;
            }
            float top = RowTop(row);
            if (focused) PixelFont.Draw(Pad - PixelFont.Measure(">") - 2, kind == Kind.Link ? top + 6 : top, ">", Fade(Gold, alpha), Fade(Outline, alpha));
            if (kind == Kind.Link)
            {
                DrawLink(row, focused || hover, alpha);
                continue;
            }
            PixelFont.Draw(Pad, top, RowTitles[(int)row], Fade(focused ? Gold : Parchment, alpha), Fade(Outline, alpha));
            string value = ValueText(row);
            if (value.Length > 0) PixelFont.Draw(Pad + ContentWidth - PixelFont.Measure(value), top, value, Fade(Gold, alpha), Fade(Outline, alpha));
            if (kind == Kind.Pair) DrawPair(row, focused, alpha);
            else DrawSlider(row, focused || hover || live && dragging == i);
        }

    }

    // A groove, gold up to the knob; the knob lit while picked, hovered or dragged.
    private void DrawSlider(Row row, bool lit)
    {
        Rect slider = SliderArt(row);
        float trackTop = slider.y + (KnobHeight - TrackHeight) / 2;
        trackStyle.Draw(new Rect(slider.x, trackTop, slider.width, TrackHeight), false, false, false, false);
        int stops = StopCount(row);
        float knobX = slider.x + Mathf.Round(CurrentStop(row) * (slider.width - KnobWidth) / Mathf.Max(1f, stops - 1));
        float fillWidth = knobX - slider.x + Mathf.Ceil(KnobWidth * 0.5f);
        // At the first stop the fill is narrower than its own end caps and hides under the knob.
        if (fillWidth >= InventoryPixelArt.SliderBorder.horizontal)
            fillStyle.Draw(new Rect(slider.x, trackTop, fillWidth, TrackHeight), false, false, false, false);
        GUI.DrawTexture(new Rect(knobX, slider.y, KnobWidth, KnobHeight),
            lit ? InventoryPixelArt.SliderKnobLitTexture : InventoryPixelArt.SliderKnobTexture);
    }

    // A pair's two buttons side by side, the chosen one studded and gold.
    private void DrawPair(Row row, bool focused, float alpha)
    {
        int chosen = CurrentStop(row);
        for (int option = 0; option < 2; option++)
        {
            Rect box = PairArt(row, option);
            bool on = option == chosen;
            (on ? litBoxStyle : boxStyle).Draw(box, false, false, false, false);
            string label = PairLabel(row, option);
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

    // A page button the width of the board: its name, and an arrow at the far end; studded and gold
    // while picked or pointed at.
    private void DrawLink(Row row, bool lit, float alpha)
    {
        Rect box = LinkArt(row);
        (lit ? litBoxStyle : boxStyle).Draw(box, false, false, false, false);
        RectOffset border = InventoryPixelArt.SlotBorder;
        float y = box.y + border.top + Mathf.Floor((box.height - border.vertical - PixelFont.CapHeight) * 0.5f);
        PixelFont.Draw(box.x + border.left + 3, y, RowTitles[(int)row], Fade(lit ? Gold : Parchment, alpha), Fade(Outline, alpha));
        const string arrow = ">";
        PixelFont.Draw(box.xMax - border.right - 3 - PixelFont.Measure(arrow), y, arrow, Fade(lit ? Gold : Muted, alpha), Fade(Outline, alpha));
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
