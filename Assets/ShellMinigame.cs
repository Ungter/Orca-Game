using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Four rounds of identity tracking in the magician's window and legacy clue inspections.
// Rounds 3 and 4 hide two panthers that must be found in order: while they are shown before the
// shuffle, a big pixel "1" and "2" sits on each lifted hat right above its panther (HatPose.order)
// and the prompt reads "1: BLUE PANTHER  2: YELLOW PANTHER"; the numbers go once the hats come down.
// Rounds 1 and 2, with one panther, mix a fake-out among the swaps (two neighbouring hats slide
// together, bump and slide back home; never the first or last move). Every round with three hats
// or more finishes on the three-way shuffle: of three neighbouring hats (one of them a panther's),
// left goes to middle, middle to right, and the right one arcs wide over both back to the left,
// every hat in sight the whole time.
// Winning writes the spell "A de gui" on the reward paper and banks it as one word, ADEGUI.
// In the window A/D pick a hat and Enter lifts it; with the mouse controls (ControlSettings) the
// pointer picks the hat it is over and a click lifts it, and a click on NEXT ROUND / RETRY ROUND
// presses it.
[DefaultExecutionOrder(20)]
public class ShellMinigame : MonoBehaviour
{
    private const int CanvasWidth = 800;
    private const int CanvasHeight = 500;
    private const float HatY = 265f;
    private const float HatWidth = 130f;
    private const float HatHeight = 145f;
    private const int RoundCount = 4;
    private const float ResultSeconds = 0.8f;
    private const float KeywordHoldSeconds = 3f;
    private const float KeywordFadeSeconds = 0.65f;
    private const string ItemName = "Clue Letter 2";
    private const string LossMessage = "OUTPLAYED BY A HAT.";
    // The big find-order number on a lifted hat: cap height and offset above the hat's centre.
    private const float OrderFontSize = 48f;
    private const float OrderLift = 10f;
    // A fake-out's hats stop when this much of a hat's width separates their centres: brims touching.
    private const float BumpGap = 0.8f;
    // How high the three-way shuffle's right hat arcs over the other two: twice a swap's hop, and
    // still under the message line.
    private const float WideArc = 70f;

    [SerializeField] private string victoryKeyword = "A de gui";

    // The spell goes into the word bank as one word, spaces stripped (StoryScript.PantherWord).
    private string BankWord => victoryKeyword.Replace(" ", "");

    private static readonly Color Ink = new Color32(60, 42, 30, 255);
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color Green = new Color32(65, 190, 112, 255);
    private static readonly Color Red = new Color32(210, 65, 55, 255);

    private enum Phase { Reveal, Shuffle, Guess, Found, RoundWon, Won, Lost }

    // What the current shuffle move does: two hats trade places, two neighbours feint a swap, or
    // every hat moves one place right with the rightmost arcing back to the left.
    public enum ShuffleMove { Swap, FakeOut, ThreeWay }

    private static readonly int[] RoundHats = { 2, 3, 4, 5 };
    private static readonly int[] RoundPanthers = { 1, 1, 2, 2 };
    private static readonly float[] RevealTimes = { 2.4f, 2.2f, 3.8f, 3.8f };
    private static readonly string[] PantherNames = { "Blue Panther", "Yellow Panther", "Green Panther", "Pink Panther", "Purple Panther", "White Panther" };
    private static readonly string[] PantherResources = { "Azure", "Amber", "Jade", "Rose", "Violet", "Pearl" };
    private static readonly Color[] HatColors =
    {
        new Color32(90, 170, 255, 255), new Color32(255, 215, 80, 255),
        new Color32(100, 225, 135, 255), new Color32(255, 120, 150, 255),
        new Color32(195, 135, 255, 255), new Color32(255, 165, 85, 255)
    };

    public struct HatPose
    {
        public float x, y, lift, tilt, scaleX, scaleY;
        public int panther;
        public Color color;
        public bool revealed, showPanther, hovered;
        // The order this hat's panther must be found in (1, 2); only during a two-panther reveal
        // while the panther is showing, otherwise 0 for no number.
        public int order;
    }

    private class Hat
    {
        public float x;
        public float startX;
        public float targetX;
        public float arc;
        public float tilt;
        public Color color = Color.white;
        public Color startColor = Color.white;
        public Color targetColor = Color.white;
        public int colorIndex = -1;
        public int pantherType = -1;
        public bool revealed;
        public float revealedAt;
        public RawImage image;
        public RawImage panther;
        public RawImage marker;
        public PixelText order;
    }

    // The final round uses the most hats.
    public static int MaxHatCount => RoundHats[RoundHats.Length - 1];

    private readonly Hat[] hats = CreateHats();
    private RectTransform surface;
    private RectTransform gameRoot;
    private RawImage backgroundImage;
    private PixelText roundLabel;
    private PixelText message;
    private PixelText footer;
    private PixelText controls;
    private Image roundAction;
    private PixelText roundActionLabel;
    private RectTransform victory;
    private Image victoryPaper;
    private RawImage keywordInk;
    private CanvasGroup victoryFade;
    [System.NonSerialized] private CursiveWriter keywordWriter;
    private Texture2D markerTexture;
    private Phase phase;
    private int roundIndex;
    private float phaseElapsed;
    private float animationElapsed;
    private float swapElapsed;
    private int movesLeft;
    private int swapA;
    private int swapB;
    private int previousA = -1;
    private int previousB = -1;
    private ShuffleMove move;
    // Bit i set: move i of this shuffle is a fake-out.
    private int fakeOutMoves;
    // The hat picked with A/D in the window (the outdoor stage sets it from the nearest hat).
    private int hoveredHat = -1;
    // Where the A/D selection starts when a guess opens: the middle, then the last hat chosen.
    private float selectionX = CanvasWidth * 0.5f;
    private float keywordHoldElapsed;
    private int targetPanther;
    private bool started;
    private bool worldMode;
    private bool worldPlayback;
    private bool keywordRecorded;
    private WorldHatStage worldStage;

    private int ActiveHatCount => RoundHats[roundIndex];
    private int ShuffleMoves => 6 + roundIndex * 6;
    private float SwapSeconds => 0.78f - roundIndex * 0.13f;
    // The fake-out goes there and back; the three-way shuffle's arc covers the whole row.
    private float MoveSeconds => move == ShuffleMove.ThreeWay ? SwapSeconds * 1.6f :
        move == ShuffleMove.FakeOut ? SwapSeconds * 1.3f : SwapSeconds;
    private float RevealSeconds => RevealTimes[roundIndex];

    public int HatCount => ActiveHatCount;
    public int PantherCount => RoundPanthers[roundIndex];
    public int RequestedPanther => targetPanther;
    public ShuffleMove CurrentMove => move;
    public bool IsWorldGame => worldMode;
    public bool AcceptsGuess => phase == Phase.Guess && (!worldMode || worldPlayback);
    public bool CanContinue => (phase == Phase.RoundWon || phase == Phase.Lost) && phaseElapsed >= ResultSeconds;
    public string RoundTitle => $"ROUND {roundIndex + 1}";
    public string Message => phase == Phase.Reveal ? PantherCount == 1 ? "Remember the panther's hat" : "Remember both panthers' hats" :
        phase == Phase.Shuffle ? "Keep your eyes on the hats..." :
        phase == Phase.Guess ? $"Find {PantherName(targetPanther)}" :
        phase == Phase.Found ? $"{PantherName(targetPanther)} FOUND!" :
        phase == Phase.RoundWon ? "FOUND THEM! Ready for the next round?" :
        phase == Phase.Won ? "ALL FOUR ROUNDS CLEARED!" : LossMessage;
    public string Instructions => phase == Phase.Reveal ? PantherCount == 1 ? "Follow this hat through every swap." : OrderPrompt(PantherCount) :
        phase == Phase.Shuffle ? $"{ShuffleMoves - movesLeft}/{ShuffleMoves} moves" :
        phase == Phase.Guess ? $"{targetPanther}/{PantherCount} found. " +
            (worldMode ? ControlSettings.UsesMouse ? "Walk up to the requested panther's hat, or click it." : "Walk up to the requested panther's hat." :
                ControlSettings.UsesMouse ? "Click the requested panther's hat, or pick it with A and D." : "Pick the requested panther's hat with A and D.") :
        phase == Phase.Found ? $"Next, find {targetPanther + 2}: {PantherName(targetPanther + 1)}." :
        phase == Phase.RoundWon ? $"Next: {RoundHats[roundIndex + 1]} hats. Faster swaps." : "";
    public string ActionLabel => phase == Phase.RoundWon ? "NEXT ROUND" : "RETRY ROUND";

    // The find order spelled out with the same numbers that sit over the panthers.
    public static string OrderPrompt(int count)
    {
        var prompt = new System.Text.StringBuilder("Find them in order:");
        for (int i = 0; i < count; i++) prompt.Append($"  {i + 1}: {PantherName(i)}");
        return prompt.ToString();
    }

    public static string PantherName(int type) => PantherNames[Mathf.Clamp(type, 0, PantherNames.Length - 1)].ToUpperInvariant();
    public static Texture2D PantherTexture(int type) =>
        Resources.Load<Texture2D>("ShellGame/Panthers/" + PantherResources[Mathf.Clamp(type, 0, PantherResources.Length - 1)]);

    public bool Handles(string itemName) => itemName == ItemName;

    public bool IsSolved => phase == Phase.Won;
    // The hat the A/D selection is on (-1 for none).
    public int SelectedHat => AcceptsGuess && hoveredHat >= 0 && hoveredHat < ActiveHatCount && !hats[hoveredHat].revealed ? hoveredHat : -1;
    // The win has been on screen long enough to read; the magician takes over from here.
    public bool WinShown => phase == Phase.Won && phaseElapsed >= ResultSeconds;

    public bool DebugComplete()
    {
        if (InventorySystem.instance == null) return false;
        roundIndex = RoundCount - 1;
        started = true;
        targetPanther = PantherCount;
        SetPhase(Phase.Won);
        if (keywordInk != null)
        {
            EnsureKeywordWriter();
            keywordWriter.Complete();
        }
        InventorySystem.instance.RevealClueWords(BankWord);
        keywordRecorded = true;
        ShouldClose = true;
        Hide();
        return true;
    }

    public bool ShouldClose { get; private set; }

    // Outdoors the player walks up to a hat and presses E; in the window A/D pick a hat and Enter
    // (or Space or E) lifts it. With the mouse controls a click does either.
    public string Controls
    {
        get
        {
            bool mouse = ControlSettings.UsesMouse;
            string act = (worldMode ? "[E]" : "[ENTER]") + (mouse ? " OR [CLICK]" : "");
            string close = worldMode ? "[ESC] END" : "[ESC] CLOSE";
            string pick = mouse ? "[A/D] OR [MOUSE] PICK A HAT" : "[A/D] PICK A HAT";
            return phase == Phase.Guess ? (worldMode ? $"{act} CHOOSE A HAT    {close}" : $"{pick}    {act} LIFT IT    {close}") :
                phase == Phase.RoundWon ? $"{act} NEXT ROUND    {close}" :
                phase == Phase.Lost ? $"{act} RETRY ROUND    {close}" : close;
        }
    }

    private static Hat[] CreateHats()
    {
        var created = new Hat[MaxHatCount];
        for (int i = 0; i < created.Length; i++) created[i] = new Hat();
        return created;
    }

    public bool IsShowing => worldMode ? worldStage != null && worldStage.IsShowing :
        surface != null && surface.gameObject.activeSelf;

    // Visits resume an unfinished trick, but a completed trick can be played again.
    public void Play(RectTransform parent, Sprite letter = null)
    {
        ResetSolvedGame();
        Show(parent, letter);
    }

    public void PlayInWorld(Transform house, Vector3 entrance, Sprite letter = null)
    {
        if (surface != null) surface.gameObject.SetActive(false);
        worldMode = true;
        worldPlayback = false;
        if (worldStage == null) worldStage = gameObject.AddComponent<WorldHatStage>();
        worldStage.Open(this, house, entrance);
        BuildVictory(worldStage.Hud);
        ResetSolvedGame();
        if (!started) ResetGame();
        victoryPaper.sprite = letter;
        victoryPaper.color = letter != null ? Color.white : new Color32(233, 214, 168, 255);
        ShouldClose = false;
        keywordHoldElapsed = 0f;
        UpdateVisuals();
    }

    public void StartWorldPlayback() => worldPlayback = true;
    public void PauseWorldPlayback() => worldPlayback = false;
    public void GuessHat(int index) { if (AcceptsGuess) ChooseHat(index); }
    public void HoverHat(int index) => hoveredHat = AcceptsGuess && index >= 0 && index < HatCount && !hats[index].revealed ? index : -1;

    public void ContinueRound()
    {
        if (CanContinue) BeginRound(phase == Phase.RoundWon ? roundIndex + 1 : roundIndex);
    }

    private void ResetSolvedGame()
    {
        if (!IsSolved) return;
        if (keywordWriter != null)
        {
            if (Application.isPlaying) keywordWriter.Dispose();
            else DestroyImmediate(keywordWriter.Texture);
            keywordWriter = null;
            keywordInk.texture = null;
        }
        ResetGame();
    }

    public void Show(RectTransform parent, Sprite letter = null)
    {
        if (worldStage != null) worldStage.Hide();
        worldMode = false;
        if (surface == null)
        {
            BuildView(parent);
        }
        else if (surface.parent != parent)
        {
            surface.SetParent(parent, false);
        }
        BuildVictory(surface);
        if (!started) ResetGame();
        victoryPaper.sprite = letter;
        victoryPaper.color = letter != null ? Color.white : new Color32(233, 214, 168, 255);
        ShouldClose = false;
        keywordHoldElapsed = 0f;
        if (IsSolved)
        {
            // Solved letters only show their clue, never restart the game.
            EnsureKeywordWriter();
            keywordWriter.Complete();
            phaseElapsed = ResultSeconds;
            RememberKeyword();
        }
        surface.gameObject.SetActive(true);
        LayoutView();
        UpdateVisuals();
    }

    public void Hide()
    {
        if (keywordWriter != null && keywordWriter.IsPlaying) keywordWriter.Complete();
        RememberKeyword();
        if (surface != null) surface.gameObject.SetActive(false);
        if (worldStage != null) worldStage.Hide();
    }

    private void OnDestroy()
    {
        if (markerTexture != null)
        {
            if (Application.isPlaying) Destroy(markerTexture);
            else DestroyImmediate(markerTexture);
        }
        if (keywordWriter != null)
        {
            if (Application.isPlaying) keywordWriter.Dispose();
            else DestroyImmediate(keywordWriter.Texture);
        }
    }

    private void Update()
    {
        if (GameplayDebugMenu.BlocksInput) return;
        if (!IsShowing) return;
        if (worldMode && !worldPlayback) return;

        Tick(Time.unscaledDeltaTime);
        if (worldMode)
        {
            worldStage.HandleInput();
            UpdateVisuals();
            return;
        }
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            bool left = keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame;
            bool right = keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame;
            bool confirm = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame ||
                keyboard.spaceKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame;
            HandleKeys(left ? -1 : right ? 1 : 0, confirm);
        }
        Mouse mouse = ControlSettings.Mouse;
        if (mouse != null && !PauseMenu.IsPaused)
            HandlePointer(mouse.position.ReadValue(), mouse.delta.ReadValue().sqrMagnitude > 0f, mouse.leftButton.wasPressedThisFrame);
        UpdateVisuals();
    }

    // The window's mouse: the pointer picks the hat still down under it (only when it moves, so a
    // parked cursor never fights A/D), a click lifts the hat under it, and once the result has shown
    // a click on the round button goes on. screen: pixels from the bottom-left, as the mouse gives.
    // True when the click did something.
    public bool HandlePointer(Vector2 screen, bool moved, bool clicked)
    {
        if (worldMode || surface == null || !surface.gameObject.activeInHierarchy) return false;
        if (phase == Phase.Guess)
        {
            int hat = HatAt(screen);
            if (hat >= 0 && (moved || clicked)) hoveredHat = hat;
            if (!clicked || hat < 0) return false;
            ChooseHat(hat);
            return true;
        }
        if (!clicked || !CanContinue || roundAction == null || !roundAction.gameObject.activeInHierarchy) return false;
        if (!RectTransformUtility.RectangleContainsScreenPoint(roundAction.rectTransform, screen, CanvasCamera())) return false;
        ContinueRound();
        return true;
    }

    // The hat still down under a screen point, or -1.
    public int HatAt(Vector2 screen)
    {
        if (worldMode || surface == null) return -1;
        Camera eye = CanvasCamera();
        for (int i = 0; i < ActiveHatCount; i++)
        {
            if (hats[i].revealed || hats[i].image == null || !hats[i].image.gameObject.activeInHierarchy) continue;
            if (RectTransformUtility.RectangleContainsScreenPoint(hats[i].image.rectTransform, screen, eye)) return i;
        }
        return -1;
    }

    // Where a hat or the round button sits on screen in pixels (tests click there): its middle.
    public Vector2 ScreenPoint(int hat) => ScreenCentre(hats[hat].image.rectTransform);
    public Vector2 RoundButtonScreenPoint => ScreenCentre(roundAction.rectTransform);

    private Vector2 ScreenCentre(RectTransform rect) =>
        RectTransformUtility.WorldToScreenPoint(CanvasCamera(), rect.TransformPoint(rect.rect.center));

    // An overlay canvas draws without a camera; any other through its own.
    private Camera CanvasCamera()
    {
        Canvas canvas = surface != null ? surface.GetComponentInParent<Canvas>() : null;
        return canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
    }

    // The window's controls: A/D (or the arrows) move between the hats still down, and Enter, Space
    // or E lifts the picked one, or goes on to the next round (or a retry) once the result has shown.
    public void HandleKeys(int move, bool confirm)
    {
        if (worldMode) return;
        if (phase == Phase.Guess)
        {
            if (SelectedHat < 0) SelectNearest(selectionX);
            if (move != 0) MoveSelection(move);
            if (confirm) ChooseHat(SelectedHat);
        }
        else if (confirm && CanContinue) ContinueRound();
    }

    // To the next hat still down to the left (-1) or right (+1) on screen; stays put at the end.
    public bool MoveSelection(int direction)
    {
        if (!AcceptsGuess || direction == 0) return false;
        int from = SelectedHat;
        if (from < 0) return SelectNearest(selectionX);
        int best = -1;
        float bestGap = float.MaxValue;
        for (int i = 0; i < ActiveHatCount; i++)
        {
            if (i == from || hats[i].revealed) continue;
            float gap = (hats[i].x - hats[from].x) * Mathf.Sign(direction);
            if (gap <= 0f || gap >= bestGap) continue;
            bestGap = gap;
            best = i;
        }
        if (best < 0) return false;
        hoveredHat = best;
        return true;
    }

    private bool SelectNearest(float x)
    {
        int best = -1;
        float bestGap = float.MaxValue;
        for (int i = 0; i < ActiveHatCount; i++)
        {
            if (hats[i].revealed) continue;
            float gap = Mathf.Abs(hats[i].x - x);
            if (gap >= bestGap) continue;
            bestGap = gap;
            best = i;
        }
        hoveredHat = best;
        return best >= 0;
    }

    private void Tick(float deltaTime)
    {
        phaseElapsed += deltaTime;
        animationElapsed += deltaTime;

        if (phase == Phase.Reveal)
        {
            if (phaseElapsed >= RevealSeconds)
            {
                SetPhase(Phase.Shuffle);
                movesLeft = ShuffleMoves;
                fakeOutMoves = PlanFakeOuts();
                ScheduleSwap();
            }
        }
        else if (phase == Phase.Shuffle)
        {
            swapElapsed += deltaTime;
            float progress = Mathf.Clamp01(swapElapsed / MoveSeconds);
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            float arc = Mathf.Sin(progress * Mathf.PI);
            for (int i = 0; i < ActiveHatCount; i++)
            {
                Hat hat = hats[i];
                hat.color = Color.Lerp(hat.startColor, hat.targetColor, eased);
                if (move == ShuffleMove.FakeOut)
                {
                    PoseFakeOut(hat, i, progress);
                    continue;
                }
                hat.x = Mathf.Lerp(hat.startX, hat.targetX, eased);
                if (move == ShuffleMove.ThreeWay)
                {
                    // The two sliding hats lean into the move; the wide one sails over them.
                    bool wide = i == swapA;
                    float travel = hat.targetX - hat.startX;
                    hat.arc = wide ? arc * WideArc : 0f;
                    hat.tilt = travel == 0f ? 0f : -Mathf.Sign(travel) * arc * (wide ? 14f : 5f);
                    continue;
                }
                float direction = i == swapA ? 1f : i == swapB ? -1f : 0f;
                hat.arc = direction * arc * (26f + roundIndex * 7f);
                hat.tilt = direction * arc * 12f;
            }
            if (progress >= 1f)
            {
                if (movesLeft > 0) ScheduleSwap();
                else SetPhase(Phase.Guess);
            }
        }
        else if (phase == Phase.Found && phaseElapsed >= ResultSeconds)
        {
            targetPanther++;
            SetPhase(Phase.Guess);
        }
        else if (phase == Phase.Won && phaseElapsed >= ResultSeconds && !ShouldClose)
        {
            EnsureKeywordWriter();
            if (!keywordWriter.HasStarted) keywordWriter.Play();
            if (keywordWriter.IsPlaying)
            {
                keywordWriter.Tick(deltaTime);
            }
            else
            {
                keywordHoldElapsed += deltaTime;
                ShouldClose = keywordHoldElapsed >= KeywordHoldSeconds + KeywordFadeSeconds;
            }
            RememberKeyword();
        }
    }

    private void ChooseHat(int index)
    {
        if (phase != Phase.Guess || index < 0 || index >= ActiveHatCount || hats[index].revealed) return;
        selectionX = hats[index].x;
        hats[index].revealed = true;
        hats[index].revealedAt = animationElapsed;
        if (hats[index].pantherType == targetPanther)
        {
            SetPhase(targetPanther + 1 < PantherCount ? Phase.Found :
                roundIndex == RoundCount - 1 ? Phase.Won : Phase.RoundWon);
            if (phase == Phase.Won) EnsureKeywordWriter();
        }
        else
        {
            for (int i = 0; i < ActiveHatCount; i++)
            {
                if (hats[i].pantherType < 0 || hats[i].revealed) continue;
                hats[i].revealed = true;
                hats[i].revealedAt = animationElapsed;
            }
            SetPhase(Phase.Lost);
        }
    }

    private void SetPhase(Phase next)
    {
        phase = next;
        phaseElapsed = 0f;
        hoveredHat = -1;
        // In the window a guess opens with a hat already picked, ready for A/D.
        if (next == Phase.Guess && !worldMode) SelectNearest(selectionX);
    }

    private void EnsureKeywordWriter()
    {
        if (keywordWriter == null)
            keywordWriter = new CursiveWriter(victoryKeyword, 440f, 40f, 4);
        keywordInk.texture = keywordWriter.Texture;
        keywordInk.rectTransform.sizeDelta = keywordWriter.SizeInLetterPixels;
    }

    private void RememberKeyword()
    {
        if (keywordRecorded || !IsSolved || keywordWriter == null || !keywordWriter.HasStarted ||
            keywordWriter.IsPlaying || InventorySystem.instance == null) return;
        InventorySystem.instance.RevealClueWords(BankWord);
        keywordRecorded = true;
    }

    private void LateUpdate()
    {
        if (!IsShowing) return;
        if (worldMode)
        {
            worldStage.Frame();
            return;
        }
        LayoutView();
    }

    private void LayoutView()
    {
        Rect bounds = ((RectTransform)surface.parent).rect;
        if (bounds.width <= 0f || bounds.height <= 0f) return;
        float scale = Mathf.Min(bounds.width / CanvasWidth, bounds.height / CanvasHeight);
        surface.localScale = Vector3.one * scale;
        backgroundImage.rectTransform.sizeDelta = bounds.size / scale;
        if (backgroundImage.texture == null) return;
        // Cover the viewport with the artwork, but keep hats and controls uniformly scaled.
        float artAspect = (float)backgroundImage.texture.width / backgroundImage.texture.height;
        float viewAspect = bounds.width / bounds.height;
        float width = Mathf.Min(1f, viewAspect / artAspect);
        float height = Mathf.Min(1f, artAspect / viewAspect);
        backgroundImage.uvRect = new Rect((1f - width) * 0.5f, (1f - height) * 0.5f, width, height);
    }

    private void ResetGame()
    {
        BeginRound(0);
    }

    private void BeginRound(int index)
    {
        roundIndex = index;
        started = true;
        targetPanther = 0;
        selectionX = CanvasWidth * 0.5f;
        float spacing = Mathf.Min(175f, 660f / (ActiveHatCount - 1));
        for (int i = 0; i < hats.Length; i++)
        {
            hats[i].x = CanvasWidth * 0.5f + (i - (ActiveHatCount - 1) * 0.5f) * spacing;
            hats[i].startX = hats[i].x;
            hats[i].targetX = hats[i].x;
            hats[i].arc = 0f;
            hats[i].tilt = 0f;
            hats[i].color = hats[i].startColor = hats[i].targetColor = Color.white;
            hats[i].colorIndex = -1;
            hats[i].pantherType = -1;
            hats[i].revealed = false;
        }
        int[] slots = new int[ActiveHatCount];
        for (int i = 0; i < slots.Length; i++) slots[i] = i;
        for (int i = 0; i < PantherCount; i++)
        {
            int chosen = Random.Range(i, slots.Length);
            int temp = slots[i];
            slots[i] = slots[chosen];
            slots[chosen] = temp;
            hats[slots[i]].pantherType = i;
        }
        previousA = previousB = -1;
        move = ShuffleMove.Swap;
        fakeOutMoves = 0;
        movesLeft = 0;
        keywordHoldElapsed = 0f;
        ShouldClose = false;
        SetPhase(Phase.Reveal);
        UpdateVisuals();
    }

    private void ScheduleSwap()
    {
        for (int i = 0; i < ActiveHatCount; i++)
        {
            hats[i].startX = hats[i].x;
            hats[i].arc = hats[i].tilt = 0f;
            hats[i].startColor = hats[i].color;
            int color = Random.Range(0, HatColors.Length - (hats[i].colorIndex >= 0 ? 1 : 0));
            if (hats[i].colorIndex >= 0 && color >= hats[i].colorIndex) color++;
            hats[i].colorIndex = color;
            hats[i].targetColor = HatColors[color];
        }
        int moveIndex = ShuffleMoves - movesLeft;
        move = ActiveHatCount >= 3 && movesLeft == 1 ? ShuffleMove.ThreeWay :
            (fakeOutMoves >> moveIndex & 1) != 0 ? ShuffleMove.FakeOut : ShuffleMove.Swap;
        swapElapsed = -0.08f;
        movesLeft--;
        if (move == ShuffleMove.FakeOut)
        {
            ScheduleFakeOut();
            return;
        }
        if (move == ShuffleMove.ThreeWay)
        {
            ScheduleThreeWay();
            return;
        }
        swapA = Random.Range(0, ActiveHatCount);
        // Cycle through the identities so no panther can sit out the hard rounds.
        if (moveIndex % 3 == 0)
            for (int i = 0; i < ActiveHatCount; i++)
                if (hats[i].pantherType == moveIndex / 3 % PantherCount) swapA = i;
        swapB = Random.Range(0, ActiveHatCount - 1);
        if (swapB >= swapA) swapB++;
        if (ActiveHatCount > 2 &&
            (swapA == previousA && swapB == previousB || swapA == previousB && swapB == previousA))
        {
            // Avoid an immediate undo of the same pair once there are alternatives.
            do { swapB = (swapB + 1) % ActiveHatCount; }
            while (swapB == swapA || swapB == previousA || swapB == previousB);
        }
        float target = hats[swapA].targetX;
        hats[swapA].targetX = hats[swapB].targetX;
        hats[swapB].targetX = target;
        previousA = swapA;
        previousB = swapB;
    }

    // One-panther rounds hide a fake-out in every six moves, never the first or the last, and
    // never two in a row.
    private int PlanFakeOuts()
    {
        if (PantherCount != 1 || ShuffleMoves < 4) return 0;
        int count = Mathf.Max(1, ShuffleMoves / 6);
        int span = (ShuffleMoves - 2) / count;
        int plan = 0;
        for (int k = 0; k < count; k++)
            plan |= 1 << (1 + k * span + Random.Range(0, Mathf.Max(1, span - 1)));
        return plan;
    }

    // Two neighbours, usually the panther's hat and one beside it, so the feint is worth watching.
    // Nothing changes place.
    private void ScheduleFakeOut()
    {
        int[] order = HatsLeftToRight();
        int at = Random.Range(0, order.Length);
        if (Random.value < 0.6f)
            for (int k = 0; k < order.Length; k++)
                if (hats[order[k]].pantherType >= 0) at = k;
        int next = at == 0 ? 1 : at == order.Length - 1 ? at - 1 : at + (Random.value < 0.5f ? -1 : 1);
        swapA = order[at];
        swapB = order[next];
        previousA = previousB = -1;
    }

    // Three neighbouring hats, at least one of them a panther's (any such three, at random): each
    // one place right, and the rightmost (swapA) arcs back to the leftmost place. With three hats
    // that is all of them; the others wait.
    private void ScheduleThreeWay()
    {
        int[] order = HatsLeftToRight();
        int width = Mathf.Min(3, order.Length);
        var windows = new System.Collections.Generic.List<int>();
        for (int first = 0; first + width <= order.Length; first++)
            for (int k = first; k < first + width; k++)
                if (hats[order[k]].pantherType >= 0)
                {
                    windows.Add(first);
                    break;
                }
        int start = windows.Count > 0 ? windows[Random.Range(0, windows.Count)] : Random.Range(0, order.Length - width + 1);
        int last = start + width - 1;
        float leftmost = hats[order[start]].targetX;
        for (int k = start; k < last; k++) hats[order[k]].targetX = hats[order[k + 1]].targetX;
        hats[order[last]].targetX = leftmost;
        swapA = order[last];
        swapB = -1;
        previousA = previousB = -1;
    }

    // The active hats by their resting places, left to right.
    private int[] HatsLeftToRight()
    {
        int[] order = new int[ActiveHatCount];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        System.Array.Sort(order, (a, b) => hats[a].targetX.CompareTo(hats[b].targetX));
        return order;
    }

    // The fake-out's pair slide together until their brims meet, knock (a jolt back and a hop)
    // and slide home; the other hats wait where they are.
    private void PoseFakeOut(Hat hat, int index, float progress)
    {
        hat.x = hat.startX;
        hat.arc = hat.tilt = 0f;
        if (index != swapA && index != swapB) return;
        Hat other = hats[index == swapA ? swapB : swapA];
        float toward = Mathf.Sign(other.startX - hat.startX);
        float reach = Mathf.Max(0f, (Mathf.Abs(other.startX - hat.startX) - HatWidth * BumpGap) * 0.5f);
        const float Meet = 0.42f, Part = 0.55f;
        float slide = progress < Meet ? Mathf.SmoothStep(0f, 1f, progress / Meet) :
            progress < Part ? 1f : Mathf.SmoothStep(1f, 0f, (progress - Part) / (1f - Part));
        float knock = progress >= Meet && progress < Part ? Mathf.Sin((progress - Meet) / (Part - Meet) * Mathf.PI) : 0f;
        float lean = progress < Meet ? Mathf.Sin(progress / Meet * Mathf.PI) : 0f;
        hat.x = hat.startX + toward * (reach * slide - knock * 6f);
        hat.arc = knock * 7f;
        hat.tilt = -toward * (lean * 6f - knock * 10f);
    }

    private void UpdateVisuals()
    {
        if (worldMode)
        {
            worldStage.Refresh();
            UpdateVictory();
            return;
        }
        if (surface == null) return;
        roundLabel.text = RoundTitle;
        message.text = Message;
        footer.text = Instructions;
        controls.text = Controls;
        roundAction.gameObject.SetActive(CanContinue);
        roundActionLabel.text = ActionLabel;

        for (int i = 0; i < hats.Length; i++)
        {
            Hat hat = hats[i];
            bool active = i < ActiveHatCount;
            hat.image.gameObject.SetActive(active);
            if (!active)
            {
                hat.panther.gameObject.SetActive(false);
                hat.marker.gameObject.SetActive(false);
                hat.order.gameObject.SetActive(false);
                continue;
            }
            HatPose pose = GetHatPose(i);
            float entrance = phase == Phase.Reveal ?
                (1f - Mathf.SmoothStep(0f, 1f, phaseElapsed / 0.4f)) * 35f : 0f;
            hat.image.rectTransform.anchoredPosition = new Vector2(pose.x, pose.y + pose.lift * 100f + entrance + (pose.hovered ? 8f : 0f));
            hat.image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, pose.tilt);
            hat.image.rectTransform.localScale = new Vector3(pose.scaleX, pose.scaleY, 1f);
            hat.image.color = pose.color;
            if (hat.pantherType >= 0) hat.panther.texture = PantherTexture(hat.pantherType);
            hat.panther.rectTransform.anchoredPosition = new Vector2(pose.x, -45f + Mathf.Sin(animationElapsed * 4f) * 3f);
            hat.panther.gameObject.SetActive(pose.showPanther);
            hat.marker.rectTransform.anchoredPosition = new Vector2(pose.x, -60f);
            hat.marker.gameObject.SetActive(pose.revealed || pose.hovered);
            hat.marker.color = pose.revealed ? hat.pantherType >= 0 ? Green : Red : Gold;
            hat.marker.rectTransform.localScale = Vector3.one *
                (1f + Mathf.Sin(animationElapsed * 6f) * 0.025f);
            // The find-order number rides on the lifted hat, right above its panther.
            hat.order.gameObject.SetActive(pose.order > 0);
            hat.order.text = pose.order > 0 ? pose.order.ToString() : "";
            hat.order.rectTransform.anchoredPosition =
                new Vector2(pose.x, pose.y + pose.lift * 100f + entrance + OrderLift);
            hat.order.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, pose.lift);
        }
        UpdateVictory();
    }

    public HatPose GetHatPose(int index)
    {
        Hat hat = hats[index];
        float lift = phase == Phase.Reveal ?
            Mathf.SmoothStep(0f, 1f, phaseElapsed / 0.35f) *
            (1f - Mathf.SmoothStep(0f, 1f, (phaseElapsed - RevealSeconds + 0.45f) / 0.35f)) :
            hat.revealed ? Mathf.SmoothStep(0f, 1f, (animationElapsed - hat.revealedAt) / 0.4f) : 0f;
        // The three-way shuffle's high arc squashes no more than a swap's.
        float squash = phase == Phase.Shuffle ? Mathf.Min(Mathf.Abs(hat.arc), 47f) / 700f : 0f;
        return new HatPose
        {
            x = hat.x - CanvasWidth * 0.5f, y = CanvasHeight * 0.5f - HatY + hat.arc,
            lift = lift, tilt = hat.tilt, scaleX = 1f + squash, scaleY = 1f - squash,
            panther = hat.pantherType, revealed = hat.revealed,
            color = hat.color,
            showPanther = hat.pantherType >= 0 && (phase == Phase.Reveal && lift > 0.1f || hat.revealed),
            hovered = AcceptsGuess && hoveredHat == index && !hat.revealed,
            order = phase == Phase.Reveal && PantherCount > 1 && hat.pantherType >= 0 && lift > 0.1f ?
                hat.pantherType + 1 : 0,
        };
    }

    private void BuildView(RectTransform parent)
    {
        surface = new GameObject("Shell game", typeof(RectTransform)).GetComponent<RectTransform>();
        surface.SetParent(parent, false);
        surface.anchorMin = surface.anchorMax = new Vector2(0.5f, 0.5f);
        surface.anchoredPosition = Vector2.zero;
        surface.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);

        gameRoot = new GameObject("Hat board", typeof(RectTransform)).GetComponent<RectTransform>();
        gameRoot.SetParent(surface, false);
        gameRoot.anchorMin = Vector2.zero;
        gameRoot.anchorMax = Vector2.one;
        gameRoot.offsetMin = gameRoot.offsetMax = Vector2.zero;

        Texture2D background = Resources.Load<Texture2D>("ShellGame/background");
        Texture2D shell = Resources.Load<Texture2D>("ShellGame/shell");
        Texture2D panther = Resources.Load<Texture2D>("ShellGame/panther");
        if (background == null || shell == null || panther == null)
            Debug.LogError("Shell game artwork is missing from Resources/ShellGame.");
        if (background != null) background.filterMode = FilterMode.Point;
        if (shell != null) shell.filterMode = FilterMode.Point;
        if (panther != null) panther.filterMode = FilterMode.Point;

        backgroundImage = CreateImage("Background", gameRoot, background, new Vector2(CanvasWidth, CanvasHeight));
        CreateLabel("Title", "THE PANTHER'S HATS", 26f, 35f, Ink);
        roundLabel = CreateLabel("Round", "", 12f, 72f, Ink);
        message = CreateLabel("Message", "", 16f, 108f, Ink);
        footer = CreateLabel("Instructions", "", 14f, 460f, Ink);
        controls = CreateLabel("Controls", gameRoot, "", 10f, new Vector2(0f, -232f),
            new Vector2(CanvasWidth, 20f), Ink);
        controls.highlightBrackets = true;

        // Panthers and reveal rings stay behind the hats while they cross.
        for (int i = 0; i < hats.Length; i++)
        {
            hats[i].panther = CreateImage("Panther", gameRoot, panther, new Vector2(85f, 85f));
            // The source is a two-frame vertical sheet; only draw the top panther.
            hats[i].panther.uvRect = new Rect(0f, 0.5f, 1f, 0.5f);
        }
        markerTexture = CreateMarkerTexture();
        for (int i = 0; i < hats.Length; i++)
            hats[i].marker = CreateImage("Reveal ring", gameRoot, markerTexture, new Vector2(148f, 153f));
        for (int i = 0; i < hats.Length; i++)
            hats[i].image = CreateImage("Hat", gameRoot, shell, new Vector2(HatWidth, HatHeight));
        // Find-order numbers draw over the hats so they stay readable on the lifted brims.
        for (int i = 0; i < hats.Length; i++)
        {
            hats[i].order = CreateLabel("Panther order", gameRoot, "", OrderFontSize, Vector2.zero,
                new Vector2(90f, 90f), Gold);
            hats[i].order.shadowColor = Ink;
            hats[i].order.gameObject.SetActive(false);
        }
        roundAction = CreateButton("Round action", gameRoot, "", new Vector2(0f, -155f), new Vector2(270f, 48f));
        roundActionLabel = roundAction.GetComponentInChildren<PixelText>();
    }

    private PixelText CreateLabel(string name, string text, float size, float y, Color color)
    {
        return CreateLabel(name, gameRoot, text, size, new Vector2(0f, CanvasHeight * 0.5f - y),
            new Vector2(CanvasWidth, 42f), color);
    }

    private static PixelText CreateLabel(string name, Transform parent, string text, float size,
        Vector2 position, Vector2 bounds, Color color)
    {
        PixelText label = new GameObject(name, typeof(RectTransform), typeof(PixelText)).GetComponent<PixelText>();
        label.transform.SetParent(parent, false);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        label.rectTransform.anchoredPosition = position;
        label.rectTransform.sizeDelta = bounds;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.text = text;
        return label;
    }

    private static Image CreatePanel(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        Image panel = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        panel.transform.SetParent(parent, false);
        panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        panel.rectTransform.anchoredPosition = position;
        panel.rectTransform.sizeDelta = size;
        panel.color = color;
        panel.raycastTarget = false;
        return panel;
    }

    private static Image CreateButton(string name, Transform parent, string text, Vector2 position, Vector2 size)
    {
        Image button = CreatePanel(name, parent, position, size, Gold);
        CreateLabel("Label", button.transform, text, 14f, Vector2.zero, size, Ink);
        return button;
    }

    private void BuildVictory(RectTransform parent)
    {
        if (victory != null)
        {
            victory.SetParent(parent, false);
            victory.anchoredPosition = Vector2.zero;
            victory.localScale = Vector3.one;
            return;
        }
        victoryPaper = CreatePanel("Clue letter", parent, Vector2.zero,
            new Vector2(650f, 406.25f), new Color32(233, 214, 168, 255));
        victoryPaper.preserveAspect = true;
        victory = victoryPaper.rectTransform;
        victoryFade = victory.gameObject.AddComponent<CanvasGroup>();
        keywordInk = CreateImage("Keyword", victory, null, Vector2.zero);
        victory.gameObject.SetActive(false);
    }

    private void UpdateVictory()
    {
        bool show = phase == Phase.Won && phaseElapsed >= ResultSeconds;
        if (worldMode) worldStage.SetRewardVisible(show);
        else gameRoot.gameObject.SetActive(!show);
        victory.gameObject.SetActive(show);
        if (!show) return;
        victoryFade.alpha = 1f - Mathf.SmoothStep(0f, 1f,
            (keywordHoldElapsed - KeywordHoldSeconds) / KeywordFadeSeconds);
    }

    private static RawImage CreateImage(string name, Transform parent, Texture texture, Vector2 size)
    {
        RawImage image = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        image.transform.SetParent(parent, false);
        image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        image.rectTransform.sizeDelta = size;
        image.texture = texture;
        image.raycastTarget = false;
        return image;
    }

    internal static Texture2D CreateMarkerTexture()
    {
        const int width = 148;
        const int height = 153;
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float dx = (x + 0.5f - width * 0.5f) / (width * 0.5f);
                float dy = (y + 0.5f - height * 0.5f) / (height * 0.5f);
                float distance = dx * dx + dy * dy;
                if (distance <= 1f && distance >= 0.88f)
                    pixels[y * width + x] = new Color32(255, 255, 255, 255);
            }
        }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }
}
