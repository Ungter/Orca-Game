using UnityEngine;

// The card the solved Orca statue's riddle comes up on (StoryDirector.BeginRiddle), before the
// player reads it out: a parchment sheet framed in the statue's dark wood over the dimmed game, the
// solved anagram along its top, the poem (StoryScript.RiddlePoem) in ink in big pixel letters, the
// hint (StoryScript.RiddleHint) smaller and fainter under it, and a continue prompt below the card.
// It fades in; from MinShow seconds on, E, Enter, Space, Esc or a click puts it away.
public sealed class RiddleCard
{
    public const float FadeIn = 0.3f;
    public const float MinShow = 0.4f;
    public const string Header = "A SAILOR'S NIGHT GUIDE";
    public const string MousePrompt = "[E] / [CLICK] CONTINUE";
    public const string KeyPrompt = "[E] CONTINUE";

    private static readonly Color Frame = new Color32(26, 15, 10, 255);
    private static readonly Color Wood = new Color32(92, 58, 33, 255);
    private static readonly Color Paper = new Color32(233, 214, 168, 255);
    private static readonly Color Ink = new Color32(59, 36, 22, 255);
    private static readonly Color HeaderInk = new Color32(122, 78, 44, 255);
    private static readonly Color Faint = new Color32(140, 118, 88, 255);
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color Shadow = new Color32(26, 15, 10, 230);

    public float Time { get; private set; }
    public float Opacity => Mathf.Clamp01(Time / FadeIn);
    public static string[] Poem => StoryScript.RiddlePoem;
    public static string Hint => StoryScript.RiddleHint;

    // One frame; true once the player puts the card away.
    public bool Tick(float deltaTime, DialogueInput input)
    {
        Time += Mathf.Max(0f, deltaTime);
        if (Time < MinShow) return false;
        return input.Advance || input.Click || input.Escape || Continues(input.Typed);
    }

    // E or Space among the letters typed this frame.
    private static bool Continues(string typed) =>
        !string.IsNullOrEmpty(typed) && (typed.IndexOf('e') >= 0 || typed.IndexOf('E') >= 0 || typed.IndexOf(' ') >= 0);

    // Screen pixels a font pixel of the poem: 4 at 720p, less if the card would not fit.
    public static int PoemScale(int screenWidth, int screenHeight)
    {
        int widest = 0;
        foreach (string line in Poem) widest = Mathf.Max(widest, PixelFont.Measure(line));
        int big = Mathf.Max(1, Mathf.RoundToInt(4f * Mathf.Max(0.5f, Mathf.Min(screenWidth / 1280f, screenHeight / 720f))));
        while (big > 1 && (widest * big + 28 * Mathf.Max(1, big / 2) > screenWidth - 16 ||
                           (Poem.Length * (PixelFont.LineHeight + 3) + 8) * big + 60 * Mathf.Max(1, big / 2) > screenHeight - 16))
            big--;
        return big;
    }

    public void Draw()
    {
        if (Event.current == null || Event.current.type != EventType.Repaint) return;
        float alpha = Opacity;
        int big = PoemScale(Screen.width, Screen.height);
        int small = Mathf.Max(1, Mathf.RoundToInt(big * 0.75f));
        int unit = Mathf.Max(1, big / 2);
        int poemWidth = 0;
        foreach (string line in Poem) poemWidth = Mathf.Max(poemWidth, PixelFont.Measure(line));
        int contentWidth = Mathf.Max(poemWidth * big, Mathf.Max(PixelFont.Measure(Hint), PixelFont.Measure(Header)) * small);
        int border = 4 * unit;
        int padX = 10 * unit, padY = 9 * unit;
        int lineStep = (PixelFont.LineHeight + 3) * big;
        int headerHeight = PixelFont.Height * small;
        int poemHeight = (Poem.Length - 1) * lineStep + PixelFont.Height * big;
        int hintHeight = PixelFont.Height * small;
        int width = contentWidth + 2 * (padX + border);
        int height = 2 * (padY + border) + headerHeight + 11 * unit + poemHeight + 8 * unit + hintHeight;
        int x = (Screen.width - width) / 2;
        int y = Mathf.Max(0, (Screen.height - height) / 2 - 6 * unit);

        Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f), alpha);
        Fill(new Rect(x + unit, y + unit, width, height), Shadow, alpha * 0.6f);
        Fill(new Rect(x, y, width, height), Frame, alpha);
        Fill(new Rect(x + unit, y + unit, width - 2 * unit, height - 2 * unit), Wood, alpha);
        Fill(new Rect(x + 3 * unit, y + 3 * unit, width - 6 * unit, height - 6 * unit), Frame, alpha);
        Fill(new Rect(x + border, y + border, width - 2 * border, height - 2 * border), Paper, alpha);

        int pen = y + border + padY;
        DrawCentred(x, width, pen, Header, small, HeaderInk, alpha);
        pen += headerHeight + 4 * unit;
        Fill(new Rect(x + border + padX, pen, width - 2 * (border + padX), unit), Faint, alpha);
        pen += 7 * unit;
        foreach (string line in Poem)
        {
            DrawCentred(x, width, pen, line, big, Ink, alpha);
            pen += lineStep;
        }
        pen += PixelFont.Height * big - lineStep + 8 * unit;
        DrawCentred(x, width, pen, Hint, small, Faint, alpha);

        // The prompt under the card, in the world prompts' gold, once the card can be put away.
        string prompt = ControlSettings.UsesMouse ? MousePrompt : KeyPrompt;
        int promptX = x + (width - PixelFont.Measure(prompt) * small) / 2;
        int promptY = y + height + 6 * unit;
        float shown = Time < MinShow ? 0f : alpha;
        PixelFont.Draw(new Vector2(promptX, promptY), prompt, small, Fade(Gold, shown), Fade(Shadow, shown));
    }

    private static void DrawCentred(int x, int width, int y, string text, int size, Color colour, float alpha) =>
        PixelFont.Draw(new Vector2(x + (width - PixelFont.Measure(text) * size) / 2, y), text, size, Fade(colour, alpha));

    private static Color Fade(Color colour, float alpha) => new Color(colour.r, colour.g, colour.b, colour.a * alpha);

    private static void Fill(Rect rect, Color colour, float alpha)
    {
        Color previous = GUI.color;
        GUI.color = Fade(colour, alpha);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
