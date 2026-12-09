using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(220)]
[DisallowMultipleComponent]
public class TwentyOneGame : MonoBehaviour
{
    // Talking: after a win Antelope talks over the table in the shared dialogue box
    // (StoryScript.AntelopeBeaten, which may stop on a choice); his last line, about the LOSS in the
    // AIR, puts LOSS and AIR in the bag.
    // Hint: losses count up across retries (and visits) in a session. Trying again after the
    // first loss, Orca whispers the strategy (OrcaHintFor: the board's own safe stops, every fourth
    // tile counted back from the last one, which the orca tiles mark). From the third try on the
    // orca tiles ahead glow (GlowsOrcaTiles, drawn by TwentyOneTable) and Orca says GlowLine the
    // first time they do. Both play in the shared dialogue box before he asks to go second again.
    public enum Phase { Closed, ChoosingOrder, Rules, PlayerRolling, OpponentRolling, Throwing, TakingTiles, Lost, Talking, Hint }
    public const int HintAfterLosses = 1;
    public const int GlowAfterLosses = 2;
    private bool dealtNext;
    public static readonly DialogueLine[] GlowLine =
    {
        DialogueLine.Say(Speaker.Orca, "I'll light the way: step on the glowing tiles."),
    };
    // The first of his clue words (StoryDirector checks for it); Keywords is all of them.
    public const string Keyword = "LOSS";
    public const string Keywords = StoryScript.AntelopeWords;
    public const string OrderQuestion = "Can I go second?";
    public const float FaceDuration = 0.6f;
    public const float RulesDuration = 1.2f;
    public const float ThrowDuration = 1.1f;
    public const float TileDuration = 0.2f;
    public const float OpponentThinkDuration = 0.75f;

    [SerializeField] private Sprite[] tileSprites = new Sprite[4];
    private static TwentyOneGame active;
    public static bool IsOpen => active != null;
    public Phase CurrentPhase { get; private set; }
    public TwentyOneMatch Match { get; private set; } = new TwentyOneMatch(TwentyOneMatch.MinLimit);
    public float PhaseTime { get; private set; }
    public int Face { get; private set; } = 1;
    public int SelectedOrder { get; private set; }
    public bool OpponentGoesSecond { get; private set; }
    public bool IsSolved { get; private set; }
    public bool KeywordRecorded { get; private set; }
    public int Wins { get; private set; }
    public int Losses { get; private set; }
    public bool HintGiven { get; private set; }
    public bool GlowAnnounced { get; private set; }
    // From the third try (two losses) on, the orca tiles light the way.
    public bool GlowsOrcaTiles => Losses >= GlowAfterLosses;
    public DialogueRunner Runner => runner;
    // Where the counter is along the tiles: it stays put while the die is in the air, then hops
    // one tile per TileDuration.
    public float TokenProgress => CurrentPhase == Phase.Throwing ? beforeRoll :
        CurrentPhase == Phase.TakingTiles ? Mathf.Min(Match.Total, beforeRoll + PhaseTime / TileDuration) : Match.Total;
    public int VisibleTotal => Mathf.FloorToInt(TokenProgress);
    public float ThrowProgress => CurrentPhase == Phase.Throwing ? Mathf.Clamp01(PhaseTime / ThrowDuration) : 1f;
    public bool IsRolling => CurrentPhase == Phase.PlayerRolling || CurrentPhase == Phase.OpponentRolling;
    public TwentyOneView View => view;

    private TwentyOneView view;
    private CameraFollow follow;
    private bool followWasEnabled;
    private CursorLockMode cursorLock;
    private bool cursorVisible;
    private int beforeRoll;
    private int opponentDecision;
    private int dealtLimit;
    private readonly DialogueRunner runner = new DialogueRunner();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active = null;

    public bool Begin(CachudCallout owner, Transform player, Camera camera = null)
    {
        if (!isActiveAndEnabled || IsOpen || Interactables.Busy || TitleScreen.IsOpen ||
            InventoryInspection.IsOpen || PauseMenu.IsPaused || owner == null || !owner.IsReadyForGame ||
            player == null || player.gameObject.scene != gameObject.scene || !HasTileArt()) return false;
        if (view == null) view = new TwentyOneView(transform, tileSprites, owner.GetComponent<SpriteRenderer>().sprite);
        if (camera == null) camera = Camera.main;
        follow = camera != null ? camera.GetComponent<CameraFollow>() : null;
        followWasEnabled = follow != null && follow.enabled;
        if (follow != null) follow.enabled = false;
        cursorLock = Cursor.lockState;
        cursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        active = this;
        ChooseAgain();
        view.Show(camera);
        view.Refresh(this);
        return true;
    }

    private bool HasTileArt()
    {
        if (tileSprites == null || tileSprites.Length != 4) return false;
        foreach (Sprite sprite in tileSprites) if (sprite == null) return false;
        return true;
    }

    private void Update()
    {
        if (GameplayDebugMenu.BlocksInput) return;
        if (active != this || PauseMenu.IsPaused) return;
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = ControlSettings.Mouse;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }
        bool enter = keyboard != null &&
            (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
        if (CurrentPhase == Phase.ChoosingOrder)
        {
            if (keyboard != null && (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame ||
                keyboard.aKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)) SelectedOrder = 1 - SelectedOrder;
            if (keyboard != null && keyboard.digit1Key.wasPressedThisFrame) ChooseOrder(true);
            else if (keyboard != null && keyboard.digit2Key.wasPressedThisFrame) ChooseOrder(false);
            else if (enter) ChooseOrder(SelectedOrder == 0);
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                int choice = view.OrderChoiceAt(mouse.position.ReadValue());
                if (choice >= 0) ChooseOrder(choice == 0);
            }
            view.Refresh(this);
            return;
        }
        if (CurrentPhase == Phase.Talking || CurrentPhase == Phase.Hint)
        {
            Talk(Time.unscaledDeltaTime, DialogueInput.Read());
            return;
        }
        bool stop = keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
        Tick(Time.unscaledDeltaTime, stop, enter);
    }

    public bool ChooseOrder(bool letHimGoSecond)
    {
        if (active != this || CurrentPhase != Phase.ChoosingOrder) return false;
        OpponentGoesSecond = letHimGoSecond;
        Match.Start(letHimGoSecond);
        Face = 1;
        SetPhase(Phase.Rules);
        view.Refresh(this);
        return true;
    }

    public void Tick(float deltaTime, bool stop = false, bool advance = false)
    {
        if (active != this || PauseMenu.IsPaused) return;
        float dt = Mathf.Max(0f, deltaTime);
        PhaseTime += dt;
        if (CurrentPhase == Phase.Rules && PhaseTime >= RulesDuration) BeginTurn();
        else if (CurrentPhase == Phase.PlayerRolling || CurrentPhase == Phase.OpponentRolling)
        {
            if (CurrentPhase == Phase.PlayerRolling && stop) TakeRoll(Face);
            else
            {
                Face = 1 + Mathf.FloorToInt(PhaseTime / FaceDuration) % 3;
                if (CurrentPhase == Phase.OpponentRolling &&
                    PhaseTime >= OpponentThinkDuration && Face == opponentDecision) TakeRoll(Face);
            }
        }
        else if (CurrentPhase == Phase.Throwing && PhaseTime >= ThrowDuration) SetPhase(Phase.TakingTiles);
        else if (CurrentPhase == Phase.TakingTiles &&
                 PhaseTime >= (Match.Total - beforeRoll + 1) * TileDuration)
        {
            if (!Match.Finished) BeginTurn();
            else if (Match.Loser == TwentyOneMatch.Side.Player)
            {
                Losses++;
                SetPhase(Phase.Lost);
            }
            else Win();
        }
        else if (CurrentPhase == Phase.Lost && advance) TryAgain();
        else if (CurrentPhase == Phase.Talking || CurrentPhase == Phase.Hint)
        {
            Talk(dt, advance ? DialogueInput.Continue : DialogueInput.None);
            return;
        }
        // The die rattles while its face cycles.
        if (IsRolling) GameSfx.Hold(CurrentPhase == Phase.PlayerRolling ? GameSfx.Cue.DiceRolling : GameSfx.Cue.OpponentDiceRolling);
        if (active == this) view.Refresh(this);
    }

    private void Win()
    {
        IsSolved = true;
        Wins++;
        SetPhase(Phase.Talking);
        if (Wins == 1) StoryScript.AntelopeBeaten().Play(runner, Speaker.Antelope, Close);
        else runner.Play(Speaker.Antelope, StoryScript.AntelopeBeatenAgain, Close);
    }

    // The conversation after a win; LOSS and AIR are revealed once his last line is out in full.
    private void Talk(float deltaTime, DialogueInput input)
    {
        PhaseTime += Mathf.Max(0f, deltaTime);
        runner.Tick(deltaTime, input);
        if (CurrentPhase == Phase.Talking && runner.IsWaiting && runner.RawText == StoryScript.AntelopeClueLine) RememberKeyword();
        if (active == this) view.Refresh(this);
    }

    private void BeginTurn()
    {
        GameSfx.Play(GameSfx.Cue.DicePickup);
        if (Match.Turn == TwentyOneMatch.Side.Player) SetPhase(Phase.PlayerRolling);
        else
        {
            opponentDecision = Match.OpponentRoll();
            SetPhase(Phase.OpponentRolling);
        }
        Face = 1;
    }

    private void TakeRoll(int face)
    {
        beforeRoll = Match.Total;
        if (!Match.Take(Match.Turn, face)) return;
        SetPhase(Phase.Throwing);
        GameSfx.Play(GameSfx.Cue.DiceThrow, 1f, 0.04f);
    }

    // Try again after a loss: Orca first says whichever of his hints is due (the strategy after
    // the first loss, the glowing tiles once they light up), then he asks again.
    private void TryAgain()
    {
        var lines = new List<DialogueLine>();
        if (Losses >= HintAfterLosses && !HintGiven)
        {
            DealNext();
            lines.AddRange(OrcaHintFor(Match));
            HintGiven = true;
        }
        if (GlowsOrcaTiles && !GlowAnnounced)
        {
            lines.AddRange(GlowLine);
            GlowAnnounced = true;
        }
        if (lines.Count == 0)
        {
            ChooseAgain();
            return;
        }
        SetPhase(Phase.Hint);
        runner.Play(Speaker.Orca, lines, ChooseAgain);
    }

    // Every offer, retries included, deals a last tile different from the one before.
    // He always asks to go second, but his casual opening can give away the advantage.
    private void ChooseAgain()
    {
        if (!dealtNext) DealNext();
        dealtNext = false;
        SelectedOrder = 0;
        Face = 1;
        SetPhase(Phase.ChoosingOrder);
    }

    // The next board is dealt before Orca whispers, so his hint names this board's stopping tiles.
    private void DealNext()
    {
        Match = new TwentyOneMatch(NextLimit(dealtLimit));
        dealtLimit = Match.Limit;
        dealtNext = true;
    }

    // Orca's strategy hint, built from the board: the actual winning stops in ascending order.
    public static DialogueLine[] OrcaHintFor(TwentyOneMatch match)
    {
        var tiles = new List<int>();
        for (int tile = 1; tile < match.Limit; tile++) if (match.IsOptimalStoppingTile(tile)) tiles.Add(tile);
        string list = tiles.Count > 1
            ? string.Join(", ", tiles.GetRange(0, tiles.Count - 1)) + " or " + tiles[tiles.Count - 1]
            : string.Join(", ", tiles);
        return new[]
        {
            DialogueLine.Say(Speaker.Orca, "Psst, {NAME}... I've watched him play for years. It's all about counting in fours."),
            DialogueLine.Say(Speaker.Orca, "End every turn on " + list + ". The orca tiles mark them!"),
        };
    }

    // Any last tile from 20 to 30 except the previous one (0 for none).
    public static int NextLimit(int previous)
    {
        bool hadOne = previous >= TwentyOneMatch.MinLimit && previous <= TwentyOneMatch.MaxLimit;
        int limit = Random.Range(TwentyOneMatch.MinLimit, TwentyOneMatch.MaxLimit + (hadOne ? 0 : 1));
        return hadOne && limit >= previous ? limit + 1 : limit;
    }

    private void SetPhase(Phase next)
    {
        CurrentPhase = next;
        PhaseTime = 0f;
    }

    private void RememberKeyword()
    {
        if (Match.Winner != TwentyOneMatch.Side.Player || InventorySystem.instance == null) return;
        InventorySystem.instance.RevealClueWords(Keywords);
        KeywordRecorded = true;
    }

    public bool DebugComplete()
    {
        if (InventorySystem.instance == null) return false;
        Match.DebugComplete();
        IsSolved = true;
        RememberKeyword();
        Close();
        return true;
    }

    public void Close()
    {
        if (active != this) return;
        // A won clue must survive Escape or a scene exit during the victory dialogue.
        if (Match.Winner == TwentyOneMatch.Side.Player) RememberKeyword();
        active = null;
        runner.Stop();
        CurrentPhase = Phase.Closed;
        if (view != null) view.Hide();
        if (follow != null) follow.enabled = followWasEnabled;
        Cursor.lockState = cursorLock;
        Cursor.visible = cursorVisible;
    }

    private void OnGUI()
    {
        if (active != this || (CurrentPhase != Phase.Talking && CurrentPhase != Phase.Hint)) return;
        int depth = GUI.depth;
        GUI.depth = -900;
        runner.Draw();
        GUI.depth = depth;
    }

    private void OnDisable() => Close();

    private void OnDestroy()
    {
        Close();
        view?.Dispose();
        view = null;
    }
}
