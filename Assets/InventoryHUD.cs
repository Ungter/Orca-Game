using UnityEngine;
using UnityEngine.InputSystem;

// A bottom-left, pixel-art inventory. A backpack (Resources/Inventory/Backpack.png) sits in the
// corner all through gameplay; opening it slides the wooden slots out of it. Only as many slots as
// there are items show (at least one), so the row grows as things are picked up - the new slot
// slides out of the bag - and shrinks back as they are handed in. Tab, I, clicking the backpack, a
// slot's number key or picking something up opens it, and it folds back into the backpack a few
// seconds after the last interaction - unless an item is in use (the lantern held up, the clue
// letter's map held: InventorySystem.IsInUse). Then it stays out, its slots drawn like any other,
// until the item is put away, when it folds away again. Hidden on the title screen, while
// inspecting an item and during conversations, encounters and cutscenes (Interactables.Busy). Art
// lives in InventoryPixelArt; text uses PixelFont.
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
    // Seconds the slots stay out after an item is put away.
    private const float PutAwayDelay = 0.8f;
    // Seconds for the slots to slide all the way out of (or back into) the backpack.
    private const float SlideDuration = 0.3f;
    // How much later each slot leaves than the one before, as a fraction of the slide.
    private const float SlideStagger = 0.18f;
    // Art pixels between the backpack and the first slot.
    private const int BackpackGap = 3;

    // Layout in art pixels.
    private const int SlotWidth = 32;
    private const int SlotHeight = 26;
    private const int SlotGap = 2;
    private const int NameGap = 2;
    private const int LineHeight = PixelFont.CapHeight + 1;
    private const int PanelHeight = SlotHeight + NameGap + LineHeight * 2;

    private static readonly Color Parchment = new Color32(233, 214, 168, 255);
    private static readonly Color ParchmentDim = new Color32(200, 168, 114, 255);
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color Outline = new Color32(26, 15, 10, 220);
    // The halo round the lantern's slot while it is held: warm, three art pixels deep, breathing.
    private static readonly Color LanternGlow = new Color32(255, 196, 92, 255);
    private const int GlowRings = 3;
    private const float GlowStrength = 0.4f;
    private const float GlowBreath = 2.4f;

    private InventorySystem inventory;
    private bool expanded;
    private bool wasInUse;
    private bool backpackHovered;
    private float collapseAt;
    private float openAmount;
    // How many slots are out of the bag along the row, easing towards VisibleSlots.
    private float grown = 1f;
    private GUIStyle slotStyle;
    private GUIStyle slotFilledStyle;

    // The slots are out of the backpack (or on their way out).
    public bool IsExpanded => expanded;
    // 0 folded into the backpack, 1 all the way out.
    public float OpenAmount => openAmount;

    // The slots the row shows: one for each item carried, and at least one.
    public int VisibleSlots => inventory == null ? 1 : Mathf.Clamp(inventory.ItemCount(), 1, Mathf.Max(1, inventory.SlotCount()));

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
        // A slot for a new item slides out after the others; one emptied slides back in.
        grown = Mathf.MoveTowards(grown, VisibleSlots, Time.unscaledDeltaTime / SlideDuration);
    }

    private void HandleInput(float now)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.tabKey.wasPressedThisFrame || keyboard.iKey.wasPressedThisFrame))
        {
            Toggle();
        }

        Mouse mouse = ControlSettings.Mouse;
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
        int slots = VisibleSlots;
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
        float y = (point.y - panel.y) / p;
        if (y < 0f || y >= SlotHeight || x < 0f) return -1;
        int slot = Mathf.FloorToInt(x / (SlotWidth + SlotGap));
        bool inGap = x - slot * (SlotWidth + SlotGap) >= SlotWidth;
        return slot < VisibleSlots && !inGap ? slot : -1;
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

    // The slots and their names, once out: right of the backpack, sharing its bottom edge. Screen pixels
    // (IMGUI top-left origin), snapped to whole pixels.
    private Rect PanelRect()
    {
        int p = PixelScale();
        Vector2 corner = Corner();
        float x = corner.x + (BackpackSize().x + BackpackGap) * p;
        return new Rect(x, corner.y - PanelHeight * p, PanelWidth() * p, PanelHeight * p);
    }

    // How far slot i is out of the backpack, eased 0..1. Each slot leaves a little after the one
    // before it, and the last one goes back in first; a slot only just added (or emptied) is on
    // its own way out (or in).
    private float SlotProgress(int slot)
    {
        float span = 1f + SlideStagger * Mathf.Max(0, VisibleSlots - 1);
        float raw = Mathf.Min(Mathf.Clamp01(openAmount * span - SlideStagger * slot), Mathf.Clamp01(grown - slot));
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

        if (openAmount > 0f) DrawSlots(tucked, alpha);

        // The backpack goes on top, so the slots seem to come out of it. It hops a pixel when pointed at.
        GUI.color = new Color(1f, 1f, 1f, alpha);
        DrawBackpack(new Rect(bagX, bagY - (backpackHovered ? 1 : 0), bag.x, bag.y));

        GUI.color = previousColor;
        GUI.matrix = previousMatrix;
    }

    private void DrawSlots(float tucked, float alpha)
    {
        const int top = 0;
        for (int i = 0; i < inventory.SlotCount(); i++)
        {
            float out01 = SlotProgress(i);
            if (out01 <= 0f) continue;
            int x = Mathf.RoundToInt(Mathf.Lerp(tucked, i * (SlotWidth + SlotGap), out01));
            bool occupied = i < inventory.ItemCount();
            string item = occupied ? inventory.GetItem(i) : null;
            int y = top;
            float a = alpha * out01;
            var frame = new Rect(x, y, SlotWidth, SlotHeight);

            if (occupied && PlayerLantern.Handles(item) && PlayerLantern.Current != null && PlayerLantern.Current.Equipped)
                DrawLanternGlow(frame, a);
            GUI.color = new Color(1f, 1f, 1f, a);
            (occupied ? slotFilledStyle : slotStyle).Draw(frame, false, false, false, false);

            // The well inside the frame, one pixel in from its shadowed edge.
            var well = new Rect(x + InventoryPixelArt.SlotBorder.left + 1, y + InventoryPixelArt.SlotBorder.top + 1,
                SlotWidth - InventoryPixelArt.SlotBorder.horizontal - 2, SlotHeight - InventoryPixelArt.SlotBorder.vertical - 2);
            if (occupied)
            {
                DrawIcon(well, inventory.GetSprite(i));
                DrawName(x, top + SlotHeight + NameGap, item, Parchment);
            }

            Color number = occupied ? Gold : new Color(ParchmentDim.r, ParchmentDim.g, ParchmentDim.b, 0.55f);
            PixelFont.Draw(well.x, well.y, (i + 1).ToString(), number, Outline);
        }
    }

    // Rings of warm light round the slot's frame, fainter further out, without their corner pixels
    // so the halo is rounded like the frame.
    private static void DrawLanternGlow(Rect frame, float alpha)
    {
        float breath = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * GlowBreath);
        for (int ring = 1; ring <= GlowRings; ring++)
        {
            GUI.color = new Color(LanternGlow.r, LanternGlow.g, LanternGlow.b, alpha * breath * GlowStrength / ring);
            float x = frame.x - ring, y = frame.y - ring, w = frame.width + ring * 2, h = frame.height + ring * 2;
            GUI.DrawTexture(new Rect(x + 1, y, w - 2, 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x + 1, y + h - 1, w - 2, 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x, y + 1, 1, h - 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x + w - 1, y + 1, 1, h - 2), Texture2D.whiteTexture);
        }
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
    }
}
