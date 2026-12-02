using UnityEngine;

// The title screen's banner, which also opens the end credits: the pause menu's parchment scroll
// blown up to a whole-number multiple with the game's name on it, and the orca leaping out from
// behind it, bobbing a pixel and flicking between its two frames. Drawn in art pixels under the
// caller's GUI matrix (one GUI unit is one art pixel), faded by the alpha given.
public static class TitleBanner
{
    public const string Title = "The Magic of Moore Isle";
    private const string OrcaPath = "TitleScreen/Orca Sprite";

    // The orca sheet is two 64x64 frames stacked vertically, drawn 4 texels per art pixel.
    // Content spans rows 8-56 of a frame and is centred 27 pixels from its left edge.
    public const int OrcaFrameSize = 64;
    public const int OrcaContentTop = 8;
    public const int OrcaContentBottom = 56;
    public const int OrcaContentCentre = 27;
    // The tail tucks this far behind the top of the scroll.
    public const int OrcaOverlap = 5;
    private const float OrcaFrameRate = 3f;

    private static readonly Color Ink = new Color32(59, 36, 22, 255);
    private static readonly Color InkShadow = new Color32(200, 168, 114, 140);

    private static Texture2D orca;
    private static GUIStyle scroll;

    // The scroll's size in art pixels before it is blown up, and how far the orca rises above it.
    public static int ScrollWidth => InventoryPixelArt.BannerBorder.horizontal + PixelFont.Measure(Title) + 6;
    public static int ScrollHeight => InventoryPixelArt.Banner.Length;
    public static int OrcaRise => OrcaContentBottom - OrcaContentTop - OrcaOverlap;

    // The orca's sheet, point-filtered (null if it is missing).
    public static Texture2D Orca
    {
        get
        {
            if (orca != null) return orca;
            orca = Resources.Load<Texture2D>(OrcaPath);
            if (orca != null) orca.filterMode = FilterMode.Point;
            return orca;
        }
    }

    // The orca centred on centreX, its tail tucked behind a scroll whose top is at top.
    public static void DrawOrca(float centreX, float top, float time, float alpha)
    {
        Texture2D sheet = Orca;
        if (sheet == null) return;
        int frame = Mathf.FloorToInt(time * OrcaFrameRate) % 2;
        // Texture rows count from the bottom, so the sheet's top frame is the upper half.
        var uv = new Rect(0f, frame == 0 ? 0.5f : 0f, 1f, 0.5f);
        float bob = Mathf.Round(Mathf.Sin(time * 2f));
        float y = top - OrcaContentBottom + OrcaOverlap + bob;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTextureWithTexCoords(new Rect(centreX - OrcaContentCentre, y, OrcaFrameSize, OrcaFrameSize), sheet, uv);
    }

    // The scroll with the title on it, its top-left at (x, top) in artMatrix's art pixels, scale
    // times bigger. Leaves GUI.matrix scaled to the scroll.
    public static void DrawScroll(Matrix4x4 artMatrix, float x, float top, int scale, float alpha)
    {
        if (scroll == null || scroll.normal.background == null)
            scroll = InventoryPixelArt.NineSlice(InventoryPixelArt.BannerTexture, InventoryPixelArt.BannerBorder);
        GUI.matrix = artMatrix * Matrix4x4.TRS(new Vector3(x, top, 0f), Quaternion.identity, new Vector3(scale, scale, 1f));
        GUI.color = new Color(1f, 1f, 1f, alpha);
        scroll.Draw(new Rect(0f, 0f, ScrollWidth, ScrollHeight), false, false, false, false);
        PixelFont.Draw(InventoryPixelArt.BannerBorder.left + 3, 4f, Title, Ink, InkShadow);
    }
}
