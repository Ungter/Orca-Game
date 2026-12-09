using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// The final game, played from the top of the lighthouse once the Orca statue's anagram is solved, in
// two stages: on the island, then out on the sea. The player presses E at the foot of the
// lighthouse's stair (trigger); the screen fades to black, they are carried up into the lantern
// (lookout), and the view rises high above the lighthouse's side of the island and looks steeply
// down on it like an eagle, the whole island in frame. The island splits into hexes
// (MouseTrapIsland), the houses stand as walls (their hexes glowing yellow, MouseTrapWalls), and the
// villain starts on a hex picked at random from Spawns. He runs from the first strike.
//
// Each turn the player aims the lighthouse's light at a hex with WASD (its beam swings over onto
// it, quickly but smoothly) and locks it in with Space or E: the guardians' spirits in the
// bottom-left corner (Spirits) charge up one after another, then a big pixel bolt of lightning
// (MouseTrapLightning) cracks down out of the sky onto the hex (flash, sparks, a shake of the
// view) and a low wall of light shoots up round it (MouseTrapWalls). Then the villain takes a step
// towards the shore by the shortest way (now and then a blunder off it), knocking flat any fence he
// runs through.
//
// Instead of the light, the player may call on one of the spirits (keys 1 to 4, or Q to cycle;
// each PowerUses times a stage). Each has its own power on each stage (MouseTrapMarks shows them):
// - Orca: on the island a shore patrol (a shore hex and the shore beside it are no way out for
//   PatrolTurns of his turns); on the sea a breach beside him that knocks him BreachPush hexes back.
// - Panther (the magician): on the island a magic bolt that sinks a hex into the sea, so quick he
//   gets no step; on the sea a reef that never fades.
// - Iguana (the alchemist): on the island a sticky potion over a hex and its neighbours; on the sea
//   a slick that spreads for SlickGrowTurns turns. Every step he takes into either costs him a turn.
// - Antelope: on the island foresight (the best hex to strike glows, and an arrow shows where he
//   will run from the aimed hex); on the sea his three-sided die from the twenty-one table: 1 and
//   nothing comes of it, 2 or 3 and that many walls of light go up before he moves.
// The breach, the bolt and foresight cost no turn; the others take the turn the light would.
//
// Stage one ends either way. Shut in, the strain is too much for Ollie's orb: in a short cutscene
// (Phase.OrbBreak, no input) the view closes in on him, the orb in his hand trembles harder and
// harder, cracks and bursts in a blue blast, and a small glowing shard of it is left floating by his
// empty hand; then he breaks free and dives for his boat. Reaching the shore instead, he gets away
// onto the water, EscapeLead hexes out, his orb still whole. The island's seams fade, its walls go down,
// the view pulls out over the sea (MouseTrapSea: hexes SeaHexScale times bigger, SeaRings deep all
// round the island) and the sea's outlines ripple out from the coast, the rim he runs for in red.
// On the water a wall of light fades after SeaWallTurns of his turns, and every SeaGustEvery-th
// turn the wind fills his sail and he goes two hexes (the turn before, a warning says so). Shut
// him in on the sea and he is caught: the screen fades slowly to black, the winning line shows and
// the end credits roll (EndCredits), then the title screen. Let him reach the rim and he gets
// away: the losing line shows with TRY AGAIN (E, Space, Enter or a click), which starts the sea
// again from where it began, the spirits renewed.
//
// The view can zoom in on the aimed hex and back out: the mouse wheel, or Z (in) and X (out). The
// mouse plays too: pointing at a hex aims the light there, a click strikes it, and a click on a
// spirit's head calls on that spirit.
//
// While it runs, the moonlight is turned to fall from the lighthouse, the lighthouse's turning
// beam is put out, and the aim is a six-sided shaft from the lantern whose foot lights exactly the
// aimed hex, glowing brighter as the spirits charge. The villain stands tall and leans back to the
// view so the steep view doesn't squash him, a red beacon stands over him wherever he goes, and
// when anything blocks the view of him, a cone of view opens to him (MouseTrapSightline). The board
// sits in the middle of the picture; the controls are written up top while the player plays.
//
// On the sea every wall of light carries a number: how many more of his turns it holds before it
// fades (MouseTrapBoard.TurnsLeft), red on its last. The first time the sea's stage begins Orca
// says why, in a card up top (WeakenedText: Ollie weakened them, their powers only last
// SeaWallTurns turns), for WarningTime seconds.
//
// Shut him in on the sea and he isn't done yet (NotDoneText): the sea's board grows DarkRings rings
// deeper all round (if his orb is still whole, it bursts now as it did on the island), he raises the
// orb's shard over his head, glowing blue (the screen takes on its tint), and vanishes from his cage;
// the broken orb's mana rolls out as fog over the whole sea and he hides in it somewhere
// (MouseTrapFog, MouseTrapDark). The lighthouse is a sailor's night guide (the statue's riddle): its
// own turning beam comes back on and sweeps the fog, a notch clockwise after each of his turns,
// lifting the fog where it falls. First the hunt: he lurks unseen, slinking away from the light, and
// his shard glimmers through the fog near him; the light fires flares instead of walls (anywhere,
// lighting the fog round them for good). The moment light falls on him he is found (FoundText), and
// the chase begins: his shard blazes (he is seen, and lights the hexes round him) and he makes a
// beeline for the rim, but he fears the beam and runs round it. Walls of light now go only where the
// light falls. Corner him so that every way out runs through the beam and he is caught in the light;
// shut him in and he is caught as well; let him reach the rim and TRY AGAIN starts the fog again from
// where it began.
//
// The music (MouseTrapMusic, Music) follows the game: pt1 fades in as the island splits; the strike
// that ends stage one, as it lands, turns it to pt2 on the next beat, entered late enough that its
// drop comes StageTurnHold after his result (after the orb's cutscene too, OrbBreakTime, when he is
// shut in), and the view pulls out over the sea on the drop; the
// strike that catches him in the fog crossfades it into the bar its final chord follows in, on the
// next bar line, as it lands. Nothing is cued before the strike lands, so aiming gives nothing away.
// The powers are heard too (GameSfx): a bolt charges up from the lock-in and cracks down as it lands,
// the panther's rocks crumble (the hex sinking, the reef rising), the iguana's potion tumbles through
// the air and smashes as it lands, and the orca comes in on a gust of wind.
[DefaultExecutionOrder(-40)]
public sealed class LighthouseMouseTrap : MonoBehaviour, IInteractable
{
    public const string WinText = "You solved the mystery and captured Ollie";
    public const string LoseText = "You solved the mystery, but Ollie got away...";
    public const string EscapedText = "HE ESCAPED!";
    public const string CaughtText = "TRAPPED!";
    public const float MouseSize = 4.5f;
    // Ollie stands this many times MouseSize tall, leant back from the view by VillainLean
    // degrees so the steep eagle's view doesn't squash him flat.
    public const float VillainHeight = 3.5f;
    public const float VillainLean = 30f;
    // His outline, a flat red copy of him this much bigger just behind him (so his dark suit shows
    // against the dark island).
    public const float OutlineScale = 1.2f;
    private static readonly Color OutlineRed = new Color(1f, 0.35f, 0.25f, 1f);
    private const float FadeOutTime = 0.6f;
    private const float FadeInTime = 1f;
    private const float EndFadeTime = 3.5f;
    // Gone home, its black goes over everything but the pause and debug menus, as the credits' did.
    private const int HomeDepth = -950;
    private const float TextFadeTime = 1.2f;
    private const float TextHoldTime = 4.5f;
    public const string TryAgainText = "TRY AGAIN";
    // The controls up top, for the controls chosen.
    public const string ControlsLine = "[MOUSE/WASD] AIM   [CLICK/SPACE] STRIKE   [1-4] SPIRITS   [WHEEL] ZOOM";
    // Where the villain may start, one picked at random each go: hexes of the island's board five or
    // six steps from the shore from which the search below (MouseTrapBoard.StrikesToTrap) finds
    // strikes sure to shut him in however he runs by the shortest way, the first SpawnFreeStrikes of
    // them the panther's bolts (which give him no step), so every start can be won. Searching every
    // hex at least four steps in found these (the deepest are six). The world tests search each one
    // again, so a change to the island that spoils one shows.
    public static readonly Hex[] Spawns =
    {
        new Hex(-4, 3), new Hex(-3, 3), new Hex(-3, 2), new Hex(-3, 4), new Hex(-1, 0),
        new Hex(4, -11), new Hex(3, -10), new Hex(-5, 10), new Hex(-3, 8),
    };
    public const int SpawnFreeStrikes = 2;
    // That search: at most SpawnStrikes strikes within SpawnReach hexes of him, the SpawnBreadth
    // most promising tried each turn, giving up after SpawnBudget positions.
    public const int SpawnStrikes = 8;
    public const int SpawnReach = 3;
    public const int SpawnBreadth = 10;
    public const int SpawnBudget = 8000;
    // The island's own dice (how each hex settles), fixed so it always splits the same.
    private const int IslandSeed = 12;
    // Locked in, the spirits charge this long before the lightning strikes; then the hex shakes
    // and drops for StrikeDelay before the villain moves.
    public const float ChargeTime = 0.9f;
    public const float StrikeDelay = 0.8f;
    // The panther's bolt cracks this much softer than the light's, under its crumbling rocks.
    private const float PantherCrack = 0.6f;
    private const float HopTime = 0.55f;
    public const float EscapeHopTime = 1.1f;
    private const float ResultHoldTime = 2.6f;
    // From stage one's end (he is shut in, or lands on the water) to the view pulling out over the sea,
    // besides the orb's cutscene when he is shut in. With music, pt2's drop marks the moment instead
    // (Music.ToSea is asked for it this far ahead), and the wait for it never runs past MaxDropWait
    // (after the cutscene).
    public const float StageTurnHold = 2f;
    private const float MaxDropWait = 6f;
    // Shut in on the island: TRAPPED! shows for CaughtBeat, then the orb's cutscene (Phase.OrbBreak)
    // runs OrbBreakTime: the view closes in to CloseUpDistance from his hand, the orb trembles harder
    // and harder (cracking at three points on the way) and bursts at OrbShatterAt (a blue blast of
    // BurstRadius metres, a flash over FlashTime), leaving its shard; then the rest of StageTurnHold
    // (or pt2's drop) before the view pulls out over the sea.
    public const float CaughtBeat = 1.2f;
    public const float OrbBreakTime = 3.6f;
    public const float OrbShatterAt = 2.6f;
    private const float CloseUpDistance = 34f;
    private const float BurstRadius = 2.6f;
    public const float FlashTime = 0.5f;
    // Where his hand holds the orb in his sprite (a share of the picture across and down from its top
    // left), and the orb's width there (a share of the picture's width).
    private static readonly Vector2 HandAt = new Vector2(175f / 512f, 233f / 512f);
    private const float HeldOrbWidth = 50f / 512f;
    // The shard's size (a share of MouseSize) in his hand and raised over his head in the fog.
    private const float ShardHeld = 0.32f;
    private const float ShardHigh = 1f;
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
    // Zooming in: at full zoom the camera is ZoomNear of the eagle's distance from the aimed hex,
    // looking at it from the same side. One wheel notch (or press) moves the zoom by ZoomStep,
    // a held key ZoomKeySpeed a second; the view eases there at ZoomFollow.
    public const float ZoomNear = 0.35f;
    public const float ZoomStep = 0.25f;
    private const float ZoomKeySpeed = 1.6f;
    private const float ZoomFollow = 8f;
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
    // The guardians' spirits (their four ghost heads from DialoguePortraits), bottom-left, in this order;
    // each starts to charge this share of the charge after the one before it.
    public static readonly Speaker[] Spirits = { Speaker.Orca, Speaker.Panther, Speaker.Iguana, Speaker.Antelope };
    private const float SpiritStagger = 0.2f;
    private const float SpiritFlashTime = 0.45f;
    private static readonly Color SpiritGlow = new Color(0.6f, 0.92f, 1f);
    // The spirits by number, in Spirits' order (and on keys 1 to 4), their names, and how many times
    // each can be called on each stage.
    public const int OrcaSpirit = 0, PantherSpirit = 1, IguanaSpirit = 2, AntelopeSpirit = 3;
    private static readonly string[] SpiritNames = { "ORCA", "PANTHER", "IGUANA", "ANTELOPE" };
    public static readonly int[] PowerUses = { 1, 2, 2, 1 };
    public const int PatrolTurns = 3;
    public const int PuddleRadius = 1;
    public const int SlickGrowTurns = 3;
    public const int BreachPush = 2;
    // The antelope's foresight looks for a sure trap within this many strikes, giving up after this
    // many positions (a lighter search than the starts', so it doesn't stall a frame).
    public const int ForesightStrikes = 6;
    public const int ForesightBudget = 1200;
    // Each spirit's power on the island and on the sea, and a line on what it does.
    private static readonly string[,] PowerNames =
    {
        { "SHORE PATROL", "BREACH" },
        { "MAGIC BOLT", "REEF" },
        { "STICKY POTION", "SPREADING SLICK" },
        { "FORESIGHT", "DOUBLE OR NOTHING" },
    };
    private static readonly string[,] PowerHints =
    {
        { "AIM AT THE SHORE: NO WAY OUT THERE FOR 3 TURNS", "AIM AT HIM OR BESIDE HIM: SHE KNOCKS HIM 2 HEXES BACK" },
        { "SINKS A HEX - SO QUICK HE GETS NO STEP", "RAISES A ROCK THAT NEVER FADES" },
        { "SPLASHES 7 HEXES: EVERY STEP IN COSTS HIM A TURN", "SPREADS FOR 3 TURNS: EVERY STEP IN COSTS HIM A TURN" },
        { "THE BEST HEX GLOWS, AN ARROW SHOWS HIS NEXT STEP", "ROLL HIS DIE: 1 NOTHING, 2 OR 3 FREE WALLS" },
    };
    private static readonly Color RefusedRed = new Color(1f, 0.25f, 0.18f);
    // Stage two: the sea round the island, in hexes SeaHexScale times the island's, SeaRings deep.
    public const float SeaHexScale = 2f;
    public const int SeaRings = 7;
    // On the water a wall of light lasts this many of his turns, and every SeaGustEvery-th turn the
    // wind fills his sail and he goes two hexes. Got away from the island, he starts EscapeLead
    // hexes further out to sea.
    public const int SeaWallTurns = 6;
    public const int SeaGustEvery = 3;
    public const int EscapeLead = 2;
    public static readonly string[] StageNames = { "STAGE 1: THE ISLAND", "STAGE 2: THE SEA", "STAGE 3: THE FOG" };
    public const string BrokeFreeText = "HE BREAKS FREE AND DIVES FOR HIS BOAT!";
    public const string TookToSeaText = "HE'S AWAY ON THE WATER!";
    public const string AfterHimText = "AFTER HIM!";
    public const string StuckText = "STUCK IN THE POTION!";
    public const string DratText = "DRAT!";
    public const string GustText = "THE WIND IS RISING: NEXT TURN HE SAILS 2 HEXES";
    // Stage three: the sea's board DarkRings rings deeper, walls that hold for good, the wind
    // dropped (DarkGustEvery 0: none), his line as he breaks out and Orca's before the first move.
    public const int DarkRings = 3;
    public const int DarkGustEvery = 0;
    public const string NotDoneText = "I'M NOT DONE JUST YET!";
    public const string FlareHint = "LIGHTS THE FOG ROUND IT. FIRE IT ANYWHERE";
    public const string HuntText = "FIND OLLIE: WATCH FOR THE SHARD'S GLOW";
    public const string ObjectiveText = "HE'S RUNNING! CORNER HIM IN THE BEAM OR SHUT HIM IN";
    public const string FoundText = "THERE HE IS!";
    public const string FleeText = "CURSE THAT LIGHT! YOU'LL NEVER TAKE ME!";
    public const string SnaredText = "CAUGHT IN THE LIGHT!";
    // How long his line shows once he is found, and how many of his orb's glimmers stay up.
    private const float FleeSayTime = 2.6f;
    public const int GlimmersShown = 3;
    // Into stage three: TRAPPED! holds TrappedHold, then (DarkBreak, DarkBreakTime in all) his line
    // shows for SayTime while the board's new rings ripple out (from GrowStart over GrowTime); the orb
    // rises from OrbStart over OrbRiseTime; he blinks out of his cage from BlinkStart (gone for
    // BlinkTime); the fog rolls out from FogStart over FogRollTime, swallowing him; the lighthouse's
    // beam comes on from BeamStart over BeamRiseTime and swings to its first notch.
    public const float TrappedHold = 1.4f;
    public const float DarkBreakTime = 5.6f;
    private const float SayTime = 2.6f;
    private const float GrowStart = 0.3f;
    private const float GrowTime = 2f;
    private const float OrbStart = 0.4f;
    private const float OrbRiseTime = 0.9f;
    private const float BlinkStart = 1.6f;
    private const float BlinkTime = 0.5f;
    private const float FogStart = 2.4f;
    private const float FogRollTime = 1.6f;
    private const float BeamStart = 4f;
    private const float BeamRiseTime = 0.8f;
    // How fast the lighthouse's beam swings round to its notch (degrees a second).
    private const float BeamSwing = 60f;
    // The sea's walls dim to this as the shard goes up; the screen's tint at its strongest (a deep
    // night blue); the shard's blue (its glow, its light, his vanishing flash), the hunt's line in a
    // paler, icy blue that reads over the fog; what stands over the fog draws from OverFog.
    private const float ExtinguishedAlpha = 0.3f;
    private const float TintAlpha = 0.2f;
    public static readonly Color DarkTint = new Color(0.04f, 0.12f, 0.4f);
    public static readonly Color ShardBlue = new Color(0.45f, 0.75f, 1f);
    public static readonly Color ShardIce = new Color(0.72f, 0.9f, 1f);
    private static readonly Color OllieRed = new Color(1f, 0.32f, 0.26f);
    private const int OverFog = MouseTrapFog.DrawOrder + 20;
    // Orca's warning as the sea's stage begins, how long it stays up and how fast it comes and goes.
    public static readonly string WeakenedText = "OLLIE WEAKENED US! OUR POWERS ONLY LAST FOR " + SeaWallTurns + " TURNS.";
    public const string CountdownHint = "THE NUMBER ON EACH WALL IS THE TURNS IT HAS LEFT";
    public const float WarningTime = 7f;
    private const float WarningFade = 0.4f;
    private static readonly Color CountdownRed = new Color(1f, 0.35f, 0.28f);
    // Over the sea the eagle looks down more steeply, so the far side of the band reads.
    private const float SeaPitch = 70f;
    // Between the stages: the island's seams fade over SeamFadeTime while he dives (DiveTime), the
    // sea's outlines ripple out from RevealStart over RevealTime, and play resumes at StageBreakTime.
    public const float StageBreakTime = 3.6f;
    private const float DiveTime = 1.2f;
    private const float SeamFadeTime = 1f;
    private const float RevealStart = 1f;
    private const float RevealTime = 2f;
    // The antelope's die tumbles for RollTime, then shows its face for RollShowTime.
    public const float RollTime = 0.9f;
    public const float RollShowTime = 0.8f;
    private const float NoticeTime = 1.6f;
    // His boat on the sea: this share of a sea hex long, riding Freeboard (at the model's own size)
    // out of the water as in the opening, his feet on its aft bench.
    private const float BoatLengthShare = 0.8f;
    private const float Freeboard = 0.35f;

    public enum Phase { Idle, Entering, Splitting, Aiming, Striking, MouseMoving, Caught, Escaped, StageBreak, Rolling, Ending, Home, Lost, Retrying, Credits, DarkBreak, OrbBreak }

    public enum Stage { Island, Sea, Dark }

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
    public Stage CurrentStage { get; private set; } = Stage.Island;
    // The board of the stage being played, and the two boards.
    public MouseTrapBoard Board => CurrentStage == Stage.Dark ? DarkBoard : CurrentStage == Stage.Sea ? SeaBoard : IslandBoard;
    public MouseTrapBoard IslandBoard { get; private set; }
    public MouseTrapBoard SeaBoard { get; private set; }
    public MouseTrapIsland Island { get; private set; }
    public MouseTrapSea Sea { get; private set; }
    // Stage three: its board (the sea's, DarkRings rings deeper, made as it begins), its ground, its
    // fog, where he blinked to, the lit hexes, and the walls raised in the fog (the beacons).
    public MouseTrapBoard DarkBoard { get; private set; }
    public MouseTrapSea DarkSea { get; private set; }
    public MouseTrapFog Fog => fog;
    public Hex DarkStart { get; private set; }
    public IReadOnlyCollection<Hex> Lit => litHexes;
    public IReadOnlyList<Hex> Beacons => beacons;
    public bool IsLit(Hex hex) => litHexes.Contains(hex);
    // The lighthouse's beam in the fog: its notch (MouseTrapDark), the one it began on, the hexes it
    // lights now, and how far it has come on (0 to 1).
    public int BeamNotch { get; private set; }
    public int StartNotch { get; private set; }
    public IReadOnlyCollection<Hex> Beam => beamHexes;
    public bool InBeam(Hex hex) => beamHexes.Contains(hex);
    public float BeamOn => beamOn;
    // Whether he can be seen (always, but in the fog only on a lit hex until he is found); whether he
    // has been found (the chase), and where his orb has glimmered (oldest first).
    public bool VillainSeen => VillainShown();
    public bool Spotted { get; private set; }
    public IReadOnlyList<Hex> Glimmers => glimmers;
    // The flares fired in the fog (light, no wall).
    public IReadOnlyList<Hex> Flares => flares;
    // The lighthouse's own turning beams, woken for the fog (none in a scene without them).
    public int LighthouseBeams => sceneBeams.Count;
    // Ollie's orb in his hand while it breaks (shown only then), whether it has broken, how hard it
    // trembles (0 to 1) and how many cracks run through it (0 to 3), and the break's flash (1 at the
    // burst, fading to 0 over FlashTime). His sprite now: holding the orb, plain once it broke.
    public Transform HeldOrb => heldOrb != null ? heldOrb.transform : null;
    public bool OrbBroken => orbBroken;
    public float OrbTremble => orbBroken ? 0f : Mathf.Pow(Mathf.Clamp01((BreakProgress - 0.1f) / 0.9f), 2f);
    public int OrbCracks => orbBroken ? 0 : BreakProgress >= 0.85f ? 3 : BreakProgress >= 0.65f ? 2 : BreakProgress >= 0.4f ? 1 : 0;
    public float Flash => flashTime < 0f ? 0f : Mathf.Clamp01(1f - flashTime / FlashTime);
    public Sprite VillainArt => figureArt != null ? figureArt.sprite : null;
    // How many times the orb's cutscene has begun this game (once at most: only when shut in on the island).
    public int OrbBreaks { get; private set; }
    // The orb's shard, left once it broke: by his hand, then raised over his head in the fog, its glow
    // and its light; and how far it has gone up (0 to 1).
    public Transform Shard => shard != null ? shard.transform : null;
    public Light ShardLight => shardLight;
    public float ShardRaised => orbAmount;
    // His line as the sea's trap fails to hold him, while it shows.
    public string Speech => CurrentPhase == Phase.DarkBreak && phaseTime < SayTime ? NotDoneText : null;
    // The ground of the stage being played.
    public IHexField Field => CurrentStage == Stage.Dark && DarkSea != null ? DarkSea :
        CurrentStage == Stage.Sea && Sea != null ? Sea : (IHexField)Island;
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
    // Fixes the next game's dice (where he starts each go, his blunders, ties, which way he swims
    // off: tests); otherwise each game differs.
    public int? Seed { get; set; }
    // The strikes' lightning and its bursts.
    public MouseTrapLightning Lightning => lightning;
    // The walls of light on struck hexes (and on the island the houses' yellow hexes), this stage.
    public MouseTrapWalls Walls => CurrentStage == Stage.Dark ? darkWalls : CurrentStage == Stage.Sea ? seaWalls : walls;
    // The sea's walls of light (in the dark: the old, unlit ones).
    public MouseTrapWalls SeaWalls => seaWalls;
    // The spirits' marks on this stage.
    public MouseTrapMarks Marks => CurrentStage == Stage.Dark ? darkMarks : CurrentStage == Stage.Sea ? seaMarks : islandMarks;
    // The spirit called on for the next turn (-1: the lighthouse's own light), and how many more
    // times each can be called on this stage.
    public int Selected { get; private set; } = -1;
    public int UsesLeft(int spirit) => uses != null && spirit >= 0 && spirit < uses.Length ? uses[spirit] : 0;
    // Walls of light still to place before he moves (the antelope's die), and the die's last face.
    public int FreeWalls { get; private set; }
    public int LastRoll { get; private set; }
    // The hex the antelope's foresight picked for this turn, if any.
    public Hex? Foresight { get; private set; }
    // How stage one ended (shut in, or he got away), and where he took to the sea.
    public bool CaughtOnIsland { get; private set; }
    public Hex SeaStart { get; private set; }
    public Transform Boat => boat != null ? boat.transform : null;
    // The island's walls of light and house glows, put away once the sea's stage begins.
    public bool IslandWallsShowing => walls != null && walls.Root != null && walls.Root.gameObject.activeInHierarchy;
    // A word over the game for a moment (STUCK, DRAT), while it shows.
    public string Notice => noticeTime > 0f ? notice : null;
    // How much of Orca's warning shows (0 to 1): up as the sea's stage first begins.
    public float WarningAlpha => warningTime < 0f ? 0f :
        Mathf.Clamp01(warningTime / WarningFade) * Mathf.Clamp01((WarningTime - warningTime) / WarningFade);
    // The number on a hex's wall of light on the sea: the turns it still holds, or -1 for none (no
    // wall there, a lasting reef, or the island's stage, where walls never fade).
    public int Countdown(Hex hex) =>
        CurrentStage == Stage.Sea && seaWalls != null && seaWalls.Has(hex) && Board != null ? Board.TurnsLeft(hex) : -1;
    // How far the spirits have charged for the hex just locked in (0 to 1), until it strikes.
    public float Charge => CurrentPhase == Phase.Striking && !impacted ? Mathf.Clamp01(phaseTime / ChargeTime) : 0f;
    // Retries so far this game.
    public int Retries { get; private set; }
    // How far the view is zoomed in on the aimed hex (0: the whole board, 1: all the way), and
    // where it is heading.
    public float ZoomLevel => zoom;
    public float ZoomTarget => zoomTarget;
    // The music (MouseTrapMusic), made when the game begins in play mode unless one is given
    // (tests), and let go when it is left.
    public IMouseTrapMusic Music { get; set; }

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
    // The dice for where he starts each go.
    private System.Random spawnDice;
    private float zoom, zoomTarget;
    // The eagle's view without its shake, and the shake's clock.
    private Quaternion steadyView = Quaternion.identity;
    private float shakeClock;

    // The game's own objects.
    private MouseTrapLightning lightning;
    private MouseTrapWalls walls;
    private MouseTrapWalls seaWalls;
    private MouseTrapMarks islandMarks, seaMarks, darkMarks;
    // Stage three: the walls raised in the dark, the fog, the lit hexes and what changes them, the
    // game's seed (for the dark board's dice), the orb, and Orca's line before the first move.
    private MouseTrapWalls darkWalls;
    private MouseTrapFog fog;
    private HashSet<Hex> litHexes = new HashSet<Hex>();
    private readonly List<Hex> beacons = new List<Hex>();
    private int litVersion;
    private int gameSeed;
    // The orb's shard (its own pixel art in a soft halo, blue sparks round it, a light) and how far it
    // has risen over his head in the fog.
    private GameObject shard;
    private Light shardLight;
    private SpriteRenderer shardHalo;
    private Material shardMaterial, shardHaloMaterial;
    private Texture2D shardTexture, shardHaloTexture;
    private Sprite shardSprite, shardHaloSprite;
    private float orbAmount;
    // His sprite, and the orb in his hand for its breaking: OrbMagic's frames laid over the orb drawn
    // in his sprite (at handLocal in the sprite's own space, handSize across), the cracks over that
    // (three textures, each with more of them), blue sparks round it. Whether it has broken, the
    // break's flash clock (-1: none) and the bursts it threw (gone with the game).
    private SpriteRenderer figureArt;
    private Vector3 handLocal = new Vector3(-0.3f, 0.1f, -0.55f);
    private float handSize = 0.25f;
    private GameObject heldOrb;
    private SpriteRenderer heldOrbArt, heldOrbCracks;
    private ParticleSystem heldOrbGlow, shardGlow;
    private Material heldOrbMaterial, crackMaterial;
    private Texture2D[] crackTextures = new Texture2D[0];
    private Sprite[] crackSprites = new Sprite[0];
    private bool orbBroken;
    private float flashTime = -1f;
    private readonly List<GameObject> bursts = new List<GameObject>();
    // The beam in the fog: the hexes it lights, how far on it is, the bearing it is drawn at now and
    // a hex it has swung onto to catch him; the lighthouse's own beams (their pivots, their own turn
    // and the bearing they point along then), woken once; whether he was seen as his hop began and
    // the course he held when last seen; the blink's flash.
    private HashSet<Hex> beamHexes = new HashSet<Hex>();
    private float beamOn;
    private float beamBearing;
    private Hex? beamFocus;
    private readonly List<(Transform pivot, Quaternion rest, float bearing)> sceneBeams = new List<(Transform, Quaternion, float)>();
    private bool beamsAwake;
    private bool seenAtHop = true;
    // The hunt's dice (where the orb takes him, where it glimmers), his glimmers, the flares fired,
    // and how long ago he was found (for his line).
    private System.Random darkDice;
    private readonly List<Hex> glimmers = new List<Hex>();
    private readonly List<Hex> flares = new List<Hex>();
    private float foundTime = -1f;
    private Renderer[] villainRenderers = new Renderer[0];
    private bool blinked;
    // Uses left of each spirit this stage (set whenever a stage starts, never lazily).
    private int[] uses;
    // The power being cast (-1: the light), the antelope's die and its faces' art.
    private int casting = -1;
    private System.Random powerDice;
    private Texture2D[] dieFaces;
    // What the marks last showed for the aim, so they are only redrawn when it changes.
    private (int power, Hex aim, Stage stage, Hex mouse, Hex? foresight, int free, int lit) shownFor;
    private bool marksShown;
    private string notice;
    private float noticeTime;
    // The island's seams' own colour (faded out between the stages), and whether the island has been put away.
    private Color seamColour = Color.white;
    private bool islandPutAway;
    // Where he was as stage one ended, the way his boat points, and the boat with its bench (in
    // its own space) and how high that stands above the sea.
    private Vector3 breakFrom;
    private Vector3 heading = Vector3.forward;
    private GameObject boat;
    private Vector3 boatBench;
    private float deckLift = 1f;
    // Orca's warning: its clock (-1 while it isn't showing), and whether it has been given this game.
    private float warningTime = -1f;
    private bool warned;
    private Texture2D halo;
    private GameObject mouse;
    // His own scale (the placeholder cube is MouseSize wide), shrunk as he blinks.
    private Vector3 mouseScale = Vector3.one;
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
    // His hop as points, each leg HopTime (two legs in a gust, or the way an orca knocks him); when
    // he gets away the last leg is the long leap out onto the water.
    private readonly List<Vector3> hopPath = new List<Vector3>();
    private bool leap;
    private Quaternion mouseTurn = Quaternion.identity;
    private Vector3 rollAxis;
    // How long the result of a turn that shut him in is held (on the island, until pt2's drop).
    private float resultHold = ResultHoldTime;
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
        if (active == this && Cinematic)
        {
            // The orb's cutscene can't be skipped: every key and click is ignored until it is over.
            Tick(Time.deltaTime);
            return;
        }
        if (active == this)
        {
            bool strike = keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame);
            // TRY AGAIN also takes Enter or a click.
            if (CurrentPhase == Phase.Lost)
                strike |= keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) ||
                          ControlSettings.Mouse != null && ControlSettings.Mouse.leftButton.wasPressedThisFrame;
            if (keyboard != null)
            {
                // 1 to 4 call on a spirit (again: back to the light); Q goes round them.
                for (int i = 0; i < Spirits.Length; i++)
                    if (keyboard[Key.Digit1 + i].wasPressedThisFrame || keyboard[Key.Numpad1 + i].wasPressedThisFrame) Select(Selected == i ? -1 : i);
                if (keyboard.qKey.wasPressedThisFrame) CycleSpirit();
                // Z zooms in, X out (and + / -).
                bool zoomIn = keyboard.zKey.isPressed || keyboard.equalsKey.isPressed || keyboard.numpadPlusKey.isPressed;
                bool zoomOut = keyboard.xKey.isPressed || keyboard.minusKey.isPressed || keyboard.numpadMinusKey.isPressed;
                if (zoomIn != zoomOut) ZoomBy((zoomIn ? 1f : -1f) * ZoomKeySpeed * Time.unscaledDeltaTime);
            }
            UnityEngine.InputSystem.Mouse pointer = ControlSettings.Mouse;
            if (pointer != null && CurrentPhase != Phase.Lost)
                strike |= HandlePointer(pointer.position.ReadValue(), pointer.delta.ReadValue().sqrMagnitude > 0f,
                    pointer.leftButton.wasPressedThisFrame, pointer.scroll.ReadValue().y);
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
        CurrentStage = Stage.Island;
        phaseTime = 0f;
        fade = 0f;
        textFade = 0f;
        textHold = 0f;
        prompt = 0f;
        escaped = false;
        message = null;
        Ending = null;
        Retries = 0;
        zoom = zoomTarget = 0f;
        warned = false;
        warningTime = -1f;
        CaughtOnIsland = false;
        islandPutAway = false;
        orbAmount = 0f;
        orbBroken = false;
        flashTime = -1f;
        OrbBreaks = 0;
        RefillPowers();
        if (Music == null && Application.isPlaying) Music = MouseTrapMusic.Create(gameObject.scene);
        return true;
    }

    // Every spirit ready again, nothing chosen, no free walls or foresight left over: a new stage
    // or another go.
    private void RefillPowers()
    {
        uses = (int[])PowerUses.Clone();
        Selected = -1;
        FreeWalls = 0;
        Foresight = null;
        casting = -1;
        notice = null;
        noticeTime = 0f;
        marksShown = false;
    }

    // Calls on a spirit for the next turn (-1: back to the light); false while it can't be (spent,
    // or free walls still to place).
    public bool Select(int spirit)
    {
        if (spirit < 0)
        {
            Selected = -1;
            return true;
        }
        if (spirit >= Spirits.Length || UsesLeft(spirit) <= 0 || FreeWalls > 0) return false;
        Selected = spirit;
        return true;
    }

    // On to the next spirit that can be called on, round through the light.
    private void CycleSpirit()
    {
        for (int step = 1; step <= Spirits.Length + 1; step++)
            if (Select((Selected + 1 + step) % (Spirits.Length + 1) - 1)) return;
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
        noticeTime = Mathf.Max(0f, noticeTime - deltaTime);
        switch (CurrentPhase)
        {
            case Phase.Entering:
                fade = Mathf.MoveTowards(fade, 1f, deltaTime / FadeOutTime);
                if (fade >= 1f)
                {
                    if (!Setup()) { Abort(); return; }
                    Music?.Play();
                    Island.BeginSplit();
                    Enter(Phase.Splitting);
                }
                break;
            case Phase.Splitting:
                fade = Mathf.MoveTowards(fade, 0f, deltaTime / FadeInTime);
                if (fade <= 0f && !Island.IsSplitting) Enter(Phase.Aiming);
                break;
            case Phase.Aiming:
                if (move == Vector2Int.zero && queuedMove != Vector2Int.zero) move = queuedMove;
                queuedMove = Vector2Int.zero;
                if (move != Vector2Int.zero) MoveAim(move);
                if (strike) TryStrike();
                break;
            case Phase.Striking:
                if (move != Vector2Int.zero) queuedMove = move;
                // The spirits charge and the power lands; then, unless it cost no turn, he takes his.
                if (!impacted && phaseTime >= ChargeTime) Impact();
                if (impacted && CurrentPhase == Phase.Striking && phaseTime - impactTime >= StrikeDelay) Resolve();
                break;
            case Phase.Rolling:
                if (move != Vector2Int.zero) queuedMove = move;
                if (phaseTime >= RollTime + RollShowTime) AfterRoll();
                break;
            case Phase.MouseMoving:
                if (move != Vector2Int.zero) queuedMove = move;
                if (phaseTime >= HopDuration)
                {
                    mouseTurn = Quaternion.AngleAxis(90f, rollAxis) * mouseTurn;
                    // Landed in the beam (or knocked into it): caught. Otherwise in the dark the light
                    // comes with him.
                    if (Board.State == MouseTrapBoard.Outcome.Trapped)
                    {
                        CaughtInTheLight();
                        break;
                    }
                    if (CurrentStage == Stage.Dark) RefreshLight();
                    Enter(Phase.Aiming);
                }
                break;
            case Phase.Caught:
                // Shut in on the island: TRAPPED! for a beat, then his orb breaks.
                if (StageOneEnding) { if (phaseTime >= CaughtBeat) BeginOrbBreak(); }
                else if (StageTwoEnding) { if (phaseTime >= TrappedHold) BeginDarkBreak(); }
                else if (phaseTime >= ResultHoldTime) BeginEnding();
                break;
            case Phase.OrbBreak:
                // The orb bursts on its moment; once the cutscene is over, the rest of the hold (or
                // the wait for pt2's drop) and then the view pulls out over the sea.
                if (!orbBroken && phaseTime >= OrbShatterAt) BreakOrb();
                if (phaseTime >= OrbBreakTime && !HoldingStageOne(CaughtBeat + phaseTime, OrbBreakTime)) BeginStageBreak(true);
                break;
            case Phase.Escaped:
                if (StageOneEnding) { if (!HoldingStageOne(phaseTime, HopDuration)) BeginStageBreak(false); }
                else if (phaseTime >= HopDuration + ResultHoldTime) BeginLost();
                break;
            case Phase.StageBreak:
                TickStageBreak();
                break;
            case Phase.DarkBreak:
                TickDarkBreak();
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
        if (Island == null) return;
        Island.Tick(deltaTime);
        lightning?.Tick(deltaTime);
        walls?.Tick(deltaTime);
        seaWalls?.Tick(deltaTime);
        darkWalls?.Tick(deltaTime);
        islandMarks?.Tick(deltaTime);
        seaMarks?.Tick(deltaTime);
        darkMarks?.Tick(deltaTime);
        fog?.Tick(deltaTime);
        if (foundTime >= 0f) foundTime += deltaTime;
        if (flashTime >= 0f)
        {
            flashTime += deltaTime;
            if (flashTime >= FlashTime) flashTime = -1f;
        }
        UpdateMarks();
        PoseMouse();
        if (warningTime >= 0f)
        {
            warningTime += deltaTime;
            if (warningTime >= WarningTime) warningTime = -1f;
        }
        AimCamera(deltaTime);
        UpdateLights(deltaTime);
        bool watching = CurrentPhase == Phase.Aiming || CurrentPhase == Phase.Striking || CurrentPhase == Phase.MouseMoving ||
            CurrentPhase == Phase.Rolling || CurrentPhase == Phase.Caught || CurrentPhase == Phase.Escaped ||
            CurrentPhase == Phase.Splitting || CurrentPhase == Phase.StageBreak || CurrentPhase == Phase.DarkBreak ||
            CurrentPhase == Phase.OrbBreak;
        if (Sightline != null)
        {
            if (watching && mouse != null && VillainShown()) Sightline.Update(mouse.transform.position, MouseSize, deltaTime);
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
        Vector3 here = Field.Top(Aim);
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
            Vector3 there = Field.Top(next);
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

    // Zooms in (positive) or out by amount, between the whole board and ZoomNear.
    public void ZoomBy(float amount) => zoomTarget = Mathf.Clamp01(zoomTarget + amount);

    // The mouse at a screen point (pixels from the bottom-left): the wheel (scroll, notches up for
    // in) zooms; a click on a spirit's head calls on it (again: back to the light); while aiming,
    // pointing at a hex of the board aims there (only when the mouse moves, so a parked cursor
    // never fights WASD) and a click strikes it. True when that click should strike.
    public bool HandlePointer(Vector2 screen, bool moved, bool clicked, float scroll)
    {
        if (active != this || Cinematic) return false;
        if (scroll != 0f) ZoomBy(Mathf.Sign(scroll) * ZoomStep);
        if (clicked)
        {
            int spirit = SpiritAt(new Vector2(screen.x, Screen.height - screen.y));
            if (spirit >= 0)
            {
                Select(Selected == spirit ? -1 : spirit);
                return false;
            }
        }
        if (CurrentPhase != Phase.Aiming || !(moved || clicked) || !HexAt(screen, out Hex hex)) return false;
        if (hex != Aim) AimAt(hex);
        return clicked;
    }

    // The board's hex under a screen point (pixels from the bottom-left), on the ground where the
    // ray from the camera meets it.
    public bool HexAt(Vector2 screen, out Hex hex)
    {
        hex = default;
        IHexField field = Field;
        if (view == null || field == null || Board == null) return false;
        Ray ray = view.ScreenPointToRay(screen);
        if (ray.direction.y > -1e-3f) return false;
        // First on the board's middle height, then again on the height of the hex that found.
        float height = field.BoardBounds.center.y;
        for (int pass = 0; pass < 2; pass++)
        {
            float t = (height - ray.origin.y) / ray.direction.y;
            Vector3 at = ray.origin + ray.direction * t;
            hex = field.Grid.At(at.x, at.z);
            if (!Board.Contains(hex)) return false;
            height = field.Top(hex).y;
        }
        return true;
    }

    // The spirit whose head (with its key and pips) is at a GUI point (top-left origin), or -1;
    // laid out as DrawSpirits draws them.
    public int SpiritAt(Vector2 gui)
    {
        for (int i = 0; i < Spirits.Length; i++)
            if (SpiritRect(i).Contains(gui)) return i;
        return -1;
    }

    // Where a spirit's head, its key over it and its pips under it are drawn (GUI, top-left origin).
    public static Rect SpiritRect(int spirit)
    {
        int p = Mathf.Max(1, Mathf.RoundToInt(3f * InteractPrompt.UIScale()));
        float edge = 14f * InteractPrompt.UIScale();
        float size = 22f * p, gap = 9f * p;
        float rowY = Screen.height - edge - size - 7f * p;
        return new Rect(edge + spirit * (size + gap), rowY - (PixelFont.CapHeight + 9) * p, size, size + (PixelFont.CapHeight + 14) * p);
    }

    // Puts the aim straight on a hex of the board (tests).
    public bool AimAt(Hex hex)
    {
        if (Board == null || !Board.Contains(hex)) return false;
        Aim = hex;
        hasLine = false;
        return true;
    }

    // Locks the aimed hex in for the power called on (the light without one): false where it can't
    // go, and the light flushes red. The rules take it at once; the world shows it as the spirits'
    // charge lands (Impact).
    public bool TryStrike()
    {
        if (CurrentPhase != Phase.Aiming || Board == null) return false;
        int power = FreeWalls > 0 ? -1 : Selected;
        if (!CanCast(power, Aim))
        {
            refused = 0.4f;
            return false;
        }
        bool sea = CurrentStage != Stage.Island;
        switch (power)
        {
            // In the hunt the light fires a flare: light, no wall.
            case -1: if (!Hunting) Board.Strike(Aim); break;
            case PantherSpirit: Board.Strike(Aim, true); break;
            case IguanaSpirit:
                if (sea) Board.Spill(Aim, SlickGrowTurns);
                else Board.Splash(Aim, PuddleRadius);
                break;
            case OrcaSpirit:
                if (!sea) Board.Guard(Aim, PatrolTurns);
                break;
        }
        if (power >= 0) uses[power]--;
        casting = power;
        Selected = -1;
        struck = Aim;
        impacted = false;
        impactTime = 0f;
        Enter(Phase.Striking);
        // A bolt (the light's, the panther's) is heard charging up until it lands.
        if (power == -1 || power == PantherSpirit) GameSfx.Play(GameSfx.Cue.LightningCharge, 1f, 0f, true);
        return true;
    }

    // A strike that ends a stage cues the music as it lands (never on the click, so aiming at the
    // winning hex gives nothing away): stage one's (shut in, or let get away) sends it on to pt2,
    // whose drop then meets the view pulling out over the sea; the trap that catches him for good
    // brings the final chord in with the lightning. Only powers that give him his turn now can end
    // it (the antelope's die on the sea, rolled later, is left to MouseTurn).
    private void CueMusic(int power)
    {
        if (Music == null) return;
        bool sea = CurrentStage != Stage.Island;
        bool turn = power == -1 ? FreeWalls <= 1 : power == IguanaSpirit || (power == PantherSpirit && sea) || (power == OrcaSpirit && !sea);
        if (!turn) return;
        MouseTrapBoard.Outcome next = Board.NextTurn();
        // Got away, after his leap; shut in, after the orb's cutscene.
        if (!sea && SeaBoard != null && next != MouseTrapBoard.Outcome.Playing)
            Music.ToSea(StrikeDelay + (next == MouseTrapBoard.Outcome.Escaped ? EscapeHopTime : OrbBreakTime) + StageTurnHold);
        // Shut in on the sea he isn't done yet: the music plays on into the fog.
        else if (next == MouseTrapBoard.Outcome.Trapped && !StageTwoEnding) Music.ToEnding(0f);
    }

    // Stage one is ending and stage two follows (otherwise the old single-stage ending is kept).
    private bool StageOneEnding => CurrentStage == Stage.Island && SeaBoard != null;

    // Stage two is ending and stage three follows (a sea to grow; otherwise the sea's trap wins).
    private bool StageTwoEnding => CurrentStage == Stage.Sea && SeaBoard != null && Sea != null;

    // Stage one's result holds StageTurnHold after what comes first (his leap when he got away, the
    // orb's cutscene when he was shut in), elapsed counting from the result; with the music on its
    // way to pt2's drop, until the drop is heard instead (at most MaxDropWait after that).
    private bool HoldingStageOne(float elapsed, float after)
    {
        float toDrop = Music != null ? Music.SecondsToDrop : float.NaN;
        if (float.IsNaN(toDrop)) return elapsed < after + StageTurnHold;
        return toDrop > 0f && elapsed < after + MaxDropWait;
    }

    // The orb's cutscene is playing (no input).
    private bool Cinematic => CurrentPhase == Phase.OrbBreak;

    // How far the orb in his hand is along to its breaking (0 to 1): over the cutscene up to
    // OrbShatterAt, or (when he got away from the island with it whole) up to OrbStart as the fog's
    // break begins.
    private float BreakProgress =>
        CurrentPhase == Phase.OrbBreak ? Mathf.Clamp01(phaseTime / OrbShatterAt) :
        CurrentPhase == Phase.DarkBreak && !orbBroken ? Mathf.Clamp01(phaseTime / OrbStart) : 0f;

    // Whether the power (-1: the light) can go at the hex now: the light and the bolt (or reef) on
    // an open hex that isn't his; the potion anywhere on the board but a wall; the orca's patrol on
    // the shore, her breach at him or beside him; the antelope anywhere.
    public bool CanCast(int power, Hex hex)
    {
        MouseTrapBoard board = Board;
        if (board == null || board.State != MouseTrapBoard.Outcome.Playing) return false;
        if (power >= 0 && (UsesLeft(power) <= 0 || FreeWalls > 0)) return false;
        bool sea = CurrentStage != Stage.Island;
        // In the hunt a flare goes anywhere on the board but a wall (or another flare), and the orca
        // can't breach at what can't be seen.
        if (Hunting && power == -1) return board.Contains(hex) && !board.IsWall(hex) && !board.IsSunk(hex) && !flares.Contains(hex);
        if (Hunting && power == OrcaSpirit) return false;
        // In the fog what goes on a hex goes only on a lit one.
        if (CurrentStage == Stage.Dark && (power == -1 || power == PantherSpirit || power == IguanaSpirit) && !litHexes.Contains(hex)) return false;
        switch (power)
        {
            case -1:
            case PantherSpirit: return board.CanStrike(hex);
            case IguanaSpirit: return board.Contains(hex) && !board.IsWall(hex);
            case OrcaSpirit: return sea ? Hex.Distance(hex, board.Mouse) <= 1 : board.IsShore(hex) && !board.IsWall(hex);
            case AntelopeSpirit: return true;
            default: return false;
        }
    }

    // Charged: the lightning strikes the hex, and a wall of light shoots up round it.
    // Charged: the power lands. The light's bolt raises a wall of light; the panther's blue bolt sinks
    // the hex (on the sea, a reef rises); the iguana's potion flies from the lantern; the orca patrols
    // the shore or breaches beside him, knocking him back; the antelope shows the way or rolls.
    private void Impact()
    {
        impacted = true;
        impactTime = phaseTime;
        bool sea = CurrentStage != Stage.Island;
        float radius = Field.Grid.Radius;
        switch (casting)
        {
            case -1:
                lightning?.Strike(Field.Top(struck), radius);
                GameSfx.Play(GameSfx.Cue.LightningStrike, 1f, 0.04f);
                if (Hunting)
                {
                    // A flare: it hangs over the hex and lights the fog round it for good.
                    flares.Add(struck);
                    Marks?.AddFlare(struck);
                    RefreshLight();
                    break;
                }
                Walls?.Raise(struck);
                // In the fog a wall of light is a beacon: its neighbours light up at once.
                if (CurrentStage == Stage.Dark)
                {
                    beacons.Add(struck);
                    RefreshLight();
                }
                break;
            case PantherSpirit:
                lightning?.Strike(Field.Top(struck), radius, MouseTrapMarks.PantherBlue);
                GameSfx.Play(GameSfx.Cue.LightningStrike, PantherCrack, 0.04f);
                // The rocks crumble on every stage: the hex sinking, or the reef rising.
                if (sea || Island.CanSink(struck)) GameSfx.Play(GameSfx.Cue.RockCrumble, 1f, 0.06f);
                if (sea) Marks?.AddReef(struck);
                else if (Island.CanSink(struck)) Island.Sink(struck);
                else walls?.Raise(struck);
                break;
            case IguanaSpirit:
                Marks?.Throw(LanternPosition, struck, StrikeDelay);
                GameSfx.Play(GameSfx.Cue.PotionThrow, 1f, 0.03f);
                break;
            case OrcaSpirit:
                GameSfx.Play(GameSfx.Cue.OrcaWind, 1f, 0.05f);
                if (!sea)
                {
                    Marks?.SetGuarded(Board.Guarded);
                    break;
                }
                Marks?.Breach(struck);
                Hex from = Board.Mouse;
                if (Board.Push(BreachPush) > 0)
                {
                    hopPath.Clear();
                    leap = false;
                    hopPath.Add(MouseRest(from));
                    foreach (Hex hex in Board.Pushed) hopPath.Add(MouseRest(hex));
                    Roll(hopPath[hopPath.Count - 1] - hopPath[hopPath.Count - 2]);
                    Enter(Phase.MouseMoving);
                }
                break;
            case AntelopeSpirit:
                if (sea)
                {
                    LastRoll = powerDice.Next(1, 4);
                    Enter(Phase.Rolling);
                    break;
                }
                Board.SuggestStrike(out Hex best, ForesightStrikes, SpawnReach, SpawnBreadth, ForesightBudget);
                Board.Foresee();
                Foresight = best;
                break;
        }
        // The music turns as the strike lands (and after it has shown what it did, in the fog).
        CueMusic(casting);
    }

    // After the power has landed, he takes his turn, unless it cost none (the bolt on the island,
    // the breach, foresight) or free walls are still to place.
    private void Resolve()
    {
        bool sea = CurrentStage != Stage.Island;
        switch (casting)
        {
            case -1:
                if (FreeWalls > 0 && --FreeWalls > 0) Enter(Phase.Aiming);
                else MouseTurn();
                break;
            case PantherSpirit:
                if (sea) MouseTurn();
                else Enter(Phase.Aiming);
                break;
            case IguanaSpirit:
                // The potion lands now (it flew for StrikeDelay) and breaks.
                GameSfx.Play(GameSfx.Cue.PotionBreak, 1f, 0.05f);
                Marks?.SetSticky(Board.Sticky);
                MouseTurn();
                break;
            case OrcaSpirit:
                if (sea) Enter(Phase.Aiming);
                else MouseTurn();
                break;
            default:
                Enter(Phase.Aiming);
                break;
        }
    }

    // The antelope's die has shown its face: on a 1 he simply goes on; on a 2 or a 3 that many walls
    // of light go up before he moves.
    private void AfterRoll()
    {
        if (LastRoll <= 1)
        {
            ShowNotice(DratText);
            MouseTurn();
            return;
        }
        FreeWalls = LastRoll;
        Enter(Phase.Aiming);
    }

    private void ShowNotice(string text)
    {
        notice = text;
        noticeTime = NoticeTime;
    }

    private void MouseTurn()
    {
        seenAtHop = VillainShown();
        // Hidden in the fog he slinks away from the light; found, he runs by the board's rules.
        bool lurking = Hunting;
        MouseTrapBoard.Step step = lurking
            ? Board.SneakTo(MouseTrapDark.Lurk(Board, litHexes, MouseTrapDark.Beam(Board, DarkSea.Grid, Lantern, MouseTrapDark.NextNotch(BeamNotch))))
            : Board.MouseTurn();
        AfterHisTurn();
        if (lurking && Hunting) AddGlimmer();
        hopPath.Clear();
        leap = false;
        switch (step.Kind)
        {
            case MouseTrapBoard.StepKind.Moved:
                hopPath.Add(MouseRest(step.Start));
                if (step.Gusted) hopPath.Add(MouseRest(step.Via));
                hopPath.Add(MouseRest(step.To));
                AfterHop();
                Enter(Phase.MouseMoving);
                break;
            case MouseTrapBoard.StepKind.Escaped:
                hopPath.Add(MouseRest(step.Start));
                if (step.Gusted) hopPath.Add(MouseRest(step.Via));
                hopPath.Add(Beyond(step));
                leap = true;
                AfterHop();
                escaped = true;
                message = EscapedText;
                if (StageOneEnding) Music?.ToSea(HopDuration + StageTurnHold);
                Enter(Phase.Escaped);
                break;
            case MouseTrapBoard.StepKind.Snared:
                // Every way out runs through the beam: it swings onto him where he stands.
                CaughtInTheLight();
                break;
            case MouseTrapBoard.StepKind.Stuck:
                if (VillainShown()) ShowNotice(StuckText);
                Enter(Phase.Aiming);
                break;
            case MouseTrapBoard.StepKind.Waited:
                Enter(Phase.Aiming);
                break;
            default:
                message = CaughtText;
                // (A fallback: pt2 was cued as the strike landed. Shut in on the island, the orb's
                // cutscene comes before the hold.)
                if (StageOneEnding) Music?.ToSea(StageTurnHold + OrbBreakTime);
                else if (!StageTwoEnding) Music?.ToEnding(0f);
                Enter(Phase.Caught);
                resultHold = StageTwoEnding ? TrappedHold : StageOneEnding ? CaughtBeat : ResultHoldTime;
                break;
        }
    }

    // Cornered in the lighthouse's beam (or knocked into it): the beam swings onto him and he is
    // caught, as when shut in.
    private void CaughtInTheLight()
    {
        message = SnaredText;
        beamFocus = Board.Mouse;
        // The fog lifts round him as the beam finds him.
        if (CurrentStage == Stage.Dark && fog != null)
        {
            var shine = new HashSet<Hex>(litHexes) { Board.Mouse };
            for (int d = 0; d < 6; d++) shine.Add(Board.Mouse.Neighbour(d));
            fog.SetLit(shine);
        }
        Music?.ToEnding(0f);
        resultHold = ResultHoldTime;
        Enter(Phase.Caught);
    }

    // Whatever his turn changed: walls of light fading on the water, the slick spreading, the patrol
    // leaving, the foresight spent.
    private void AfterHisTurn()
    {
        // In the fog the lighthouse's beam turns a notch while he runs.
        if (CurrentStage == Stage.Dark && Board.State == MouseTrapBoard.Outcome.Playing) TurnBeam(MouseTrapDark.NextNotch(BeamNotch));
        foreach (Hex hex in Board.Faded) Walls?.Lower(hex);
        MouseTrapMarks marks = Marks;
        marks?.SetSticky(Board.Sticky);
        marks?.SetGuarded(Board.Guarded);
        marks?.ShowForesight(null, null, null);
        Foresight = null;
        marksShown = false;
    }

    // The fences he runs through fall (on the island), and his boat turns the way he goes.
    private void AfterHop()
    {
        if (CurrentStage == Stage.Island)
            for (int i = 1; i < hopPath.Count; i++) Island.KnockDown(hopPath[i - 1], hopPath[i]);
        Vector3 last = hopPath[hopPath.Count - 1] - hopPath[hopPath.Count - 2];
        Roll(last);
        last.y = 0f;
        if (last.sqrMagnitude > 0.01f) heading = last.normalized;
    }

    // Where he lands getting away: out on the water off the island's shore, or past the sea's rim.
    private Vector3 Beyond(MouseTrapBoard.Step step)
    {
        if (CurrentStage == Stage.Island) return Island.WaterBeyond(step.From, step.Direction) + Vector3.up * (MouseSize * 0.2f);
        Vector2 c = Field.Grid.Centre(step.To);
        return new Vector3(c.x, Sea.SeaLevel + deckLift + MouseSize * 0.5f, c.y);
    }

    // How long his hop takes, all its legs together.
    private float HopDuration
    {
        get
        {
            int legs = Mathf.Max(0, hopPath.Count - 1);
            if (legs == 0) return 0f;
            return leap ? (legs - 1) * HopTime + EscapeHopTime : legs * HopTime;
        }
    }

    // Where he is along his hop at a time into it, and how far he leans into it.
    private Vector3 HopPoint(float time, out float lean)
    {
        lean = 0f;
        if (hopPath.Count < 2) return MouseRest(Board.Mouse);
        for (int i = 1; i < hopPath.Count; i++)
        {
            bool last = i == hopPath.Count - 1;
            bool far = leap && last;
            float length = far ? EscapeHopTime : HopTime;
            if (time > length && !last)
            {
                time -= length;
                continue;
            }
            float t = Mathf.Clamp01(time / length);
            lean = Mathf.Sin(t * Mathf.PI) * (far ? 6f : 12f);
            return Vector3.Lerp(hopPath[i - 1], hopPath[i], t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * (far ? 7f : 3f);
        }
        return hopPath[hopPath.Count - 1];
    }

    private void Roll(Vector3 towards)
    {
        towards.y = 0f;
        rollAxis = towards.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, towards.normalized) : Vector3.right;
    }

    // Caught: the slow fade to the winning line, then the credits.
    private void BeginEnding()
    {
        Music?.ToEnding(0f);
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

    // Debug (the debug menu's button): wins the game outright from wherever it is, straight to the
    // winning line, the credits and home. False before the island is set up or once the ending has
    // begun.
    public bool DebugComplete()
    {
        if (active != this || Island == null) return false;
        if (CurrentPhase == Phase.Ending || CurrentPhase == Phase.Credits || CurrentPhase == Phase.Home) return false;
        escaped = false;
        hopPath.Clear();
        leap = false;
        BeginEnding();
        return true;
    }

    // Shut in on the island, after TRAPPED!: the orb's cutscene. The view closes in on him (AimCamera)
    // while the orb in his hand trembles and cracks (PoseHeldOrb) until it bursts (BreakOrb); input is
    // ignored until it is over. It plays once a game: only this way out of stage one leads here.
    private void BeginOrbBreak()
    {
        OrbBreaks++;
        zoomTarget = 0f;
        message = null;
        Enter(Phase.OrbBreak);
    }

    // The orb bursts in his hand: a blue blast and flash, his sprite turns to the plain one (his hand
    // empty) and the shard is left glowing by it. Once only.
    private void BreakOrb()
    {
        if (orbBroken) return;
        orbBroken = true;
        Vector3 at = HandPoint();
        if (heldOrb != null) heldOrb.SetActive(false);
        ParticleSystem blast = OrbMagic.Burst(gameObject.scene, at, BurstRadius);
        if (blast != null) bursts.Add(blast.gameObject);
        flashTime = 0f;
        SetVillainArt(PlainSprite());
        PoseMouse();
    }

    // Stage one is over, either way: he takes to the sea. Shut in, he dives off his hex for the
    // boat; got away, he is already out on the water, EscapeLead hexes further out. The spirits are
    // renewed, the island's seams and walls fade, the view pulls out over the sea (EaglePose frames
    // the sea's board now) and the sea's outlines ripple out from the coast (TickStageBreak).
    private void BeginStageBreak(bool caught)
    {
        CaughtOnIsland = caught;
        // The view pulls all the way out over the sea.
        zoomTarget = 0f;
        breakFrom = mouse != null ? mouse.transform.position : MouseRest(IslandBoard.Mouse);
        Vector3 feet = breakFrom - Vector3.up * (MouseSize * 0.5f);
        Hex start = Sea.Nearest(feet);
        if (!caught) start = OutToSea(start, EscapeLead);
        SeaStart = start;
        SeaBoard.Reset(start);
        CurrentStage = Stage.Sea;
        escaped = false;
        message = null;
        RefillPowers();
        islandMarks?.Clear();
        hopPath.Clear();
        leap = false;
        Aim = AimBeside(start);
        hasLine = false;
        beamPlaced = false;
        queuedMove = Vector2Int.zero;
        Vector3 away = Sea.Surface(start) - Island.BoardBounds.center;
        away.y = 0f;
        if (away.sqrMagnitude > 0.01f) heading = away.normalized;
        ThinFog();
        Enter(Phase.StageBreak);
    }

    private void TickStageBreak()
    {
        float gone = Mathf.Clamp01(phaseTime / SeamFadeTime);
        if (seam != null) seam.SetColor("_Color", new Color(seamColour.r, seamColour.g, seamColour.b, seamColour.a * (1f - gone)));
        walls?.SetAlpha(1f - gone);
        if (gone >= 1f && !islandPutAway)
        {
            // Whole again: every sunk hex back up and the island's walls of light gone.
            islandPutAway = true;
            Island.Raise();
            walls?.Clear();
            if (walls != null && walls.Root != null) walls.Root.gameObject.SetActive(false);
        }
        if (Sea != null) Sea.Reveal = Mathf.Clamp01((phaseTime - RevealStart) / RevealTime);
        if (phaseTime >= StageBreakTime)
        {
            Enter(Phase.Aiming);
            // The first time on the water, Orca says why the walls won't hold.
            if (!warned)
            {
                warned = true;
                warningTime = 0f;
            }
        }
    }

    // From a sea hex, up to steps hexes further out (each to the deepest water beside it, the
    // furthest from the island on a tie), never as far as the rim.
    private Hex OutToSea(Hex hex, int steps)
    {
        for (int s = 0; s < steps; s++)
        {
            Hex best = hex;
            int depth = Sea.Depth(hex);
            float far = float.MinValue;
            for (int d = 0; d < 6; d++)
            {
                Hex next = hex.Neighbour(d);
                int nextDepth = Sea.Depth(next);
                if (!Sea.IsWater(next) || nextDepth <= depth || nextDepth >= Sea.MaxDepth - 1) continue;
                float out_ = (Sea.Grid.Centre(next) - Sea.Grid.Origin).sqrMagnitude;
                if (out_ > far) { far = out_; best = next; }
            }
            if (best == hex) break;
            hex = best;
        }
        return hex;
    }

    // Stage two is over, shut in: he isn't done yet. The sea's board grows DarkRings rings deeper
    // (DarkSea); the sea's walls stand on in it (they block him but give no light), his orb (if it is
    // still whole, it bursts now as on the island) left its shard, which takes him
    // out of his cage to a hex hidden in the fog (MouseTrapDark.Hide), and the lighthouse's beam
    // swings onto his empty cage. He runs true and holds his course (the way he blinked to start
    // with). The spirits are renewed; TickDarkBreak plays the rest. Without a bigger sea the sea's
    // trap wins.
    private void BeginDarkBreak()
    {
        if (!EnsureDark())
        {
            Music?.ToEnding(0f);
            BeginEnding();
            return;
        }
        zoomTarget = 0f;
        breakFrom = mouse != null ? mouse.transform.position : MouseRest(SeaBoard.Mouse);
        var blocked = new List<Hex>(DarkSea.Walls);
        blocked.AddRange(SeaBoard.Sunk);
        DarkBoard = new MouseTrapBoard(DarkSea.Cells, blocked, gameSeed ^ 0xDA4C)
        {
            StrikeLife = 0,
            GustEvery = DarkGustEvery,
            BlunderChance = 0.0,
            HoldsCourse = true
        };
        Hex cage = SeaBoard.Mouse;
        StartNotch = MouseTrapDark.NotchOf(Lantern, DarkSea.Grid.Centre(cage));
        darkDice = new System.Random(gameSeed ^ 0x61A3);
        HashSet<Hex> firstBeam = MouseTrapDark.Beam(DarkBoard, DarkSea.Grid, Lantern, StartNotch);
        // Somewhere the beam won't sweep for HideTurns of his turns.
        var soon = new HashSet<Hex>();
        for (int k = 0, notch = StartNotch; k <= MouseTrapDark.HideTurns; k++, notch = MouseTrapDark.NextNotch(notch))
            soon.UnionWith(MouseTrapDark.Beam(DarkBoard, DarkSea.Grid, Lantern, notch));
        DarkStart = MouseTrapDark.Hide(DarkBoard, cage, firstBeam, darkDice, soon);
        DarkBoard.StartCourse = MouseTrapDark.CourseFrom(cage, DarkStart);
        DarkBoard.Reset(DarkStart);
        blinked = false;
        beamOn = 0f;
        beamFocus = null;
        CurrentStage = Stage.Dark;
        escaped = false;
        message = null;
        RefillPowers();
        // The sea's own marks stop; its reefs stand on, as walls of the fog's board.
        seaMarks?.SetSticky(new Hex[0]);
        seaMarks?.SetGuarded(new Hex[0]);
        seaMarks?.SetPreview(new Hex[0], Color.clear);
        seaMarks?.ShowForesight(null, null, null);
        hopPath.Clear();
        leap = false;
        StartHunt();
        // No light until the beam comes on.
        beamHexes = new HashSet<Hex>();
        litHexes = new HashSet<Hex>();
        litVersion++;
        Aim = cage;
        hasLine = false;
        beamPlaced = false;
        queuedMove = Vector2Int.zero;
        DrawOverFog();
        ThinFog();
        Enter(Phase.DarkBreak);
    }

    // The hunt from its start: him hidden on his landing, no flares, walls or glimmers, the beam on
    // its first notch (to be lit), the dice for his glimmers as they began.
    private void StartHunt()
    {
        Spotted = false;
        foundTime = -1f;
        flares.Clear();
        beacons.Clear();
        glimmers.Clear();
        darkDice = new System.Random(gameSeed ^ 0x61A3 ^ DarkStart.GetHashCode());
        BeamNotch = StartNotch;
        DarkBoard.Glare = new Hex[0];
        darkMarks?.ShowGlimmers(glimmers);
    }

    // In the fog and not found yet: the hunt.
    private bool Hunting => CurrentStage == Stage.Dark && DarkBoard != null && !Spotted && DarkBoard.State == MouseTrapBoard.Outcome.Playing;

    // The lantern on the ground, where the beam turns about.
    private Vector2 Lantern => new Vector2(LanternPosition.x, LanternPosition.z);

    // Into the fog: his line while the bigger board's new rings ripple out past the old rim; his orb,
    // if he got away from the island with it whole, trembling, cracking and bursting in his hand (by
    // OrbStart); the shard rising (the sea's walls dimming and the blue tint coming on with it), his
    // vanishing from the cage (a blue flash), the broken orb's mana rolling out as fog over the board
    // from the cage, then the lighthouse's beam coming on and swinging onto the empty cage, and the
    // shard's first glimmer. Then the player's move.
    private void TickDarkBreak()
    {
        if (!orbBroken && phaseTime >= OrbStart) BreakOrb();
        if (Sea != null) Sea.Reveal = 0f;
        if (DarkSea != null)
        {
            float shown = (SeaRings + 1.5f) / (DarkSea.MaxDepth + 2f);
            DarkSea.Reveal = Mathf.Lerp(shown, 1f, Mathf.Clamp01((phaseTime - GrowStart) / GrowTime));
        }
        orbAmount = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((phaseTime - OrbStart) / OrbRiseTime));
        seaWalls?.SetAlpha(Mathf.Lerp(1f, ExtinguishedAlpha, orbAmount));
        Hex cage = SeaBoard.Mouse;
        if (!blinked && phaseTime >= BlinkStart + BlinkTime * 0.5f)
        {
            blinked = true;
            lightning?.Strike(DarkSea.Top(cage), DarkSea.Grid.Radius, ShardBlue);
        }
        if (phaseTime >= FogStart && phaseTime < BeamStart) fog?.Roll(cage, null, (phaseTime - FogStart) / FogRollTime);
        if (phaseTime >= BeamStart)
        {
            if (!beamsAwake) WakeLighthouseBeams();
            if (beamOn <= 0f) TurnBeam(StartNotch);
            beamOn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((phaseTime - BeamStart) / BeamRiseTime));
        }
        if (phaseTime < DarkBreakTime) return;
        beamOn = 1f;
        if (glimmers.Count == 0) AddGlimmer();
        Enter(Phase.Aiming);
    }

    // The beam to a notch: the hexes it lights (which he shuns once found), and the light and fog.
    private void TurnBeam(int notch)
    {
        BeamNotch = notch;
        beamHexes = MouseTrapDark.Beam(DarkBoard, DarkSea.Grid, Lantern, notch);
        DarkBoard.Glare = Spotted ? (IReadOnlyCollection<Hex>)beamHexes : new Hex[0];
        RefreshLight();
    }

    // The lit hexes as they stand (the beam's, round each flare and wall, round him once found), and
    // the fog over the rest. Light falling on him while he hides finds him.
    private void RefreshLight(bool snap = false)
    {
        if (DarkBoard == null) return;
        var lights = new List<Hex>(flares);
        lights.AddRange(beacons);
        litHexes = MouseTrapDark.Lit(DarkBoard, beamHexes, lights, Spotted ? DarkBoard.Mouse : (Hex?)null);
        if (!Spotted && beamOn > 0f && litHexes.Contains(DarkBoard.Mouse) && DarkBoard.State == MouseTrapBoard.Outcome.Playing)
        {
            Spot();
            return;
        }
        litVersion++;
        fog?.SetLit(litHexes, snap);
    }

    // Found: THERE HE IS! His shard blazes (he is seen from now on and lights the hexes round him), the
    // glimmers go, he fears the beam, and from his next turn he makes a beeline for the rim.
    private void Spot()
    {
        Spotted = true;
        foundTime = 0f;
        glimmers.Clear();
        darkMarks?.ShowGlimmers(glimmers);
        DarkBoard.Glare = beamHexes;
        ShowNotice(FoundText);
        RefreshLight();
    }

    // His shard glimmers through the fog near him (the last GlimmersShown stay up, the newest brightest).
    private void AddGlimmer()
    {
        if (DarkBoard == null || darkDice == null) return;
        glimmers.Add(MouseTrapDark.Glimmer(DarkBoard, DarkBoard.Mouse, darkDice));
        while (glimmers.Count > GlimmersShown) glimmers.RemoveAt(0);
        darkMarks?.ShowGlimmers(glimmers);
    }

    // Whether he is drawn: always, but in the fog only once found (or on a lit hex), until he vanishes
    // from his cage; shown again once caught or away.
    private bool VillainShown()
    {
        if (CurrentStage != Stage.Dark || Board == null) return true;
        if (CurrentPhase == Phase.DarkBreak) return phaseTime < BlinkStart + BlinkTime * 0.5f;
        if (Spotted || Board.State != MouseTrapBoard.Outcome.Playing || escaped) return true;
        return IsLit(Board.Mouse);
    }

    // The dark's ground, walls, marks and fog, made as it first begins (the bigger sea takes a
    // moment to lay out, so not before it is needed). False without a sea to grow.
    private bool EnsureDark()
    {
        if (DarkSea != null) return true;
        if (Island == null || Sea == null) return false;
        DarkSea = MouseTrapSea.Build(gameObject.scene, Island, hexRadius * SeaHexScale, SeaRings + DarkRings, seam);
        if (DarkSea == null || DarkSea.Exits.Count == 0)
        {
            DarkSea?.Dispose();
            DarkSea = null;
            return false;
        }
        darkWalls = new MouseTrapWalls(gameObject.scene, DarkSea, null, seam);
        darkMarks = new MouseTrapMarks(gameObject.scene, DarkSea, view, seam);
        fog = new MouseTrapFog(gameObject.scene, DarkSea, DarkSea.Cells, seam);
        return true;
    }

    // The lighthouse's own turning beams come back on for the fog, turned by the game instead of
    // their own clock: each is measured for the bearing it points along (from its pivot to the
    // middle of what it draws), and put back as it was if the game is left.
    private void WakeLighthouseBeams()
    {
        beamsAwake = true;
        sceneBeams.Clear();
        Transform tower = lookout != null && lookout.parent != null ? lookout.parent : lookout;
        if (tower == null) return;
        foreach (LighthouseBeam beam in tower.GetComponentsInChildren<LighthouseBeam>(true))
        {
            Transform pivot = beam.transform;
            Vector3 reach = Vector3.zero;
            int parts = 0;
            foreach (MeshFilter part in pivot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (part.sharedMesh == null) continue;
                reach += part.transform.TransformPoint(part.sharedMesh.bounds.center) - pivot.position;
                parts++;
            }
            if (parts == 0) reach = pivot.forward;
            float bearing = MouseTrapDark.Bearing(Vector2.zero, new Vector2(reach.x, reach.z));
            sceneBeams.Add((pivot, pivot.rotation, bearing));
            paused.Add((beam, beam.enabled));
            beam.enabled = false;
            if (!beam.gameObject.activeSelf) beam.gameObject.SetActive(true);
        }
        beamBearing = sceneBeams.Count > 0 ? sceneBeams[0].bearing : MouseTrapDark.NotchBearing(StartNotch);
    }

    // The lighthouse's beams swing (the short way, BeamSwing degrees a second) onto the notch's
    // bearing, or onto him once he is caught in it.
    private void TurnSceneBeams(float deltaTime)
    {
        if (!beamsAwake || CurrentStage != Stage.Dark) return;
        float target = beamFocus.HasValue && DarkSea != null ? MouseTrapDark.Bearing(Lantern, DarkSea.Grid.Centre(beamFocus.Value)) : MouseTrapDark.NotchBearing(BeamNotch);
        beamBearing = Mathf.MoveTowardsAngle(beamBearing, target, BeamSwing * Mathf.Max(0f, deltaTime));
        // A turn about +y by an angle takes a bearing down by that angle.
        foreach (var (pivot, rest, bearing) in sceneBeams)
            if (pivot != null) pivot.rotation = Quaternion.AngleAxis(bearing - beamBearing, Vector3.up) * rest;
    }

    // What must still read over the dark's fog: the aim's shaft, his beacon and figure (with the orb
    // in his hand and its cracks), the lightning.
    private void DrawOverFog()
    {
        if (beamMaterial != null) beamMaterial.renderQueue = OverFog;
        if (beaconMaterial != null) beaconMaterial.renderQueue = OverFog;
        if (outlineMaterial != null) outlineMaterial.renderQueue = OverFog + 1;
        if (mouseMaterial != null) mouseMaterial.renderQueue = OverFog + 2;
        if (heldOrbMaterial != null) heldOrbMaterial.renderQueue = OverFog + 3;
        if (crackMaterial != null) crackMaterial.renderQueue = OverFog + 4;
        lightning?.DrawOver(OverFog);
    }

    // A hex's neighbours on the board being played.
    private List<Hex> Beside(Hex hex)
    {
        var beside = new List<Hex>(6);
        for (int d = 0; d < 6; d++)
            if (Board.Contains(hex.Neighbour(d))) beside.Add(hex.Neighbour(d));
        return beside;
    }

    // TRY AGAIN: fades out, raises the island back and starts over (false until it can be
    // pressed, a moment after the lost screen comes up).
    public bool Retry()
    {
        if (CurrentPhase != Phase.Lost || phaseTime < RetryDelay) return false;
        Enter(Phase.Retrying);
        return true;
    }

    // Everything back as the game began: the walls of light down, the fences standing, him on a new
    // random start, the aim beside him, no lightning about.
    // Everything back as this stage began, for another go: on the island the walls of light down, the
    // fences standing and him on a new random start; on the sea the walls and the spirits' marks
    // gone and him back where he took to the water. The spirits are renewed either way.
    private void ResetRound()
    {
        Retries++;
        if (CurrentStage == Stage.Dark)
        {
            // The hunt again from where he hid, the sea's walls still standing, no flares or walls, the
            // beam back on its first notch.
            DarkBoard.Reset(DarkStart);
            darkWalls?.Clear();
            darkMarks?.Clear();
            beamFocus = null;
            StartHunt();
            beamHexes = MouseTrapDark.Beam(DarkBoard, DarkSea.Grid, Lantern, StartNotch);
            RefreshLight(true);
            AddGlimmer();
        }
        else if (CurrentStage == Stage.Sea)
        {
            SeaBoard.Reset(SeaStart);
            seaWalls?.Clear();
            seaMarks?.Clear();
            Vector3 away = Sea.Surface(SeaStart) - Island.BoardBounds.center;
            away.y = 0f;
            if (away.sqrMagnitude > 0.01f) heading = away.normalized;
        }
        else
        {
            IslandBoard.Reset(PickSpawn());
            Island.Raise();
            walls?.Clear();
            islandMarks?.Clear();
        }
        lightning?.Clear();
        RefillPowers();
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
        hopPath.Clear();
        leap = false;
        Aim = AimBeside(Board.Mouse);
        beamPlaced = false;
        PoseMouse();
    }

    // Where he starts this go: one of Spawns at random (those open on this board), or the board's
    // own start if none is.
    private Hex PickSpawn()
    {
        var open = new List<Hex>();
        foreach (Hex hex in Spawns)
            if (IslandBoard.IsOpen(hex)) open.Add(hex);
        return open.Count > 0 ? open[spawnDice.Next(open.Count)] : IslandBoard.Start;
    }

    // The villain's open neighbour nearest the lighthouse, where the aim starts.
    private Hex AimBeside(Hex hex)
    {
        Hex aim = hex;
        float nearest = float.MaxValue;
        for (int d = 0; d < 6; d++)
        {
            Hex next = hex.Neighbour(d);
            if (!Board.Contains(next)) continue;
            float distance = (Field.Surface(next) - Eye).sqrMagnitude + (Board.IsOpen(next) ? 0f : 1e6f);
            if (distance < nearest) { nearest = distance; aim = next; }
        }
        return aim;
    }

    // While aiming, what the chosen spirit's power would cover shows at the aim (in its colour, or red
    // where it can't go), and while the antelope's foresight lasts its arrow follows the aim, showing
    // where he would run if the light struck there. Redrawn only when any of that changes.
    private void UpdateMarks()
    {
        MouseTrapMarks marks = Marks;
        MouseTrapBoard current = Board;
        if (marks == null || current == null) return;
        bool aiming = CurrentPhase == Phase.Aiming;
        int power = aiming ? (FreeWalls > 0 ? -1 : Selected) : -2;
        var now = (power, Aim, CurrentStage, current.Mouse, Foresight, FreeWalls, litVersion);
        if (marksShown && now.Equals(shownFor)) return;
        shownFor = now;
        marksShown = true;
        // In the dark the light previews the neighbours its wall would light (only the hex, in red,
        // where it can't go).
        if (CurrentStage == Stage.Dark && power == -1)
        {
            bool can = CanCast(-1, Aim);
            // A flare previews the seven hexes it would light; a wall the six round it.
            var reach = Beside(Aim);
            if (Hunting) reach.Add(Aim);
            marks.SetPreview(can ? reach : new List<Hex> { Aim }, can ? (Hunting ? MouseTrapMarks.AntelopeGold : MouseTrapWalls.SpiritLight) : RefusedRed);
        }
        else marks.SetPreview(PowerReach(power, Aim), CanCast(power, Aim) ? SpiritColour(power) : RefusedRed);
        if (Foresight.HasValue)
            marks.ShowForesight(Foresight, current.Mouse, current.PredictStep(aiming && current.CanStrike(Aim) ? Aim : (Hex?)null));
    }

    // The hexes a power would cover cast at the hex (none for the light, which has its own beam, or
    // for the antelope, who needs no aim).
    private List<Hex> PowerReach(int power, Hex hex)
    {
        var reach = new List<Hex>();
        MouseTrapBoard current = Board;
        bool sea = CurrentStage != Stage.Island;
        switch (power)
        {
            case PantherSpirit:
                reach.Add(hex);
                break;
            case IguanaSpirit:
                if (sea) { reach.Add(hex); break; }
                foreach (Hex cell in current.Cells)
                    if (Hex.Distance(cell, hex) <= PuddleRadius && !current.IsWall(cell)) reach.Add(cell);
                break;
            case OrcaSpirit:
                reach.Add(hex);
                if (sea || !current.IsShore(hex)) break;
                for (int d = 0; d < 6; d++)
                    if (current.IsShore(hex.Neighbour(d))) reach.Add(hex.Neighbour(d));
                break;
        }
        return reach;
    }

    public static Color SpiritColour(int spirit)
    {
        switch (spirit)
        {
            case OrcaSpirit: return MouseTrapMarks.OrcaTeal;
            case PantherSpirit: return MouseTrapMarks.PantherBlue;
            case IguanaSpirit: return MouseTrapMarks.IguanaGreen;
            case AntelopeSpirit: return MouseTrapMarks.AntelopeGold;
            default: return Gold;
        }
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
        // Like the pause menu's HOME: a fresh scene opens on the title screen, which (unlike HOME)
        // holds black a moment and comes in slowly, the title music rising with it.
        active = null;
        TitleScreen.ComeHome();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ---- Setting up and putting back ---------------------------------------------------------

    private bool Setup()
    {
        int seed = Seed ?? System.Environment.TickCount;
        gameSeed = seed;
        var copies = new Dictionary<Mesh, Mesh>();
        for (int i = 0; i < Mathf.Min(unreadableMeshes.Count, readableCopies.Count); i++)
            if (unreadableMeshes[i] != null && readableCopies[i] != null) copies[unreadableMeshes[i]] = readableCopies[i];
        seam = MaterialFrom("MouseTrap/MouseTrapSeam");
        cone = MaterialFrom("MouseTrap/SightCone");
        Island = MouseTrapIsland.Build(gameObject.scene, hexRadius, IslandSeed, seam, copies);
        if (Island == null || Island.Cells.Count == 0) return false;
        CurrentStage = Stage.Island;
        IslandBoard = new MouseTrapBoard(Island.Cells, Island.Walls, seed);
        spawnDice = new System.Random(seed ^ 0x5EED);
        powerDice = new System.Random(seed ^ 0xD1CE);
        IslandBoard.Reset(PickSpawn());
        if (!IslandBoard.IsOpen(IslandBoard.Mouse) || !IslandBoard.CanReachShore()) return false;
        if (seam != null) seamColour = seam.GetColor("_Color");
        // Stage two's sea, built now while the screen is black, its outlines hidden till then.
        Sea = MouseTrapSea.Build(gameObject.scene, Island, hexRadius * SeaHexScale, SeaRings, seam);
        if (Sea != null && Sea.Exits.Count > 0)
            SeaBoard = new MouseTrapBoard(Sea.Cells, Sea.Walls, seed ^ 0x5EA) { StrikeLife = SeaWallTurns, GustEvery = SeaGustEvery };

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

        Aim = AimBeside(IslandBoard.Mouse);
        lightning = new MouseTrapLightning(gameObject.scene, view, seed);
        walls = new MouseTrapWalls(gameObject.scene, Island, IslandBoard.Walls, seam);
        islandMarks = new MouseTrapMarks(gameObject.scene, Island, view, seam);
        if (SeaBoard != null)
        {
            seaWalls = new MouseTrapWalls(gameObject.scene, Sea, null, seam);
            seaMarks = new MouseTrapMarks(gameObject.scene, Sea, view, seam);
            MakeBoat();
        }

        mouse = CreateVillain(out mouseMaterial);
        mouseScale = mouse.transform.localScale;
        villainRenderers = mouse.GetComponentsInChildren<Renderer>(true);
        SceneManager.MoveGameObjectToScene(mouse, gameObject.scene);
        mouseTurn = Quaternion.identity;
        // The orb in his hand (for its breaking) and the shard it leaves, both hidden till then.
        MakeHeldOrb();
        MakeShard();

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
        ThinFog();
        if (moon == null) return;
        moonRotation = moon.transform.rotation;
        moonIntensity = moon.intensity;
        Vector3 flat = new Vector3(across.x, 0f, across.z).normalized;
        float fall = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(-across.y / distance, -1f, 1f)) * Mathf.Rad2Deg, 24f, 50f);
        // Tipped down from level by the fall angle, still heading away from the lighthouse.
        moon.transform.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(fall, Vector3.Cross(Vector3.up, flat)) * flat);
        moon.intensity = moonIntensity * TitleScreen.TitleMoonBoost;
    }

    // The fog thinned just enough for the farthest of the lantern and the eagle's view over this
    // stage's board (thinner again over the sea).
    private void ThinFog()
    {
        if (!atmosphereHeld) return;
        Bounds bounds = Field.BoardBounds;
        float distance = (bounds.center - LanternPosition).magnitude;
        EaglePose(out Vector3 eagleAt, out _);
        float seen = Mathf.Max(distance, Vector3.Distance(eagleAt, bounds.center) + bounds.extents.magnitude);
        RenderSettings.fogDensity = TitleScreen.TitleFogDensity(fogDensity, seen * 1.25f);
    }

    // His boat for the sea: the starting boat's model (made under a sleeping holder, so none of its
    // own behaviour wakes, then stripped of it and of its colliders), BoatLengthShare of a sea hex
    // long, hidden until he takes to the water. deckLift: how high its aft bench stands above the sea.
    private void MakeBoat()
    {
        GameObject model = Resources.Load<GameObject>("WorldModels/StartingBoat");
        if (model == null) return;
        var holder = new GameObject("Villain's boat holder");
        holder.SetActive(false);
        boat = Instantiate(model, holder.transform);
        boat.name = "Villain's boat";
        foreach (MonoBehaviour behaviour in boat.GetComponentsInChildren<MonoBehaviour>(true)) DestroyNow(behaviour);
        BoxCollider hull = boat.GetComponent<BoxCollider>();
        float length = hull != null ? hull.size.z * Mathf.Abs(boat.transform.lossyScale.z) : 0f;
        float grow = length > 0.01f ? Sea.Grid.Width * BoatLengthShare / length : 1f;
        boat.transform.localScale *= grow;
        float depth = hull != null ? hull.size.y * Mathf.Abs(boat.transform.lossyScale.y) : 0f;
        Renderer bench = BoatFit.RidingBench(boat);
        Bounds seat = bench != null ? BoatFit.LocalBounds(boat.transform, bench) : new Bounds(Vector3.zero, Vector3.zero);
        boatBench = new Vector3(seat.center.x, seat.max.y, seat.center.z);
        foreach (Collider c in boat.GetComponentsInChildren<Collider>(true)) DestroyNow(c);
        boat.transform.SetParent(null, false);
        DestroyNow(holder);
        SceneManager.MoveGameObjectToScene(boat, gameObject.scene);
        // Afloat as the opening's boat rides: its middle Freeboard (grown with it) above half its depth down.
        boat.transform.SetPositionAndRotation(new Vector3(0f, Sea.SeaLevel + Freeboard * grow - depth * 0.5f, 0f), Quaternion.identity);
        deckLift = boat.transform.TransformPoint(boatBench).y - Sea.SeaLevel;
        boat.SetActive(false);
    }

    // Leaves the game without its ending, putting everything back (tests, or the component going
    // away). The ending itself reloads the scene instead.
    public void Abort()
    {
        if (active != this) return;
        if (CurrentPhase == Phase.Credits) EndCredits.Cancel();
        Music?.Dispose();
        Music = null;
        lightning?.Dispose();
        lightning = null;
        walls?.Dispose();
        walls = null;
        seaWalls?.Dispose();
        seaWalls = null;
        islandMarks?.Dispose();
        islandMarks = null;
        seaMarks?.Dispose();
        seaMarks = null;
        Sea?.Dispose();
        Sea = null;
        SeaBoard = null;
        darkWalls?.Dispose();
        darkWalls = null;
        darkMarks?.Dispose();
        darkMarks = null;
        fog?.Dispose();
        fog = null;
        DarkSea?.Dispose();
        DarkSea = null;
        DarkBoard = null;
        beacons.Clear();
        litHexes = new HashSet<Hex>();
        if (shard != null) DestroyNow(shard);
        shard = null;
        shardLight = null;
        shardHalo = null;
        foreach (Object o in new Object[] { shardMaterial, shardHaloMaterial, shardSprite, shardHaloSprite, shardTexture, shardHaloTexture }) if (o != null) DestroyNow(o);
        // The orb in his hand goes with him (below); its materials and cracks here, and any burst
        // still flying.
        foreach (Object o in new Object[] { heldOrbMaterial, crackMaterial }) if (o != null) DestroyNow(o);
        foreach (Sprite s in crackSprites) if (s != null) DestroyNow(s);
        foreach (Texture2D t in crackTextures) if (t != null) DestroyNow(t);
        crackSprites = new Sprite[0];
        crackTextures = new Texture2D[0];
        foreach (GameObject b in bursts) if (b != null) DestroyNow(b);
        bursts.Clear();
        heldOrb = null;
        heldOrbArt = heldOrbCracks = null;
        heldOrbGlow = shardGlow = null;
        figureArt = null;
        orbBroken = false;
        flashTime = -1f;
        // The lighthouse's beams back as they were turned (their clocks and their being on are put
        // back with the rest below).
        foreach (var (pivot, rest, _) in sceneBeams) if (pivot != null) pivot.rotation = rest;
        sceneBeams.Clear();
        beamsAwake = false;
        beamHexes = new HashSet<Hex>();
        beamOn = 0f;
        beamFocus = null;
        Spotted = false;
        foundTime = -1f;
        flares.Clear();
        glimmers.Clear();
        orbAmount = 0f;
        if (boat != null) DestroyNow(boat);
        boat = null;
        dieFaces = null;
        warningTime = -1f;
        if (halo != null) DestroyNow(halo);
        halo = null;
        Sightline?.Dispose();
        Sightline = null;
        Island?.Dispose();
        Island = null;
        IslandBoard = null;
        CurrentStage = Stage.Island;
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

    // Ollie (in his sprite holding the orb), VillainHeight times MouseSize tall, standing on its hex
    // and always turned to the camera, leant back about his feet by VillainLean (a plain cube without
    // his art).
    private GameObject CreateVillain(out Material material)
    {
        Sprite art = VillainSprite();
        figureArt = null;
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
            // The orb at the cube's front corner, in its own (MouseSize) space.
            handLocal = new Vector3(-0.3f, 0.1f, -0.55f);
            handSize = 0.25f;
            return cube;
        }
        var root = new GameObject("Villain (Ollie)");
        // Leant back about his feet (the root sits MouseSize / 2 above the hex).
        var lean = new GameObject("Lean back");
        lean.transform.SetParent(root.transform, false);
        lean.transform.localPosition = Vector3.down * (MouseSize * 0.5f);
        lean.transform.localRotation = Quaternion.Euler(VillainLean, 0f, 0f);
        var figure = new GameObject("Ollie");
        figure.transform.SetParent(lean.transform, false);
        figureArt = figure.AddComponent<SpriteRenderer>();
        material = new Material(Shader.Find("Sprites/Default")) { name = "Villain" };
        figureArt.sharedMaterial = material;
        figureArt.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        Shader flat = Resources.Load<Shader>("MouseTrap/VillainFigure");
        if (flat != null)
        {
            outlineMaterial = new Material(flat) { name = "Villain outline" };
            outlineMaterial.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            outlineMaterial.SetColor("_Solid", OutlineRed);
            // Before him, so he is drawn over it.
            outlineMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10;
            var rim = new GameObject("Outline");
            rim.transform.SetParent(figure.transform, false);
            rim.transform.localScale = Vector3.one * OutlineScale;
            Outline = rim.AddComponent<SpriteRenderer>();
            Outline.sharedMaterial = outlineMaterial;
            Outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Outline.receiveShadows = false;
            Outline.sortingOrder = figureArt.sortingOrder - 1;
        }
        SetVillainArt(art);
        return root;
    }

    // Puts a sprite on him and on every copy of him (his red outline), sized and placed for it (feet
    // on the hex, VillainHeight times MouseSize tall), and finds his hand in it for the orb.
    private void SetVillainArt(Sprite art)
    {
        if (art == null || figureArt == null) return;
        figureArt.sprite = art;
        Transform figure = figureArt.transform;
        float scale = MouseSize * VillainHeight / Mathf.Max(0.01f, art.bounds.size.y);
        figure.localScale = Vector3.one * scale;
        figure.localPosition = Vector3.up * (-art.bounds.min.y * scale);
        if (Outline != null)
        {
            Outline.sprite = art;
            // Grown about the middle of his sprite, and a hair behind him.
            Outline.transform.localPosition = art.bounds.center * (1f - OutlineScale) + Vector3.forward * 0.05f;
        }
        handLocal = HandIn(art, out handSize);
        if (heldOrb != null)
        {
            heldOrb.transform.localPosition = handLocal;
            heldOrb.transform.localScale = Vector3.one * handSize;
        }
    }

    // Where his hand (and the orb in it) is in a sprite of him, in the sprite's own space, a hair in
    // front of him; size: the orb's width there.
    private static Vector3 HandIn(Sprite art, out float size)
    {
        Texture2D texture = art.texture;
        float ppu = Mathf.Max(0.01f, art.pixelsPerUnit);
        Rect rect = art.rect;
        float width = texture != null ? texture.width : rect.width, height = texture != null ? texture.height : rect.height;
        var pixel = new Vector2(HandAt.x * width - rect.x, (1f - HandAt.y) * height - rect.y);
        size = HeldOrbWidth * width / ppu;
        return new Vector3((pixel.x - art.pivot.x) / ppu, (pixel.y - art.pivot.y) / ppu, -0.05f);
    }

    // His hand in the world, where the orb is held (and where its shard is left).
    private Vector3 HandPoint()
    {
        if (figureArt != null) return figureArt.transform.TransformPoint(handLocal);
        return mouse != null ? mouse.transform.TransformPoint(handLocal) : Vector3.zero;
    }

    // His sprite holding the orb (until it breaks), or the plain one if there is none.
    private static Sprite VillainSprite() => OllieSprite(Speaker.OllieWithOrb, Speaker.Ollie);

    // His plain sprite, his hand empty (once the orb has broken), or the orb-holding one if there is none.
    private static Sprite PlainSprite() => OllieSprite(Speaker.Ollie, Speaker.OllieWithOrb);

    private static Sprite OllieSprite(Speaker first, Speaker otherwise)
    {
        DialoguePortraitSet set = Resources.Load<DialoguePortraitSet>(DialoguePortraits.SetResource);
        if (set == null) return null;
        DialoguePortraitSet.Entry entry = set.Find(first);
        if (entry == null || entry.sprite == null) entry = set.Find(otherwise);
        return entry != null ? entry.sprite : null;
    }

    // Where he stands on a hex: on the island's ground, or on the sea on his boat's aft bench.
    private Vector3 MouseRest(Hex hex)
    {
        Vector3 at = Field.Surface(hex);
        if (CurrentStage != Stage.Island && Sea != null) at.y = Sea.SeaLevel + deckLift;
        return at + Vector3.up * (MouseSize * 0.5f);
    }

    private void PoseMouse()
    {
        if (mouse == null || Board == null) return;
        Vector3 position = MouseRest(Board.Mouse);
        Quaternion rotation = mouseTurn;
        float lean = 0f;
        switch (CurrentPhase)
        {
            case Phase.MouseMoving:
            {
                position = HopPoint(phaseTime, out lean);
                rotation = Quaternion.AngleAxis(90f * Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, HopDuration)), rollAxis) * mouseTurn;
                break;
            }
            case Phase.Caught:
            {
                // Shut in: he shakes.
                float shake = Mathf.Clamp01(1f - phaseTime / resultHold) * 0.35f;
                position += new Vector3(Mathf.Sin(phaseTime * 61f), 0f, Mathf.Sin(phaseTime * 47f)) * shake;
                break;
            }
            case Phase.StageBreak:
            {
                // Off to the sea: a high dive when he broke free, a glide out when already afloat.
                float t = Mathf.Clamp01(phaseTime / DiveTime);
                position = Vector3.Lerp(breakFrom, MouseRest(SeaStart), t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * (CaughtOnIsland ? 14f : 2f);
                lean = Mathf.Sin(t * Mathf.PI) * 12f;
                break;
            }
            case Phase.DarkBreak:
                // Where he stands until he vanishes, then (hidden) where the orb took him.
                position = phaseTime < BlinkStart + BlinkTime * 0.5f ? breakFrom : MouseRest(DarkStart);
                break;
        }
        if (escaped)
        {
            if (CurrentPhase == Phase.Escaped && phaseTime < HopDuration) position = HopPoint(phaseTime, out lean);
            else
            {
                // Off on the water, bobbing away.
                float bob = Time.time;
                position = (hopPath.Count > 0 ? hopPath[hopPath.Count - 1] : position) + Vector3.up * (Mathf.Sin(bob * 2.1f) * 0.35f);
                lean = Mathf.Sin(bob * 1.7f) * 6f;
            }
        }
        // A sprite can't roll: it faces the camera and leans into its hops instead.
        if (figureArt != null && view != null)
            rotation = Quaternion.Euler(0f, view.transform.eulerAngles.y, lean);
        mouse.transform.SetPositionAndRotation(position, rotation);
        mouse.transform.localScale = mouseScale * BlinkScale;
        // In the fog he (with his beacon, boat and shard) shows only where light falls.
        bool shown = VillainShown();
        foreach (Renderer drawn in villainRenderers) if (drawn != null && drawn.enabled != shown) drawn.enabled = shown;
        if (beacon != null && beacon.activeSelf != shown) beacon.SetActive(shown);
        PoseBeacon(position - Vector3.up * (MouseSize * 0.5f));
        PoseBoat(position - Vector3.up * (MouseSize * 0.5f));
        PoseHeldOrb();
        PoseShard();
        if (outlineMaterial != null)
        {
            // Red, pulsing a little.
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.realtimeSinceStartup * 5f);
            outlineMaterial.SetColor("_Solid", new Color(OutlineRed.r * pulse, OutlineRed.g * pulse, OutlineRed.b * pulse, 1f));
        }
    }

    // His boat under his feet on the sea (from the moment his dive lands), pointing the way he
    // goes, rocking a little.
    private void PoseBoat(Vector3 feet)
    {
        if (boat == null) return;
        // Gone with him while he blinks out of his cage into the dark.
        bool blinking = CurrentPhase == Phase.DarkBreak && phaseTime >= BlinkStart && phaseTime < BlinkStart + BlinkTime;
        bool afloat = CurrentStage != Stage.Island && (CurrentPhase != Phase.StageBreak || phaseTime >= DiveTime) && !blinking && VillainShown();
        if (boat.activeSelf != afloat) boat.SetActive(afloat);
        if (!afloat) return;
        float clock = Time.time;
        Quaternion turn = Quaternion.LookRotation(heading, Vector3.up) * Quaternion.Euler(Mathf.Sin(clock * 1.3f) * 2.5f, 0f, Mathf.Sin(clock * 1.7f) * 4f);
        boat.transform.rotation = turn;
        boat.transform.position = feet - boat.transform.TransformVector(boatBench);
    }

    // How big he is drawn: shrinking to nothing and back as he blinks out of his cage.
    private float BlinkScale
    {
        get
        {
            if (CurrentPhase != Phase.DarkBreak) return 1f;
            float t = (phaseTime - BlinkStart) / BlinkTime;
            if (t <= 0f || t >= 1f) return 1f;
            return Mathf.SmoothStep(0f, 1f, Mathf.Abs(t * 2f - 1f));
        }
    }

    // The orb in his hand while it breaks (the cutscene, or the start of the fog's break when he got
    // away from the island with it whole): over the orb drawn in his sprite, its frames turning faster
    // and faster, trembling harder and harder about his hand, its cracks spreading. Hidden otherwise.
    private void PoseHeldOrb()
    {
        if (heldOrb == null) return;
        bool showing = !orbBroken && (CurrentPhase == Phase.OrbBreak || CurrentPhase == Phase.DarkBreak) && mouse != null && VillainShown();
        if (heldOrb.activeSelf != showing)
        {
            heldOrb.SetActive(showing);
            // Its sparks start up again each time it shows.
            if (showing && heldOrbGlow != null) heldOrbGlow.Play();
        }
        if (!showing) return;
        float tremble = OrbTremble;
        float clock = phaseTime;
        Vector3 shake = new Vector3(Mathf.Sin(clock * 73f), Mathf.Sin(clock * 59f + 1.7f), 0f) * (tremble * handSize * 0.2f);
        heldOrb.transform.localPosition = handLocal + shake;
        heldOrb.transform.localScale = Vector3.one * (handSize * (1f + 0.08f * tremble * Mathf.Sin(clock * 41f)));
        if (heldOrbArt != null) heldOrbArt.sprite = OrbMagic.FrameAt(clock * (1f + 2f * tremble));
        int cracks = OrbCracks;
        if (heldOrbCracks != null) heldOrbCracks.sprite = cracks > 0 && cracks <= crackSprites.Length ? crackSprites[cracks - 1] : null;
    }

    // The shard, once the orb has broken: floating just over his empty hand (on the island in the
    // cutscene, on the sea, in the fog until it rises), and in the fog rising over his head as it
    // goes up (ShardRaised), bigger and brighter; facing the view, its glow and light pulsing blue,
    // flaring with the break's flash. Shown with him.
    private void PoseShard()
    {
        if (shard == null) return;
        bool showing = orbBroken && mouse != null && VillainShown() && (CurrentStage != Stage.Island || CurrentPhase == Phase.OrbBreak);
        if (shard.activeSelf != showing)
        {
            shard.SetActive(showing);
            if (showing && shardGlow != null) shardGlow.Play();
        }
        if (!showing) return;
        float clock = Time.realtimeSinceStartup;
        float rise = CurrentStage == Stage.Dark ? orbAmount : 0f;
        float flash = Flash;
        Vector3 feet = mouse.transform.position - Vector3.up * (MouseSize * 0.5f);
        // Up through his leant-back figure: from his hand to over his head.
        Vector3 up = mouse.transform.rotation * Quaternion.Euler(VillainLean, 0f, 0f) * Vector3.up;
        Vector3 atHand = HandPoint() + Vector3.up * (MouseSize * 0.12f + Mathf.Sin(clock * 2.4f) * 0.15f);
        Vector3 overHead = feet + up * (MouseSize * VillainHeight * 1.15f + Mathf.Sin(clock * 2.4f) * 0.4f);
        shard.transform.SetPositionAndRotation(Vector3.Lerp(atHand, overHead, rise), view != null ? view.transform.rotation : Quaternion.identity);
        shard.transform.localScale = Vector3.one * (MouseSize * Mathf.Lerp(ShardHeld, ShardHigh, rise) * BlinkScale * (1f + 0.6f * flash));
        float pulse = 0.8f + 0.2f * Mathf.Sin(clock * 4.2f);
        if (shardHalo != null) shardHalo.color = new Color(ShardBlue.r, ShardBlue.g, ShardBlue.b, Mathf.Clamp01(Mathf.Lerp(0.45f, 0.75f, rise) * pulse + 0.25f * flash));
        if (shardLight != null)
        {
            shardLight.range = Mathf.Lerp(36f, 70f, rise);
            shardLight.intensity = Mathf.Lerp(2.5f, 9f, rise) * pulse + 16f * flash;
        }
    }

    // The orb in his hand, for its breaking: OrbMagic's frames over the orb in his sprite (a hair in
    // front of him, drawn just after him), its cracks over that, and blue sparks drifting up round it.
    // A child of his figure, so it leans and turns with him. Hidden until it trembles.
    private void MakeHeldOrb()
    {
        if (mouse == null) return;
        Transform holder = figureArt != null ? figureArt.transform : mouse.transform;
        heldOrb = new GameObject("Ollie's orb");
        heldOrb.transform.SetParent(holder, false);
        heldOrb.transform.localPosition = handLocal;
        heldOrb.transform.localScale = Vector3.one * handSize;
        int order = figureArt != null ? figureArt.sortingOrder : 0;
        int queue = Mathf.Max((int)UnityEngine.Rendering.RenderQueue.Transparent, mouseMaterial != null ? mouseMaterial.renderQueue : 0);
        var ball = new GameObject("Orb");
        ball.transform.SetParent(heldOrb.transform, false);
        heldOrbArt = ball.AddComponent<SpriteRenderer>();
        heldOrbArt.sprite = OrbMagic.Frame(0);
        heldOrbArt.sortingOrder = order + 1;
        heldOrbArt.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var lines = new GameObject("Cracks");
        lines.transform.SetParent(heldOrb.transform, false);
        lines.transform.localPosition = Vector3.back * 0.01f;
        heldOrbCracks = lines.AddComponent<SpriteRenderer>();
        heldOrbCracks.sortingOrder = order + 2;
        heldOrbCracks.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Shader sprites = Shader.Find("Sprites/Default");
        if (sprites != null)
        {
            heldOrbMaterial = new Material(sprites) { name = "Ollie's orb", renderQueue = queue + 1 };
            crackMaterial = new Material(sprites) { name = "Orb cracks", renderQueue = queue + 2 };
            heldOrbArt.sharedMaterial = heldOrbMaterial;
            heldOrbCracks.sharedMaterial = crackMaterial;
        }
        crackTextures = new Texture2D[3];
        crackSprites = new Sprite[3];
        for (int k = 0; k < 3; k++)
        {
            crackTextures[k] = CrackArt(k + 1);
            crackSprites[k] = Sprite.Create(crackTextures[k], new Rect(0f, 0f, crackTextures[k].width, crackTextures[k].height), new Vector2(0.5f, 0.5f), crackTextures[k].width);
            crackSprites[k].name = crackTextures[k].name;
        }
        heldOrbGlow = OrbMagic.Glow(heldOrb.transform, MouseSize * 0.16f);
        heldOrb.SetActive(false);
    }

    // The shard: a sliver of the orb in blue pixel art in a soft blue halo, blue sparks drifting up
    // round it, and a blue light; drawn over the fog, hidden until the orb breaks.
    private void MakeShard()
    {
        shard = new GameObject("Ollie's orb shard");
        SceneManager.MoveGameObjectToScene(shard, gameObject.scene);
        Shader sprites = Shader.Find("Sprites/Default");
        shardTexture = ShardArt();
        shardHaloTexture = GlowArt();
        // One metre tall, the halo one metre across (both grown with the shard).
        shardSprite = Sprite.Create(shardTexture, new Rect(0f, 0f, shardTexture.width, shardTexture.height), new Vector2(0.5f, 0.5f), shardTexture.height);
        shardHaloSprite = Sprite.Create(shardHaloTexture, new Rect(0f, 0f, shardHaloTexture.width, shardHaloTexture.height), new Vector2(0.5f, 0.5f), shardHaloTexture.width);
        var halo = new GameObject("Glow");
        halo.transform.SetParent(shard.transform, false);
        halo.transform.localScale = Vector3.one * 3.5f;
        shardHalo = halo.AddComponent<SpriteRenderer>();
        shardHalo.sprite = shardHaloSprite;
        shardHalo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var piece = new GameObject("Shard");
        piece.transform.SetParent(shard.transform, false);
        SpriteRenderer drawn = piece.AddComponent<SpriteRenderer>();
        drawn.sprite = shardSprite;
        drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        drawn.sortingOrder = shardHalo.sortingOrder + 1;
        if (sprites != null)
        {
            shardHaloMaterial = new Material(sprites) { name = "Shard glow", renderQueue = OverFog + 5 };
            shardMaterial = new Material(sprites) { name = "Shard", renderQueue = OverFog + 10 };
            shardHalo.sharedMaterial = shardHaloMaterial;
            drawn.sharedMaterial = shardMaterial;
        }
        shardGlow = OrbMagic.Glow(shard.transform, MouseSize * 0.2f);
        var glow = new GameObject("Shard light");
        glow.transform.SetParent(shard.transform, false);
        shardLight = glow.AddComponent<Light>();
        shardLight.type = LightType.Point;
        shardLight.color = ShardBlue;
        shardLight.range = 36f;
        shardLight.shadows = LightShadows.None;
        shardLight.intensity = 0f;
        shard.SetActive(false);
    }

    // The shard in pixel art, written top-down: a jagged sliver of the orb, a deep navy rim round
    // two blues, lit pale and white along its top-left edge.
    private static readonly string[] ShardRows =
    {
        "....oo......",
        "...owwo.....",
        "...owlmo....",
        "..owlmmo....",
        "..olmmmdo...",
        ".olmmmmdo...",
        ".olmmdmddo..",
        "olmmddmddo..",
        "olmmdmmmddo.",
        ".olmdddmddo.",
        ".oldmmdddo..",
        "..odmddddo..",
        "..oddddoo...",
        "...oddo.....",
        "....oo......",
    };

    private static Texture2D ShardArt()
    {
        int height = ShardRows.Length, width = ShardRows[0].Length;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Ollie's orb shard",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color32 colour;
                switch (ShardRows[y][x])
                {
                    case 'o': colour = new Color32(14, 26, 84, 255); break;
                    case 'd': colour = new Color32(28, 78, 205, 255); break;
                    case 'm': colour = new Color32(72, 140, 245, 255); break;
                    case 'l': colour = new Color32(160, 212, 255, 255); break;
                    case 'w': colour = new Color32(240, 250, 255, 255); break;
                    default: colour = new Color32(0, 0, 0, 0); break;
                }
                // Texture rows count from the bottom.
                pixels[(height - 1 - y) * width + x] = colour;
            }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    // The orb's cracks, as lines on a 32-pixel square the size of an orb frame: each a stage (1 to
    // 3) it shows from, then the line from (x, y) to (x, y), counted from the top left.
    private static readonly int[][] CrackLines =
    {
        new[] { 1, 16, 5, 14, 11 }, new[] { 1, 14, 11, 17, 15 }, new[] { 1, 17, 15, 15, 20 },
        new[] { 2, 17, 15, 22, 17 }, new[] { 2, 22, 17, 25, 22 }, new[] { 2, 14, 11, 9, 10 }, new[] { 2, 9, 10, 6, 13 },
        new[] { 3, 15, 20, 12, 24 }, new[] { 3, 12, 24, 13, 28 }, new[] { 3, 22, 17, 26, 12 }, new[] { 3, 9, 10, 8, 5 },
        new[] { 3, 12, 24, 7, 22 }, new[] { 3, 25, 22, 23, 26 },
    };

    // The cracks up to a stage in pixel art: white lines edged in pale blue, the rest clear.
    private static Texture2D CrackArt(int stage)
    {
        const int Size = 32;
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            name = "Orb cracks " + stage,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var core = new bool[Size * Size];
        foreach (int[] line in CrackLines)
        {
            if (line[0] > stage) continue;
            int x = line[1], y = line[2], x1 = line[3], y1 = line[4];
            int dx = Mathf.Abs(x1 - x), dy = -Mathf.Abs(y1 - y), sx = x < x1 ? 1 : -1, sy = y < y1 ? 1 : -1, err = dx + dy;
            while (true)
            {
                if (x >= 0 && x < Size && y >= 0 && y < Size) core[(Size - 1 - y) * Size + x] = true;
                if (x == x1 && y == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x += sx; }
                if (e2 <= dx) { err += dx; y += sy; }
            }
        }
        var pixels = new Color32[Size * Size];
        var white = new Color32(255, 255, 255, 255);
        var edge = new Color32(170, 215, 255, 220);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                if (core[i]) { pixels[i] = white; continue; }
                bool beside = (x > 0 && core[i - 1]) || (x < Size - 1 && core[i + 1]) || (y > 0 && core[i - Size]) || (y < Size - 1 && core[i + Size]);
                pixels[i] = beside ? edge : new Color32(0, 0, 0, 0);
            }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    // A soft round glow, white, fading out to its edge.
    private static Texture2D GlowArt()
    {
        const int Size = 32;
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            name = "Orb glow",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[Size * Size];
        var middle = new Vector2(Size * 0.5f, Size * 0.5f);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), middle) / (Size * 0.5f));
                pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(255f * (1f - d) * (1f - d)));
            }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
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

    // The eagle's view: settles onto its pose over the whole island (or, zoomed in, closer to the
    // aimed hex from the same side) and shakes a little as each bolt of lightning strikes.
    private void AimCamera(float deltaTime)
    {
        if (view == null || mouse == null || CurrentPhase == Phase.Ending || CurrentPhase == Phase.Home || CurrentPhase == Phase.Credits) return;
        EaglePose(out Vector3 at, out Quaternion want);
        zoom = Mathf.Lerp(zoom, zoomTarget, 1f - Mathf.Exp(-Mathf.Max(0f, deltaTime) * ZoomFollow));
        if (Mathf.Abs(zoom - zoomTarget) < 1e-3f) zoom = zoomTarget;
        at = ZoomedPose(at, want, zoom);
        // The orb's cutscene: in close on his hand, looking from the eagle's side (the view eases in
        // and, once it is over, back out as it always follows).
        if (CurrentPhase == Phase.OrbBreak && phaseTime < OrbBreakTime) at = HandPoint() - want * Vector3.forward * CloseUpDistance;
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

    // The eagle's pose at eagle, moved in towards the aimed hex by zoom (0 to 1): at full zoom it
    // looks at the hex from ZoomNear of the eagle's distance to the board, same angle.
    public Vector3 ZoomedPose(Vector3 eagle, Quaternion rotation, float amount)
    {
        if (amount <= 0f || Field == null) return eagle;
        Vector3 forward = rotation * Vector3.forward;
        float distance = Mathf.Max(1f, Vector3.Dot(Field.BoardBounds.center - eagle, forward));
        Vector3 close = Field.Top(Aim) - forward * (distance * ZoomNear);
        return Vector3.Lerp(eagle, close, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(amount)));
    }

    // Looking steeply down (EaglePitch) from the lighthouse's side of the island, as far back as it
    // takes for every corner of the board to sit inside the picture with a little room round it,
    // and slid across so the board sits in the middle of the picture.
    private void EaglePose(out Vector3 position, out Quaternion rotation)
    {
        Bounds bounds = Field.BoardBounds;
        Vector3 flat = bounds.center - LanternPosition;
        flat.y = 0f;
        if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
        flat.Normalize();
        rotation = Quaternion.LookRotation(Quaternion.AngleAxis(CurrentStage == Stage.Island ? EaglePitch : SeaPitch, Vector3.Cross(Vector3.up, flat)) * flat);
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
        bool lit = CurrentPhase == Phase.Aiming || CurrentPhase == Phase.Striking || CurrentPhase == Phase.MouseMoving || CurrentPhase == Phase.Rolling;
        beamStrength = Mathf.MoveTowards(beamStrength, lit ? 1f : 0f, deltaTime * 2.5f);
        IHexField field = Field;
        Vector3 target = field.Top(Aim);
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
                Vector2 corner = field.Grid.Corner(Aim, i) + slide;
                footprint[i] = new Vector3(corner.x, field.LitHeight(corner.x, corner.y), corner.y);
            }
            if (beam != null)
            {
                ShapeShaft();
                beamMaterial.SetColor("_Color", colour * (1f + 1.5f * glow));
                beamMaterial.SetFloat("_Density", ShaftDensity * beamStrength);
            }
            if (pool != null)
            {
                LayPool(field.Grid.Centre(Aim) + slide);
                poolMaterial.SetColor("_Color", colour * (PoolBrightness * beamStrength * (1f + 2.5f * glow)));
            }
        }
        TurnSceneBeams(deltaTime);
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
                    positions.Add(new Vector3(p.x, Field.LitHeight(p.x, p.y) + 0.3f, p.y));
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
        // Set on every event, not only on repaint: Unity sorts the GUI scripts by it. Gone home, it
        // keeps the screen black over everything, as the credits left it, until the scene reloads (the
        // credits are taken down the frame before).
        GUI.depth = CurrentPhase == Phase.Home ? HomeDepth : -60;
        if (Event.current.type != EventType.Repaint) return;
        if (CurrentPhase == Phase.Home)
        {
            Color shown = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = shown;
            return;
        }
        if (active != this)
        {
            if (active == null && entrance != null && IsUnlocked)
                InteractPrompt.Draw(entrance.position + Vector3.up * 2f, 10f, "E", "Enter the lighthouse", 3, prompt);
            return;
        }
        int p = Mathf.Max(1, Mathf.RoundToInt(3f * InteractPrompt.UIScale()));
        // The shard's deep blue tint over the world, under the game's own lettering.
        if (CurrentStage == Stage.Dark && orbAmount > 0f)
        {
            Color untinted = GUI.color;
            GUI.color = new Color(DarkTint.r, DarkTint.g, DarkTint.b, TintAlpha * orbAmount);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = untinted;
        }
        if (!PauseMenu.IsPaused) Sightline?.Draw();
        bool playing = CurrentPhase == Phase.Aiming || CurrentPhase == Phase.Striking || CurrentPhase == Phase.MouseMoving ||
            CurrentPhase == Phase.Rolling || CurrentPhase == Phase.Splitting;
        float line = (PixelFont.CapHeight + 5) * p;
        // The controls up top for the whole game, the stage under them, and on the sea a warning the
        // turn before the wind fills his sail.
        if ((playing || CurrentPhase == Phase.StageBreak || CurrentPhase == Phase.DarkBreak) && !PauseMenu.IsPaused)
        {
            Centred(22f, ControlsLine, p, Color.white);
            Centred(22f + line, StageNames[(int)CurrentStage], p, Gold);
            // In the fog: the way to win.
            if (CurrentStage == Stage.Dark && (playing || CurrentPhase == Phase.DarkBreak) && beamOn > 0f)
            {
                float throb = 0.75f + 0.25f * Mathf.Sin(Time.realtimeSinceStartup * 3f);
                Color goal = Spotted ? new Color(1f, 0.55f, 0.4f, throb * beamOn) : new Color(ShardIce.r, ShardIce.g, ShardIce.b, throb * beamOn);
                Centred(22f + line * 2f, Spotted ? ObjectiveText : HuntText, p, goal);
            }
            if (CurrentStage != Stage.Island && playing && Board != null && Board.GustNext)
            {
                float pulse = 0.7f + 0.3f * Mathf.Sin(Time.realtimeSinceStartup * 6f);
                Centred(22f + line * 2f, GustText, p, new Color(1f, 0.5f, 0.35f, pulse));
            }
        }
        if (message != null && (CurrentPhase == Phase.Caught || CurrentPhase == Phase.Escaped))
            Centred(Screen.height * 0.3f, message, p * 2, Gold);
        if (CurrentPhase == Phase.StageBreak)
        {
            float show = Mathf.Clamp01(phaseTime / 0.4f) * Mathf.Clamp01((StageBreakTime - phaseTime) / 0.4f);
            Centred(Screen.height * 0.3f, CaughtOnIsland ? BrokeFreeText : TookToSeaText, p * 2, new Color(Gold.r, Gold.g, Gold.b, show));
            if (phaseTime >= DiveTime) Centred(Screen.height * 0.3f + line * 2.4f, AfterHimText, p * 2, new Color(1f, 1f, 1f, show));
        }
        // Shut in on the sea, he isn't done yet.
        if (Speech != null)
        {
            float say = Mathf.Clamp01(phaseTime / 0.3f) * Mathf.Clamp01((SayTime - phaseTime) / 0.3f);
            DrawCard(Speaker.Ollie, "OLLIE", OllieRed, NotDoneText, null, say, Mathf.Round(Screen.height * 0.28f), p * 2);
        }
        // Found, he curses the light as he runs.
        if (foundTime >= 0f && foundTime < FleeSayTime && CurrentStage == Stage.Dark && playing)
        {
            float say = Mathf.Clamp01(foundTime / 0.3f) * Mathf.Clamp01((FleeSayTime - foundTime) / 0.3f);
            DrawCard(Speaker.Ollie, "OLLIE", OllieRed, FleeText, null, say, Mathf.Round(Screen.height * 0.18f), p);
        }
        if (Notice != null && playing) Centred(Screen.height * 0.36f, Notice, p * 2, new Color(Gold.r, Gold.g, Gold.b, Mathf.Clamp01(noticeTime / 0.4f)));
        if (CurrentPhase == Phase.Rolling) DrawDie(p);
        bool watched = playing || CurrentPhase == Phase.Caught || CurrentPhase == Phase.Escaped || CurrentPhase == Phase.Lost ||
            CurrentPhase == Phase.Retrying || CurrentPhase == Phase.StageBreak || CurrentPhase == Phase.DarkBreak;
        if (watched && !PauseMenu.IsPaused)
        {
            DrawSpirits(p);
            if (playing) DrawPower(p);
            if (CurrentStage == Stage.Sea) DrawCountdowns(p, 1f - fade);
            DrawWarning(p, line);
        }
        // The orb's cutscene in letterbox bars, easing in and out.
        if (CurrentPhase == Phase.OrbBreak && phaseTime < OrbBreakTime)
            CinematicOverlay.DrawBars(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(phaseTime / 0.4f) * Mathf.Clamp01((OrbBreakTime - phaseTime) / 0.4f)));
        // The orb's burst lights the whole screen pale blue for a moment.
        if (Flash > 0f)
        {
            Color unflashed = GUI.color;
            GUI.color = new Color(OrbMagic.Blues[3].r, OrbMagic.Blues[3].g, OrbMagic.Blues[3].b, 0.55f * Flash * Flash);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = unflashed;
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

    // On the sea, over every wall of light: how many more of his turns it holds, in the spirits'
    // blue, gold on its second to last and pulsing red on its last, on a dark tag.
    private void DrawCountdowns(int p, float alpha)
    {
        if (view == null || seaWalls == null || Board == null || alpha <= 0f) return;
        int big = p * 2;
        Color previous = GUI.color;
        foreach (Hex hex in Board.Sunk)
        {
            int left = Countdown(hex);
            if (left < 1) continue;
            Vector3 at = Field.Top(hex) + Vector3.up * Mathf.Max(1f, seaWalls.Height(hex) * 0.5f);
            Vector3 screen = view.WorldToScreenPoint(at);
            if (screen.z <= 0f) continue;
            string text = left.ToString();
            float width = PixelFont.Measure(text) * big, height = PixelFont.CapHeight * big;
            var tag = new Rect(Mathf.Round(screen.x - width * 0.5f - p * 2f), Mathf.Round(Screen.height - screen.y - height * 0.5f - p * 2f),
                width + p * 4f, height + p * 4f);
            float pulse = left == 1 ? 0.65f + 0.35f * Mathf.Sin(Time.realtimeSinceStartup * 8f) : 1f;
            Color colour = left == 1 ? CountdownRed : left == 2 ? Gold : MouseTrapWalls.SpiritLight;
            GUI.color = new Color(0.04f, 0.06f, 0.1f, 0.7f * alpha);
            GUI.DrawTexture(tag, Texture2D.whiteTexture);
            GUI.color = previous;
            PixelFont.Draw(new Vector2(tag.x + p * 2f, tag.y + p * 2f), text, big,
                new Color(colour.r, colour.g, colour.b, alpha * pulse), new Color(0f, 0f, 0f, 0.9f * alpha));
        }
        GUI.color = previous;
    }

    // Orca's warning as the sea's stage begins, under the controls and the stage's name (and the
    // wind's warning's place).
    private void DrawWarning(int p, float line) =>
        DrawCard(Speaker.Orca, "ORCA", SpiritGlow, WeakenedText, CountdownHint, WarningAlpha, Mathf.Round(22f + line * 3.2f), p);

    // A speaker's card: their head, their name and a line (and a fainter line under it, if any) on a
    // dark card with a gold rim, centred across the screen with its top at y.
    private static void DrawCard(Speaker speaker, string name, Color nameColour, string text, string hint, float alpha, float y, int p)
    {
        if (alpha <= 0f) return;
        Portrait art = DialoguePortraits.Get(speaker);
        float head = 22f * p;
        int rows = hint != null ? 3 : 2;
        float textWidth = Mathf.Max(PixelFont.Measure(name), Mathf.Max(PixelFont.Measure(text), hint != null ? PixelFont.Measure(hint) : 0)) * p;
        float textHeight = PixelFont.CapHeight * p * rows + p * 3f * (rows - 1);
        float width = head + p * 6f + textWidth + p * 12f;
        float height = Mathf.Max(head, textHeight) + p * 10f;
        var card = new Rect(Mathf.Round((Screen.width - width) * 0.5f), Mathf.Round(y), Mathf.Round(width), Mathf.Round(height));
        Color previous = GUI.color;
        GUI.color = new Color(Gold.r, Gold.g, Gold.b, alpha);
        GUI.DrawTexture(card, Texture2D.whiteTexture);
        GUI.color = new Color(0.05f, 0.07f, 0.12f, 0.94f * alpha);
        GUI.DrawTexture(new Rect(card.x + p, card.y + p, card.width - 2 * p, card.height - 2 * p), Texture2D.whiteTexture);
        GUI.color = previous;
        var box = new Rect(card.x + p * 6f, Mathf.Round(card.center.y - head * 0.5f), head, head);
        if (art.IsValid)
        {
            float aspect = art.UV.width * art.Texture.width / Mathf.Max(1f, art.UV.height * art.Texture.height);
            Rect fit = aspect >= 1f
                ? new Rect(box.x, box.yMax - box.height / aspect, box.width, box.height / aspect)
                : new Rect(box.center.x - box.width * aspect * 0.5f, box.y, box.width * aspect, box.height);
            Graphics.DrawTexture(fit, art.Texture, art.UV, 0, 0, 0, 0, new Color(0.5f, 0.5f, 0.5f, 0.5f * alpha));
        }
        float x = box.xMax + p * 6f;
        float top = card.y + Mathf.Round((card.height - textHeight) * 0.5f);
        float row = PixelFont.CapHeight * p + p * 3f;
        Color shadow = new Color(0f, 0f, 0f, 0.9f * alpha);
        PixelFont.Draw(new Vector2(x, top), name, p, new Color(nameColour.r, nameColour.g, nameColour.b, alpha), shadow);
        PixelFont.Draw(new Vector2(x, top + row), text, p, new Color(1f, 1f, 1f, alpha), shadow);
        if (hint != null)
            PixelFont.Draw(new Vector2(x, top + row * 2f), hint, p,
                new Color(MouseTrapWalls.SpiritLight.r, MouseTrapWalls.SpiritLight.g, MouseTrapWalls.SpiritLight.b, 0.85f * alpha), shadow);
    }

    // What the light, or the spirit called on, will do this turn: its name in its colour over the
    // spirits, and a line on what it does under that (red for a moment when the aim won't take it).
    private void DrawPower(int p)
    {
        float edge = 14f * InteractPrompt.UIScale();
        int stage = CurrentStage == Stage.Island ? 0 : 1;
        int power = FreeWalls > 0 ? -1 : Selected;
        string title, hint;
        Color colour;
        if (FreeWalls > 0)
        {
            title = (Hunting ? "FREE FLARES: " : "FREE WALLS: ") + FreeWalls;
            hint = "HE WAITS WHILE YOU PLACE THEM";
            colour = MouseTrapMarks.AntelopeGold;
        }
        else if (power < 0 && Hunting)
        {
            title = "LIGHTHOUSE: FLARE";
            hint = FlareHint;
            colour = Gold;
        }
        else if (power < 0)
        {
            // The plain wall of light is only labelled on the island, to point out the spirits;
            // on the sea and in the fog it goes unlabelled.
            if (CurrentStage != Stage.Island) return;
            title = "LIGHTHOUSE: WALL OF LIGHT";
            hint = "OR CALL ON A SPIRIT WITH [1-4]";
            colour = Gold;
        }
        else
        {
            title = SpiritNames[power] + ": " + PowerNames[power, stage];
            hint = PowerHints[power, stage];
            colour = SpiritColour(power);
        }
        Color hintColour = refused > 0f ? RefusedRed : new Color(1f, 1f, 1f, 0.85f);
        float line = (PixelFont.CapHeight + 5) * p;
        // Over the spirits' row (their keys stand just above their heads).
        float top = Screen.height - edge - 22f * p - 7f * p - (PixelFont.CapHeight + 6) * p - 9f * p - line * 2f;
        Color shadow = new Color(0f, 0f, 0f, 0.9f);
        PixelFont.Draw(new Vector2(Mathf.Round(edge), Mathf.Round(top)), title, p, colour, shadow);
        PixelFont.Draw(new Vector2(Mathf.Round(edge), Mathf.Round(top + line)), hint, p, hintColour, shadow);
    }

    // The antelope's three-sided die, big in the middle: tumbling through its faces, then showing
    // the one it landed on, with what that means under it.
    private void DrawDie(int p)
    {
        if (dieFaces == null || dieFaces.Length != 3 || dieFaces[0] == null)
            dieFaces = new[] { TwentyOneDieArt.Face(1), TwentyOneDieArt.Face(2), TwentyOneDieArt.Face(3) };
        bool landed = phaseTime >= RollTime;
        int face = landed ? Mathf.Clamp(LastRoll, 1, 3) : 1 + Mathf.FloorToInt(phaseTime / 0.08f) % 3;
        float size = 32f * p * 2f;
        float wobble = landed ? 0f : Mathf.Sin(phaseTime * 40f) * 6f * p;
        var box = new Rect(Mathf.Round((Screen.width - size) * 0.5f + wobble), Mathf.Round(Screen.height * 0.42f - size * 0.5f), size, size);
        GUI.DrawTexture(box, dieFaces[face - 1]);
        if (!landed) return;
        string said = LastRoll <= 1 ? DratText : LastRoll + " FREE WALLS!";
        Centred(box.yMax + 6f * p, said, p * 2, LastRoll <= 1 ? RefusedRed : MouseTrapMarks.AntelopeGold);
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
    // The guardians' spirits, bottom-left, each with its key over it and a pip for each time it can
    // still be called on this stage under it. They hover there through the game in a faint halo; the
    // one called on lifts and glows in its own colour; a spent one is dim. When the light is locked
    // in they all charge up one after another (lifting, trembling and brightening as the halo grows,
    // motes rising off them) until the lightning goes, then flash and settle back; a spirit's own
    // power charges just that spirit.
    private void DrawSpirits(int p)
    {
        if (halo == null) halo = MakeHalo();
        float edge = 14f * InteractPrompt.UIScale();
        float size = 22f * p, gap = 9f * p;
        float charge = Charge;
        float flash = impacted && CurrentPhase == Phase.Striking ? Mathf.Clamp01(1f - (phaseTime - impactTime) / SpiritFlashTime) : 0f;
        float clock = Time.realtimeSinceStartup;
        float rowY = Screen.height - edge - size - 7f * p;
        Color shadow = new Color(0f, 0f, 0f, 0.9f);
        Color previous = GUI.color;
        for (int i = 0; i < Spirits.Length; i++)
        {
            Portrait art = DialoguePortraits.Get(Spirits[i]);
            if (!art.IsValid) continue;
            float own = casting < 0
                ? Mathf.Clamp01((charge - i * SpiritStagger) / (1f - (Spirits.Length - 1) * SpiritStagger))
                : casting == i ? charge : 0f;
            float power = Mathf.Max(own, casting < 0 || casting == i ? flash : 0f);
            bool chosen = Selected == i && FreeWalls == 0;
            bool spent = UsesLeft(i) <= 0;
            float lift = chosen ? 5f * p : 0f;
            float x = edge + i * (size + gap) + own * p * Mathf.Sin(clock * 70f + i * 2.1f);
            float y = rowY + Mathf.Sin(clock * 2.2f + i * 1.3f) * p - own * 4f * p - lift;
            var box = new Rect(Mathf.Round(x), Mathf.Round(y), size, size);
            // A faint halo even at rest, so the dark Panther reads against the night sea.
            float glow = Mathf.Max(power, chosen ? 0.6f : 0f);
            float grow = size * (1.1f + 0.4f * glow + 0.06f * power * Mathf.Sin(clock * 30f + i));
            Color tint = chosen ? SpiritColour(i) : SpiritGlow;
            GUI.color = new Color(tint.r, tint.g, tint.b, (spent ? 0.08f : 0.22f) + 0.63f * glow);
            GUI.DrawTexture(new Rect(Mathf.Round(box.center.x - grow * 0.5f), Mathf.Round(box.center.y - grow * 0.5f), grow, grow), halo);
            // The head, its trimmed art fitted to the box on its bottom edge: its own colours at
            // rest, up to twice as bright charged (Graphics.DrawTexture's neutral colour is 0.5).
            float aspect = art.UV.width * art.Texture.width / Mathf.Max(1f, art.UV.height * art.Texture.height);
            Rect fit = aspect >= 1f
                ? new Rect(box.x, box.yMax - box.height / aspect, box.width, box.height / aspect)
                : new Rect(box.center.x - box.width * aspect * 0.5f, box.y, box.width * aspect, box.height);
            float bright = spent ? 0.22f : Mathf.Lerp(0.5f, 1f, Mathf.Max(power, chosen ? 0.5f : 0f));
            Graphics.DrawTexture(fit, art.Texture, art.UV, 0, 0, 0, 0, new Color(bright, bright, bright, spent ? 0.3f : Mathf.Lerp(0.44f, 0.5f, power)));
            // Its key over it, and its pips under it.
            string key = (i + 1).ToString();
            Color keyColour = chosen ? SpiritColour(i) : new Color(1f, 1f, 1f, spent ? 0.3f : 0.85f);
            PixelFont.Draw(new Vector2(Mathf.Round(box.center.x - PixelFont.Measure(key) * p * 0.5f), Mathf.Round(rowY - lift - (PixelFont.CapHeight + 4) * p)), key, p, keyColour, shadow);
            int most = PowerUses[i], left = UsesLeft(i);
            for (int k = 0; k < most; k++)
            {
                GUI.color = k < left ? SpiritColour(i) : new Color(1f, 1f, 1f, 0.18f);
                float px = box.center.x + (k - (most - 1) * 0.5f) * 4f * p - p;
                GUI.DrawTexture(new Rect(Mathf.Round(px), Mathf.Round(rowY + size + 3f * p), 2f * p, 2f * p), Texture2D.whiteTexture);
            }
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
