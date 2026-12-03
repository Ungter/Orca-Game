using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// The story around the minigames (StoryScript, from the Game Script 2nd Draft): Orca waits by the
// dock while the boat comes in, greets the player once they are ashore (StoryScript.Arrival), asks
// their name and whether he may show them around. Either way he comes along and joins every
// conversation: accepted, he leads the player to whoever the story needs next; declined, he follows
// them (and the doors' beacons light the way instead). It also plays the conversations that belong
// to no one character: "Anything?" once every guardian's clue is found, the riddle the Orca statue's
// anagram spells (A SAILOR'S NIGHT GUIDE: the lighthouse, back to the dock for the boat, see
// DockGuide), and the stranger waiting on the lighthouse island (OnFerryLanded).
[DefaultExecutionOrder(-60)]
public class StoryDirector : MonoBehaviour
{
    public const string DefaultName = "Alethi";
    public static readonly string[] ClueWords = { "LOSS", "AIR", "THING", StoryScript.PantherWord };
    // How long the stranger takes to fade away once the confrontation is over.
    public const float VillainFade = 1.2f;
    // His height on the lighthouse island, and how far inland from the landing he stands.
    public const float VillainHeight = 2f;
    public const float VillainDistance = 5f;

    private static string playerName = DefaultName;
    private static bool following;

    public static StoryDirector Current { get; private set; }
    public static string PlayerName => playerName;
    // Orca travels with the player and speaks up in conversations.
    public static bool OrcaFollowing => following;
    // The player answered Orca's offer with NO: the doors' beacons light the way instead of him.
    public static bool ExploringAlone { get; private set; }
    public static bool IsTalking => Current != null && Current.runner.IsActive;

    public bool HasArrived { get; private set; }
    public bool OrcaWaitsAtStatue { get; private set; }
    public bool HasMetAtStatue { get; private set; }
    // Orca has asked "Anything?" once every clue was in the bag.
    public bool HasSaidAllHints { get; private set; }
    // The statue's riddle has been read; from then on the way leads back to the dock.
    public bool HasReadRiddle { get; private set; }
    public bool SolvedRiddleAlone { get; private set; }
    // The stranger on the lighthouse island has had his say.
    public bool HasConfronted { get; private set; }
    public GameObject Villain => villain;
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
    private GameObject villain;
    private float villainFade = -1f;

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

    private void Awake()
    {
        Current = this;
        if (GetComponent<DockGuide>() == null) gameObject.AddComponent<DockGuide>();
        playerName = DefaultName;
        following = false;
        ExploringAlone = false;
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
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

        if (runner.IsActive)
        {
            DialogueInput input = DialogueInput.Read();
            if (input.Escape && runner.Escapable && runner.IsWaiting && runner.CurrentState == DialogueRunner.State.Waiting)
                runner.Stop();
            else runner.Tick(Time.unscaledDeltaTime, input);
            return;
        }

        FadeVillain();
        if (!HasArrived && sawTitle && player != null && !Interactables.Busy) BeginArrival();
        else if (HasArrived && !HasSaidAllHints && following && !Interactables.Busy && HoldsEveryClue()) SayAllHints();
        else if (HasArrived && !following && !OrcaWaitsAtStatue && HoldsEveryClue()) WaitAtStatue();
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
    public static bool BeginRiddle()
    {
        StoryDirector story = Current;
        if (story == null) return false;
        story.runner.Escapable = false;
        story.runner.Play(Speaker.Orca, StoryScript.RiddleRead, null, StoryScript.RiddleChoices, choice =>
        {
            story.SolvedRiddleAlone = choice == 0;
            story.HasReadRiddle = true;
            story.runner.Play(Speaker.Orca, StoryScript.Concat(choice == 0 ? StoryScript.RiddleSolved : StoryScript.RiddleHelped,
                StoryScript.BackToTheDock), () => story.runner.Escapable = true);
        });
        return true;
    }

    // The ferry has put the player ashore (inland: the way into the island from the landing).
    // Orca crosses with them; the first time on the lighthouse island, once the statue's riddle is
    // read, the stranger is waiting there.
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

    private void Confront(Vector3 landing, Vector3 inland)
    {
        HasConfronted = true;
        ShowVillain(landing + inland * VillainDistance);
        runner.Escapable = false;
        runner.Play(Speaker.Villain, StoryScript.LighthouseConfrontation, () =>
        {
            runner.Escapable = true;
            villainFade = 0f;
        });
    }

    // The stranger (Al Cachud's sprite) standing on the island, turned to the camera.
    private void ShowVillain(Vector3 at)
    {
        DialoguePortraitSet set = Resources.Load<DialoguePortraitSet>(DialoguePortraits.SetResource);
        DialoguePortraitSet.Entry entry = set != null ? set.Find(Speaker.Villain) : null;
        if (entry == null || entry.sprite == null) return;
        if (Physics.Raycast(at + Vector3.up * 20f, Vector3.down, out RaycastHit ground, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            at = ground.point;
        villain = new GameObject("Stranger");
        SceneManager.MoveGameObjectToScene(villain, gameObject.scene);
        var figure = villain.AddComponent<SpriteRenderer>();
        figure.sprite = entry.sprite;
        Bounds size = entry.sprite.bounds;
        float scale = VillainHeight / Mathf.Max(size.size.y, 0.01f);
        villain.transform.localScale = Vector3.one * scale;
        villain.transform.position = at + Vector3.up * (-size.min.y * scale);
        villainFade = -1f;
        FaceCamera();
    }

    private void FadeVillain()
    {
        if (villain == null) return;
        FaceCamera();
        if (villainFade < 0f) return;
        villainFade += Time.unscaledDeltaTime;
        SpriteRenderer figure = villain.GetComponent<SpriteRenderer>();
        figure.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(villainFade / VillainFade));
        if (villainFade < VillainFade) return;
        Destroy(villain);
        villain = null;
    }

    private void FaceCamera()
    {
        Camera view = Camera.main;
        if (view == null || villain == null) return;
        Vector3 facing = villain.transform.position - view.transform.position;
        facing.y = 0f;
        if (facing.sqrMagnitude > 0.01f) villain.transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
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
    // Orca statue and finally the boat at the dock, for the lighthouse.
    public bool TryGetDestination(out Vector3 goal)
    {
        goal = default;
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
        if (!runner.IsActive) return;
        int depth = GUI.depth;
        GUI.depth = -900;
        runner.Draw();
        GUI.depth = depth;
    }
}
