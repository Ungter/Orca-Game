using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// The final game, played from the top of the lighthouse once the Orca statue's anagram is solved. The
// player presses E at the foot of the lighthouse's stair (trigger); the screen fades to black,
// they are carried up into the lantern (lookout), and the view rises high above the lighthouse's
// side of the island and looks steeply down on it like an eagle, the whole island in frame. The
// island splits into hexes (MouseTrapIsland), the houses stand as walls (their hexes glowing yellow,
// MouseTrapWalls), and the villain always starts on the same hex (Spawn), in a nook against a
// house. There the three guardians' spirits hold him for his first few turns (HeadStartTurns, one
// each): the player's free walls. A card says so as the game starts, a token over each spirit's
// head shows whose wall is still to come, and a ring of their light stands round his feet until he
// breaks free.
//
// Each turn the player aims the lighthouse's light at a hex with WASD (its beam swings over onto
// it, quickly but smoothly) and locks it in with Space or E: the guardians' spirits in the
// bottom-left corner (Spirits) charge up one after another, then a big pixel bolt of lightning
// (MouseTrapLightning) cracks down out of the sky onto the hex (flash, sparks, a shake of the
// view) and a low wall of light shoots up round it (MouseTrapWalls). Then the villain takes a step
// towards the shore by the shortest way (now and then a blunder off it), knocking flat any fence he
// runs through. Shut him in so he can't reach the shore and he is caught: the screen fades slowly
// to black, the winning line shows and the end credits roll (EndCredits), then the title screen.
// Let him reach the shore and he gets away onto the water: the losing line shows with TRY AGAIN (E,
// Space, Enter or a click), which takes the walls down and puts him back on his hex for another go.
//
// While it runs, the moonlight is turned to fall from the lighthouse, the lighthouse's turning
// beam is put out, and the aim is a six-sided shaft from the lantern whose foot lights exactly the
// aimed hex, glowing brighter as the spirits charge. The villain stands tall and leans back to the
// view so the steep view doesn't squash him, a red beacon stands over him wherever he goes, a
// spyglass in the top-right corner keeps him in close-up (MouseTrapSpyglass), and when anything
// blocks the view of him, a cone of view opens to him (MouseTrapSightline). The island sits in the
// middle of the picture; the controls are written up top while the player plays.
[DefaultExecutionOrder(-40)]
public sealed class LighthouseMouseTrap : MonoBehaviour, IInteractable
{
    public const string WinText = "You solved the mystery and captured the stranger";
    public const string LoseText = "You solved the mystery, but the stranger got away...";
    public const string EscapedText = "HE ESCAPED!";
    public const string CaughtText = "TRAPPED!";
    public const float MouseSize = 4.5f;
    // The stranger stands this many times MouseSize tall, leant back from the view by VillainLean
    // degrees so the steep eagle's view doesn't squash him flat.
    public const float VillainHeight = 2.8f;
    public const float VillainLean = 30f;
    // His outline, a flat-coloured copy of him this much bigger just behind him (so his dark suit
    // shows against the dark island): the spirits' blue while they hold him, red once he runs.
    public const float OutlineScale = 1.2f;
    private static readonly Color HeldOutline = new Color(0.6f, 0.95f, 1f, 1f);
    private static readonly Color LooseOutline = new Color(1f, 0.35f, 0.25f, 1f);
    private const float FadeOutTime = 0.6f;
    private const float FadeInTime = 1f;
    private const float EndFadeTime = 3.5f;
    private const float TextFadeTime = 1.2f;
    private const float TextHoldTime = 4.5f;
    public const string TryAgainText = "TRY AGAIN";
    // Where the villain starts, every game and every retry: a nook against the house at the
    // island's west (two of its six sides are the house), with four open sides to sink.
    public static readonly Hex Spawn = new Hex(-3, 3);
    // His first turns the spirits hold him still: with three free walls the fourth can shut him in.
    public const int HeadStartTurns = 3;
    // The card that says so as the game starts: how long it stays up, unless the first wall goes
    // in sooner, and how quickly it comes and goes. Then, when the spirits let go, how long HE RUNS
    // shows.
    public const float IntroTime = 7f;
    private const float IntroFade = 0.4f;
    private const float LooseTime = 3f;
    public const string IntroTitle = "THE SPIRITS HOLD THE STRANGER";
    public const string LooseText = "THE SPIRITS LET GO - HE RUNS!";
    private static readonly Color Loose = new Color(1f, 0.42f, 0.32f);
    // The island's own dice (how each hex settles), fixed so it always splits the same.
    private const int IslandSeed = 12;
    // Locked in, the spirits charge this long before the lightning strikes; then the hex shakes
    // and drops for StrikeDelay before the villain moves.
    public const float ChargeTime = 0.9f;
    private const float StrikeDelay = 0.8f;
    private const float HopTime = 0.55f;
    private const float EscapeHopTime = 1.1f;
    private const float ResultHoldTime = 2.6f;
    // The lost screen: how dark it goes, how fast, and how soon TRY AGAIN can be pressed.
    private const float LostDim = 0.7f;
    private const float LostFadeTime = 0.8f;
    private const float RetryDelay = 0.6f;
    // The aiming beam: how fast it swings onto a new hex (1/s), its look and its cone.
    private const float BeamFollow = 14f;
    // The eagle's view: its pitch below level (degrees), its field of view and the room left round
    // the island.
    private const float EaglePitch = 62f;
    private const float EagleFov = 40f;
    private const float EagleMargin = 1.06f;
    private const float EagleNear = 1f;
    private const float EagleFar = 2500f;
    private const float EagleFollow = 3f;
    // A strike's shake of the view, in degrees at its strongest.
    private const float ShakeAngle = 0.9f;
    // Seen from high up the shaft and the lit hex are a little denser and brighter.
    private const float ShaftDensity = 0.009f;
    private const float PoolBrightness = 1.4f;
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    // The beacon over the villain: its column of light (a door beacon's, in red) and its glow.
    private const float BeaconHeight = 80f;
    private const float BeaconWidth = 12f;
    private static readonly Color BeaconRed = new Color(1f, 0.1f, 0.06f);
    // The guardians' spirits (the three with ghost heads), bottom-left, in this order; each starts
    // to charge this share of the charge after the one before it.
    public static readonly Speaker[] Spirits = { Speaker.Orca, Speaker.Panther, Speaker.Iguana };
    private const float SpiritStagger = 0.2f;
    private const float SpiritFlashTime = 0.45f;
    private static readonly Color SpiritGlow = new Color(0.6f, 0.92f, 1f);

    public enum Phase { Idle, Entering, Splitting, Aiming, Striking, MouseMoving, Caught, Escaped, Ending, Home, Lost, Retrying, Credits }

    [SerializeField] private Transform trigger;
    [SerializeField] private Transform entrance;
    [SerializeField] private Transform lookout;
    [Tooltip("Centre to corner of each hex, in metres.")]
    [SerializeField, Min(4f)] private float hexRadius = 10f;
    // Big meshes a player build can't read back, and readable copies of them (Tools > Orca > Set
    // Up Mouse Trap bakes these), so the paved slabs can be cut into hexes too.
    [SerializeField] private List<Mesh> unreadableMeshes = new List<Mesh>();
    [SerializeField] private List<Mesh> readableCopies = new List<Mesh>();

    private static LighthouseMouseTrap active;
    public static bool IsOpen => active != null;

    public Phase CurrentPhase { get; private set; } = Phase.Idle;
    public MouseTrapBoard Board { get; private set; }
    public MouseTrapIsland Island { get; private set; }
    public MouseTrapSightline Sightline { get; private set; }
    public Hex Aim { get; private set; }
    public Transform Mouse => mouse != null ? mouse.transform : null;
    public Transform AimBeam => beam != null ? beam.transform : null;
    // The aimed hex lit on the ground, and the corners of the hex the beam lights now.
    public Transform AimedLight => pool != null ? pool.transform : null;
    public IReadOnlyList<Vector3> LitHex => footprint;
    // Where the beam is shining now, on its way to the aimed hex.
    public Vector3 BeamPoint => beamPoint;
    // The red column over the villain, and its glow round him.
    public Transform VillainBeacon => beacon != null ? beacon.transform : null;
    public Light BeaconLight => beaconLight;
    public Vector3 Eye { get; private set; }
    public Vector3 LanternPosition { get; private set; }
    public float Fade => fade;
    public string Ending { get; private set; }
    public Transform Trigger => trigger;
    public Transform Entrance => entrance;
    public Transform Lookout => lookout;
    public float HexRadius => hexRadius;
    // Fixes the next game's villain dice (his blunders, ties, which way he swims off: tests);
    // otherwise each game differs. Where he starts never does (Spawn).
    public int? Seed { get; set; }
    // The strikes' lightning and its bursts.
    public MouseTrapLightning Lightning => lightning;
    // The walls of light on struck hexes, the houses' yellow hexes and the spirits' hold on him.
    public MouseTrapWalls Walls => walls;
    // The close-up of him in the top-right corner.
    public MouseTrapSpyglass Spyglass => spyglass;
    // How much of the starting card shows (0 to 1): up as the game starts, gone once the first
    // wall is in or IntroTime has passed.
    public float IntroAlpha
    {
        get
        {
            if (introTime < 0f || Board == null || Board.HeadStart <= 0) return 0f;
            float gone = Board.Strikes > 0 ? Mathf.Min(introOut, IntroTime) : IntroTime;
            float rise = Mathf.Clamp01(introTime / IntroFade);
            float fall = Mathf.Clamp01((gone + IntroFade - introTime) / IntroFade);
            return Mathf.Min(rise, fall);
        }
    }
    // How far the spirits have charged for the hex just locked in (0 to 1), until it strikes.
    public float Charge => CurrentPhase == Phase.Striking && !impacted ? Mathf.Clamp01(phaseTime / ChargeTime) : 0f;
    // Retries so far this game.
    public int Retries { get; private set; }
    // Free strikes left before he starts to run.
    public int FreeStrikes => Board == null ? 0 : Mathf.Max(0, Board.HeadStart - Board.Turns);

    private DolphinWordPuzzle anagram;
    private Transform visitor;
    private Camera view;
    private float prompt;
    private float phaseTime;
    private float fade;
    private float textFade;
    private float textHold;
    private bool escaped;
    private string message;
    private bool impacted;
    private float impactTime;
    private Hex firstAim;
    // The eagle's view without its shake, and the shake's clock.
    private Quaternion steadyView = Quaternion.identity;
    private float shakeClock;

    // The game's own objects.
    private MouseTrapLightning lightning;
    private MouseTrapWalls walls;
    private MouseTrapSpyglass spyglass;
    private Texture2D wallToken;
    private Texture2D spentToken;
    // The starting card's clock (-1 when not showing) and when the first wall went in; the clock of
    // the HE RUNS line (-1 when not showing).
    private float introTime = -1f;
    private float introOut;
    private float looseTime = -1f;
    private Texture2D halo;
    private GameObject mouse;
    private Material mouseMaterial;
    private Material outlineMaterial;
    // His outline (a flat-coloured copy of his sprite, a little bigger, just behind him).
    public SpriteRenderer Outline { get; private set; }
    private GameObject beam;
    private Material beamMaterial;
    private Mesh beamMesh;
    private Color beamColour;
    private Vector3 beamPoint;
    private bool beamPlaced;
    private GameObject pool;
    private Material poolMaterial;
    private Mesh poolMesh;
    private readonly Vector3[] footprint = new Vector3[6];
    private readonly Vector4[] shaftPlanes = new Vector4[8];
    private float beamStrength;
    private Material seam;
    private Material cone;
    private GameObject lights;
    private GameObject beacon;
    private Material beaconMaterial;
    private Mesh beaconMesh;
    private Light beaconLight;
    private Hex struck;
    private float refused;
    private Vector3 hopFrom, hopTo;
    private Quaternion mouseTurn = Quaternion.identity;
    private Vector3 rollAxis;
    // The line of hexes the aim keeps to while one axis is held: up/down zigzag along a column,
    // left/right along a row, in world space so the camera turning after the aim doesn't bend it.
    private bool hasLine;
    private Vector3 lineAnchor;
    private Vector3 lineAcross;
    private bool lastVertical;
    // A move pressed while the strike or the villain's hop plays, made once aiming resumes.
    private Vector2Int queuedMove;
    private Vector2Int heldMove;
    private float holdTime;
    private float repeatTime;

    // What the game changed, to put back if it is ever left (tests); the ending reloads the scene.
    private Vector3 cameraPosition;
    private Quaternion cameraRotation;
    private float cameraFov, cameraNear, cameraFar;
    private CameraFollow follow;
    private bool followWasEnabled;
    private PlayerController playerController;
    private bool playerWasEnabled;
    private CharacterController body;
    private bool bodyWasEnabled;
    private Vector3 visitorPosition;
    private readonly List<(Behaviour behaviour, bool enabled)> paused = new List<(Behaviour, bool)>();
    private readonly List<(Renderer renderer, bool enabled)> hidden = new List<(Renderer, bool)>();
    private readonly List<(GameObject owner, bool active)> putOut = new List<(GameObject, bool)>();
    private Light moon;
    private Quaternion moonRotation;
    private float moonIntensity;
    private float fogDensity;
    private bool atmosphereHeld;
    private bool cameraHeld;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active = null;

    public void Configure(Transform stair, Transform foot, Transform lantern)
    {
        trigger = stair;
        entrance = foot;
        lookout = lantern;
    }

    public void SetReadableCopies(List<Mesh> originals, List<Mesh> copies)
    {
        unreadableMeshes = originals ?? new List<Mesh>();
        readableCopies = copies ?? new List<Mesh>();
    }

    public bool IsUnlocked
    {
        get
        {
            if (anagram == null && gameObject.scene.isLoaded)
                foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                {
                    anagram = root.GetComponentInChildren<DolphinWordPuzzle>(true);
                    if (anagram != null) break;
                }
            return anagram != null && anagram.IsSolved;
        }
    }

    private void OnEnable() => Interactables.Add(this);

    private void OnDisable()
    {
        Interactables.Remove(this);
        if (active == this) Abort();
    }

    public float InteractDistanceSqr()
    {
        if (visitor == null) visitor = Interactables.FindPlayer();
        if (!isActiveAndEnabled || active != null || !IsUnlocked || entrance == null || visitor == null ||
            visitor.gameObject.scene != gameObject.scene) return float.MaxValue;
        Vector3 delta = visitor.position - entrance.position;
        float distance = delta.x * delta.x + delta.z * delta.z;
        return Mathf.Abs(delta.y) <= 4f && distance <= 4f * 4f ? distance : float.MaxValue;
    }

    private void Update()
    {
        if (GameplayDebugMenu.BlocksInput) return;
        if (PauseMenu.IsPaused)
        {
            Sightline?.Suspend();
            return;
        }
        Keyboard keyboard = Keyboard.current;
        if (active == this)
        {
            bool strike = keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame);
            // TRY AGAIN also takes Enter or a click.
            if (CurrentPhase == Phase.Lost)
                strike |= keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) ||
                          UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame;
            Tick(Time.deltaTime, ReadMove(keyboard, Time.deltaTime), strike);
            return;
        }
        bool usable = active == null && !TitleScreen.IsOpen && !InventoryInspection.IsOpen && !Interactables.Busy && Interactables.IsNearest(this);
        prompt = Mathf.MoveTowards(prompt, usable ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        if (usable && keyboard != null && keyboard.eKey.wasPressedThisFrame) Begin(Interactables.FindPlayer());
    }

    // WASD (or the arrows), repeating while held.
    private Vector2Int ReadMove(Keyboard keyboard, float deltaTime)
    {
        if (keyboard == null) return Vector2Int.zero;
        Vector2Int pressed = Vector2Int.zero, held = Vector2Int.zero;
        void Key(UnityEngine.InputSystem.Controls.KeyControl a, UnityEngine.InputSystem.Controls.KeyControl b, Vector2Int dir)
        {
            if (a.wasPressedThisFrame || b.wasPressedThisFrame) pressed = dir;
            if (a.isPressed || b.isPressed) held = dir;
        }
        Key(keyboard.wKey, keyboard.upArrowKey, Vector2Int.up);
        Key(keyboard.sKey, keyboard.downArrowKey, Vector2Int.down);
        Key(keyboard.aKey, keyboard.leftArrowKey, Vector2Int.left);
        Key(keyboard.dKey, keyboard.rightArrowKey, Vector2Int.right);
        if (pressed != Vector2Int.zero)
        {
            heldMove = pressed;
            holdTime = 0f;
            repeatTime = 0f;
            return pressed;
        }
        if (held == Vector2Int.zero || held != heldMove)
        {
            heldMove = held;
            holdTime = 0f;
            return Vector2Int.zero;
        }
        holdTime += deltaTime;
        if (holdTime < 0.32f) return Vector2Int.zero;
        repeatTime += deltaTime;
        if (repeatTime < 0.14f) return Vector2Int.zero;
        repeatTime = 0f;
        return held;
    }

    public bool Begin(Transform player, Camera camera = null)
    {
        if (!isActiveAndEnabled || active != null || !IsUnlocked || player == null || lookout == null ||
            player.gameObject.scene != gameObject.scene || Interactables.Busy || TitleScreen.IsOpen ||
            InventoryInspection.IsOpen || PauseMenu.IsPaused) return false;
        view = camera != null ? camera : SceneCamera();
        if (view == null) return false;
        visitor = player;
        active = this;
        CurrentPhase = Phase.Entering;
        phaseTime = 0f;
        fade = 0f;
        textFade = 0f;
        textHold = 0f;
        prompt = 0f;
        escaped = false;
        message = null;
        Ending = null;
        Retries = 0;
        return true;
    }

    private Camera SceneCamera()
    {
        Camera main = Camera.main;
        if (main != null && main.gameObject.scene == gameObject.scene) return main;
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                if (camera.CompareTag("MainCamera")) return camera;
        return null;
    }

    // ---- Turns -------------------------------------------------------------------------------

    public void Tick(float deltaTime, Vector2Int move = default, bool strike = false)
    {
        if (active != this) return;
        deltaTime = Mathf.Max(0f, deltaTime);
        phaseTime += deltaTime;
        refused = Mathf.Max(0f, refused - deltaTime);
        switch (CurrentPhase)
        {
            case Phase.Entering:
                fade = Mathf.MoveTowards(fade, 1f, deltaTime / FadeOutTime);
                if (fade >= 1f)
                {
                    if (!Setup()) { Abort(); return; }
                    Island.BeginSplit();
                    Enter(Phase.Splitting);
                }
                break;
            case Phase.Splitting:
                fade = Mathf.MoveTowards(fade, 0f, deltaTime / FadeInTime);
                if (fade <= 0f && !Island.IsSplitting)
                {
                    Enter(Phase.Aiming);
                    // The game (or another go) starts: the spirits' card comes up.
                    introTime = 0f;
                    introOut = 0f;
                    looseTime = -1f;
                }
                break;
            case Phase.Aiming:
                if (move == Vector2Int.zero && queuedMove != Vector2Int.zero) move = queuedMove;
                queuedMove = Vector2Int.zero;
                if (move != Vector2Int.zero) MoveAim(move);
                if (strike) TryStrike();
                break;
            case Phase.Striking:
                if (move != Vector2Int.zero) queuedMove = move;
                // The spirits charge, the lightning strikes and the hex sinks; then he takes his turn.
                if (!impacted && phaseTime >= ChargeTime) Impact();
                if (impacted && phaseTime - impactTime >= StrikeDelay) MouseTurn();
                break;
            case Phase.MouseMoving:
                if (move != Vector2Int.zero) queuedMove = move;
                if (phaseTime >= HopTime)
                {
                    mouseTurn = Quaternion.AngleAxis(90f, rollAxis) * mouseTurn;
                    Enter(Phase.Aiming);
                }
                break;
            case Phase.Caught:
                if (phaseTime >= ResultHoldTime) BeginEnding();
                break;
            case Phase.Escaped:
                if (phaseTime >= EscapeHopTime + ResultHoldTime) BeginLost();
                break;
            case Phase.Lost:
                fade = Mathf.MoveTowards(fade, LostDim, deltaTime * LostDim / LostFadeTime);
                textFade = Mathf.MoveTowards(textFade, 1f, deltaTime / LostFadeTime);
                if (strike) Retry();
                break;
            case Phase.Retrying:
                fade = Mathf.MoveTowards(fade, 1f, deltaTime / FadeOutTime);
                if (fade >= 1f)
                {
                    ResetRound();
                    // Back in through the fade, as at the start.
                    Enter(Phase.Splitting);
                }
                break;
            case Phase.Ending:
                fade = Mathf.MoveTowards(fade, 1f, deltaTime / EndFadeTime);
                if (fade >= 1f)
                {
                    textFade = Mathf.MoveTowards(textFade, 1f, deltaTime / TextFadeTime);
                    if (textFade >= 1f) textHold += deltaTime;
                    if (textHold >= TextHoldTime) RollCredits();
                }
                break;
        }
        if (introTime >= 0f)
        {
            introTime += deltaTime;
            if (Board != null && Board.Strikes == 0) introOut = introTime;
            if (introTime > IntroTime + IntroFade * 2f && IntroAlpha <= 0f) introTime = -1f;
        }
        if (looseTime >= 0f)
        {
            looseTime += deltaTime;
            if (looseTime > LooseTime) looseTime = -1f;
        }
        if (Island == null) return;
        Island.Tick(deltaTime);
        lightning?.Tick(deltaTime);
        walls?.Tick(deltaTime);
        PoseMouse();
        if (walls != null && Board != null)
            walls.Bind(Island.Surface(Board.Mouse), FreeStrikes > 0 && Board.State == MouseTrapBoard.Outcome.Playing && !escaped, deltaTime);
        if (spyglass != null && mouse != null)
        {
            Renderer drawn = mouse.GetComponentInChildren<Renderer>();
            spyglass.Tick(drawn != null ? drawn.bounds.center : mouse.transform.position, deltaTime);
            spyglass.SetShowing(fade < 0.99f && CurrentPhase != Phase.Ending && CurrentPhase != Phase.Credits && CurrentPhase != Phase.Home);
        }
        AimCamera(deltaTime);
        UpdateLights(deltaTime);
        bool watching = CurrentPhase == Phase.Aiming || CurrentPhase == Phase.Striking || CurrentPhase == Phase.MouseMoving ||
            CurrentPhase == Phase.Caught || CurrentPhase == Phase.Escaped || CurrentPhase == Phase.Splitting;
        if (Sightline != null)
        {
            if (watching && mouse != null) Sightline.Update(mouse.transform.position, MouseSize, deltaTime);
            else Sightline.Suspend();
        }
    }

    private void Enter(Phase phase)
    {
        CurrentPhase = phase;
        phaseTime = 0f;
    }

    // Moves the aim to the neighbouring hex that lies most nearly the way pressed. Directions are
    // taken on the ground from the lantern's point of view: up is away from the lighthouse through
    // the aimed hex (which is up on screen, as the camera looks from the lantern at the aim), right
    // is across that. Where no neighbour lies straight that way (up and down on this grid), it
    // zigzags between the two either side, keeping to the line it started on.
    public bool MoveAim(Vector2Int move)
    {
        if (Board == null || move == Vector2Int.zero) return false;
        Vector3 here = Island.Top(Aim);
        Vector3 forward = here - (view != null ? view.transform.position : Eye);
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f) forward = view != null ? Vector3.ProjectOnPlane(view.transform.forward, Vector3.up) : Vector3.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        bool vertical = move.x == 0;
        if (!hasLine || vertical != lastVertical)
        {
            hasLine = true;
            lineAnchor = here;
            // The line runs the way pressed; distance off it is measured across.
            lineAcross = vertical ? right : forward;
        }
        lastVertical = vertical;
        Vector3 key = (right * move.x + forward * move.y).normalized;
        Hex? best = null;
        float bestScore = 0.2f;
        for (int d = 0; d < 6; d++)
        {
            Hex next = Aim.Neighbour(d);
            if (!Board.Contains(next)) continue;
            Vector3 there = Island.Top(next);
            Vector3 step = there - here;
            step.y = 0f;
            if (step.sqrMagnitude < 0.01f) continue;
            float score = Vector3.Dot(step.normalized, key);
            Vector3 fromLine = there - lineAnchor;
            fromLine.y = 0f;
            score -= 0.3f * Mathf.Abs(Vector3.Dot(fromLine, lineAcross)) / step.magnitude;
            if (score > bestScore)
            {
                bestScore = score;
                best = next;
            }
        }
        if (!best.HasValue) return false;
        Aim = best.Value;
        return true;
    }

    // Puts the aim straight on a hex of the board (tests).
    public bool AimAt(Hex hex)
    {
        if (Board == null || !Board.Contains(hex)) return false;
        Aim = hex;
        hasLine = false;
        return true;
    }

    public bool TryStrike()
    {
        if (CurrentPhase != Phase.Aiming || Board == null) return false;
        if (!Board.Strike(Aim))
        {
            refused = 0.4f;
            return false;
        }
        struck = Aim;
        impacted = false;
        impactTime = 0f;
        // Locked in: the spirits charge, and the lightning strikes when they are done.
        Enter(Phase.Striking);
        return true;
    }

    // Charged: the lightning strikes the hex, and a wall of light shoots up round it.
    private void Impact()
    {
        impacted = true;
        impactTime = phaseTime;
        lightning?.Strike(Island.Top(struck), hexRadius);
        walls?.Raise(struck);
    }

    private void MouseTurn()
    {
        MouseTrapBoard.Step step = Board.MouseTurn();
        hopFrom = MouseRest(step.From);
        switch (step.Kind)
        {
            case MouseTrapBoard.StepKind.Waited:
                // His head start: the spirits hold him this turn. The last free wall in, they let go.
                if (FreeStrikes == 0) looseTime = 0f;
                Enter(Phase.Aiming);
                break;
            case MouseTrapBoard.StepKind.Moved:
                hopTo = MouseRest(step.To);
                Roll(hopTo - hopFrom);
                Island.KnockDown(hopFrom, hopTo);
                Enter(Phase.MouseMoving);
                break;
            case MouseTrapBoard.StepKind.Escaped:
                hopTo = Island.WaterBeyond(step.From, step.Direction) + Vector3.up * (MouseSize * 0.2f);
                Roll(hopTo - hopFrom);
                Island.KnockDown(hopFrom, hopTo);
                escaped = true;
                message = EscapedText;
                Enter(Phase.Escaped);
                break;
            default:
                message = CaughtText;
                Enter(Phase.Caught);
                break;
        }
    }

    private void Roll(Vector3 towards)
    {
        towards.y = 0f;
        rollAxis = towards.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, towards.normalized) : Vector3.right;
    }

    // Caught: the slow fade to the winning line, then the credits.
    private void BeginEnding()
    {
        Ending = WinText;
        message = null;
        textFade = 0f;
        textHold = 0f;
        Enter(Phase.Ending);
    }

    // Got away: the losing line over the darkened island, with TRY AGAIN.
    private void BeginLost()
    {
        Ending = LoseText;
        message = null;
        textFade = 0f;
        Enter(Phase.Lost);
    }

    // TRY AGAIN: fades out, raises the island back and starts over (false until it can be
    // pressed, a moment after the lost screen comes up).
    public bool Retry()
    {
        if (CurrentPhase != Phase.Lost || phaseTime < RetryDelay) return false;
        Enter(Phase.Retrying);
        return true;
    }

    // Everything back as the game began: the walls of light down, the fences standing, him on
    // Spawn with his head start again, the aim back by him, no lightning about.
    private void ResetRound()
    {
        Retries++;
        Board.Reset();
        Island.Raise();
        walls?.Clear();
        lightning?.Clear();
        escaped = false;
        message = null;
        Ending = null;
        textFade = 0f;
        textHold = 0f;
        impacted = false;
        refused = 0f;
        mouseTurn = Quaternion.identity;
        queuedMove = Vector2Int.zero;
        heldMove = Vector2Int.zero;
        hasLine = false;
        Aim = firstAim;
        beamPlaced = false;
        PoseMouse();
    }

    // After the winning line: the end credits, then home to the title screen.
    private void RollCredits()
    {
        if (CurrentPhase == Phase.Credits || CurrentPhase == Phase.Home) return;
        Enter(Phase.Credits);
        EndCredits.Show(GoHome);
    }

    private void GoHome()
    {
        if (CurrentPhase == Phase.Home) return;
        Enter(Phase.Home);
        if (!Application.isPlaying) return;
        // Like the pause menu's HOME: a fresh scene opens on the title screen.
        active = null;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ---- Setting up and putting back ---------------------------------------------------------

    private bool Setup()
    {
        int seed = Seed ?? System.Environment.TickCount;
        var copies = new Dictionary<Mesh, Mesh>();
        for (int i = 0; i < Mathf.Min(unreadableMeshes.Count, readableCopies.Count); i++)
            if (unreadableMeshes[i] != null && readableCopies[i] != null) copies[unreadableMeshes[i]] = readableCopies[i];
        seam = MaterialFrom("MouseTrap/MouseTrapSeam");
        cone = MaterialFrom("MouseTrap/SightCone");
        Island = MouseTrapIsland.Build(gameObject.scene, hexRadius, IslandSeed, seam, copies);
        if (Island == null || Island.Cells.Count == 0) return false;
        Board = new MouseTrapBoard(Island.Cells, Island.Walls, seed, Spawn) { HeadStart = HeadStartTurns };
        if (!Board.IsOpen(Board.Mouse) || !Board.CanReachShore()) return false;

        Renderer lookoutRenderer = lookout.GetComponent<Renderer>();
        Eye = lookoutRenderer != null ? lookoutRenderer.bounds.center : lookout.position;
        Transform beamLight = FindUnder(lookout.parent, "lightHouseBigLight");
        LanternPosition = beamLight != null ? beamLight.position : Eye + Vector3.up * 4f;

        HidePlayer();
        PutOutLighthouse();
        HoldAtmosphere();

        follow = view.GetComponent<CameraFollow>();
        followWasEnabled = follow != null && follow.enabled;
        if (follow != null) follow.enabled = false;
        cameraPosition = view.transform.position;
        cameraRotation = view.transform.rotation;
        cameraFov = view.fieldOfView;
        cameraNear = view.nearClipPlane;
        cameraFar = view.farClipPlane;
        cameraHeld = true;
        // The eagle's view, high over the lighthouse's side of the island.
        view.fieldOfView = EagleFov;
        view.nearClipPlane = EagleNear;
        view.farClipPlane = Mathf.Max(cameraFar, EagleFar);
        EaglePose(out Vector3 eagleAt, out Quaternion eagleTurn);
        view.transform.SetPositionAndRotation(eagleAt, eagleTurn);
        steadyView = eagleTurn;

        // Start aiming at the villain's open neighbour nearest the lighthouse.
        Aim = Board.Mouse;
        float nearest = float.MaxValue;
        for (int d = 0; d < 6; d++)
        {
            Hex next = Board.Mouse.Neighbour(d);
            if (!Board.Contains(next)) continue;
            float distance = (Island.Surface(next) - Eye).sqrMagnitude + (Board.IsOpen(next) ? 0f : 1e6f);
            if (distance < nearest) { nearest = distance; Aim = next; }
        }
        firstAim = Aim;
        lightning = new MouseTrapLightning(gameObject.scene, view, seed);
        walls = new MouseTrapWalls(gameObject.scene, Island, Board.Walls, seam);

        mouse = CreateVillain(out mouseMaterial);
        SceneManager.MoveGameObjectToScene(mouse, gameObject.scene);
        mouseTurn = Quaternion.identity;
        spyglass = new MouseTrapSpyglass(gameObject.scene, view, mouse.GetComponentInChildren<SpriteRenderer>());

        lights = new GameObject("Mouse trap lights");
        SceneManager.MoveGameObjectToScene(lights, gameObject.scene);
        lights.transform.position = LanternPosition;
        MakeBeam();
        beamPlaced = false;
        beamStrength = 0f;
        MakeBeacon();

        Sightline = new MouseTrapSightline(view, Island.Occluders, cone);
        PoseMouse();
        return true;
    }

    private static Material MaterialFrom(string path)
    {
        Material template = Resources.Load<Material>(path);
        if (template == null) return null;
        var material = new Material(template);
        return material;
    }

    // The player goes up into the lantern, out of sight (the view is theirs).
    private void HidePlayer()
    {
        playerController = visitor.GetComponent<PlayerController>();
        body = visitor.GetComponent<CharacterController>();
        playerWasEnabled = playerController != null && playerController.enabled;
        bodyWasEnabled = body != null && body.enabled;
        visitorPosition = visitor.position;
        if (playerController != null) playerController.enabled = false;
        if (body != null) body.enabled = false;
        foreach (Renderer r in visitor.GetComponentsInChildren<Renderer>(true))
        {
            hidden.Add((r, r.enabled));
            r.enabled = false;
        }
        foreach (Light l in visitor.GetComponentsInChildren<Light>(true))
        {
            paused.Add((l, l.enabled));
            l.enabled = false;
        }
        foreach (PlayerLantern lantern in visitor.GetComponentsInChildren<PlayerLantern>(true))
        {
            paused.Add((lantern, lantern.enabled));
            lantern.enabled = false;
        }
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            foreach (InventoryHUD hud in root.GetComponentsInChildren<InventoryHUD>(true))
            {
                paused.Add((hud, hud.enabled));
                hud.enabled = false;
            }
        visitor.position = Eye - Vector3.up * 1.6f;
    }

    // The turning beam goes out, and the lantern's glass and frame round the eye are hidden so
    // they don't fill the view.
    private void PutOutLighthouse()
    {
        Transform tower = lookout.parent != null ? lookout.parent : lookout;
        foreach (LighthouseBeam beam in tower.GetComponentsInChildren<LighthouseBeam>(true))
        {
            putOut.Add((beam.gameObject, beam.gameObject.activeSelf));
            beam.gameObject.SetActive(false);
        }
        foreach (Renderer r in tower.GetComponentsInChildren<Renderer>(false))
        {
            Bounds b = r.bounds;
            b.Expand(3f);
            if (!r.enabled || !b.Contains(Eye)) continue;
            hidden.Add((r, r.enabled));
            r.enabled = false;
        }
        foreach (Light l in tower.GetComponentsInChildren<Light>(false))
        {
            if (!l.enabled || (l.transform.position - Eye).sqrMagnitude > 12f * 12f) continue;
            paused.Add((l, l.enabled));
            l.enabled = false;
        }
    }

    // The moon falls from the lighthouse, a little brighter, and the fog thins so the island
    // reads from the lantern (as on the title screen).
    private void HoldAtmosphere()
    {
        moon = RenderSettings.sun;
        if (moon == null)
            foreach (Light l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional && l.gameObject.scene == gameObject.scene) { moon = l; break; }
        fogDensity = RenderSettings.fogDensity;
        atmosphereHeld = true;
        Vector3 across = Island.BoardBounds.center - LanternPosition;
        float distance = across.magnitude;
        // Thin enough for the farthest of the lantern and the eagle's view.
        EaglePose(out Vector3 eagleAt, out _);
        float seen = Mathf.Max(distance, Vector3.Distance(eagleAt, Island.BoardBounds.center) + Island.BoardBounds.extents.magnitude);
        RenderSettings.fogDensity = TitleScreen.TitleFogDensity(fogDensity, seen * 1.25f);
        if (moon == null) return;
        moonRotation = moon.transform.rotation;
        moonIntensity = moon.intensity;
        Vector3 flat = new Vector3(across.x, 0f, across.z).normalized;
        float fall = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(-across.y / distance, -1f, 1f)) * Mathf.Rad2Deg, 24f, 50f);
        // Tipped down from level by the fall angle, still heading away from the lighthouse.
        moon.transform.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(fall, Vector3.Cross(Vector3.up, flat)) * flat);
        moon.intensity = moonIntensity * TitleScreen.TitleMoonBoost;
    }

    // Leaves the game without its ending, putting everything back (tests, or the component going
    // away). The ending itself reloads the scene instead.
    public void Abort()
    {
        if (active != this) return;
        if (CurrentPhase == Phase.Credits) EndCredits.Cancel();
        lightning?.Dispose();
        lightning = null;
        walls?.Dispose();
        walls = null;
        spyglass?.Dispose();
        spyglass = null;
        introTime = -1f;
        looseTime = -1f;
        foreach (Texture2D owned in new[] { halo, wallToken, spentToken }) if (owned != null) DestroyNow(owned);
        halo = null;
        wallToken = null;
        spentToken = null;
        Sightline?.Dispose();
        Sightline = null;
        Island?.Dispose();
        Island = null;
        Board = null;
        if (mouse != null) DestroyNow(mouse);
        if (lights != null) DestroyNow(lights);
        if (beacon != null) DestroyNow(beacon);
        foreach (Object o in new Object[] { mouseMaterial, outlineMaterial, beamMaterial, beamMesh, poolMaterial, poolMesh, beaconMaterial, beaconMesh, cone, seam }) if (o != null) DestroyNow(o);
        Outline = null;
        beacon = null;
        beaconLight = null;
        foreach (var (r, enabled) in hidden) if (r != null) r.enabled = enabled;
        hidden.Clear();
        foreach (var (b, enabled) in paused) if (b != null) b.enabled = enabled;
        paused.Clear();
        foreach (var (owner, on) in putOut) if (owner != null) owner.SetActive(on);
        putOut.Clear();
        if (atmosphereHeld)
        {
            RenderSettings.fogDensity = fogDensity;
            if (moon != null) { moon.transform.rotation = moonRotation; moon.intensity = moonIntensity; }
            atmosphereHeld = false;
        }
        if (visitor != null && playerController != null)
        {
            visitor.position = visitorPosition;
            playerController.enabled = playerWasEnabled;
            if (body != null) body.enabled = bodyWasEnabled;
        }
        if (view != null && cameraHeld)
        {
            view.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            view.fieldOfView = cameraFov;
            view.nearClipPlane = cameraNear;
            view.farClipPlane = cameraFar;
            if (follow != null) follow.enabled = followWasEnabled;
            cameraHeld = false;
        }
        playerController = null;
        active = null;
        CurrentPhase = Phase.Idle;
        fade = 0f;
    }

    private static void DestroyNow(Object o)
    {
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }

    private static Transform FindUnder(Transform root, string name)
    {
        if (root == null) return null;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    // ---- Each frame --------------------------------------------------------------------------

    // The stranger (in Al Cachud's sprite), VillainHeight times MouseSize tall, standing on its hex
    // and always turned to the camera, leant back about his feet by VillainLean (a plain cube without
    // his art).
    private GameObject CreateVillain(out Material material)
    {
        Sprite art = VillainSprite();
        if (art == null)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Villain (mouse)";
            if (cube.TryGetComponent(out Collider box)) DestroyNow(box);
            cube.transform.localScale = Vector3.one * MouseSize;
            material = PlaceholderMaterials.Unlit(new Color(0.93f, 0.9f, 0.82f));
            material.name = "Villain";
            cube.GetComponent<MeshRenderer>().sharedMaterial = material;
            cube.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return cube;
        }
        var root = new GameObject("Villain (the stranger)");
        // Leant back about his feet (the root sits MouseSize / 2 above the hex).
        var lean = new GameObject("Lean back");
        lean.transform.SetParent(root.transform, false);
        lean.transform.localPosition = Vector3.down * (MouseSize * 0.5f);
        lean.transform.localRotation = Quaternion.Euler(VillainLean, 0f, 0f);
        var figure = new GameObject("Stranger");
        figure.transform.SetParent(lean.transform, false);
        SpriteRenderer drawn = figure.AddComponent<SpriteRenderer>();
        drawn.sprite = art;
        material = new Material(Shader.Find("Sprites/Default")) { name = "Villain" };
        drawn.sharedMaterial = material;
        drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        // Feet on the hex.
        float scale = MouseSize * VillainHeight / Mathf.Max(0.01f, art.bounds.size.y);
        figure.transform.localScale = Vector3.one * scale;
        figure.transform.localPosition = Vector3.up * (-art.bounds.min.y * scale);
        Shader flat = Resources.Load<Shader>("MouseTrap/VillainFigure");
        if (flat != null)
        {
            outlineMaterial = new Material(flat) { name = "Villain outline" };
            outlineMaterial.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            outlineMaterial.SetColor("_Solid", HeldOutline);
            // Before him, so he is drawn over it.
            outlineMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10;
            var rim = new GameObject("Outline");
            rim.transform.SetParent(figure.transform, false);
            // Grown about the middle of his sprite, and a hair behind him.
            Vector3 middle = art.bounds.center;
            rim.transform.localScale = Vector3.one * OutlineScale;
            rim.transform.localPosition = middle * (1f - OutlineScale) + Vector3.forward * 0.05f;
            Outline = rim.AddComponent<SpriteRenderer>();
            Outline.sprite = art;
            Outline.sharedMaterial = outlineMaterial;
            Outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Outline.receiveShadows = false;
            Outline.sortingOrder = drawn.sortingOrder - 1;
        }
        return root;
    }

    private static Sprite VillainSprite()
    {
        // Not the sprite at the house by the fountain: that is Antelope's spirit now.
        DialoguePortraitSet set = Resources.Load<DialoguePortraitSet>(DialoguePortraits.SetResource);
        // The stranger's own portrait first (he wears Al Cachud's look).
        DialoguePortraitSet.Entry entry = set != null ? set.Find(Speaker.Villain) : null;
        if ((entry == null || entry.sprite == null) && set != null) entry = set.Find(Speaker.AlCachud);
        return entry != null ? entry.sprite : null;
    }

    private Vector3 MouseRest(Hex hex) => Island.Surface(hex) + Vector3.up * (MouseSize * 0.5f);

    private void PoseMouse()
    {
        if (mouse == null || Board == null) return;
        Vector3 position = MouseRest(Board.Mouse);
        Quaternion rotation = mouseTurn;
        switch (CurrentPhase)
        {
            case Phase.MouseMoving:
            {
                float t = Mathf.Clamp01(phaseTime / HopTime);
                position = Vector3.Lerp(hopFrom, hopTo, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 3f;
                rotation = Quaternion.AngleAxis(90f * t, rollAxis) * mouseTurn;
                break;
            }
            case Phase.Caught:
            {
                // Shut in: he shakes.
                float shake = Mathf.Clamp01(1f - phaseTime / ResultHoldTime) * 0.35f;
                position += new Vector3(Mathf.Sin(phaseTime * 61f), 0f, Mathf.Sin(phaseTime * 47f)) * shake;
                break;
            }
        }
        if (escaped)
        {
            float t = CurrentPhase == Phase.Escaped ? Mathf.Clamp01(phaseTime / EscapeHopTime) : 1f;
            if (t < 1f)
            {
                position = Vector3.Lerp(hopFrom, hopTo, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 7f;
                rotation = Quaternion.AngleAxis(180f * t, rollAxis) * mouseTurn;
            }
            else
            {
                // Off on the water, bobbing away.
                float bob = Time.time;
                position = hopTo + Vector3.up * (Mathf.Sin(bob * 2.1f) * 0.35f);
                rotation = Quaternion.AngleAxis(180f, rollAxis) * mouseTurn * Quaternion.Euler(Mathf.Sin(bob * 1.7f) * 6f, 0f, Mathf.Sin(bob * 1.3f) * 6f);
            }
        }
        // A sprite can't roll: it faces the camera and leans into its hops instead.
        if (mouse.GetComponentInChildren<SpriteRenderer>() != null && view != null)
        {
            float lean = CurrentPhase == Phase.MouseMoving ? Mathf.Sin(Mathf.Clamp01(phaseTime / HopTime) * Mathf.PI) * 12f :
                escaped ? Mathf.Sin(Time.time * 1.7f) * 6f : 0f;
            rotation = Quaternion.Euler(0f, view.transform.eulerAngles.y, lean);
        }
        mouse.transform.SetPositionAndRotation(position, rotation);
        PoseBeacon(position - Vector3.up * (MouseSize * 0.5f));
        if (outlineMaterial != null && Board != null)
        {
            // Blue while the spirits hold him, red once he is loose, pulsing a little.
            bool held = FreeStrikes > 0 && Board.State == MouseTrapBoard.Outcome.Playing && !escaped;
            Color rim = held ? HeldOutline : LooseOutline;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.realtimeSinceStartup * 5f);
            outlineMaterial.SetColor("_Solid", new Color(rim.r * pulse, rim.g * pulse, rim.b * pulse, 1f));
        }
    }

    // The red beacon over the villain: a door beacon's column of light in red, standing at his
    // feet (pushed away from the camera past his leant-back head, so he is drawn in front of it),
    // and a red glow round him, pulsing.
    private void MakeBeacon()
    {
        Shader shader = Resources.Load<Shader>("DoorBeacon/DoorBeacon");
        if (shader == null) shader = Shader.Find("Orca/Door Beacon");
        // Its own object, apart from the aim's lights (whose round lights stay off while aiming).
        beacon = new GameObject("Villain beacon");
        SceneManager.MoveGameObjectToScene(beacon, gameObject.scene);
        if (shader != null)
        {
            beaconMaterial = new Material(shader) { name = "Villain beacon" };
            beaconMaterial.SetColor("_Color", BeaconRed * 2.2f);
            beaconMaterial.SetFloat("_Intensity", 2f);
            beaconMaterial.SetFloat("_FadePower", 1.3f);
            beaconMaterial.SetFloat("_Core", 0.35f);
            beaconMaterial.SetFloat("_Pulse", 0.35f);
            beaconMaterial.SetFloat("_PulseSpeed", 1.2f);
            beaconMaterial.SetFloat("_Drift", 0.4f);
            beaconMaterial.SetFloat("_DriftSpeed", 0.8f);
            beaconMaterial.SetFloat("_TowardCamera", -(MouseSize + MouseSize * VillainHeight * Mathf.Sin(VillainLean * Mathf.Deg2Rad)));
            beaconMesh = new Mesh { name = "Villain beacon" };
            float half = BeaconWidth * 0.5f;
            beaconMesh.vertices = new[]
            {
                new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f),
                new Vector3(half, BeaconHeight, 0f), new Vector3(-half, BeaconHeight, 0f),
            };
            beaconMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            beaconMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            // The shader turns it to the camera: bounds for every way it can turn.
            beaconMesh.bounds = new Bounds(new Vector3(0f, BeaconHeight * 0.5f, 0f), new Vector3(BeaconWidth * 3f, BeaconHeight, BeaconWidth * 3f));
            beacon.AddComponent<MeshFilter>().sharedMesh = beaconMesh;
            MeshRenderer drawn = beacon.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = beaconMaterial;
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            drawn.receiveShadows = false;
        }
        var glow = new GameObject("Villain glow");
        glow.transform.SetParent(beacon.transform, false);
        glow.transform.localPosition = Vector3.up * 3f;
        beaconLight = glow.AddComponent<Light>();
        beaconLight.type = LightType.Point;
        beaconLight.color = BeaconRed;
        beaconLight.range = 16f;
        beaconLight.shadows = LightShadows.None;
    }

    private void PoseBeacon(Vector3 feet)
    {
        if (beacon == null) return;
        beacon.transform.SetPositionAndRotation(feet, Quaternion.identity);
        if (beaconLight != null) beaconLight.intensity = 6f + 2f * Mathf.Sin(Time.realtimeSinceStartup * 7.5f);
    }

    // The eagle's view: settles onto its pose over the whole island and shakes a little as each
    // bolt of lightning strikes.
    private void AimCamera(float deltaTime)
    {
        if (view == null || mouse == null || CurrentPhase == Phase.Ending || CurrentPhase == Phase.Home || CurrentPhase == Phase.Credits) return;
        EaglePose(out Vector3 at, out Quaternion want);
        float follow = 1f - Mathf.Exp(-deltaTime * EagleFollow);
        view.transform.position = Vector3.Lerp(view.transform.position, at, follow);
        Quaternion steady = Quaternion.Slerp(steadyView, want, follow);
        steadyView = steady;
        float shake = lightning != null ? lightning.Shake : 0f;
        shakeClock += deltaTime;
        Quaternion jolt = Quaternion.Euler(
            Mathf.Sin(shakeClock * 53f) * ShakeAngle * shake * shake,
            Mathf.Sin(shakeClock * 41f + 1.3f) * ShakeAngle * shake * shake,
            Mathf.Sin(shakeClock * 67f + 2.1f) * ShakeAngle * 0.5f * shake * shake);
        view.transform.rotation = steady * jolt;
    }

    // Looking steeply down (EaglePitch) from the lighthouse's side of the island, as far back as it
    // takes for every corner of the board to sit inside the picture with a little room round it,
    // and slid across so the board sits in the middle of the picture.
    private void EaglePose(out Vector3 position, out Quaternion rotation)
    {
        Bounds bounds = Island.BoardBounds;
        Vector3 flat = bounds.center - LanternPosition;
        flat.y = 0f;
        if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
        flat.Normalize();
        rotation = Quaternion.LookRotation(Quaternion.AngleAxis(EaglePitch, Vector3.Cross(Vector3.up, flat)) * flat);
        Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up, forward = rotation * Vector3.forward;
        float tanV = Mathf.Tan(EagleFov * 0.5f * Mathf.Deg2Rad) / EagleMargin;
        float aspect = view != null && view.aspect > 0.01f ? view.aspect : 16f / 9f;
        float tanH = tanV * aspect;
        // The window the board must fit in, as slopes off the view's axis.
        float xMin = -tanH, xMax = tanH;
        float yMin = -tanV, yMax = tanV;
        var corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
            corners[i] = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
        // Back off d along the axis and slide (a, b) across: each corner o lands at
        // ((o.r - a) / (o.f + d), (o.u - b) / (o.f + d)), which must lie in the window.
        bool Fits(float d, out float a, out float b)
        {
            float aLow = float.MinValue, aHigh = float.MaxValue, bLow = float.MinValue, bHigh = float.MaxValue;
            foreach (Vector3 c in corners)
            {
                Vector3 o = Vector3.Scale(c, bounds.extents);
                float z = Vector3.Dot(o, forward) + d;
                if (z <= 0.5f) { a = b = 0f; return false; }
                float x = Vector3.Dot(o, right), y = Vector3.Dot(o, up);
                aLow = Mathf.Max(aLow, x - xMax * z);
                aHigh = Mathf.Min(aHigh, x - xMin * z);
                bLow = Mathf.Max(bLow, y - yMax * z);
                bHigh = Mathf.Min(bHigh, y - yMin * z);
            }
            a = (aLow + aHigh) * 0.5f;
            b = (bLow + bHigh) * 0.5f;
            return aLow <= aHigh && bLow <= bHigh;
        }
        float near = 1f, far = 20000f;
        for (int i = 0; i < 40; i++)
        {
            float mid = (near + far) * 0.5f;
            if (Fits(mid, out _, out _)) far = mid;
            else near = mid;
        }
        Fits(far, out float across, out float lift);
        position = bounds.center - forward * far + right * across + up * lift;
    }

    private void UpdateLights(float deltaTime)
    {
        // The beam shines while the player aims and strikes, and stays on the struck hex while the
        // villain moves. On a new aim it swings across.
        bool lit = CurrentPhase == Phase.Aiming || CurrentPhase == Phase.Striking || CurrentPhase == Phase.MouseMoving;
        beamStrength = Mathf.MoveTowards(beamStrength, lit ? 1f : 0f, deltaTime * 2.5f);
        Vector3 target = Island.Top(Aim);
        if (!beamPlaced)
        {
            beamPoint = target;
            beamPlaced = true;
        }
        else beamPoint = Vector3.Lerp(beamPoint, target, 1f - Mathf.Exp(-deltaTime * BeamFollow));

        // The locked-in hex glows brighter as the spirits charge.
        float glow = Charge;
        // Refused (a house, a wall of light, his own): the light flushes red for a moment.
        float red = Mathf.Clamp01(refused / 0.4f);
        Color warning = new Color(1f, 0.18f, 0.12f) * Mathf.Max(0.01f, beamColour.maxColorComponent);
        Color colour = Color.Lerp(beamColour, warning, red);
        bool showing = beamStrength > 0.001f;
        if (beam != null) beam.SetActive(showing);
        if (pool != null) pool.SetActive(showing);
        if (showing)
        {
            // The lit hex: the aimed hex's own outline, carried along with the beam as it swings.
            Vector2 slide = new Vector2(beamPoint.x - target.x, beamPoint.z - target.z);
            for (int i = 0; i < 6; i++)
            {
                Vector2 corner = Island.Grid.Corner(Aim, i) + slide;
                footprint[i] = new Vector3(corner.x, Island.LitHeight(corner.x, corner.y), corner.y);
            }
            if (beam != null)
            {
                ShapeShaft();
                beamMaterial.SetColor("_Color", colour * (1f + 1.5f * glow));
                beamMaterial.SetFloat("_Density", ShaftDensity * beamStrength);
            }
            if (pool != null)
            {
                LayPool(Island.Grid.Centre(Aim) + slide);
                poolMaterial.SetColor("_Color", colour * (PoolBrightness * beamStrength * (1f + 2.5f * glow)));
            }
        }
    }

    // The aiming beam: a six-sided shaft from the lantern whose foot is the hex (Orca/Hex Beam),
    // and the hex itself lit, laid over the ground (added light in the seams' shader).
    private void MakeBeam()
    {
        beamColour = new Color(1f, 0.72f, 0.32f) * 1.6f;
        beamMaterial = MaterialFrom("MouseTrap/HexBeam");
        if (beamMaterial != null)
        {
            beamMaterial.name = "Aim beam";
            beamMaterial.SetFloat("_NearFade", 35f);
            beamMesh = new Mesh { name = "Aim beam" };
            beam = new GameObject("Aim beam");
            beam.transform.SetParent(lights.transform, false);
            // Its mesh is built in world space.
            beam.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            beam.AddComponent<MeshFilter>().sharedMesh = beamMesh;
            MeshRenderer drawn = beam.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = beamMaterial;
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            beam.SetActive(false);
        }
        if (seam != null)
        {
            poolMaterial = new Material(seam) { name = "Aimed hex light" };
            poolMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            poolMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            poolMesh = new Mesh { name = "Aimed hex light" };
            pool = new GameObject("Aimed hex light");
            pool.transform.SetParent(lights.transform, false);
            pool.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            pool.AddComponent<MeshFilter>().sharedMesh = poolMesh;
            MeshRenderer drawn = pool.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = poolMaterial;
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            pool.SetActive(false);
        }
    }

    // The shaft: from the lantern through the lit hex's corners, a little past the ground (which
    // cuts it off), with its eight bounding planes for the shader.
    private void ShapeShaft()
    {
        Vector3 apex = LanternPosition;
        Vector3 middle = Vector3.zero;
        for (int i = 0; i < 6; i++) middle += footprint[i];
        middle /= 6f;
        Vector3 axis = (middle - apex).normalized;
        var far = new Vector3[6];
        float deepest = 0f;
        for (int i = 0; i < 6; i++)
        {
            far[i] = apex + (footprint[i] - apex) * 1.1f;
            deepest = Mathf.Max(deepest, Vector3.Dot(far[i] - apex, axis));
        }
        Vector3 farMiddle = apex + (middle - apex) * 1.1f;
        var positions = new List<Vector3>(8) { apex };
        positions.AddRange(far);
        positions.Add(farMiddle);
        beamMesh.SetVertices(positions);
        if (beamMesh.GetIndexCount(0) == 0)
        {
            var triangles = new List<int>(36);
            for (int i = 0; i < 6; i++)
            {
                int a = 1 + i, b = 1 + (i + 1) % 6;
                // Corners run anticlockwise seen from above; these face out of the shaft.
                triangles.AddRange(new[] { 0, b, a });
                triangles.AddRange(new[] { 7, a, b });
            }
            beamMesh.SetTriangles(triangles, 0);
        }
        beamMesh.RecalculateBounds();
        Vector3 inside = Vector3.Lerp(apex, farMiddle, 0.5f);
        for (int i = 0; i < 6; i++)
        {
            Vector3 normal = Vector3.Cross(far[i] - apex, far[(i + 1) % 6] - apex).normalized;
            if (Vector3.Dot(normal, inside - apex) > 0f) normal = -normal;
            shaftPlanes[i] = new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(normal, apex));
        }
        Vector3 top = apex + axis * 0.5f;
        shaftPlanes[6] = new Vector4(-axis.x, -axis.y, -axis.z, Vector3.Dot(axis, top));
        Vector3 bottom = apex + axis * deepest;
        shaftPlanes[7] = new Vector4(axis.x, axis.y, axis.z, -Vector3.Dot(axis, bottom));
        beamMaterial.SetVectorArray("_HexBeamPlanes", shaftPlanes);
    }

    // The lit hex laid over whatever it falls on (the ground, or the water where a hex has gone),
    // brighter towards its edge so its outline reads crisply from the lantern.
    private void LayPool(Vector2 centre)
    {
        // Rings out from the middle, as shares of the way to the edge: the last two close together,
        // so the bright band along the edge is narrow and the hex's outline crisp.
        float[] rings = { 0f, 0.25f, 0.5f, 0.72f, 0.88f, 0.94f, 1f };
        int Steps = rings.Length - 1;
        var positions = new List<Vector3>(6 * (Steps + 1) * (Steps + 2) / 2);
        var colours = new List<Color>(positions.Capacity);
        var triangles = new List<int>(6 * Steps * Steps * 3);
        for (int side = 0; side < 6; side++)
        {
            Vector2 a = new Vector2(footprint[side].x, footprint[side].z) - centre;
            Vector2 b = new Vector2(footprint[(side + 1) % 6].x, footprint[(side + 1) % 6].z) - centre;
            int first = positions.Count;
            // A triangle of the hex (middle, corner, next corner) split into a grid of small ones.
            for (int ring = 0; ring <= Steps; ring++)
                for (int along = 0; along <= ring; along++)
                {
                    float r = rings[ring];
                    Vector2 p = centre + (ring == 0 ? Vector2.zero : Vector2.Lerp(a, b, along / (float)ring) * r);
                    positions.Add(new Vector3(p.x, Island.LitHeight(p.x, p.y) + 0.3f, p.y));
                    colours.Add(new Color(1f, 1f, 1f, r >= 0.94f ? 1f : r >= 0.88f ? 0.75f : 0.42f));
                }
            for (int ring = 0; ring < Steps; ring++)
            {
                int row = first + ring * (ring + 1) / 2, next = first + (ring + 1) * (ring + 2) / 2;
                for (int along = 0; along <= ring; along++)
                {
                    triangles.AddRange(new[] { row + along, next + along, next + along + 1 });
                    if (along < ring) triangles.AddRange(new[] { row + along, next + along + 1, row + along + 1 });
                }
            }
        }
        poolMesh.Clear();
        poolMesh.SetVertices(positions);
        poolMesh.SetColors(colours);
        poolMesh.SetTriangles(triangles, 0);
        poolMesh.RecalculateBounds();
    }

    // ---- Screen ------------------------------------------------------------------------------

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.depth = -60;
        if (active != this)
        {
            if (active == null && entrance != null && IsUnlocked)
                InteractPrompt.Draw(entrance.position + Vector3.up * 2f, 10f, "E", "Climb the lighthouse", 3, prompt);
            return;
        }
        int p = Mathf.Max(1, Mathf.RoundToInt(3f * InteractPrompt.UIScale()));
        if (!PauseMenu.IsPaused) Sightline?.Draw();
        bool playing = CurrentPhase == Phase.Aiming || CurrentPhase == Phase.Striking || CurrentPhase == Phase.MouseMoving ||
            CurrentPhase == Phase.Splitting;
        // The controls, up top for the whole game.
        if (playing && !PauseMenu.IsPaused) Centred(22f, "[WASD] AIM    [SPACE] OR [E] STRIKE", p, Color.white);
        if (message != null && (CurrentPhase == Phase.Caught || CurrentPhase == Phase.Escaped))
            Centred(Screen.height * 0.3f, message, p * 2, Gold);
        bool watched = playing || CurrentPhase == Phase.Caught || CurrentPhase == Phase.Escaped || CurrentPhase == Phase.Lost ||
            CurrentPhase == Phase.Retrying;
        if (watched && !PauseMenu.IsPaused)
        {
            DrawSpirits(p);
            spyglass?.Draw(p, 1f - fade);
            DrawIntro(p);
        }
        if (fade > 0f)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }
        if ((CurrentPhase == Phase.Ending || CurrentPhase == Phase.Lost) && Ending != null && textFade > 0f)
        {
            int big = Mathf.Max(1, Mathf.RoundToInt(4f * InteractPrompt.UIScale()));
            List<string> lines = PixelFont.Wrap(Ending, Mathf.FloorToInt(Screen.width * 0.85f / big));
            float height = PixelFont.CapHeight * big * 2.2f;
            float y = Screen.height * (CurrentPhase == Phase.Lost ? 0.4f : 0.5f) - lines.Count * height * 0.5f;
            Color colour = new Color(Gold.r, Gold.g, Gold.b, textFade);
            foreach (string text in lines)
            {
                Centred(y, text, big, colour);
                y += height;
            }
            if (CurrentPhase == Phase.Lost) DrawTryAgain(y + height, p, textFade);
        }
    }

    // TRY AGAIN, as a button under the losing line, with the keys that press it.
    private void DrawTryAgain(float y, int p, float alpha)
    {
        int big = p * 2;
        float width = PixelFont.Measure(TryAgainText) * big + p * 16f;
        float height = PixelFont.CapHeight * big + p * 10f;
        var button = new Rect((Screen.width - width) * 0.5f, y, width, height);
        bool ready = phaseTime >= RetryDelay;
        float pulse = ready ? 0.75f + 0.25f * Mathf.Sin(Time.realtimeSinceStartup * 5f) : 0.4f;
        Color previous = GUI.color;
        GUI.color = new Color(Gold.r, Gold.g, Gold.b, alpha * pulse);
        GUI.DrawTexture(button, Texture2D.whiteTexture);
        GUI.color = new Color(0.08f, 0.07f, 0.1f, alpha * 0.92f);
        GUI.DrawTexture(new Rect(button.x + p, button.y + p, button.width - 2 * p, button.height - 2 * p), Texture2D.whiteTexture);
        GUI.color = previous;
        Centred(button.y + p * 5f, TryAgainText, big, new Color(Gold.r, Gold.g, Gold.b, alpha));
        Centred(button.yMax + p * 4f, "[E] [SPACE] [ENTER] OR CLICK", p, new Color(1f, 1f, 1f, alpha * (ready ? 0.9f : 0.4f)));
    }

    // The guardians' spirits, bottom-left. They hover there through the game in a faint halo; when
    // a hex is locked in they charge up one after another (lifting, trembling and brightening as
    // the halo grows, motes rising off them) until the lightning goes, then flash and settle back.
    private void DrawSpirits(int p)
    {
        if (halo == null) halo = MakeHalo();
        float edge = 14f * InteractPrompt.UIScale();
        float size = 22f * p, gap = 9f * p;
        float charge = Charge;
        float flash = impacted && CurrentPhase == Phase.Striking ? Mathf.Clamp01(1f - (phaseTime - impactTime) / SpiritFlashTime) : 0f;
        float clock = Time.realtimeSinceStartup;
        Color previous = GUI.color;
        for (int i = 0; i < Spirits.Length; i++)
        {
            Portrait art = DialoguePortraits.Get(Spirits[i]);
            if (!art.IsValid) continue;
            float own = Mathf.Clamp01((charge - i * SpiritStagger) / (1f - (Spirits.Length - 1) * SpiritStagger));
            float power = Mathf.Max(own, flash);
            float x = edge + i * (size + gap) + own * p * Mathf.Sin(clock * 70f + i * 2.1f);
            float y = Screen.height - edge - size + Mathf.Sin(clock * 2.2f + i * 1.3f) * p - own * 4f * p;
            var box = new Rect(Mathf.Round(x), Mathf.Round(y), size, size);
            // A faint halo even at rest, so the dark Panther reads against the night sea.
            float grow = size * (1.1f + 0.4f * power + 0.06f * power * Mathf.Sin(clock * 30f + i));
            GUI.color = new Color(SpiritGlow.r, SpiritGlow.g, SpiritGlow.b, 0.22f + 0.63f * power);
            GUI.DrawTexture(new Rect(Mathf.Round(box.center.x - grow * 0.5f), Mathf.Round(box.center.y - grow * 0.5f), grow, grow), halo);
            // The head, its trimmed art fitted to the box on its bottom edge: its own colours at
            // rest, up to twice as bright charged (Graphics.DrawTexture's neutral colour is 0.5).
            float aspect = art.UV.width * art.Texture.width / Mathf.Max(1f, art.UV.height * art.Texture.height);
            Rect fit = aspect >= 1f
                ? new Rect(box.x, box.yMax - box.height / aspect, box.width, box.height / aspect)
                : new Rect(box.center.x - box.width * aspect * 0.5f, box.y, box.width * aspect, box.height);
            float bright = Mathf.Lerp(0.5f, 1f, power);
            Graphics.DrawTexture(fit, art.Texture, art.UV, 0, 0, 0, 0, new Color(bright, bright, bright, Mathf.Lerp(0.44f, 0.5f, power)));
            DrawToken(i, new Vector2(box.center.x, box.y - 3f * p), p);
            if (own <= 0.01f) continue;
            for (int m = 0; m < 4; m++)
            {
                float rise = Mathf.Repeat(clock * 1.6f + m * 0.25f + i * 0.13f, 1f);
                float across = Mathf.Repeat(Mathf.Sin(i * 12.9898f + m * 78.233f) * 43758.5453f, 1f);
                GUI.color = new Color(1f, 1f, 1f, own * (1f - rise));
                GUI.DrawTexture(new Rect(Mathf.Round(box.x + size * (0.15f + 0.7f * across)), Mathf.Round(box.yMax - rise * size * 1.4f), p, p), Texture2D.whiteTexture);
            }
        }
        GUI.color = previous;
        DrawHoldLabel(edge + Spirits.Length * (size + gap), Screen.height - edge - size * 0.5f, p);
    }

    // Over each spirit's head while the spirits hold him: a hex token, lit while that spirit's free
    // wall is still to come (the one charging now pulses), hollow once spent. They are used up left
    // to right. bottom is the token's bottom middle.
    private void DrawToken(int spirit, Vector2 bottom, int p)
    {
        if (Board == null || spirit >= Board.HeadStart || Board.Turns >= Board.HeadStart && looseTime < 0f) return;
        if (wallToken == null) wallToken = MakeToken(false);
        if (spentToken == null) spentToken = MakeToken(true);
        bool spent = spirit < Board.Turns;
        bool charging = !spent && spirit == Board.Turns && Charge > 0f;
        float size = wallToken.width * p;
        var rect = new Rect(Mathf.Round(bottom.x - size * 0.5f), Mathf.Round(bottom.y - size), size, size);
        Color previous = GUI.color;
        float pulse = charging ? 0.6f + 0.4f * Mathf.Sin(Time.realtimeSinceStartup * 18f) : 1f;
        GUI.color = new Color(1f, 1f, 1f, spent ? 0.7f : pulse);
        GUI.DrawTexture(rect, spent ? spentToken : wallToken);
        GUI.color = previous;
    }

    // Beside the spirits: how many free walls are left while they hold him.
    private void DrawHoldLabel(float x, float middle, int p)
    {
        if (Board == null || FreeStrikes <= 0) return;
        string count = FreeStrikes + (FreeStrikes == 1 ? " FREE WALL" : " FREE WALLS");
        Color spirit = MouseTrapWalls.SpiritLight;
        PixelFont.Draw(new Vector2(Mathf.Round(x), Mathf.Round(middle - PixelFont.CapHeight * p * 1.6f)), "THE SPIRITS HOLD HIM", p,
            new Color(1f, 1f, 1f, 0.85f), new Color(0f, 0f, 0f, 0.9f));
        PixelFont.Draw(new Vector2(Mathf.Round(x), Mathf.Round(middle + PixelFont.CapHeight * p * 0.2f)), count, p * 2,
            new Color(spirit.r, spirit.g, spirit.b, 1f), new Color(0f, 0f, 0f, 0.9f));
    }

    // The card as the game starts: the spirits hold him for the first walls; then, once they let
    // go, HE RUNS for a moment.
    private void DrawIntro(int p)
    {
        float alpha = IntroAlpha;
        if (alpha > 0f)
        {
            int n = Board.HeadStart;
            string grant = "THEY LET YOU RAISE " + n + (n == 1 ? " WALL" : " WALLS") + " OF LIGHT BEFORE HE RUNS";
            const string Then = "THEN SHUT HIM IN BEFORE HE REACHES THE SHORE";
            float width = Mathf.Max(PixelFont.Measure(IntroTitle) * p * 2f, PixelFont.Measure(grant) * p, PixelFont.Measure(Then) * p) + p * 20f;
            if (wallToken == null) wallToken = MakeToken(false);
            float token = wallToken.width * p;
            float height = PixelFont.CapHeight * p * 2f + token + PixelFont.CapHeight * p * 2f + p * 30f;
            // Up top, unless he stands in the top half of the picture: then down below, clear of him.
            bool low = view != null && mouse != null && view.WorldToViewportPoint(mouse.transform.position).y > 0.5f;
            float top = low ? Screen.height * 0.86f - height : Screen.height * 0.12f;
            var card = new Rect(Mathf.Round((Screen.width - width) * 0.5f), Mathf.Round(top), Mathf.Round(width), Mathf.Round(height));
            Color previous = GUI.color;
            GUI.color = new Color(Gold.r, Gold.g, Gold.b, alpha);
            GUI.DrawTexture(card, Texture2D.whiteTexture);
            GUI.color = new Color(0.06f, 0.07f, 0.12f, alpha * 0.92f);
            GUI.DrawTexture(new Rect(card.x + p, card.y + p, card.width - 2 * p, card.height - 2 * p), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            float y = card.y + p * 7f;
            Centred(y, IntroTitle, p * 2, new Color(Gold.r, Gold.g, Gold.b, alpha));
            y += PixelFont.CapHeight * p * 2f + p * 6f;
            // One wall each.
            float row = n * token + (n - 1) * p * 4f;
            for (int i = 0; i < n; i++)
                GUI.DrawTexture(new Rect(Mathf.Round((Screen.width - row) * 0.5f + i * (token + p * 4f)), y, token, token), wallToken);
            GUI.color = previous;
            y += token + p * 6f;
            Color spirit = MouseTrapWalls.SpiritLight;
            Centred(y, grant, p, new Color(spirit.r, spirit.g, spirit.b, alpha));
            y += PixelFont.CapHeight * p + p * 5f;
            Centred(y, Then, p, new Color(1f, 1f, 1f, alpha * 0.8f));
        }
        if (looseTime >= 0f && CurrentPhase != Phase.Lost && CurrentPhase != Phase.Retrying)
        {
            float a = Mathf.Clamp01(looseTime / 0.2f) * Mathf.Clamp01((LooseTime - looseTime) / 0.6f);
            Centred(Mathf.Round(Screen.height * 0.16f), LooseText, p * 2, new Color(Loose.r, Loose.g, Loose.b, a));
        }
    }

    // A pointy-top pixel hex like the board's: lit in the spirits' light, or hollow (spent).
    private static Texture2D MakeToken(bool hollow)
    {
        string[] rows =
        {
            ".....#.....",
            "...##o##...",
            ".##ooooo##.",
            "#ooo+++ooo#",
            "#oo+++++oo#",
            "#o+++++++o#",
            "#o+++++++o#",
            "#oo+++++oo#",
            ".##o+++o##.",
            "...##o##...",
            ".....#.....",
        };
        int size = rows.Length;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = hollow ? "Spent wall token" : "Wall token",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        Color32 ink = new Color32(14, 22, 34, 255);
        Color32 rim = hollow ? new Color32(110, 120, 135, 255) : new Color32(150, 230, 255, 255);
        Color32 core = hollow ? new Color32(30, 36, 48, 160) : new Color32(235, 252, 255, 255);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                char c = rows[size - 1 - y][x];
                pixels[y * size + x] = c == '#' ? ink : c == 'o' ? rim : c == '+' ? core : new Color32(0, 0, 0, 0);
            }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    // A pixel-art glow: three hard rings, brightest in the middle.
    private static Texture2D MakeHalo()
    {
        const int Size = 16;
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            name = "Spirit halo",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[Size * Size];
        var middle = new Vector2(Size * 0.5f, Size * 0.5f);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), middle) / (Size * 0.5f);
                byte a = (byte)(d < 0.45f ? 200 : d < 0.7f ? 120 : d < 0.95f ? 50 : 0);
                pixels[y * Size + x] = new Color32(255, 255, 255, a);
            }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    private static void Centred(float y, string text, int p, Color colour)
    {
        float x = (Screen.width - PixelFont.Measure(text) * p) * 0.5f;
        PixelFont.Draw(new Vector2(x, y), text, p, colour, new Color(0f, 0f, 0f, 0.9f * colour.a));
    }
}
