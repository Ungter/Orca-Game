using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// The end credits, rolled after the winning ending's line (LighthouseMouseTrap): a dark screen
// with the game's title, the programmers, the artists and a thank-you scrolling up in the pixel
// font. Any key or click skips to the end (the thank-you, held a moment); another press, or the
// end itself, finishes it. Finished, it calls the caller's done, or else opens the title screen
// the way the ending always did (a fresh copy of the scene).
//
// EndCredits.Show(done) starts it; EndCredits.IsShowing says whether it is up.
[DefaultExecutionOrder(-50)]
public sealed class EndCredits : MonoBehaviour
{
    public const string GameTitle = "The Magic of Moore Isle";
    public const string Thanks = "THANK YOU FOR PLAYING";
    private const float Speed = 34f;
    private const float EndHold = 2.5f;
    private const float FadeIn = 0.8f;
    private const float InputDelay = 0.4f;
    private static readonly Color Background = new Color32(10, 9, 16, 255);
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color Ink = new Color32(236, 232, 220, 255);
    private static readonly Color Heading = new Color32(140, 180, 230, 255);

    // The roll, top to bottom: text, size (times the base pixel size), colour, then the gap after.
    private static readonly (string text, int size, int colour, float gap)[] Lines =
    {
        (GameTitle, 2, 0, 3f),
        ("PROGRAMMERS", 1, 1, 1.4f),
        ("ESHAN", 1, 2, 1f),
        ("TED", 1, 2, 3f),
        ("ARTISTS", 1, 1, 1.4f),
        ("MAX", 1, 2, 1f),
        ("XANDER", 1, 2, 1f),
        ("ALEX", 1, 2, 4f),
        (Thanks, 2, 0, 0f),
    };

    private static EndCredits current;
    public static bool IsShowing => current != null;

    private Action done;
    private float age;
    private float scroll;
    private float hold;
    private bool atEnd;
    private bool finished;

    // How far the roll has come (pixels at the base size) and whether it is on its last card.
    public float Scroll => scroll;
    public bool AtEnd => atEnd;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => current = null;

    public static EndCredits Show(Action done = null)
    {
        if (current != null) return current;
        var holder = new GameObject("End credits");
        Scene scene = SceneManager.GetActiveScene();
        if (scene.IsValid() && scene.isLoaded) SceneManager.MoveGameObjectToScene(holder, scene);
        current = holder.AddComponent<EndCredits>();
        current.done = done;
        return current;
    }

    // Jumps to the last card (the thank-you), as a key or click does.
    public static void Skip()
    {
        if (current != null) current.SkipToEnd();
    }

    // Ends the credits now and goes on (done, or the title screen).
    public static void Finish()
    {
        if (current != null) current.Close();
    }

    // Takes the credits down without going on (the game that rolled them is being left).
    public static void Cancel()
    {
        if (current == null) return;
        EndCredits credits = current;
        credits.finished = true;
        current = null;
        if (Application.isPlaying) Destroy(credits.gameObject);
        else DestroyImmediate(credits.gameObject);
    }

    private void OnDestroy()
    {
        if (current == this) current = null;
    }

    private void Update() => Tick(Time.unscaledDeltaTime, Pressed());

    private static bool Pressed()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        return keyboard != null && keyboard.anyKey.wasPressedThisFrame ||
               mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
    }

    public void Tick(float deltaTime, bool pressed = false)
    {
        if (finished) return;
        deltaTime = Mathf.Max(0f, deltaTime);
        age += deltaTime;
        if (pressed && age >= InputDelay)
        {
            if (atEnd) { Close(); return; }
            SkipToEnd();
            return;
        }
        if (!atEnd)
        {
            scroll += Speed * deltaTime;
            if (scroll >= EndScroll()) SkipToEnd();
        }
        else
        {
            hold += deltaTime;
            if (hold >= EndHold) Close();
        }
    }

    private void SkipToEnd()
    {
        scroll = EndScroll();
        atEnd = true;
    }

    private void Close()
    {
        if (finished) return;
        finished = true;
        Action then = done;
        if (current == this) current = null;
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
        if (then != null) then();
        else if (Application.isPlaying) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // The roll's height at the base size, from the title's top to the thank-you's top.
    private static float RollHeight()
    {
        float y = 0f;
        for (int i = 0; i < Lines.Length - 1; i++) y += LineHeight(Lines[i].size) * (1f + Lines[i].gap);
        return y;
    }

    private static float LineHeight(int size) => PixelFont.CapHeight * size * 1.6f;

    // Scrolled far enough that the thank-you sits in the middle of the screen.
    private static float EndScroll() => RollHeight() + 1f;

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.depth = -100;
        Color previous = GUI.color;
        GUI.color = Background;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previous;
        int p = Mathf.Max(1, Mathf.RoundToInt(3f * InteractPrompt.UIScale()));
        float alpha = Mathf.Clamp01(age / FadeIn);
        // The title starts just below the screen; at the end the thank-you sits in the middle.
        float startY = Screen.height + 8f;
        float endShift = startY - Screen.height * 0.5f + LineHeight(Lines[Lines.Length - 1].size) * p * 0.5f;
        float travel = Mathf.Clamp01(scroll / EndScroll());
        float y = startY - travel * (RollHeight() * p + endShift);
        foreach (var line in Lines)
        {
            int size = line.size * p;
            Color colour = line.colour == 0 ? Gold : line.colour == 1 ? Heading : Ink;
            colour.a *= alpha;
            float height = LineHeight(line.size) * p;
            if (y > -height && y < Screen.height + height)
            {
                float x = (Screen.width - PixelFont.Measure(line.text) * size) * 0.5f;
                PixelFont.Draw(new Vector2(x, y), line.text, size, colour, new Color(0f, 0f, 0f, 0.9f * colour.a));
            }
            y += height * (1f + line.gap);
        }
        if (age >= InputDelay)
        {
            string hint = atEnd ? "PRESS ANY KEY" : "PRESS ANY KEY TO SKIP";
            float x = (Screen.width - PixelFont.Measure(hint) * p) * 0.5f;
            PixelFont.Draw(new Vector2(x, Screen.height - PixelFont.CapHeight * p * 2.5f), hint, p, new Color(1f, 1f, 1f, 0.45f * alpha), new Color(0f, 0f, 0f, 0.4f * alpha));
        }
    }
}
