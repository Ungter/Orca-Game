using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// The story around the minigames (StoryScript, from the Game Script 2nd Draft): Orca waits by the
// dock while the boat comes in, greets the player once they are ashore (StoryScript.Arrival), asks
// their name and whether he may show them around. Either way he comes along and joins every
// conversation: accepted, he leads the player to whoever the story needs next; declined, he follows
// them (and the doors' beacons light the way instead). It also plays the conversations that belong
// to no one character: "Anything?" once every guardian's clue is found, Ollie loitering by the Orca
// statue (StatueOllie) from the player's first talk with a second guardian until they go to solve
// its anagram, the riddle the anagram leads to (a card with the poem, RiddleCard, then the reading:
// the lighthouse, back to the dock for the boat, see DockGuide), and Ollie waiting with the orb on
// the lighthouse island (OnFerryLanded): his confrontation, his getaway in a blue blast
// (OllieVanish), and Orca leaving to gather the guardians, so the player goes up alone.
[DefaultExecutionOrder(-60)]
public class StoryDirector : MonoBehaviour
{
    public const string DefaultName = "Alethi";
    public static readonly string[] ClueWords = { "LOSS", "AIR", "THING", StoryScript.PantherWord };
    // How far inland from the lighthouse island's landing Ollie stands.
    public const float OllieDistance = 5f;
    // How often (seconds) the director checks whether Ollie should be at the statue.
    public const float StatueCheckInterval = 0.5f;

    private static string playerName = DefaultName;
    private static bool following;

    public static StoryDirector Current { get; private set; }
    public static string PlayerName => playerName;
    // Orca travels with the player and speaks up in conversations.
    public static bool OrcaFollowing => following;
    // The player answered Orca's offer with NO: the doors' beacons light the way instead of him.
    public static bool ExploringAlone { get; private set; }
    // A conversation, the riddle's card or Ollie's getaway holds the screen: the player stays put.
    public static bool IsTalking => Current != null && (Current.runner.IsActive || Current.riddleCard != null || Current.vanish != null);

    public bool HasArrived { get; private set; }
    public bool OrcaWaitsAtStatue { get; private set; }
    public bool HasMetAtStatue { get; private set; }
    // Orca has asked "Anything?" once every clue was in the bag.
    public bool HasSaidAllHints { get; private set; }
    // The statue's riddle has been read; from then on the way leads back to the dock.
    public bool HasReadRiddle { get; private set; }
    public bool SolvedRiddleAlone { get; private set; }
    // Ollie on the lighthouse island has had his say (and got away, once OllieVanish is over).
    public bool HasConfronted { get; private set; }
    // After Ollie's getaway Orca has gone to gather the guardians: he no longer travels along.
    public bool OrcaHasLeft { get; private set; }
    // Ollie by the statue (null while he isn't there), and whether he has left it for good.
    public StatueOllie StatueOllie => statueOllie;
    public bool StatueOllieGone { get; private set; }
    // Ollie on the lighthouse island, until he vanishes.
    public OllieFigure LighthouseOllie => lighthouseOllie;
    // The riddle's card while it is up, and Ollie's getaway while it plays.
    public RiddleCard RiddleCard => riddleCard;
    public OllieVanish Vanish => vanish;
    public OrcaSpirit Orca => orca;
    public DialogueRunner Runner => runner;

    private readonly DialogueRunner runner = new DialogueRunner();
    private OrcaSpirit orca;
    private Transform player;
    private bool sawTitle;
    private float nextGuide;
    private CachudCallout cachud;
    private AlchemistEncounter alchemist;
    private MagicianEncounter magician;
    private TalkInteractable grave;
    private DigSite dig;
    private DolphinWordPuzzle statue;
    private LighthouseFerry ferry;
    private StatueOllie statueOllie;
    private float nextStatueCheck;
    // Iguana's door has opened at least once (her first conversation has started).
    private bool metIguana;
    private RiddleCard riddleCard;
    private OllieFigure lighthouseOllie;
    private OllieVanish vanish;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Current = null;
        playerName = DefaultName;
        following = false;
        ExploringAlone = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) Bootstrap();
    }

    // Gameplay scenes only (the ones with a follow camera), once per load.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<CameraFollow>() != null && FindAnyObjectByType<StoryDirector>() == null)
            new GameObject("Story director", typeof(StoryDirector));
    }

    // Blank or unprintable names fall back to Alethi.
    public static void SetPlayerName(string name)
    {
        string clean = "";
        foreach (char c in (name ?? "").Trim())
            if (PixelFont.HasGlyph(c) && clean.Length < DialogueRunner.MaxNameLength) clean += c;
        playerName = clean.Trim().Length > 0 ? clean.Trim() : DefaultName;
    }

    public static void SetFollowing(bool on)
    {
        following = on;
        if (Current == null || Current.orca == null) return;
        if (on) Current.orca.Follow();
    }

    // A conversation over the game itself. False (and nothing played) without a director.
    public static bool Say(Speaker npc, DialogueLine[] lines, Action done = null)
    {
        if (Current == null) return false;
        Current.runner.Play(npc, lines, done);
        return true;
    }

    // Orca waiting at the statue speaks first; then the statue opens. True when it did.
    public static bool InterceptStatue(Action open)
    {
        StoryDirector story = Current;
        if (story == null || !story.OrcaWaitsAtStatue || story.HasMetAtStatue || story.runner.IsActive) return false;
        story.runner.Escapable = false;
        story.runner.Play(Speaker.Orca, StoryScript.StatueMeeting, () =>
        {
            story.HasMetAtStatue = true;
            SetFollowing(true);
            open?.Invoke();
        });
        return true;
    }

    // E at Ollie by the statue: his lines in the story's box (Esc leaves them). Repeatable.
    public static bool TalkToOllie()
    {
        StoryDirector story = Current;
        if (story == null || story.statueOllie == null || IsTalking) return false;
        story.runner.Escapable = true;
        story.runner.Play(Speaker.Ollie, StoryScript.OllieAtStatue);
        return true;
    }

    // The statue is opening to be solved (DolphinWordPuzzle): Ollie, if he is there, leaves for good.
    public static void OnStatueOpened()
    {
        StoryDirector story = Current;
        if (story != null && story.statueOllie != null) story.DismissStatueOllie();
    }

    private void Awake()
    {
        Current = this;
        if (GetComponent<DockGuide>() == null) gameObject.AddComponent<DockGuide>();
        playerName = DefaultName;
        following = false;
        ExploringAlone = false;
    }

    // Ollie's figures hang under the director, so they go with it; Orca and the getaway are cleared here.
    private void OnDestroy()
    {
        if (Current == this) Current = null;
        vanish?.Dispose();
        vanish = null;
        if (orca == null) return;
        if (Application.isPlaying) Destroy(orca.gameObject);
        else DestroyImmediate(orca.gameObject);
    }

    private void Update()
    {
        if (GameplayDebugMenu.BlocksInput || PauseMenu.IsPaused) return;
        if (player == null) player = Interactables.FindPlayer();
        if (orca == null && TitleScreen.ActiveVoyage != null) SpawnAtDock(TitleScreen.ActiveVoyage);
        if (TitleScreen.IsOpen)
        {
            sawTitle = true;
            return;
        }
        Guide();
        if (AlchemistEncounter.IsOpen) metIguana = true;
        if (Time.unscaledTime >= nextStatueCheck)
        {
            nextStatueCheck = Time.unscaledTime + StatueCheckInterval;
            RefreshStatueOllie();
        }

        if (riddleCard != null)
        {
            TickRiddle(Time.unscaledDeltaTime, DialogueInput.Read());
            return;
        }
        if (vanish != null)
        {
            StepVanish(Time.unscaledDeltaTime);
            return;
        }
        if (runner.IsActive)
        {
            DialogueInput input = DialogueInput.Read();
            if (input.Escape && runner.Escapable && runner.IsWaiting && runner.CurrentState == DialogueRunner.State.Waiting)
                runner.Stop();
            else runner.Tick(Time.unscaledDeltaTime, input);
            return;
        }

        if (!HasArrived && sawTitle && player != null && !Interactables.Busy) BeginArrival();
        else if (HasArrived && !HasSaidAllHints && following && !Interactables.Busy && HoldsEveryClue()) SayAllHints();
        // Orca gone to gather the guardians does not come back to wait at the statue.
        else if (HasArrived && !following && !OrcaHasLeft && !OrcaWaitsAtStatue && HoldsEveryClue()) WaitAtStatue();
    }

    // Puts Ollie by the statue once the player has started talking to a second guardian (Antelope
    // out of his door, Iguana's door opened, Panther visited, or their clue already in the bag), and
    // takes him away for good once the anagram is solved. Public so tests can drive it.
    public void RefreshStatueOllie()
    {
        if (StatueOllieGone) return;
        if (statue == null) statue = FindAnyObjectByType<DolphinWordPuzzle>();
        if (statue == null) return;
        if (statue.IsSolved || statue.HasReadRiddle || HasReadRiddle)
        {
            DismissStatueOllie();
            return;
        }
        if (statueOllie != null || GuardiansMet() < 2) return;
        Vector3 from = player != null ? player.position : statue.transform.position + Vector3.back;
        Vector3 at = StatueOllie.SpotBesideStatue(statue.Bounds, from, player);
        OllieFigure figure = OllieFigure.Create(transform, at, Speaker.Ollie, "Ollie by the statue");
        if (figure == null) return;
        // Lit like the player, so he darkens in shadow as they do.
        figure.gameObject.AddComponent<SpriteLightTint>();
        statueOllie = figure.gameObject.AddComponent<StatueOllie>();
    }

    // How many guardians the player has at least started talking to.
    public int GuardiansMet()
    {
        if (cachud == null) cachud = FindAnyObjectByType<CachudCallout>();
        if (alchemist == null) alchemist = FindAnyObjectByType<AlchemistEncounter>();
        if (magician == null) magician = FindAnyObjectByType<MagicianEncounter>();
        if (AlchemistEncounter.IsOpen) metIguana = true;
        int met = 0;
        if (cachud != null && cachud.HasComeOut || StoryScript.HasHeardFrom(StoryScript.Guardian.Antelope)) met++;
        if (metIguana || alchemist != null && (alchemist.HasHeardIntroduction || alchemist.HasGivenLetter) ||
            StoryScript.HasHeardFrom(StoryScript.Guardian.Iguana)) met++;
        if (magician != null && magician.HasVisited || StoryScript.HasHeardFrom(StoryScript.Guardian.Panther)) met++;
        return met;
    }

    private void DismissStatueOllie()
    {
        StatueOllieGone = true;
        if (statueOllie == null) return;
        if (Application.isPlaying) Destroy(statueOllie.gameObject);
        else DestroyImmediate(statueOllie.gameObject);
        statueOllie = null;
    }

    // Every guardian heard from: Orca asks, and the player heads for the statue.
    private void SayAllHints()
    {
        HasSaidAllHints = true;
        runner.Escapable = true;
        runner.Play(Speaker.Orca, StoryScript.AllHints);
    }

    // The solved anagram spells A SAILOR'S NIGHT GUIDE: the player either has it or Orca helps
    // (StoryScript.RiddleChoices); either way the lighthouse is next, by the boat at the dock.
    // First the riddle comes up on its card (RiddleCard); putting it away reads it out.
    public static bool BeginRiddle()
    {
        StoryDirector story = Current;
        if (story == null) return false;
        story.riddleCard = new RiddleCard();
        return true;
    }

    // One frame of the riddle's card; once it is put away the reading starts. Public so tests can drive it.
    public void TickRiddle(float deltaTime, DialogueInput input)
    {
        if (riddleCard == null || !riddleCard.Tick(deltaTime, input)) return;
        riddleCard = null;
        ReadRiddle();
    }

    private void ReadRiddle()
    {
        runner.Escapable = false;
        runner.Play(Speaker.Orca, StoryScript.RiddleRead, null, StoryScript.RiddleChoices, choice =>
        {
            SolvedRiddleAlone = choice == 0;
            HasReadRiddle = true;
            runner.Play(Speaker.Orca, StoryScript.Concat(choice == 0 ? StoryScript.RiddleSolved : StoryScript.RiddleHelped,
                StoryScript.BackToTheDock), () => runner.Escapable = true);
        });
    }

    // The ferry has put the player ashore (inland: the way into the island from the landing).
    // Orca crosses with them (until he has left to gather the guardians); the first time on the
    // lighthouse island, once the statue's riddle is read, Ollie is waiting there with the orb.
    public static void OnFerryLanded(Vector3 landing, Vector3 inland, bool atLighthouse)
    {
        StoryDirector story = Current;
        if (story == null) return;
        inland.y = 0f;
        inland = inland.sqrMagnitude > 0.01f ? inland.normalized : Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, inland);
        // Orca who travelled beside the boat just carries on following from where he is (no snap);
        // one who did not come along (waiting somewhere, or not made yet) is brought across.
        if (following && story.orca != null && story.orca.IsEscorting)
        {
            story.orca.EndEscort();
            story.orca.Follow();
        }
        else if (following) story.BringOrca(landing + inland * 2f + side * 1.2f);
        if (atLighthouse && story.HasReadRiddle && !story.HasConfronted) story.Confront(landing, inland);
    }

    private void BringOrca(Vector3 at)
    {
        if (player == null) player = Interactables.FindPlayer();
        if (orca != null)
        {
            if (Application.isPlaying) Destroy(orca.gameObject);
            else DestroyImmediate(orca.gameObject);
        }
        orca = OrcaSpirit.Create(gameObject.scene, at, player);
        orca.Follow();
    }

    // Ollie with the orb (OllieWithOrb's sprite) stands inland of the landing and has his say; the
    // last line closes the box and his getaway plays (OllieVanish), then LighthouseAfterVanish, and
    // Orca leaves to gather the guardians. Nothing in it can be skipped or escaped.
    private void Confront(Vector3 landing, Vector3 inland)
    {
        HasConfronted = true;
        Vector3 at = landing + inland * OllieDistance;
        if (Physics.Raycast(at + Vector3.up * 20f, Vector3.down, out RaycastHit ground, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            at = ground.point;
        lighthouseOllie = OllieFigure.Create(transform, at, Speaker.OllieWithOrb, "Ollie at the lighthouse");
        // The view swings round to him (the follow camera eases there).
        Camera view = Camera.main;
        CameraFollow follow = view != null ? view.GetComponent<CameraFollow>() : null;
        if (follow != null) follow.LookTowards(at);
        runner.Escapable = false;
        runner.Play(Speaker.OllieWithOrb, StoryScript.LighthouseConfrontation, () =>
            vanish = new OllieVanish(lighthouseOllie, at, transform, gameObject.scene));
    }

    // One frame of Ollie's getaway; once it is over Orca calls after the player. Public so tests can drive it.
    public void StepVanish(float deltaTime)
    {
        if (vanish == null) return;
        vanish.Step(deltaTime);
        if (!vanish.IsDone) return;
        vanish.Dispose();
        vanish = null;
        lighthouseOllie = null;
        runner.Escapable = false;
        runner.Play(Speaker.Orca, StoryScript.LighthouseAfterVanish, OrcaLeaves);
    }

    // Orca goes to gather the guardians: he fades away and no longer travels along, so the player
    // climbs the lighthouse alone (the ferry, the final game and the ending carry on without him).
    private void OrcaLeaves()
    {
        runner.Escapable = true;
        OrcaHasLeft = true;
        SetFollowing(false);
        if (orca != null) orca.Vanish();
    }

    private void SpawnAtDock(OpeningVoyage voyage)
    {
        Vector3 inland = voyage.Inland - voyage.Landing;
        inland.y = 0f;
        Vector3 at = voyage.Landing + inland.normalized * 3.5f + Vector3.Cross(Vector3.up, inland.normalized) * 0.8f;
        orca = OrcaSpirit.Create(gameObject.scene, at, player);
    }

    public void BeginArrival()
    {
        HasArrived = true;
        if (orca == null && player != null)
        {
            Camera view = Camera.main;
            Vector3 ahead = view != null ? Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized : Vector3.forward;
            orca = OrcaSpirit.Create(gameObject.scene, player.position + ahead * 3f, player);
        }
        runner.Escapable = false;
        runner.Play(Speaker.Orca, StoryScript.Arrival, null, StoryScript.AcceptHelp, AnswerHelp);
    }

    public void AnswerHelp(int choice)
    {
        bool accepted = choice == 0;
        ExploringAlone = !accepted;
        runner.Escapable = false;
        runner.Play(Speaker.Orca, accepted ? StoryScript.HelpAccepted : StoryScript.HelpDeclined, () =>
        {
            runner.Escapable = true;
            SetFollowing(true);
        });
    }

    // While Orca travels along, he leads the way to the story's next stop; with nowhere to lead
    // (the potion hunt, the lighthouse island), or for a player who wanted to explore on their
    // own, he follows the player instead.
    private void Guide()
    {
        if (!following || orca == null || orca.CurrentMode == OrcaSpirit.Mode.Vanishing) return;
        // Crossing by ferry (and gliding back afterwards) he is beside the boat, not leading or following.
        if (orca.IsEscorting || orca.IsRejoining || LighthouseFerry.IsSailing) return;
        if (Time.unscaledTime < nextGuide) return;
        nextGuide = Time.unscaledTime + 0.5f;
        if (!ExploringAlone && TryGetDestination(out Vector3 goal)) orca.Lead(goal);
        else if (orca.CurrentMode != OrcaSpirit.Mode.Following) orca.Follow();
    }

    // The next stop: Antelope (and the fountain for his dice, then the game of 21), Iguana (her book
    // by the statue, then back with the potions), Panther (his grave, the dig site for his wand, then his trick), the
    // Orca statue and finally the boat at the dock, for the lighthouse. Nowhere once Orca has left
    // to gather the guardians.
    public bool TryGetDestination(out Vector3 goal)
    {
        goal = default;
        if (OrcaHasLeft) return false;
        FindStops();
        InventorySystem inventory = InventorySystem.instance;
        bool Has(string item) => inventory != null && inventory.Contains(item);

        if (cachud != null && cachud.isActiveAndEnabled)
        {
            if (!cachud.HasRequestedDice) return At(cachud.MeetingPoint, out goal);
            if (!cachud.HasDice && !Has(CachudCallout.DiceItemName))
            {
                PickupItem dice = FindPickup(CachudCallout.DiceItemName);
                if (dice != null) return At(dice.transform.position, out goal);
            }
            else if (!cachud.HasDice || inventory == null || !inventory.HasRevealedWord(TwentyOneGame.Keyword))
                return At(cachud.MeetingPoint, out goal);
        }

        ClueMinigame clue = ClueMinigame.Current;
        if (alchemist != null)
        {
            // Her book, while she waits for it and it still lies by the statue.
            if (alchemist.WantsBook && !Has(AlchemistEncounter.BookItemName))
            {
                PickupItem book = FindPickup(AlchemistEncounter.BookItemName);
                if (book != null) return At(book.transform.position, out goal);
            }
            if (!alchemist.HasGivenLetter || clue != null && clue.IsFound) return At(alchemist.transform.position, out goal);
            // The hunt itself is the player's to lead.
            if (clue != null && !clue.IsDelivered) return false;
        }

        if (magician != null)
        {
            if (!magician.HasRequestedWand) return At(magician.transform.position, out goal);
            if (!magician.HasWand && !Has(MagicianEncounter.WandItemName))
            {
                if (grave != null && !grave.HasSpoken) return At(grave.transform.position, out goal);
                if (dig != null && !dig.IsDug) return At(dig.transform.position, out goal);
                PickupItem wand = FindPickup(MagicianEncounter.WandItemName);
                if (wand != null) return At(wand.transform.position, out goal);
            }
            if (!magician.HasRevealedSecret) return At(magician.transform.position, out goal);
        }

        if (statue != null && !statue.HasReadRiddle) return At(statue.transform.position, out goal);

        if (ferry != null && ferry.IsReady && !ferry.AtLighthouse && !LighthouseFerry.IsSailing)
            return At(ferry.MainLanding, out goal);
        return false;
    }

    private static bool At(Vector3 point, out Vector3 goal)
    {
        goal = point;
        return true;
    }

    private void FindStops()
    {
        if (cachud == null) cachud = FindAnyObjectByType<CachudCallout>();
        if (alchemist == null) alchemist = FindAnyObjectByType<AlchemistEncounter>();
        if (magician == null) magician = FindAnyObjectByType<MagicianEncounter>();
        if (grave == null) grave = FindAnyObjectByType<TalkInteractable>();
        if (dig == null) dig = FindAnyObjectByType<DigSite>();
        if (statue == null) statue = FindAnyObjectByType<DolphinWordPuzzle>();
        if (ferry == null) ferry = FindAnyObjectByType<LighthouseFerry>();
    }

    private static PickupItem FindPickup(string item)
    {
        foreach (PickupItem pickup in FindObjectsByType<PickupItem>(FindObjectsSortMode.None))
            if (pickup.ItemName == item && pickup.isActiveAndEnabled) return pickup;
        return null;
    }

    public static bool HoldsEveryClue()
    {
        InventorySystem inventory = InventorySystem.instance;
        if (inventory == null) return false;
        foreach (string word in ClueWords) if (!inventory.HasRevealedWord(word)) return false;
        return true;
    }

    private void WaitAtStatue()
    {
        DolphinWordPuzzle statue = FindAnyObjectByType<DolphinWordPuzzle>();
        if (statue == null) return;
        OrcaWaitsAtStatue = true;
        Vector3 at = statue.OrcaWaitingSpot(player != null ? player.position : statue.transform.position);
        if (orca == null) orca = OrcaSpirit.Create(gameObject.scene, at, player);
        orca.WaitAt(at);
    }

    private void OnGUI()
    {
        if (!runner.IsActive && riddleCard == null) return;
        int depth = GUI.depth;
        GUI.depth = -900;
        if (riddleCard != null) riddleCard.Draw();
        else runner.Draw();
        GUI.depth = depth;
    }
}
