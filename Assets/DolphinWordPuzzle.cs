using UnityEngine;
using UnityEngine.InputSystem;

// The Orca statue's anagram. The guardians' clue words (LOSS, AIR, THING, A DE GUI) supply the
// letter bank as they are discovered; move tiles between the bank and the answer slots to spell
// A SAILOR'S NIGHT GUIDE. A letter dropped on its right slot locks in there (it turns green and
// can't be moved again, nor anything swapped onto it). Closing the solved statue brings up the
// riddle's card and then reads it (StoryDirector.BeginRiddle).
//
// Two ways to move tiles, both always on (the mouse only with the mouse controls, ControlSettings):
// - Mouse: drag a tile and drop it on another place (they swap).
// - Keyboard: a gold cursor sits on a tile. The arrows move it (up and down between the answer and
//   the bank), Enter or Space picks the tile up and puts it down where the cursor is (they swap; Esc
//   puts it back). Typing a letter takes a tile with that letter from the bank (or a loose one from
//   the answer) to the cursor's answer slot and steps on; Backspace sends the slot's letter (or the
//   one before) back to the bank and Delete the slot's own. WASD would type letters here, so only
//   the arrows move. The cursor shows with the keyboard controls, or once a key is used.
[DefaultExecutionOrder(-50)]
public class DolphinWordPuzzle : MonoBehaviour, IInteractable
{
    private const string Answer = "ASAILORSNIGHTGUIDE";
    private static readonly string[] ClueWords = { "LOSS", "AIR", "THING", StoryScript.PantherWord };
    // How each clue word is shown once found.
    private static readonly string[] ClueLabels = { "LOSS", "AIR", "THING", StoryScript.PantherSpell };
    // Answer slots after which a word ends (A / SAILORS / NIGHT / GUIDE).
    private static readonly int[] AnswerBreaks = { 1, 8, 13 };
    private const int PanelWidth = 348;
    private const int PanelHeight = 194;
    private const int TileSize = 16;
    private const int TileStep = 17;
    private const int TileStart = 12;
    private const int GroupGap = 6;
    private const int SlotY = 84;
    private const int BankY = 130;

    private static readonly Color Frame = new Color32(26, 15, 10, 255);
    private static readonly Color Wood = new Color32(92, 58, 33, 255);
    private static readonly Color Well = new Color32(36, 25, 19, 255);
    private static readonly Color Paper = new Color32(233, 214, 168, 255);
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color Muted = new Color32(132, 113, 87, 255);
    private static readonly Color Correct = new Color32(104, 186, 92, 255);
    private static readonly Color CorrectPaper = new Color32(206, 236, 176, 255);

    public static bool IsOpen { get; private set; }
    public bool IsSolved { get; private set; }
    // Seconds the solved answer stays up before the statue closes by itself.
    public const float SolvedHold = 1.6f;
    // The riddle the solved anagram spells has been read (once).
    public bool HasReadRiddle { get; private set; }
    private float solvedFor;
    public bool IsDragging => dragged >= 0;
    public string ArrangedLetters => new string(slots).Replace('\0', '_');
    public string BankLetters => new string(bank).Replace('\0', '_');
    public int AvailableLetterCount { get; private set; }
    public int LockedCount { get; private set; }
    public bool IsLocked(int slot) => slot >= 0 && slot < Answer.Length && locked[slot];
    // Everything the statue draws, found on Awake: Orca and Ollie stand round it.
    public Bounds Bounds => bounds;

    [SerializeField] private float interactRadius = 2.5f;
    [SerializeField] private float hintOffsetY = 10f;
    [SerializeField] private int promptPixelSize = 3;
    [SerializeField] private int uiPixelSize = 3;

    private readonly char[] bank = new char[Answer.Length];
    private readonly char[] slots = new char[Answer.Length];
    private readonly bool[] locked = new bool[Answer.Length];
    private readonly bool[] revealed = new bool[ClueWords.Length];
    private Transform player;
    private Bounds bounds;
    private float promptAlpha;
    private int dragged = -1;
    private bool draggedSlot;
    private Vector2 pointer;
    private Vector2 grabOffset = Vector2.one * (TileSize * 0.5f);
    // The keyboard cursor: which row (the answer or the bank) and which tile. keyHold: the tile in
    // hand was picked up with the keyboard, not dragged. keyCursor: the cursor is showing.
    private bool cursorSlot = true;
    private int cursorIndex;
    private bool keyHold;
    private bool keyCursor;
    // A short note under the tiles after a key that could do nothing ("NO X LEFT"), and its clock.
    private string note;
    private float noteTime;
    public const float NoteSeconds = 1.4f;

    public bool CursorOnSlot => cursorSlot;
    public int CursorIndex => cursorIndex;
    public bool IsHoldingWithKeys => IsDragging && keyHold;
    public bool ShowsKeyCursor => keyCursor || !ControlSettings.UsesMouse;
    public string Note => noteTime > 0f ? note : null;

    private void Awake()
    {
        player = Interactables.FindPlayer();
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            bounds = new Bounds(transform.position, Vector3.zero);
        }
        else
        {
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        }
    }

    private void OnEnable() => Interactables.Add(this);

    private void OnDisable()
    {
        Interactables.Remove(this);
        Close();
    }

    private void Update()
    {
        if (GameplayDebugMenu.BlocksInput) return;
        if (PauseMenu.IsPaused) return;
        Keyboard keyboard = Keyboard.current;
        if (IsOpen)
        {
            promptAlpha = 0f;
            noteTime = Mathf.Max(0f, noteTime - Time.unscaledDeltaTime);
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                // Esc first puts back a tile held with the keys; then it closes.
                if (IsHoldingWithKeys) CancelDrag();
                else Close();
                return;
            }
            RefreshClues();
            if (IsSolved)
            {
                solvedFor += Time.unscaledDeltaTime;
                if (solvedFor >= SolvedHold) Close();
                return;
            }
            if (keyboard != null) HandleKeys(keyboard);
            Mouse mouse = ControlSettings.Mouse;
            if (mouse == null)
            {
                if (IsDragging && !keyHold) CancelDrag();
                return;
            }
            int p = PixelSize();
            Vector2 screen = mouse.position.ReadValue();
            Vector2 point = (new Vector2(screen.x, Screen.height - screen.y) - PanelOrigin(p)) / p;
            bool moved = mouse.delta.ReadValue().sqrMagnitude > 0f;
            if (moved || mouse.leftButton.wasPressedThisFrame) keyCursor = false;
            // A click takes over from a tile held with the keys: it goes back first.
            if (keyHold && mouse.leftButton.wasPressedThisFrame) CancelDrag();
            if (keyHold) pointer = point;
            else HandlePointer(point, mouse.leftButton.wasPressedThisFrame, mouse.leftButton.wasReleasedThisFrame);
            if (IsDragging && !keyHold && !mouse.leftButton.isPressed && !mouse.leftButton.wasPressedThisFrame) CancelDrag();
            return;
        }

        bool active = !Interactables.Busy && !InventoryInspection.IsOpen &&
            !TitleScreen.IsOpen && Interactables.IsNearest(this);
        promptAlpha = Mathf.MoveTowards(promptAlpha, active ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        if (active && keyboard != null && keyboard.eKey.wasPressedThisFrame) Begin();
    }

    public float InteractDistanceSqr()
    {
        if (player == null || !isActiveAndEnabled) return float.MaxValue;
        Vector3 nearest = bounds.ClosestPoint(player.position);
        Vector3 delta = player.position - nearest;
        float sqr = delta.x * delta.x + delta.z * delta.z;
        return sqr <= interactRadius * interactRadius ? sqr : float.MaxValue;
    }

    public static Vector3 GroundPromptAnchor(Bounds renderedBounds, Vector3 playerPosition)
    {
        Vector3 nearest = renderedBounds.ClosestPoint(playerPosition);
        return new Vector3(nearest.x, Mathf.Min(renderedBounds.max.y, renderedBounds.min.y + 2.5f), nearest.z);
    }

    // Orca, waiting here for a player who went alone, speaks before the statue opens.
    public void Begin()
    {
        if (IsOpen || Interactables.Busy || InventoryInspection.IsOpen || PauseMenu.IsPaused || TitleScreen.IsOpen) return;
        if (StoryDirector.InterceptStatue(Open)) return;
        Open();
    }

    // Opening it to solve sends Ollie away from beside the statue for good (StoryDirector).
    private void Open()
    {
        StoryDirector.OnStatueOpened();
        RefreshClues();
        CancelDrag();
        solvedFor = 0f;
        noteTime = 0f;
        keyCursor = false;
        // The cursor starts on the first answer slot still to fill.
        cursorSlot = true;
        cursorIndex = Mathf.Max(0, NextOpenSlot(0, 1));
        IsOpen = true;
    }

    // Closing a solved statue reads the riddle it spells (once).
    public void Close()
    {
        CancelDrag();
        bool wasOpen = IsOpen;
        IsOpen = false;
        if (!wasOpen || !IsSolved || HasReadRiddle) return;
        HasReadRiddle = true;
        StoryDirector.BeginRiddle();
    }

    // Where Orca waits for the player: just outside the statue on the side facing from.
    public Vector3 OrcaWaitingSpot(Vector3 from)
    {
        Vector3 edge = bounds.ClosestPoint(new Vector3(from.x, bounds.center.y, from.z));
        Vector3 outward = edge - bounds.center;
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.01f) outward = Vector3.back;
        Vector3 spot = edge + outward.normalized * 1.6f;
        return new Vector3(spot.x, bounds.min.y, spot.z);
    }

    public void DebugComplete()
    {
        for (int i = 0; i < Answer.Length; i++) { slots[i] = Answer[i]; bank[i] = '\0'; locked[i] = true; }
        LockedCount = Answer.Length;
        for (int i = 0; i < revealed.Length; i++) revealed[i] = true;
        AvailableLetterCount = Answer.Length;
        IsSolved = true;
        Close();
    }

    private void RefreshClues()
    {
        InventorySystem inventory = InventorySystem.instance;
        if (inventory == null) return;
        int start = 0;
        for (int word = 0; word < ClueWords.Length; word++)
        {
            string text = ClueWords[word];
            if (!revealed[word] && inventory.HasRevealedWord(text))
            {
                revealed[word] = true;
                for (int i = 0; i < text.Length; i++) bank[start + i] = text[i];
                AvailableLetterCount += text.Length;
            }
            start += text.Length;
        }
    }

    private bool Usable(bool isSlot, int index)
    {
        if (index < 0 || index >= Answer.Length) return false;
        if (isSlot) return true;
        int start = 0;
        for (int word = 0; word < ClueWords.Length; word++)
        {
            start += ClueWords[word].Length;
            if (index < start) return revealed[word];
        }
        return false;
    }

    public bool BeginDrag(bool isSlot, int index)
    {
        if (!IsOpen || IsSolved || IsDragging || !Usable(isSlot, index)) return false;
        if (isSlot && locked[index]) return false;
        if ((isSlot ? slots : bank)[index] == '\0') return false;
        dragged = index;
        draggedSlot = isSlot;
        grabOffset = Vector2.one * (TileSize * 0.5f);
        return true;
    }

    public bool DropTile(bool isSlot, int index)
    {
        if (!IsOpen || IsSolved || !IsDragging) return false;
        if (!Usable(isSlot, index) || isSlot && locked[index]) { CancelDrag(); return false; }
        char[] source = draggedSlot ? slots : bank;
        char[] destination = isSlot ? slots : bank;
        char letter = source[dragged];
        source[dragged] = destination[index];
        destination[index] = letter;
        if (isSlot) LockIfCorrect(index);
        if (draggedSlot) LockIfCorrect(dragged);
        CancelDrag();
        for (int i = 0; i < Answer.Length; i++)
            if (slots[i] != Answer[i]) return true;
        IsSolved = true;
        return true;
    }

    public void CancelDrag()
    {
        dragged = -1;
        keyHold = false;
    }

    // ---- Keyboard ------------------------------------------------------------------------------

    // One frame of keys: the arrows move the cursor, Enter or Space picks up / puts down, letters
    // type, Backspace and Delete send letters back.
    private void HandleKeys(Keyboard keyboard)
    {
        bool used = false;
        int dx = keyboard.leftArrowKey.wasPressedThisFrame ? -1 : keyboard.rightArrowKey.wasPressedThisFrame ? 1 : 0;
        int dy = keyboard.upArrowKey.wasPressedThisFrame ? -1 : keyboard.downArrowKey.wasPressedThisFrame ? 1 : 0;
        if (dx != 0 || dy != 0)
        {
            if (dy != 0) MoveCursor(0, dy);
            if (dx != 0) MoveCursor(dx, 0);
            used = true;
        }
        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
        {
            PressCursor();
            used = true;
        }
        if (keyboard.backspaceKey.wasPressedThisFrame)
        {
            Backspace();
            used = true;
        }
        if (keyboard.deleteKey.wasPressedThisFrame)
        {
            ReturnToBank(cursorSlot ? cursorIndex : -1, true);
            used = true;
        }
        for (Key key = Key.A; key <= Key.Z; key++)
        {
            if (!keyboard[key].wasPressedThisFrame) continue;
            TypeLetter((char)('A' + (key - Key.A)));
            used = true;
        }
        if (used) keyCursor = true;
    }

    // Moves the keyboard cursor: dx along the row, dy between the rows (up: the answer, down: the
    // bank), onto the tile in the other row nearest above or below it. False at an edge.
    public bool MoveCursor(int dx, int dy)
    {
        keyCursor = true;
        if (dy != 0)
        {
            bool toSlot = dy < 0;
            if (toSlot == cursorSlot) return false;
            float x = TileRect(cursorIndex, cursorSlot).center.x;
            int nearest = 0;
            for (int i = 1; i < Answer.Length; i++)
                if (Mathf.Abs(TileRect(i, toSlot).center.x - x) < Mathf.Abs(TileRect(nearest, toSlot).center.x - x)) nearest = i;
            cursorSlot = toSlot;
            cursorIndex = nearest;
            return true;
        }
        int next = Mathf.Clamp(cursorIndex + dx, 0, Answer.Length - 1);
        if (next == cursorIndex) return false;
        cursorIndex = next;
        return true;
    }

    // Puts the cursor straight on a tile (tests).
    public void PlaceCursor(bool isSlot, int index)
    {
        cursorSlot = isSlot;
        cursorIndex = Mathf.Clamp(index, 0, Answer.Length - 1);
        keyCursor = true;
    }

    // Enter or Space: picks up the tile under the cursor, or puts the one in hand down there (the
    // two swap; on its own place it simply goes back). False when nothing happened.
    public bool PressCursor()
    {
        keyCursor = true;
        if (!IsOpen || IsSolved) return false;
        if (IsDragging)
        {
            if (!keyHold) return false;
            bool dropped = DropTile(cursorSlot, cursorIndex);
            if (!dropped) Say(cursorSlot && locked[cursorIndex] ? "THAT LETTER IS LOCKED IN" : "IT CAN'T GO THERE");
            return dropped;
        }
        if (!BeginDrag(cursorSlot, cursorIndex))
        {
            Say(cursorSlot && locked[cursorIndex] ? "THAT LETTER IS LOCKED IN" :
                !Usable(cursorSlot, cursorIndex) ? "FIND MORE CLUES FOR THESE" : "NOTHING TO PICK UP");
            return false;
        }
        keyHold = true;
        return true;
    }

    // Typing a letter: a tile with it from the bank (or else one not locked in elsewhere in the
    // answer) goes to the cursor's answer slot (whatever was there swaps back), and the cursor steps
    // on to the next slot still to fill. With the cursor in the bank it starts at the first open
    // slot. False when there is no such tile or nowhere to put it.
    public bool TypeLetter(char letter)
    {
        keyCursor = true;
        if (!IsOpen || IsSolved || IsDragging) return false;
        letter = char.ToUpperInvariant(letter);
        int target = cursorSlot ? cursorIndex : NextOpenSlot(0, 1);
        if (target >= 0 && locked[target]) target = NextOpenSlot(target, 1);
        if (target < 0)
        {
            Say("NO SLOT LEFT TO FILL");
            return false;
        }
        bool fromSlot = false;
        int source = -1;
        for (int i = 0; i < Answer.Length && source < 0; i++)
            if (bank[i] == letter && Usable(false, i)) source = i;
        for (int i = 0; i < Answer.Length && source < 0; i++)
            if (i != target && slots[i] == letter && !locked[i]) { source = i; fromSlot = true; }
        if (source < 0)
        {
            Say("NO " + letter + " LEFT");
            return false;
        }
        cursorSlot = true;
        cursorIndex = target;
        if (!BeginDrag(fromSlot, source) || !DropTile(true, target)) return false;
        if (!IsSolved)
        {
            int next = NextOpenSlot(target + 1, 1);
            cursorIndex = next >= 0 ? next : target;
        }
        return true;
    }

    // Backspace: the letter on the cursor's slot goes back to the bank; on an empty (or locked)
    // slot the cursor steps back to the one before and sends that letter back.
    public bool Backspace()
    {
        keyCursor = true;
        if (!IsOpen || IsSolved || IsDragging) return false;
        if (!cursorSlot)
        {
            cursorSlot = true;
            cursorIndex = Mathf.Max(0, NextOpenSlot(0, 1));
        }
        if (slots[cursorIndex] != '\0' && !locked[cursorIndex]) return ReturnToBank(cursorIndex, false);
        for (int i = cursorIndex - 1; i >= 0; i--)
        {
            if (locked[i]) continue;
            cursorIndex = i;
            return slots[i] != '\0' && ReturnToBank(i, false);
        }
        return false;
    }

    // Sends an answer slot's letter back to the first empty place in the bank. Delete says so
    // when there is nothing to send back.
    public bool ReturnToBank(int slot, bool complain)
    {
        keyCursor = true;
        if (!IsOpen || IsSolved || IsDragging || slot < 0 || slot >= Answer.Length) return false;
        if (locked[slot] || slots[slot] == '\0')
        {
            if (complain) Say(locked[slot] ? "THAT LETTER IS LOCKED IN" : "NOTHING TO SEND BACK");
            return false;
        }
        for (int i = 0; i < Answer.Length; i++)
        {
            if (bank[i] != '\0' || !Usable(false, i)) continue;
            return BeginDrag(true, slot) && DropTile(false, i);
        }
        return false;
    }

    // The next answer slot from start on (step +1 right, -1 left) that is neither filled with its
    // own letter nor locked: empty first, else any not locked. -1 for none.
    private int NextOpenSlot(int start, int step)
    {
        for (int i = start; i >= 0 && i < Answer.Length; i += step)
            if (!locked[i] && slots[i] == '\0') return i;
        for (int i = start; i >= 0 && i < Answer.Length; i += step)
            if (!locked[i]) return i;
        return -1;
    }

    private void Say(string text)
    {
        note = text;
        noteTime = NoteSeconds;
    }

    // A letter on its own slot of the answer stays there.
    private void LockIfCorrect(int slot)
    {
        if (locked[slot] || slots[slot] == '\0' || slots[slot] != Answer[slot]) return;
        locked[slot] = true;
        LockedCount++;
    }

    // Panel-space coordinates keep dragging independent of screen resolution and UI scale.
    public void HandlePointer(Vector2 point, bool pressed, bool released)
    {
        pointer = point;
        if (!IsOpen || IsSolved) return;
        bool hit = TileAt(point, out bool isSlot, out int index);
        if (pressed && hit && BeginDrag(isSlot, index))
            grabOffset = point - TileRect(index, isSlot).position;
        if (!released || !IsDragging) return;
        if (hit) DropTile(isSlot, index);
        else CancelDrag();
    }

    private bool TileAt(Vector2 point, out bool isSlot, out int index)
    {
        for (int i = 0; i < Answer.Length; i++)
        {
            if (TileRect(i, true).Contains(point)) { isSlot = true; index = i; return true; }
            if (Usable(false, i) && TileRect(i, false).Contains(point)) { isSlot = false; index = i; return true; }
        }
        isSlot = false;
        index = -1;
        return false;
    }

    // Gaps split the slots into the answer's words and the bank into the clue words.
    private static Rect TileRect(int index, bool isSlot)
    {
        int extra = 0;
        if (isSlot)
        {
            foreach (int end in AnswerBreaks) if (index >= end) extra += GroupGap;
        }
        else
        {
            int end = 0;
            for (int word = 0; word < ClueWords.Length - 1; word++)
            {
                end += ClueWords[word].Length;
                if (index >= end) extra += GroupGap;
            }
        }
        return new Rect(TileStart + index * TileStep + extra, isSlot ? SlotY : BankY, TileSize, TileSize);
    }

    private int PixelSize()
    {
        int desired = Mathf.Max(1, Mathf.RoundToInt(uiPixelSize * InteractPrompt.UIScale()));
        return Mathf.Max(1, Mathf.Min(desired, Screen.width / PanelWidth, Screen.height / PanelHeight));
    }

    private static Vector2 PanelOrigin(int p) =>
        new Vector2(Mathf.RoundToInt((Screen.width - PanelWidth * p) * 0.5f),
            Mathf.RoundToInt((Screen.height - PanelHeight * p) * 0.5f));

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!IsOpen)
        {
            InteractPrompt.Draw(GroundPromptAnchor(bounds, player != null ? player.position : transform.position),
                hintOffsetY, "E", "Arrange", promptPixelSize, promptAlpha);
            return;
        }

        int p = PixelSize();
        Matrix4x4 previous = GUI.matrix;
        int previousDepth = GUI.depth;
        GUI.depth = -1000;
        Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
        GUI.matrix = previous * Matrix4x4.TRS(PanelOrigin(p), Quaternion.identity, new Vector3(p, p, 1f));
        Fill(new Rect(0, 0, PanelWidth, PanelHeight), Frame);
        Fill(new Rect(2, 2, PanelWidth - 4, PanelHeight - 4), Wood);
        Fill(new Rect(4, 4, PanelWidth - 8, PanelHeight - 8), Well);
        DrawCentred(11, "ORCA STATUE", Gold);
        DrawCentred(30, "REVEALED WORDS", Gold);
        string words = "";
        for (int i = 0; i < ClueWords.Length; i++)
            words += (i > 0 ? "    " : "") + (revealed[i] ? ClueLabels[i] : "????");
        DrawCentred(47, words, Paper);
        DrawCentred(66, IsSolved ? "YOU WIN" : AvailableLetterCount == 0 ?
            "FIND CLUES TO UNLOCK TILES" : ControlSettings.UsesMouse ? "DRAG OR TYPE LETTERS INTO THE ANSWER" :
            "TYPE OR MOVE LETTERS INTO THE ANSWER", IsSolved ? Gold : Paper);
        DrawCentred(114, "LETTER BANK", Gold);

        bool hovering = TileAt(pointer, out bool hoverSlot, out int hoverIndex);
        // Held with the keys, the tile goes where the cursor is.
        if (keyHold)
        {
            hovering = true;
            hoverSlot = cursorSlot;
            hoverIndex = cursorIndex;
        }
        for (int i = 0; i < Answer.Length; i++)
        {
            bool slotSource = IsDragging && draggedSlot && dragged == i;
            bool bankSource = IsDragging && !draggedSlot && dragged == i;
            DrawTile(TileRect(i, true), slotSource ? '\0' : slots[i],
                IsDragging && hovering && hoverSlot && hoverIndex == i && !locked[i], IsSolved, false, locked[i]);
            DrawTile(TileRect(i, false), bankSource ? '\0' : bank[i],
                IsDragging && hovering && !hoverSlot && hoverIndex == i, false, !Usable(false, i), false);
        }
        if (!IsSolved && ShowsKeyCursor) DrawCursor(TileRect(cursorIndex, cursorSlot));
        if (Note != null) DrawCentred(156, Note, Gold);
        else DrawCentred(156, AvailableLetterCount < Answer.Length ? "MORE CLUES ADD MORE LETTERS" :
            LockedCount > 0 ? "CORRECT LETTERS LOCK IN GREEN" : "ALL CLUE LETTERS FOUND", Muted);
        if (IsSolved) DrawCentred(177, "A SAILOR'S NIGHT GUIDE", Paper);
        else
        {
            DrawCentred(170, ControlSettings.UsesMouse ? "[DRAG] OR [ARROWS] + [ENTER] MOVE TILES    [A-Z] TYPE" :
                "[ARROWS] MOVE    [ENTER] PICK UP / PUT DOWN    [A-Z] TYPE", Paper);
            DrawCentred(181, "[BACKSPACE] TAKE BACK    [ESC] CLOSE", Paper);
        }
        if (IsDragging)
        {
            char letter = (draggedSlot ? slots : bank)[dragged];
            // In hand from the keys it floats just above the cursor; dragged, under the pointer.
            Rect cursor = TileRect(cursorIndex, cursorSlot);
            Vector2 at = keyHold ? new Vector2(cursor.x, cursor.y - TileSize * 0.6f) : pointer - grabOffset;
            DrawTile(new Rect(at, Vector2.one * TileSize), letter, true, false, false, false);
        }
        GUI.matrix = previous;
        GUI.depth = previousDepth;
    }

    // hidden: a bank tile whose clue isn't found yet. correct: a slot whose letter has locked in.
    private static void DrawTile(Rect rect, char letter, bool highlighted, bool won, bool hidden, bool correct)
    {
        Fill(new Rect(rect.x + 1f, rect.y + 2f, rect.width, rect.height), Frame);
        Fill(rect, correct ? Correct : highlighted || won ? Gold : Wood);
        Fill(new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 3f),
            hidden || letter == '\0' ? Well : correct ? CorrectPaper : Paper);
        if (letter == '\0' && !hidden) return;
        string text = hidden ? "?" : letter.ToString();
        PixelFont.Draw(rect.x + Mathf.Floor((rect.width - PixelFont.Measure(text)) * 0.5f),
            rect.y + 5f, text, hidden ? Muted : Frame);
    }

    // The keyboard cursor: a pulsing gold frame two pixels round the tile, with a notch under it.
    private static void DrawCursor(Rect tile)
    {
        float pulse = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 8f);
        var colour = new Color(Gold.r, Gold.g, Gold.b, pulse);
        Rect frame = new Rect(tile.x - 2f, tile.y - 2f, tile.width + 4f, tile.height + 5f);
        Fill(new Rect(frame.x, frame.y, frame.width, 1f), colour);
        Fill(new Rect(frame.x, frame.yMax - 1f, frame.width, 1f), colour);
        Fill(new Rect(frame.x, frame.y, 1f, frame.height), colour);
        Fill(new Rect(frame.xMax - 1f, frame.y, 1f, frame.height), colour);
        Fill(new Rect(Mathf.Floor(tile.center.x) - 1f, frame.yMax, 3f, 1f), colour);
    }

    private static void DrawCentred(int y, string text, Color color) =>
        PixelFont.Draw((PanelWidth - PixelFont.Measure(text)) * 0.5f, y, text, color);

    private static void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
