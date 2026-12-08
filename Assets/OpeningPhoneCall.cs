using UnityEngine;

// Ollie's phone call at the very start of the opening, before the boat sets off. The screen fades
// into a dark room (Resources/Story/dark_room) where the phone rings on the lit spot of the floor,
// flipping between its one-arc and two-arc pictures in bursts, over an "[E] ANSWER" prompt
// ("[E] OR [CLICK] ANSWER" with the mouse on; Enter answers too).
// Answering plays StoryScript.PhoneCall in the shared dialogue box, Ollie speaking with the phone
// as his portrait. Esc hangs up at any point, ringing or talking. While the call is on the boat is
// held where it set off (OpeningVoyage.Held); it lets go the moment the call ends, and the room
// fades off onto the boat already under way. TitleScreen ticks it and draws it from OnGUI.
public sealed class OpeningPhoneCall
{
    public enum Phase { Ringing, Talking, Over }

    public const string PhoneResource = "Story/Phone";
    public const string RoomResource = "Story/dark_room";
    // The dark room fades in over RoomFadeIn as the call starts. Once the call is over it stays
    // RoomHold, then fades over RoomFadeOut onto the boat, which set off when the call ended.
    public const float RoomFadeIn = 0.6f;
    public const float RoomHold = 0.3f;
    public const float RoomFadeOut = 1.2f;
    // Where the phone stands in the room (its foot, as shares of the picture across and down: the
    // lit spot on the floor) and its height as a share of the room's.
    private static readonly Vector2 FloorSpot = new Vector2(0.5f, 0.8f);
    private const float PhoneRoomShare = 0.32f;
    public const string KeyboardKeys = "[E]";
    public const string MouseKeys = "[E] OR [CLICK]";
    public const string Action = " ANSWER";
    public const string HangUpHint = "[ESC] HANG UP";
    // The phone texture is two frames stacked; its art is drawn in blocks of this many texels.
    public const int PhoneFrames = 2;
    public const int TexelsPerArtPixel = 4;
    // While Ollie talks, the phone's arcs flip this many times a second.
    public const float TalkFramesPerSecond = 6f;
    // It rings in bursts: flipping every RingFlip seconds for RingBurst, then quiet to RingCycle.
    public const float RingFlip = 0.12f;
    public const float RingBurst = 1.2f;
    public const float RingCycle = 2f;

    // Screen pixels per art pixel at 720p (rounded to a whole number), for the phone and the prompt.
    private const int PhoneScale = 2;
    private const int PromptScale = 3;
    private const float FadeSeconds = 0.4f;
    private static readonly Color KeyColor = new Color32(242, 211, 107, 255);
    private static readonly Color TextColor = new Color32(233, 214, 168, 255);
    private static readonly Color ShadowColor = new Color32(26, 15, 10, 230);

    private static Texture2D phone;
    private static Texture2D room;

    private readonly DialogueRunner runner = new DialogueRunner();
    private readonly OpeningVoyage voyage;
    private float time;
    // Seconds since the call ended (-1 while it is on), and how dark the room was then.
    private float overTime = -1f;
    private float endAlpha = 1f;

    public Phase CurrentPhase { get; private set; }
    public bool IsRinging => CurrentPhase == Phase.Ringing;
    public bool IsOver => CurrentPhase == Phase.Over;
    // The dark room is up: from the call's start until it has faded off after the call.
    public bool IsShowing => CurrentPhase != Phase.Over || overTime < RoomHold + RoomFadeOut;
    // How opaque the dark room is (0 to 1).
    public float RoomAlpha => CurrentPhase != Phase.Over
        ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / RoomFadeIn))
        : endAlpha * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((overTime - RoomHold) / RoomFadeOut)));
    // The dialogue box the call plays in.
    public DialogueRunner Runner => runner;
    // What the prompt under the ringing phone says, by the control mode.
    public static string Keys => ControlSettings.UsesMouse ? MouseKeys : KeyboardKeys;

    // The ringing phone (Resources/Story/Phone), with crisp point filtering; null if it is missing.
    public static Texture2D PhoneTexture
    {
        get
        {
            if (phone == null)
            {
                phone = Resources.Load<Texture2D>(PhoneResource);
                if (phone != null) phone.filterMode = FilterMode.Point;
            }
            return phone;
        }
    }

    // The dark room behind the call, with crisp point filtering; null if it is missing.
    public static Texture2D RoomTexture
    {
        get
        {
            if (room == null)
            {
                room = Resources.Load<Texture2D>(RoomResource);
                if (room != null) room.filterMode = FilterMode.Point;
            }
            return room;
        }
    }

    // The phone as Ollie's portrait in the dialogue box, its arcs flipping while he talks.
    public static Portrait PhonePortrait() => DialoguePortraits.Stacked(PhoneTexture, PhoneFrames, TalkFramesPerSecond);

    // Which picture the ringing phone shows time seconds after it starts: 1 (two arcs) every
    // other flip through each burst, else 0 (one arc).
    public static int RingFrame(float time)
    {
        float inCycle = Mathf.Repeat(time, RingCycle);
        return inCycle < RingBurst ? Mathf.FloorToInt(inCycle / RingFlip) % 2 : 0;
    }

    // voyage: the boat to hold at sea until the call is over (null for none).
    public OpeningPhoneCall(OpeningVoyage voyage)
    {
        this.voyage = voyage;
        if (voyage != null) voyage.Held = true;
        runner.Escapable = true;
        runner.EscapeHint = HangUpHint;
    }

    // Picks up: Ollie starts talking. False unless the phone is ringing.
    public bool Answer()
    {
        if (CurrentPhase != Phase.Ringing) return false;
        CurrentPhase = Phase.Talking;
        runner.Play(Speaker.Ollie, PhonePortrait(), StoryScript.PhoneCall, End);
        return true;
    }

    // Hangs up wherever the call got to, and lets the boat go.
    public void End()
    {
        if (CurrentPhase == Phase.Over) return;
        endAlpha = RoomAlpha;
        CurrentPhase = Phase.Over;
        overTime = 0f;
        runner.Stop();
        if (voyage != null) voyage.Held = false;
    }

    // answer: E this frame. input: the dialogue box's keys and clicks; Enter or a click also
    // answers the ringing phone, and Esc hangs up.
    public void Tick(float deltaTime, bool answer, DialogueInput input)
    {
        if (CurrentPhase == Phase.Over)
        {
            // Only the room fading off is left.
            if (overTime >= 0f) overTime += Mathf.Max(0f, deltaTime);
            return;
        }
        time += Mathf.Max(0f, deltaTime);
        if (input.Escape)
        {
            End();
            return;
        }
        if (CurrentPhase == Phase.Ringing)
        {
            // The press that answers doesn't also skip Ollie's first words.
            if (answer || input.Advance || input.Click) Answer();
            return;
        }
        runner.Tick(deltaTime, input);
        if (!runner.IsActive) End();
    }

    // The dark room, then the ringing phone on its floor with the prompt, or the conversation once
    // it is answered; after the call, the room fading off. Call from OnGUI.
    public void Draw()
    {
        if (!IsShowing) return;
        bool repaint = Event.current != null && Event.current.type == EventType.Repaint;
        Rect room = RoomRect();
        if (repaint) DrawRoom(room);
        if (CurrentPhase == Phase.Talking)
        {
            runner.Draw();
            return;
        }
        if (CurrentPhase != Phase.Ringing || !repaint) return;

        Matrix4x4 previousMatrix = GUI.matrix;
        Color previousColor = GUI.color;
        GUI.matrix = Matrix4x4.identity;
        float uiScale = InteractPrompt.UIScale();
        float fade = Mathf.Min(RoomAlpha, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / FadeSeconds)));
        int p = Mathf.Max(1, Mathf.RoundToInt(PromptScale * uiScale));
        Texture2D texture = PhoneTexture;
        float artSize = texture != null ? texture.width / (float)TexelsPerArtPixel : 64f;
        bool inRoom = room.height > 0f;
        // In the room it stands on the lit spot of the floor, sized to the room, its prompt under it;
        // without the room, in the lower right just above the opening's letterbox bar
        // (CinematicOverlay: 8% of the screen).
        int k = inRoom ? Mathf.Max(1, Mathf.RoundToInt(PhoneRoomShare * room.height / artSize))
            : Mathf.Max(1, Mathf.RoundToInt(PhoneScale * uiScale));
        float centreX = inRoom ? Mathf.Round(room.x + room.width * FloorSpot.x) : Mathf.Round(Screen.width * 0.78f);
        float promptTop, phoneBottom;
        if (inRoom)
        {
            phoneBottom = Mathf.Round(room.y + room.height * FloorSpot.y);
            promptTop = Mathf.Min(phoneBottom + 3 * p, Screen.height - (PixelFont.CapHeight + 4) * p);
        }
        else
        {
            promptTop = Mathf.Round(Screen.height * 0.92f) - (PixelFont.CapHeight + 4) * p;
            phoneBottom = promptTop - 2 * k;
        }

        string keys = Keys;
        float keysWidth = (PixelFont.Measure(keys) + PixelFont.Spacing) * p;
        float width = keysWidth + PixelFont.Measure(Action) * p;
        float left = Mathf.Round(centreX - width * 0.5f);
        Color shadow = Fade(ShadowColor, fade);
        PixelFont.Draw(new Vector2(left, promptTop), keys, p, Fade(KeyColor, fade), shadow);
        PixelFont.Draw(new Vector2(left + keysWidth, promptTop), Action, p, Fade(TextColor, fade), shadow);

        if (texture != null)
        {
            // Whole screen pixels per art pixel, so every block of the art stays square and sharp.
            float size = artSize * k;
            int frame = RingFrame(time);
            // It buzzes one art pixel sideways with the louder ring.
            float x = Mathf.Round(centreX - size * 0.5f) + (frame == 1 ? k : 0);
            float y = phoneBottom - size;
            float step = 1f / PhoneFrames;
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTextureWithTexCoords(new Rect(x, y, size, size), texture, new Rect(0f, 1f - (frame + 1) * step, 1f, step));
        }

        GUI.color = previousColor;
        GUI.matrix = previousMatrix;
    }

    // Where the dark room goes: as big as fits the screen, centred (empty without the picture).
    public static Rect RoomRect()
    {
        Texture2D texture = RoomTexture;
        if (texture == null) return default;
        float scale = Mathf.Min(Screen.width / (float)texture.width, Screen.height / (float)texture.height);
        float w = Mathf.Round(texture.width * scale), h = Mathf.Round(texture.height * scale);
        return new Rect(Mathf.Round((Screen.width - w) * 0.5f), Mathf.Round((Screen.height - h) * 0.5f), w, h);
    }

    // Black over the whole screen, the room picture on it, both at RoomAlpha.
    private void DrawRoom(Rect at)
    {
        float alpha = RoomAlpha;
        if (alpha <= 0f) return;
        Matrix4x4 previousMatrix = GUI.matrix;
        Color previousColor = GUI.color;
        GUI.matrix = Matrix4x4.identity;
        GUI.color = new Color(0f, 0f, 0f, alpha);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        Texture2D texture = RoomTexture;
        if (texture != null && at.width > 0f)
        {
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(at, texture);
        }
        GUI.color = previousColor;
        GUI.matrix = previousMatrix;
    }

    private static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, color.a * alpha);
}
