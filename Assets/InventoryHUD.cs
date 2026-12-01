using UnityEngine;
using UnityEngine.InputSystem;

// A bottom-left, pixel-art inventory. A backpack (Resources/Inventory/Backpack.png) sits in the
// corner all through gameplay; opening it slides the wooden slots under their parchment banner out
// of it. Tab, I, clicking the backpack, a slot's number key or picking something up opens it, and
// it folds back into the backpack a few seconds after the last interaction - unless an item is in
// use (the lantern held up, the clue letter's map held: InventorySystem.IsInUse). Then it stays
// out and that slot is lifted with a pulsing bright rim until the item is put away, when it folds
// away again. Hidden on the title screen, while inspecting an item and during conversations,
// encounters and cutscenes (Interactables.Busy). Art lives in InventoryPixelArt; text uses PixelFont.
[RequireComponent(typeof(InventorySystem), typeof(InventoryInspection))]
public class InventoryHUD : MonoBehaviour
{
    // Gap to the screen edge, in reference pixels at 1280x720.
    [SerializeField]
    private float margin = 24f;

    // Screen pixels per art pixel at 1280x720; rounded to a whole number at any resolution.
    [SerializeField]
    private int pixelSize = 3;

    // Seconds after the last interaction before the slots fold back into the backpack.
    private const float CollapseDelay = 4f;
    // Seconds the slots stay out after an item is put away, so its rim is seen going out.
    private const float PutAwayDelay = 0.8f;
    // Seconds for the slots to slide all the way out of (or back into) the backpack.
    private const float SlideDuration = 0.3f;
    // How much later each slot leaves than the one before, as a fraction of the slide.
    private const float SlideStagger = 0.18f;
    // Art pixels between the backpack and the first slot.
    private const int BackpackGap = 3;
    // Art pixels the in-use slot is lifted above the others.
    private const int InUseLift = 2;
    // Radians per second of the in-use rim's pulse.
    private const float GlowPulseSpeed = 5f;

    // Layout in art pixels.
    private const int SlotWidth = 32;
    private const int SlotHeight = 26;
    private const int SlotGap = 2;
    private const int BannerHeight = 14;
    private const int RowGap = 3;
    private const int NameGap = 2;
    private const int LineHeight = PixelFont.CapHeight + 1;
    private const int PanelHeight = BannerHeight + RowGap + SlotHeight + NameGap + LineHeight * 2;

    private static readonly Color Ink = new Color32(59, 36, 22, 255);
    private static readonly Color InkShadow = new Color32(200, 168, 114, 140);
    private static readonly Color Parchment = new Color32(233, 214, 168, 255);
    private static readonly Color ParchmentDim = new Color32(200, 168, 114, 255);
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color Glow = new Color32(255, 244, 200, 255);
    private static readonly Color Blood = new Color32(196, 52, 40, 255);
    private static readonly Color Outline = new Color32(26, 15, 10, 220);

    private InventorySystem inventory;
    private bool expanded;
    private bool wasInUse;
    private bool backpackHovered;
    private float collapseAt;
    private float openAmount;
    private GUIStyle slotStyle;
    private GUIStyle slotFilledStyle;
    private GUIStyle bannerStyle;

    // The slots are out of the backpack (or on their way out).
    public bool IsExpanded => expanded;
    // 0 folded into the backpack, 1 all the way out.
    public float OpenAmount => openAmount;

    // Nothing of the inventory is drawn (or clickable) on the title screen, while an item is
    // inspected, or during conversations, encounters and cutscenes.
    public static bool Hidden => TitleScreen.IsOpen || InventoryInspection.IsOpen || Interactables.Busy;

    private void Awake()
    {
        inventory = GetComponent<InventorySystem>();
    }

    private void OnEnable()
    {
        inventory.Interacted += Open;
    }

    private void OnDisable()
    {
        inventory.Interacted -= Open;
    }

    // Slides the slots out (or keeps them out) and restarts the wait before they fold away.
    public void Open()
    {
        expanded = true;
        collapseAt = Time.unscaledTime + CollapseDelay;
    }

    // Folds the slots into the backpack - not while an item is in use.
    public void Collapse()
    {
        if (inventory != null && inventory.AnyInUse()) return;
        expanded = false;
    }

    public void Toggle()
    {
        if (expanded) Collapse();
        else Open();
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        if (!GameplayDebugMenu.BlocksInput && !PauseMenu.IsPaused && !Hidden)
        {
            HandleInput(now);
        }
        else
        {
            backpackHovered = false;
        }

        // An item in use keeps the slots out; putting it away lets them fold up shortly after.
        bool inUse = inventory.AnyInUse();
        if (inUse) expanded = true;
        else if (wasInUse) collapseAt = now + PutAwayDelay;
        wasInUse = inUse;
        if (!inUse && expanded && now >= collapseAt) expanded = false;

        openAmount = Mathf.MoveTowards(openAmount, expanded ? 1f : 0f, Time.unscaledDeltaTime / SlideDuration);
    }

    private void HandleInput(float now)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.tabKey.wasPressedThisFrame || keyboard.iKey.wasPressedThisFrame))
        {
            Toggle();
        }

        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            backpackHovered = false;
            return;
        }
        Vector2 position = mouse.position.ReadValue();
        position = new Vector2(position.x, Screen.height - position.y);
        backpackHovered = BackpackAt(position);
        bool slotsOut = expanded && openAmount > 0.5f;
        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (backpackHovered)
            {
                Toggle();
            }
            else if (slotsOut)
            {
                // Clicking the lantern's or the clue letter's slot holds it up or puts it away, like its number key.
                int slot = SlotAt(position);
                string item = slot >= 0 ? inventory.GetItem(slot) : null;
                if (PlayerLantern.Current != null && PlayerLantern.Handles(item)) PlayerLantern.Current.Toggle();
                else if (ClueMinigame.Current != null && item != null && ClueMinigame.Current.Handles(item)) ClueMinigame.Current.ToggleHeld();
            }
        }
        bool pointerActivity = mouse.delta.ReadValue().sqrMagnitude > 0f
            || mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame
            || mouse.scroll.ReadValue().sqrMagnitude > 0f;
        // Pointing at the open slots keeps them out; a parked cursor does not.
        if (pointerActivity && expanded && (PanelRect().Contains(position) || backpackHovered))
        {
            collapseAt = Mathf.Max(collapseAt, now + CollapseDelay);
        }
    }

    private static float UIScale()
    {
        return Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
    }

    private int PixelScale()
    {
        return Mathf.Max(1, Mathf.RoundToInt(pixelSize * UIScale()));
    }

    private int PanelWidth()
    {
        int slots = inventory.SlotCount();
        return slots * SlotWidth + Mathf.Max(0, slots - 1) * SlotGap;
    }

    // Backpack size in art pixels.
    private static Vector2Int BackpackSize()
    {
        return InventoryPixelArt.BackpackSize;
    }

    // Slot under a screen point (IMGUI top-left origin), or -1. Geometry only: the slots' place when out.
    public int SlotAt(Vector2 point)
    {
        Rect panel = PanelRect();
        int p = PixelScale();
        float x = (point.x - panel.x) / p;
        float y = (point.y - panel.y) / p - (BannerHeight + RowGap);
        if (y < 0f || y >= SlotHeight || x < 0f) return -1;
        int slot = Mathf.FloorToInt(x / (SlotWidth + SlotGap));
        bool inGap = x - slot * (SlotWidth + SlotGap) >= SlotWidth;
        return slot < inventory.SlotCount() && !inGap ? slot : -1;
    }

    // True when a screen point (IMGUI top-left origin) is on the backpack.
    public bool BackpackAt(Vector2 point)
    {
        return BackpackRect().Contains(point);
    }

    // Bottom-left corner of the HUD in screen pixels (IMGUI top-left origin), snapped to whole pixels.
    private Vector2 Corner()
    {
        float scale = UIScale();
        Rect safeArea = Screen.safeArea;
        // IMGUI uses a top-left origin; Screen.safeArea uses a bottom-left origin.
        return new Vector2(Mathf.Round(safeArea.xMin + margin * scale),
            Mathf.Round(Screen.height - safeArea.yMin - margin * scale));
    }

    // The backpack in the bottom-left corner, in screen pixels (IMGUI top-left origin).
    private Rect BackpackRect()
    {
        int p = PixelScale();
        Vector2 corner = Corner();
        Vector2Int size = BackpackSize();
        return new Rect(corner.x, corner.y - size.y * p, size.x * p, size.y * p);
    }

    // Banner and slots, once out: right of the backpack, sharing its bottom edge. Screen pixels
    // (IMGUI top-left origin), snapped to whole pixels.
    private Rect PanelRect()
    {
        int p = PixelScale();
        Vector2 corner = Corner();
        float x = corner.x + (BackpackSize().x + BackpackGap) * p;
        return new Rect(x, corner.y - PanelHeight * p, PanelWidth() * p, PanelHeight * p);
    }

    // How far slot i is out of the backpack, eased 0..1. Each slot leaves a little after the one
    // before it, and the last one goes back in first.
    private float SlotProgress(int slot)
    {
        float span = 1f + SlideStagger * Mathf.Max(0, inventory.SlotCount() - 1);
        float raw = Mathf.Clamp01(openAmount * span - SlideStagger * slot);
        return raw * raw * (3f - 2f * raw);
    }

    private void OnGUI()
    {
        if (inventory == null || Hidden || Event.current.type != EventType.Repaint)
        {
            return;
        }

        BuildStyles();
        Color previousColor = GUI.color;
        Matrix4x4 previousMatrix = GUI.matrix;
        Rect panel = PanelRect();
        int p = PixelScale();
        // Draw in art pixels: one GUI unit is one art pixel, an exact p x p block on screen. Every
        // position is rounded to a whole art pixel, so the sliding slots stay pixel-perfect.
        GUI.matrix = Matrix4x4.TRS(new Vector3(panel.x, panel.y, 0f), Quaternion.identity, new Vector3(p, p, 1f));
        float alpha = previousColor.a;

        Vector2Int bag = BackpackSize();
        int bagX = -(BackpackGap + bag.x);
        int bagY = PanelHeight - bag.y;
        // Slots start out tucked behind the middle of the backpack.
        float tucked = bagX + bag.x * 0.5f - SlotWidth * 0.5f;

        if (openAmount > 0f)
        {
            float bannerOut = SlotProgress(0);
            GUI.color = new Color(1f, 1f, 1f, alpha * bannerOut);
            DrawHeader(Mathf.Round(Mathf.Lerp(tucked, 0f, bannerOut)));
            DrawSlots(tucked, alpha);
        }

        // The backpack goes on top, so the slots seem to come out of it. It hops a pixel when pointed at.
        GUI.color = new Color(1f, 1f, 1f, alpha);
        DrawBackpack(new Rect(bagX, bagY - (backpackHovered ? 1 : 0), bag.x, bag.y));

        GUI.color = previousColor;
        GUI.matrix = previousMatrix;
    }

    private void DrawSlots(float tucked, float alpha)
    {
        int top = BannerHeight + RowGap;
        float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * GlowPulseSpeed);
        for (int i = 0; i < inventory.SlotCount(); i++)
        {
            float out01 = SlotProgress(i);
            if (out01 <= 0f) continue;
            int x = Mathf.RoundToInt(Mathf.Lerp(tucked, i * (SlotWidth + SlotGap), out01));
            bool occupied = i < inventory.ItemCount();
            string item = occupied ? inventory.GetItem(i) : null;
            bool inUse = occupied && InventorySystem.IsInUse(item);
            int y = top - (inUse ? Mathf.RoundToInt(InUseLift * out01) : 0);
            float a = alpha * out01;
            var frame = new Rect(x, y, SlotWidth, SlotHeight);

            if (inUse)
            {
                // A bright, pulsing halo round the frame of the item being used.
                DrawRing(frame, 1, Glow, a * pulse);
                DrawRing(frame, 2, Gold, a * pulse * 0.6f);
                DrawRing(frame, 3, Gold, a * pulse * 0.25f);
            }

            GUI.color = new Color(1f, 1f, 1f, a);
            (occupied ? slotFilledStyle : slotStyle).Draw(frame, false, false, false, false);

            // The well inside the frame, one pixel in from its shadowed edge.
            var well = new Rect(x + InventoryPixelArt.SlotBorder.left + 1, y + InventoryPixelArt.SlotBorder.top + 1,
                SlotWidth - InventoryPixelArt.SlotBorder.horizontal - 2, SlotHeight - InventoryPixelArt.SlotBorder.vertical - 2);
            if (inUse)
            {
                // And a solid gold rim round its well.
                DrawRing(well, 1, Gold, a);
                GUI.color = new Color(1f, 1f, 1f, a);
            }
            if (occupied)
            {
                DrawIcon(well, inventory.GetSprite(i));
                DrawName(x, top + SlotHeight + NameGap, item, inUse ? Gold : Parchment);
            }

            Color number = occupied ? Gold : new Color(ParchmentDim.r, ParchmentDim.g, ParchmentDim.b, 0.55f);
            PixelFont.Draw(well.x, well.y, (i + 1).ToString(), number, Outline);
        }
    }

    // A one-pixel ring `distance` pixels outside a rect, its corners cut so it reads round.
    private static void DrawRing(Rect inner, int distance, Color color, float alpha)
    {
        var r = new Rect(inner.x - distance, inner.y - distance, inner.width + distance * 2, inner.height + distance * 2);
        GUI.color = new Color(color.r, color.g, color.b, alpha);
        GUI.DrawTexture(new Rect(r.x + 1, r.y, r.width - 2, 1), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x + 1, r.yMax - 1, r.width - 2, 1), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.y + 1, 1, r.height - 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.xMax - 1, r.y + 1, 1, r.height - 2), Texture2D.whiteTexture);
    }

    private void DrawBackpack(Rect target)
    {
        Texture2D texture = InventoryPixelArt.BackpackTexture;
        if (texture == null)
        {
            // Without its picture the bag is still a place to click: an empty slot frame.
            slotStyle.Draw(target, false, false, false, false);
            return;
        }
        // The source is drawn on a grid of BackpackTexel pixels per art pixel, so point sampling
        // it at one art pixel per cell lands every cell on an exact p x p block.
        RectInt source = InventoryPixelArt.BackpackSource;
        var uv = new Rect((float)source.x / texture.width, (float)source.y / texture.height,
            (float)source.width / texture.width, (float)source.height / texture.height);
        GUI.DrawTextureWithTexCoords(target, texture, uv);
    }

    private void DrawHeader(float x)
    {
        string title = "INVENTORY " + inventory.ItemCount() + "/" + inventory.SlotCount();
        int titleWidth = PixelFont.Measure(title);
        int bannerWidth = InventoryPixelArt.BannerBorder.horizontal + titleWidth + 6;
        bannerStyle.Draw(new Rect(x, 0f, bannerWidth, BannerHeight), false, false, false, false);
        PixelFont.Draw(x + InventoryPixelArt.BannerBorder.left + 3, 4f, title, Ink, InkShadow);

        if (inventory.IsFull())
        {
            PixelFont.Draw(x + bannerWidth + 3, 5f, "FULL", Blood, Outline);
        }
    }

    private static void DrawIcon(Rect well, Sprite sprite)
    {
        if (sprite == null || sprite.texture == null)
        {
            return;
        }

        Rect source = sprite.textureRect;
        float fit = Mathf.Min(well.width / source.width, well.height / source.height);
        float width = source.width * fit;
        float height = source.height * fit;
        var target = new Rect(well.x + (well.width - width) * 0.5f, well.y + (well.height - height) * 0.5f, width, height);
        var uv = new Rect(source.x / sprite.texture.width, source.y / sprite.texture.height,
            source.width / sprite.texture.width, source.height / sprite.texture.height);
        GUI.DrawTextureWithTexCoords(target, sprite.texture, uv);
    }

    // Item name under its slot: word-wrapped to the slot width, at most two centred lines.
    private static void DrawName(int slotX, int y, string name, Color color)
    {
        if (string.IsNullOrEmpty(name))
        {
            return;
        }

        string[] words = name.ToUpperInvariant().Split(' ');
        string line = "";
        int lines = 0;
        for (int w = 0; w <= words.Length && lines < 2; w++)
        {
            string candidate = w < words.Length ? (line.Length == 0 ? words[w] : line + " " + words[w]) : null;
            bool flush = candidate == null || (line.Length > 0 && PixelFont.Measure(candidate) > SlotWidth);
            if (flush)
            {
                if (lines == 1 && w < words.Length)
                {
                    line += "..";
                }
                int width = PixelFont.Measure(line);
                PixelFont.Draw(slotX + Mathf.Floor((SlotWidth - width) * 0.5f), y + lines * LineHeight, line, color, Outline);
                lines++;
                line = w < words.Length ? words[w] : "";
            }
            else
            {
                line = candidate;
            }
        }
    }

    private void BuildStyles()
    {
        if (slotStyle != null && slotStyle.normal.background != null)
        {
            return;
        }

        slotStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.SlotTexture, InventoryPixelArt.SlotBorder);
        slotFilledStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.SlotFilledTexture, InventoryPixelArt.SlotBorder);
        bannerStyle = InventoryPixelArt.NineSlice(InventoryPixelArt.BannerTexture, InventoryPixelArt.BannerBorder);
    }
}
