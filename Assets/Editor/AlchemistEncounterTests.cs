using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AlchemistEncounterTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject player;
    private GameObject door;
    private PickupItem letter;
    private PickupItem book;
    private Texture2D texture;
    private Sprite letterSprite;
    private AlchemistEncounter encounter;
    private InventorySystem inventory;

    [SetUp]
    public void SetUp()
    {
        player = new GameObject("Player") { tag = "Player" };
        inventory = player.AddComponent<InventorySystem>();
        typeof(InventorySystem).GetMethod("Awake", PrivateInstance).Invoke(inventory, null);
        // A 1 x 2 m door standing on the ground at (10, 0, 5).
        door = GameObject.CreatePrimitive(PrimitiveType.Cube);
        door.name = AlchemistEncounter.DoorName;
        door.transform.position = new Vector3(10f, 1f, 5f);
        door.transform.localScale = new Vector3(1f, 2f, 0.2f);
        texture = new Texture2D(4, 4);
        letterSprite = Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0f));
        var letterObject = new GameObject("Clue Letter", typeof(SpriteRenderer));
        letterObject.GetComponent<SpriteRenderer>().sprite = letterSprite;
        letter = letterObject.AddComponent<PickupItem>();
        var serialized = new SerializedObject(letter);
        serialized.FindProperty("itemName").stringValue = AlchemistEncounter.LetterItemName;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        book = new GameObject("Grimoire").AddComponent<PickupItem>();
        serialized = new SerializedObject(book);
        serialized.FindProperty("itemName").stringValue = AlchemistEncounter.BookItemName;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        Reinstall(book);
    }

    // A fresh entrance at the door, with the given book (or none).
    private void Reinstall(PickupItem withBook)
    {
        if (encounter != null)
        {
            encounter.Cancel();
            Object.DestroyImmediate(encounter.gameObject);
        }
        encounter = AlchemistEncounter.Install(door, letter, withBook);
        typeof(AlchemistEncounter).GetMethod("Awake", PrivateInstance).Invoke(encounter, null);
    }

    [TearDown]
    public void TearDown()
    {
        // Opening the sample scene has already destroyed the scene objects.
        if (encounter != null)
        {
            encounter.Cancel();
            Object.DestroyImmediate(encounter.gameObject);
        }
        if (letter != null) Object.DestroyImmediate(letter.gameObject);
        if (book != null) Object.DestroyImmediate(book.gameObject);
        if (door != null) Object.DestroyImmediate(door);
        if (player != null) Object.DestroyImmediate(player);
        Object.DestroyImmediate(letterSprite);
        Object.DestroyImmediate(texture);
    }

    [Test]
    public void TheEntranceStandsAtTheFootOfTheDoorAndHoldsTheLetterOutOfTheWorld()
    {
        Vector3 entrance = encounter.transform.position;
        Assert.AreEqual(10f, entrance.x, 1e-4f);
        Assert.AreEqual(0f, entrance.y, 1e-4f);
        Assert.AreEqual(5f, entrance.z, 1e-4f);
        Assert.IsFalse(letter.gameObject.activeSelf, "The letter can't be picked up before the alchemist gives it.");
        Assert.IsFalse(book.gameObject.activeSelf, "The grimoire only lies by the statue once she asks for it.");
        player.transform.position = new Vector3(12f, 0f, 5f);
        Assert.AreEqual(4f, encounter.InteractDistanceSqr(), 1e-3f);
        player.transform.position = new Vector3(13.1f, 0f, 5f);
        Assert.AreEqual(float.MaxValue, encounter.InteractDistanceSqr());
    }

    [Test]
    public void TheIntroductionSendsThePlayerForTheGrimoireAndTheLetterFollowsItsReturn()
    {
        encounter.Begin();
        Assert.IsTrue(AlchemistEncounter.IsOpen);
        Assert.IsTrue(Interactables.Busy);
        Assert.IsTrue(Interactables.BlocksMovement);
        foreach (DialogueLine line in StoryScript.IguanaMeeting)
        {
            RunUntil(AlchemistEncounter.Phase.Waiting);
            Assert.AreEqual(line.Text, encounter.CurrentLine);
            Assert.AreEqual(Speaker.Iguana, encounter.Runner.Npc);
            Assert.IsFalse(inventory.Contains(AlchemistEncounter.LetterItemName));
            Assert.IsFalse(book.gameObject.activeSelf, "The meeting ends before she asks for anything.");
            Advance();
        }
        Assert.AreEqual(StoryScript.GrimoireRequest[0].Text, encounter.CurrentLine);
        Assert.IsTrue(encounter.WantsBook);
        Assert.IsFalse(encounter.HasRequestedPotions, "The potions come after the grimoire.");
        Assert.IsTrue(book.gameObject.activeSelf, "Sent for it, the grimoire lies by the statue.");
        Assert.IsFalse(encounter.HasGivenLetter);
        ReadThrough();
        RunUntil(AlchemistEncounter.Phase.Idle);
        Assert.AreEqual(0, inventory.ItemCount(), "No letter without the grimoire.");

        encounter.Begin();
        RunUntil(AlchemistEncounter.Phase.Waiting);
        Assert.AreEqual(StoryScript.GrimoireStillMissing[0].Text, encounter.CurrentLine, "Without the grimoire she only asks after it.");
        ReadThrough();
        RunUntil(AlchemistEncounter.Phase.Idle);
        Assert.IsFalse(encounter.HasGivenLetter);

        Assert.IsTrue(book.Collect());
        encounter.Begin();
        Assert.AreEqual(StoryScript.GrimoireReturned(false)[0].Text, encounter.CurrentLine);
        Assert.IsFalse(inventory.Contains(AlchemistEncounter.BookItemName), "She takes her grimoire back.");
        Assert.IsTrue(encounter.HasReturnedBook);
        Assert.IsTrue(encounter.HasRequestedPotions);
        Assert.IsFalse(encounter.WantsBook);
        ReadLines(StoryScript.GrimoireReturned(false));
        Assert.AreEqual(StoryScript.LetterGiven[0].Text, encounter.CurrentLine);
        Assert.IsTrue(encounter.HasGivenLetter);
        Assert.AreEqual(AlchemistEncounter.LetterItemName, inventory.GetItem(0));
        Assert.AreEqual(letterSprite, inventory.GetSprite(0));
        ReadThrough();
        Assert.AreEqual(AlchemistEncounter.Phase.LeavingRoom, encounter.CurrentPhase);
        RunUntil(AlchemistEncounter.Phase.Idle);
        Assert.IsFalse(AlchemistEncounter.IsOpen);
        Assert.IsFalse(Interactables.Busy);
        Assert.IsFalse(letter.gameObject.activeSelf);

        encounter.Begin();
        RunUntil(AlchemistEncounter.Phase.Waiting);
        Assert.AreEqual(StoryScript.IguanaFarewell[0].Text, encounter.CurrentLine, "Without a hunt to check, she just says goodbye.");
        Advance();
        RunUntil(AlchemistEncounter.Phase.Idle);
        Assert.AreEqual(1, inventory.ItemCount(), "The letter is only given once.");
    }

    [Test]
    public void SheAsksForTheGrimoirePantherHidAroundTheIsland()
    {
        string request = string.Join(" ", System.Array.ConvertAll(StoryScript.GrimoireRequest, line => line.Text));
        StringAssert.Contains("grimoire", request);
        StringAssert.Contains("Panther", request);
        StringAssert.Contains("hid", request);
        StringAssert.Contains("Orca statue", request, "She hints at where it is, in her own words.");
        StringAssert.Contains("grimoire", StoryScript.GrimoireStillMissing[0].Text);
        StringAssert.Contains("Orca statue", StoryScript.GrimoireStillMissing[0].Text, "And again when the player comes back without it.");
        foreach (bool askedAboutOrb in new[] { false, true })
        {
            DialogueLine[] meeting = StoryScript.IguanaMeetingFor(askedAboutOrb);
            Assert.AreEqual(Speaker.Iguana, meeting[meeting.Length - 1].Speaker, "The meeting ends on Iguana's answer.");
            foreach (DialogueLine line in meeting)
            {
                StringAssert.DoesNotContain("grimoire", line.Text, "The meeting ends before any request.");
                StringAssert.DoesNotContain("potions", line.Text, "The meeting ends before any request.");
            }
            string potions = string.Join(" ", System.Array.ConvertAll(StoryScript.PotionsRequest(askedAboutOrb), line => line.Text));
            StringAssert.Contains("potions", potions);
            Assert.AreEqual(askedAboutOrb, potions.Contains("orb"), "Only a player who asked about the orb is promised more about it.");
            DialogueLine[] returned = StoryScript.GrimoireReturned(askedAboutOrb);
            StringAssert.Contains("grimoire", returned[0].Text);
            CollectionAssert.IsSubsetOf(System.Array.ConvertAll(StoryScript.PotionsRequest(askedAboutOrb), line => line.Text),
                System.Array.ConvertAll(returned, line => line.Text), "Taking the grimoire back, she asks for her potions.");
        }
    }

    // Whether the player asked about the orb is decided at the meeting (had they heard from another
    // guardian then?) and her later lines follow on from it, even if they have heard from one since.
    [TestCase(true)]
    [TestCase(false)]
    public void AskingAboutTheOrbAtTheMeetingCarriesIntoTheGrimoiresReturn(bool heardFromAntelopeFirst)
    {
        if (heardFromAntelopeFirst) inventory.RevealClueWords(StoryScript.AntelopeWords);
        encounter.Begin();
        ReadLines(StoryScript.IguanaMeetingFor(heardFromAntelopeFirst));
        Assert.AreEqual(heardFromAntelopeFirst, encounter.AskedAboutOrb);
        Assert.AreEqual(StoryScript.GrimoireRequest[0].Text, encounter.CurrentLine);
        encounter.Tick(0.01f, false, true);
        RunUntil(AlchemistEncounter.Phase.Idle);

        if (!heardFromAntelopeFirst) inventory.RevealClueWords(StoryScript.AntelopeWords);
        Assert.IsTrue(StoryScript.HasHeardFromAnother(StoryScript.Guardian.Iguana));
        Assert.IsTrue(book.Collect());
        encounter.Begin();
        Assert.AreEqual(heardFromAntelopeFirst, encounter.AskedAboutOrb, "Decided at the meeting, not now.");
        ReadLines(StoryScript.GrimoireReturned(heardFromAntelopeFirst));
        Assert.AreEqual(StoryScript.LetterGiven[0].Text, encounter.CurrentLine);
        Assert.IsTrue(encounter.HasGivenLetter);
    }

    [Test]
    public void ReturningTheGrimoireMakesRoomForTheLetterEvenInAFullBag()
    {
        HearIntroduction();
        Assert.AreEqual(StoryScript.GrimoireRequest[0].Text, encounter.CurrentLine);
        encounter.Tick(0.01f, false, true);
        RunUntil(AlchemistEncounter.Phase.Idle);
        Assert.IsTrue(book.gameObject.activeSelf, "Leaving early still leaves the grimoire out to find.");
        for (int i = 0; i < 100 && inventory.ItemCount() < inventory.SlotCount() - 1; i++) inventory.TryAdd("Filler " + i);
        Assert.IsTrue(book.Collect());
        Assert.IsTrue(inventory.IsFull());

        encounter.Begin();
        Assert.AreEqual(StoryScript.GrimoireReturned(false)[0].Text, encounter.CurrentLine);
        ReadLines(StoryScript.GrimoireReturned(false));
        Assert.AreEqual(StoryScript.LetterGiven[0].Text, encounter.CurrentLine);
        Assert.IsTrue(inventory.Contains(AlchemistEncounter.LetterItemName));
        Assert.IsFalse(inventory.Contains(AlchemistEncounter.BookItemName));
    }

    [Test]
    public void DebugCompletingTheHuntTakesTheGrimoireBackToo()
    {
        HearIntroduction();
        encounter.Tick(0.01f, false, true);
        RunUntil(AlchemistEncounter.Phase.Idle);
        Assert.IsTrue(book.Collect());
        var hunt = new GameObject("Potion hunt").AddComponent<ClueMinigame>();
        try
        {
            typeof(ClueMinigame).GetMethod("Awake", PrivateInstance).Invoke(hunt, null);
            typeof(ClueMinigame).GetMethod("OnEnable", PrivateInstance).Invoke(hunt, null);
            Assert.AreEqual(hunt, ClueMinigame.Current);
            Assert.IsTrue(encounter.DebugCompleteHunt());
            Assert.IsTrue(encounter.HasReturnedBook);
            Assert.IsFalse(encounter.WantsBook);
            Assert.IsFalse(inventory.Contains(AlchemistEncounter.BookItemName));
            Assert.IsTrue(inventory.Contains(AlchemistEncounter.LetterItemName));
        }
        finally
        {
            typeof(ClueMinigame).GetProperty("Current").SetValue(null, null);
            Object.DestroyImmediate(hunt.gameObject);
        }
    }

    // The grimoire lies in the crevice where the stairs meet the wall, just below the statue's plinth.
    [Test]
    public void SampleSceneHidesTheGrimoireInTheMoundUnderTheOrcaStatue()
    {
        string previousPath = SceneManager.GetActiveScene().path;
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
            PickupItem found = null;
            foreach (PickupItem item in Object.FindObjectsByType<PickupItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (item.ItemName == AlchemistEncounter.BookItemName) found = item;
            Assert.IsNotNull(found, "The scene has the Grimoire.");
            Assert.AreEqual("Grimoire", found.gameObject.name);
            Sprite art = found.GetComponent<SpriteRenderer>().sprite;
            Assert.IsNotNull(art);
            Assert.AreEqual("Assets/Sprites/Grimoire.png", AssetDatabase.GetAssetPath(art));
            Assert.AreEqual("Grimoire_0", art.name, "The top frame of the sheet.");
            var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/Sprites/Grimoire.png");
            Assert.AreEqual(SpriteImportMode.Multiple, importer.spriteImportMode);
            Assert.AreEqual(256f, importer.spritePixelsPerUnit);
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            GameObject statue = GameObject.Find("DolphinStatue");
            Vector3 offset = found.transform.position - statue.GetComponentInChildren<Renderer>().bounds.center;
            offset.y = 0f;
            Assert.Less(offset.magnitude, 10f, "It lies by the statue.");
            Assert.Less(found.transform.position.y, statue.GetComponentInChildren<Renderer>().bounds.min.y - 2f,
                "Down in the crevice, below the plinth's top.");
        }
        finally
        {
            if (!string.IsNullOrEmpty(previousPath))
                EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
            else
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }

    [Test]
    public void OrcaGreetsIguanaFirstAndSheAsksForHerPotions()
    {
        encounter.Begin();
        Assert.AreEqual("Iguana! My friend, it's good to see you.", encounter.CurrentLine);
        CollectionAssert.AreEqual(new[] { Speaker.Orca, Speaker.Player }, encounter.Runner.RightSide);
        Assert.IsTrue(System.Array.Exists(StoryScript.PotionsRequest(false), line => line.Text.Contains("potions")));
    }

    // Without a grimoire in the scene she asks for her potions straight after the meeting, then
    // hands over the letter.
    [Test]
    public void WithoutAGrimoireSheAsksForThePotionsRightAfterTheMeetingThenGivesTheLetter()
    {
        Reinstall(null);
        HearIntroduction();
        Assert.IsTrue(encounter.HasHeardIntroduction);
        Assert.IsTrue(encounter.HasRequestedPotions);
        Assert.IsFalse(encounter.WantsBook);
        Assert.AreEqual(StoryScript.PotionsRequest(false)[0].Text, encounter.CurrentLine);
        Assert.IsFalse(encounter.HasGivenLetter, "The letter only comes after the request.");
        ReadLines(StoryScript.PotionsRequest(false));
        Assert.AreEqual(StoryScript.LetterGiven[0].Text, encounter.CurrentLine);
        Assert.IsTrue(encounter.HasGivenLetter);
        Assert.IsTrue(inventory.Contains(AlchemistEncounter.LetterItemName));
        ReadThrough();
        RunUntil(AlchemistEncounter.Phase.Idle);
    }

    // Without a grimoire in the scene she goes from the potions request to the letter; a full bag
    // keeps it for later, and the request isn't repeated.
    [Test]
    public void AFullBagKeepsTheLetterForALaterVisitWithoutReplayingTheIntroduction()
    {
        Reinstall(null);
        for (int i = 0; i < inventory.SlotCount(); i++) inventory.TryAdd("Filler " + i);
        HearIntroduction();
        ReadLines(StoryScript.PotionsRequest(false));
        Assert.AreEqual(StoryScript.LetterNoRoom[0].Text, encounter.CurrentLine);
        Assert.IsFalse(encounter.HasGivenLetter);
        Assert.IsFalse(inventory.Contains(AlchemistEncounter.LetterItemName));
        Advance();
        RunUntil(AlchemistEncounter.Phase.Idle);

        inventory.TryRemove("Filler 0");
        encounter.Begin();
        Assert.AreEqual(StoryScript.LetterGiven[0].Text, encounter.CurrentLine);
        Assert.IsTrue(encounter.HasGivenLetter);
        Assert.IsTrue(inventory.Contains(AlchemistEncounter.LetterItemName));
    }

    [Test]
    public void EscapeDuringTheIntroductionLeavesWithoutTheLetterAndEnterOnlyFinishesTypingFirst()
    {
        encounter.Begin();
        encounter.Tick(AlchemistEncounter.FadeDuration, true);
        encounter.Tick(AlchemistEncounter.RoomEnterDuration, true);
        Assert.AreEqual(AlchemistEncounter.Phase.Typing, encounter.CurrentPhase);
        Assert.AreEqual(0, encounter.VisibleCharacters);
        Advance();
        Assert.AreEqual(AlchemistEncounter.Phase.Waiting, encounter.CurrentPhase);
        Assert.AreEqual(StoryScript.IguanaMeeting[0].Text, encounter.CurrentLine);
        encounter.Tick(0.01f, false, true);
        Assert.AreEqual(AlchemistEncounter.Phase.LeavingRoom, encounter.CurrentPhase);
        RunUntil(AlchemistEncounter.Phase.Idle);
        Assert.IsFalse(AlchemistEncounter.IsOpen);
        Assert.IsFalse(encounter.HasGivenLetter);
        Assert.IsFalse(inventory.Contains(AlchemistEncounter.LetterItemName));
        Assert.IsFalse(book.gameObject.activeSelf, "Not asked for yet.");
        encounter.Begin();
        Assert.AreEqual(StoryScript.IguanaMeeting[0].Text, encounter.CurrentLine);
    }

    private void HearIntroduction()
    {
        encounter.Begin();
        foreach (DialogueLine _ in StoryScript.IguanaMeeting)
        {
            RunUntil(AlchemistEncounter.Phase.Waiting);
            Advance();
        }
        RunUntil(AlchemistEncounter.Phase.Waiting);
    }

    // Reads the given lines in order, checking each is the one on screen.
    private void ReadLines(DialogueLine[] lines)
    {
        foreach (DialogueLine line in lines)
        {
            RunUntil(AlchemistEncounter.Phase.Waiting);
            Assert.AreEqual(line.Text, encounter.CurrentLine);
            Advance();
        }
    }

    private void ReadThrough()
    {
        for (int i = 0; i < 50 && (encounter.CurrentPhase == AlchemistEncounter.Phase.Typing ||
            encounter.CurrentPhase == AlchemistEncounter.Phase.Waiting); i++)
        {
            if (encounter.CurrentPhase == AlchemistEncounter.Phase.Typing) Advance();
            Advance();
        }
    }

    private void Advance() => encounter.Tick(0.01f, true);

    private void RunUntil(AlchemistEncounter.Phase phase)
    {
        for (int i = 0; i < 1000 && encounter.CurrentPhase != phase; i++)
            encounter.Tick(1f / 60f, false);
        Assert.AreEqual(phase, encounter.CurrentPhase);
    }
}
