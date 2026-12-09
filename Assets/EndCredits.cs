using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// The end credits, rolled after the winning ending's line (LighthouseMouseTrap), like a film's. On
// black, the title screen's banner (TitleBanner: the orca leaping from behind the parchment scroll)
// rises from the bottom of the screen with the credits under it, each role in blue and its names in
// cream, one name a line under the first, and last a big gold THANK YOU FOR PLAYING. The guardians
// and the island's folk are stuck down the left and right edges like stickers (white die-cut
// borders, a soft shadow, each at its own slant), slapped on one after another as the roll starts,
// then rocking left and right every StickerRock seconds. The roll stops with the thank-you in the
// middle of the screen, holds it a moment, then fades to black and holds black; then the caller's
// done runs (the game goes home to the title screen, which holds black a moment and fades in slowly
// from black: TitleScreen.ComeHome), or else the scene reloads onto it the same way. The credits'
// music fades out with the picture, and nothing sounds until the title comes in (GameMusic,
// IslandAmbience). Any key or click skips straight to the fade.
//
// It is drawn over everything but the pause and debug menus (GUI.depth, set before any early
// return: Unity sorts the GUI scripts by the depth they set on every event, not only on repaint).
//
// EndCredits.Show(done) starts it; EndCredits.IsShowing says whether it is up.
[DefaultExecutionOrder(-50)]
public sealed class EndCredits : MonoBehaviour
{
    public const string GameTitle = TitleBanner.Title;
    public const string Thanks = "THANK YOU FOR PLAYING";
    // Under the banner: each role, then its names, one a line.
    public static readonly (string role, string names)[] Credits =
    {
        ("Programmers:", "Ted Sha\nEshan Agarwal"),
        ("3D Artist:", "Xander Kucsak"),
        ("Artists:", "Alex Wilkins\nMaxwell Hite"),
        ("Special Guest Artist:", "Reece Parrish"),
        ("Music & SFX:", "Brayden Asher\nNathan Tamassia\nWyatt Leeth"),
    };
    // The folk on the stickers, down the left edge then down the right, and each one's slant in degrees.
    public static readonly Speaker[] StickerFolk =
        { Speaker.Orca, Speaker.Magician, Speaker.Iguana, Speaker.Panther, Speaker.Antelope, Speaker.Ollie };
    private static readonly float[] StickerSlant = { -11f, 7f, -5f, 9f, -7f, 12f };
    // Once on, every StickerRock seconds each sticker tips RockAngle the other way about its own
    // slant (neighbours in opposite step), snapping over RockSnap.
    public const float StickerRock = 0.75f;
    public const float RockAngle = 6f;
    private const float RockSnap = 0.12f;

    // Screen pixels per art pixel at 1280x720 (as the title screen), rounded to a whole number.
    private const int PixelSize = 4;
    // The roll rises this many art pixels a second, moving a whole screen pixel at a time (not a
    // whole art pixel, which stepped it only Speed times a second), so it glides at the game's frame
    // rate. The scroll is blown up to the biggest whole
    // multiple (up to MaxBannerScale) that fills no more than BannerShare of the width, leaving the
    // edges to the stickers.
    private const float Speed = 16f;
    private const float BannerShare = 0.5f;
    private const int MaxBannerScale = 3;
    // Art pixels from the scroll's foot to the first credit, between credits, and from the last
    // credit to the thank-you (written ThanksSize times bigger).
    private const int BannerGap = 40;
    private const int CreditGap = 16;
    private const int ThanksGap = 48;
    private const int ThanksSize = 2;
    // Over everything but the pause menu (-1000) and the debug menu.
    private const int Depth = -950;
    // The roll stops with the thank-you in the middle of the screen and holds it for ThanksHold; then
    // it fades to black over FadeOut and holds black for BlackHold.
    public const float ThanksHold = 2f;
    public const float FadeOut = 1.6f;
    public const float BlackHold = 0.6f;
    private const float FadeIn = 0.8f;
    private const float InputDelay = 0.4f;
    // Each sticker stands this share of the screen's height. The first is slapped on StickerStart
    // into the roll and the rest StickerGap apart, each landing over StickerSlap.
    private const float StickerHeight = 0.24f;
    public const float StickerStart = 0.6f;
    public const float StickerGap = 0.35f;
    private const float StickerSlap = 0.25f;
    // A sticker's art is fitted into StickerArt texels, with a paper border StickerBorder texels wide.
    private const int StickerArt = 96;
    private const int StickerBorder = 4;
    private static readonly Color Heading = new Color32(140, 180, 230, 255);
    private static readonly Color Ink = new Color32(236, 232, 220, 255);
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color InkShadow = new Color(0f, 0f, 0f, 0.9f);
    private static readonly Color32 Paper = new Color32(250, 247, 238, 255);
    private static readonly Color32 PaperEdge = new Color32(208, 202, 190, 255);

    private static EndCredits current;
    public static bool IsShowing => current != null;
    // Up and fading to black at the end (or black), and how black (0 to 1): the sound goes with it.
    public static bool IsFadingOut => current != null && current.AtEnd;
    public static float Darkness => current != null ? current.Blackness : 0f;

    private readonly List<Texture2D> stickers = new List<Texture2D>();
    private readonly List<int> stickerSlots = new List<int>();
    private Action done;
    private float age;
    private float scroll;
    private float held;
    private float fadeTime = -1f;
    private bool finished;

    // How far the roll has risen (art pixels), whether it has stopped with the thank-you in the
    // middle, whether it is fading out (or black), and how black it is.
    public float Scroll => scroll;
    public bool Stopped => scroll >= EndScroll();
    public bool AtEnd => fadeTime >= 0f;
    public float Blackness => fadeTime < 0f ? 0f : Mathf.Clamp01(fadeTime / FadeOut);
    public IReadOnlyList<Texture2D> Stickers => stickers;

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
        current.MakeStickers();
        return current;
    }

    // Goes straight to the fade to black, as a key or click does.
    public static void Skip()
    {
        if (current != null) current.BeginFade();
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
        foreach (Texture2D sticker in stickers)
            if (sticker != null) DestroyNow(sticker);
        stickers.Clear();
    }

    private void Update() => Tick(Time.unscaledDeltaTime, Pressed());

    private static bool Pressed()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = ControlSettings.Mouse;
        return keyboard != null && keyboard.anyKey.wasPressedThisFrame ||
               mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
    }

    public void Tick(float deltaTime, bool pressed = false)
    {
        if (finished) return;
        deltaTime = Mathf.Max(0f, deltaTime);
        age += deltaTime;
        if (pressed && age >= InputDelay) BeginFade();
        if (fadeTime < 0f)
        {
            float end = EndScroll();
            if (scroll < end) scroll = Mathf.Min(end, scroll + Speed * deltaTime);
            else
            {
                held += deltaTime;
                if (held >= ThanksHold) BeginFade();
            }
            return;
        }
        fadeTime += deltaTime;
        if (fadeTime >= FadeOut + BlackHold) Close();
    }

    private void BeginFade()
    {
        if (fadeTime < 0f) fadeTime = 0f;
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
        else if (Application.isPlaying)
        {
            TitleScreen.ComeHome();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    private static void DestroyNow(UnityEngine.Object o)
    {
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }

    // ---- The roll -------------------------------------------------------------------------------

    // Screen pixels per art pixel, and the scroll's multiple, for this screen.
    private static int Pixel() => Mathf.Max(1, Mathf.RoundToInt(PixelSize * Mathf.Min(Screen.width / 1280f, Screen.height / 720f)));

    private static int BannerScale(int pixel) =>
        Mathf.Clamp(Mathf.FloorToInt(Screen.width / (float)pixel * BannerShare / TitleBanner.ScrollWidth), 1, MaxBannerScale);

    // From the roll's top (the orca's head) down to the scroll's top, and to each credit's top, in art pixels.
    private static float ScrollTop => TitleBanner.OrcaRise;

    private static float CreditTop(int credit, int bannerScale)
    {
        float top = ScrollTop + TitleBanner.ScrollHeight * bannerScale + BannerGap;
        for (int i = 0; i < credit; i++) top += CreditHeight(i) + CreditGap;
        return top;
    }

    // A credit's height in art pixels: its role's line and one more for each name after the first.
    public static int CreditHeight(int credit) =>
        PixelFont.CapHeight + (Credits[credit].names.Split('\n').Length - 1) * PixelFont.LineHeight;

    // How wide a credit is: its role and a space, then its longest name.
    public static int CreditWidth(int credit) => RoleWidth(Credits[credit].role) + PixelFont.Measure(Credits[credit].names);

    private static int RoleWidth(string role) => PixelFont.Measure(role + " x") - PixelFont.Measure("x");

    private static float ThanksTop(int bannerScale) =>
        CreditTop(Credits.Length - 1, bannerScale) + CreditHeight(Credits.Length - 1) + ThanksGap;

    // How far the roll rises, from its top just below the screen until the thank-you sits in the
    // middle of the screen.
    private static float EndScroll()
    {
        int pixel = Pixel();
        float screen = Screen.height / (float)pixel;
        return screen + ThanksTop(BannerScale(pixel)) + PixelFont.CapHeight * ThanksSize * 0.5f - screen * 0.5f;
    }

    private void OnGUI()
    {
        GUI.depth = Depth;
        if (Event.current.type != EventType.Repaint) return;
        Color previousColour = GUI.color;
        Matrix4x4 previousMatrix = GUI.matrix;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

        float alpha = Mathf.Clamp01(age / FadeIn);
        int p = Pixel();
        int scale = BannerScale(p);
        // Draw in art pixels from the top middle of the screen: one GUI unit is a p x p block.
        Matrix4x4 artMatrix = Matrix4x4.TRS(new Vector3(Mathf.Round(Screen.width * 0.5f), 0f, 0f), Quaternion.identity, new Vector3(p, p, 1f));
        GUI.matrix = artMatrix;
        // In art pixels, but on a whole screen pixel: every block stays square and sharp.
        float top = Mathf.Round(Screen.height - scroll * p) / p;
        TitleBanner.DrawOrca(0f, top + ScrollTop, Time.unscaledTime, alpha);
        TitleBanner.DrawScroll(artMatrix, Mathf.Floor(-TitleBanner.ScrollWidth * scale * 0.5f), top + ScrollTop, scale, alpha);
        GUI.matrix = artMatrix;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        for (int i = 0; i < Credits.Length; i++)
        {
            var (role, names) = Credits[i];
            float y = top + CreditTop(i, scale);
            float x = Mathf.Floor(-CreditWidth(i) * 0.5f);
            PixelFont.Draw(x, y, role, Heading, InkShadow);
            // The names start where the pen stands after the role and a space, one under another.
            PixelFont.Draw(x + RoleWidth(role), y, names, Ink, InkShadow);
        }
        float thanksY = top + ThanksTop(scale);
        float thanksX = Mathf.Floor(-PixelFont.Measure(Thanks) * ThanksSize * 0.5f);
        GUI.matrix = artMatrix * Matrix4x4.TRS(new Vector3(thanksX, thanksY, 0f), Quaternion.identity, new Vector3(ThanksSize, ThanksSize, 1f));
        PixelFont.Draw(0f, 0f, Thanks, Gold, InkShadow);
        GUI.matrix = previousMatrix;

        // A black strip along the foot of the screen that the roll rises from behind, so the skip
        // hint in it never runs into a passing credit.
        int small = Mathf.Max(1, Mathf.RoundToInt(3f * InteractPrompt.UIScale()));
        float strip = PixelFont.CapHeight * small * 4f;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0f, Screen.height - strip, Screen.width, strip), Texture2D.whiteTexture);
        if (age >= InputDelay && fadeTime < 0f)
        {
            const string hint = "PRESS ANY KEY TO SKIP";
            float x = (Screen.width - PixelFont.Measure(hint) * small) * 0.5f;
            GUI.color = Color.white;
            PixelFont.Draw(new Vector2(x, Screen.height - PixelFont.CapHeight * small * 2.5f), hint, small, new Color(1f, 1f, 1f, 0.4f * alpha), new Color(0f, 0f, 0f, 0.4f * alpha));
        }

        DrawStickers(alpha);
        // The fade to black, over everything.
        if (fadeTime >= 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, Blackness);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        }
        GUI.color = previousColour;
        GUI.matrix = previousMatrix;
    }

    // ---- Stickers -------------------------------------------------------------------------------

    // Three down each edge, each slapped on in its turn: it lands a little big and settles, under a
    // soft shadow, at its own slant.
    private void DrawStickers(float alpha)
    {
        Matrix4x4 previous = GUI.matrix;
        float height = Screen.height * StickerHeight;
        for (int i = 0; i < stickers.Count; i++)
        {
            int slot = stickerSlots[i];
            float t = (age - StickerStart - i * StickerGap) / StickerSlap;
            if (t <= 0f) continue;
            float landed = Mathf.Clamp01(t);
            // Lands from 1.6 times its size, overshooting a little as it settles (an ease-out-back).
            float settle = 1f + 0.6f * (1f - EaseOutBack(landed));
            Texture2D sticker = stickers[i];
            float h = height * settle;
            float w = h * sticker.width / sticker.height;
            bool left = slot < 3;
            var centre = new Vector2(Screen.width * (left ? 0.115f : 0.885f), Screen.height * (0.2f + 0.3f * (slot % 3)));
            GUI.matrix = previous;
            GUIUtility.RotateAroundPivot(StickerAngle(i, slot, age - StickerStart - i * StickerGap - StickerSlap), centre);
            float a = alpha * Mathf.Clamp01(t * 2f);
            var box = new Rect(centre.x - w * 0.5f, centre.y - h * 0.5f, w, h);
            float drop = h * 0.035f;
            GUI.color = new Color(0f, 0f, 0f, 0.45f * a);
            GUI.DrawTexture(new Rect(box.x + drop, box.y + drop * 1.4f, w, h), sticker);
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.DrawTexture(box, sticker);
        }
        GUI.matrix = previous;
    }

    // The slant of sticker index (in slot) sinceLanded seconds after it settled: its own until then,
    // then rocking RockAngle either way of it, a step every StickerRock seconds.
    public static float StickerAngle(int index, int slot, float sinceLanded)
    {
        float slant = StickerSlant[slot % StickerSlant.Length];
        if (sinceLanded <= 0f) return slant;
        int beat = Mathf.FloorToInt(sinceLanded / StickerRock);
        float into = sinceLanded - beat * StickerRock;
        float side = (beat + index) % 2 == 0 ? 1f : -1f;
        float from = beat == 0 ? 0f : -side;
        float snap = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(into / RockSnap));
        return slant + Mathf.Lerp(from, side, snap) * RockAngle;
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    // A die-cut sticker for each of the folk whose art can be found (their dialogue portraits).
    private void MakeStickers()
    {
        for (int slot = 0; slot < StickerFolk.Length; slot++)
        {
            Portrait art = DialoguePortraits.Get(StickerFolk[slot]);
            if (!art.IsValid) continue;
            Texture2D sticker = MakeSticker(art, StickerFolk[slot].ToString());
            if (sticker == null) continue;
            stickers.Add(sticker);
            stickerSlots.Add(slot);
        }
    }

    // The portrait's drawn part fitted into StickerArt texels (point-sampled, as pixel art), on white
    // paper cut StickerBorder texels round its shape with a slightly darker edge. Its texture is read
    // back through a render texture, so it needn't be readable.
    private static Texture2D MakeSticker(Portrait art, string name)
    {
        Texture2D source = art.Texture;
        int sw = source.width, sh = source.height;
        RenderTexture target = RenderTexture.GetTemporary(sw, sh, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;
        Graphics.Blit(source, target);
        RenderTexture.active = target;
        var copy = new Texture2D(sw, sh, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, sw, sh), 0, 0);
        copy.Apply(false);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(target);
        Color32[] pixels = copy.GetPixels32();
        DestroyNow(copy);

        int x0 = Mathf.FloorToInt(art.UV.x * sw), y0 = Mathf.FloorToInt(art.UV.y * sh);
        int rw = Mathf.Max(1, Mathf.CeilToInt(art.UV.xMax * sw) - x0), rh = Mathf.Max(1, Mathf.CeilToInt(art.UV.yMax * sh) - y0);
        float fit = StickerArt / (float)Mathf.Max(rw, rh);
        int iw = Mathf.Max(1, Mathf.RoundToInt(rw * fit)), ih = Mathf.Max(1, Mathf.RoundToInt(rh * fit));
        int pad = StickerBorder + 1;
        int width = iw + pad * 2, height = ih + pad * 2;
        var inner = new Color32[iw * ih];
        for (int y = 0; y < ih; y++)
        for (int x = 0; x < iw; x++)
        {
            int sx = Mathf.Min(x0 + Mathf.FloorToInt(x / fit), sw - 1), sy = Mathf.Min(y0 + Mathf.FloorToInt(y / fit), sh - 1);
            inner[y * iw + x] = pixels[sy * sw + sx];
        }
        // The paper: every texel within StickerBorder of the art's solid part.
        var paper = new bool[width * height];
        int reach = StickerBorder * StickerBorder;
        for (int y = 0; y < ih; y++)
        for (int x = 0; x < iw; x++)
        {
            if (inner[y * iw + x].a < 128) continue;
            for (int dy = -StickerBorder; dy <= StickerBorder; dy++)
            for (int dx = -StickerBorder; dx <= StickerBorder; dx++)
                if (dx * dx + dy * dy <= reach) paper[(y + pad + dy) * width + x + pad + dx] = true;
        }
        var result = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int i = y * width + x;
            if (!paper[i]) continue;
            bool edge = x == 0 || y == 0 || x == width - 1 || y == height - 1 ||
                        !paper[i - 1] || !paper[i + 1] || !paper[i - width] || !paper[i + width];
            Color32 under = edge ? PaperEdge : Paper;
            int ix = x - pad, iy = y - pad;
            Color32 ink = ix >= 0 && iy >= 0 && ix < iw && iy < ih ? inner[iy * iw + ix] : default;
            result[i] = Color32.Lerp(under, new Color32(ink.r, ink.g, ink.b, 255), ink.a / 255f);
        }
        var sticker = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Sticker " + name,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        sticker.SetPixels32(result);
        sticker.Apply(false);
        return sticker;
    }
}
