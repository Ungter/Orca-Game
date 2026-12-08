using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// Ollie in the story: loitering by the Orca statue, the riddle's card, and his getaway on the
// lighthouse island in a blue blast, after which Orca leaves to gather the guardians.
public class OllieStoryTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject root;
    private GameObject player;
    private InventorySystem inventory;
    private InventorySystem previousInventory;
    private DolphinWordPuzzle statue;

    [SetUp]
    public void SetUp()
    {
        StoryDirector.SetPlayerName(StoryDirector.DefaultName);
        StoryDirector.SetFollowing(false);
        root = new GameObject("Ollie test");
        player = new GameObject("Player") { tag = "Player" };
        player.transform.SetParent(root.transform);
        player.transform.position = new Vector3(20f, 0f, 0f);
        previousInventory = InventorySystem.instance;
        inventory = player.AddComponent<InventorySystem>();
        typeof(InventorySystem).GetMethod("Awake", Private).Invoke(inventory, null);
    }

    [TearDown]
    public void TearDown()
    {
        if (statue != null && DolphinWordPuzzle.IsOpen) statue.Close();
        statue = null;
        StoryDirector director = Object.FindAnyObjectByType<StoryDirector>();
        if (director != null && director.Orca != null) Object.DestroyImmediate(director.Orca.gameObject);
        foreach (ParticleSystem system in Object.FindObjectsByType<ParticleSystem>())
            if (system != null && system.gameObject.name == "Orb burst") Object.DestroyImmediate(system.gameObject);
        Object.DestroyImmediate(root);
        InventorySystem.instance = previousInventory;
        StoryDirector.SetPlayerName(StoryDirector.DefaultName);
        StoryDirector.SetFollowing(false);
        typeof(StoryDirector).GetProperty("Current").SetValue(null, null);
    }

    [Test]
    public void OllieComesToTheStatueOnceASecondGuardianIsMetAndStandsClearOfOrcasSpot()
    {
        StoryDirector director = NewDirector();
        AddStatue(director);
        director.RefreshStatueOllie();
        Assert.IsNull(director.StatueOllie, "Not before any guardian.");
        inventory.RevealClueWords(StoryScript.AntelopeWords);
        director.RefreshStatueOllie();
        Assert.IsNull(director.StatueOllie, "Not after only one.");

        var house = new GameObject("Magician");
        house.transform.SetParent(root.transform);
        MagicianEncounter magician = house.AddComponent<MagicianEncounter>();
        typeof(MagicianEncounter).GetProperty("HasVisited").SetValue(magician, true);
        typeof(StoryDirector).GetField("magician", Private).SetValue(director, magician);
        Assert.AreEqual(2, director.GuardiansMet(), "Starting Panther's first talk counts.");
        director.RefreshStatueOllie();

        StatueOllie ollie = director.StatueOllie;
        Assert.IsNotNull(ollie, "He waits by the statue.");
        OllieFigure figure = ollie.Figure;
        Assert.AreEqual(Speaker.Ollie, figure.Look, "Without the orb by the statue.");
        Assert.AreSame(OllieFigure.SpriteFor(Speaker.Ollie), figure.Renderer.sprite);
        Assert.AreEqual(OllieFigure.Height, figure.Renderer.bounds.size.y, 0.05f, "About two and a half metres tall.");
        Assert.AreEqual(figure.Ground.y, figure.Renderer.bounds.min.y, 0.05f, "Feet on the ground.");
        Vector3 offset = figure.Ground - statue.transform.position;
        offset.y = 0f;
        Assert.That(offset.magnitude, Is.InRange(2f, 4f), "Beside the statue.");
        Vector3 orcaSpot = statue.OrcaWaitingSpot(player.transform.position);
        orcaSpot.y = figure.Ground.y;
        Assert.Greater(Vector3.Distance(orcaSpot, figure.Ground), 2.5f, "Clear of Orca's waiting spot.");
        director.RefreshStatueOllie();
        Assert.AreSame(ollie, director.StatueOllie, "Only one of him.");
    }

    [Test]
    public void TalkingToOllieByTheStatuePlaysHisLinesLocksMovementAndCanBeRepeated()
    {
        StoryDirector director = NewDirector();
        AddStatue(director);
        StatueOllie ollie = ShowStatueOllie(director);
        Assert.AreEqual(float.MaxValue, ollie.InteractDistanceSqr(), "Out of reach from afar.");
        player.transform.position = ollie.Figure.Ground + Vector3.right;
        Assert.Less(ollie.InteractDistanceSqr(), float.MaxValue);

        for (int visit = 0; visit < 2; visit++)
        {
            Assert.IsTrue(ollie.Talk());
            Assert.AreEqual(Speaker.Ollie, director.Runner.Npc);
            Assert.AreEqual(StoryScript.OllieAtStatue[0].Text, director.Runner.Text);
            Assert.IsTrue(director.Runner.Escapable, "Esc leaves him.");
            Assert.IsTrue(StoryDirector.IsTalking);
            Assert.IsTrue(Interactables.BlocksMovement);
            Assert.IsFalse(ollie.Talk(), "Not while he is already talking.");
            ReadToEnd(director.Runner);
            Assert.IsFalse(StoryDirector.IsTalking);
        }
        Assert.IsNotNull(director.StatueOllie, "He stays after talking.");
    }

    [Test]
    public void OpeningTheStatueSendsOllieAwayForGood()
    {
        StoryDirector director = NewDirector();
        AddStatue(director);
        StatueOllie ollie = ShowStatueOllie(director);
        statue.Begin();
        Assert.IsTrue(DolphinWordPuzzle.IsOpen);
        Assert.IsTrue(ollie == null, "His figure is gone.");
        Assert.IsNull(director.StatueOllie);
        Assert.IsTrue(director.StatueOllieGone);
        statue.Close();
        director.RefreshStatueOllie();
        Assert.IsNull(director.StatueOllie, "He does not come back.");
    }

    [Test]
    public void ASolvedStatueAlsoSendsHimAwayAndOpeningItEarlyDoesNot()
    {
        StoryDirector director = NewDirector();
        AddStatue(director);
        statue.Begin();
        statue.Close();
        Assert.IsFalse(director.StatueOllieGone, "A look at the statue before he came changes nothing.");
        ShowStatueOllie(director);
        typeof(DolphinWordPuzzle).GetProperty("IsSolved").SetValue(statue, true);
        director.RefreshStatueOllie();
        Assert.IsNull(director.StatueOllie);
        Assert.IsTrue(director.StatueOllieGone);
    }

    [Test]
    public void TheRiddleCardShowsThePoemAndHintThenAnyContinueKeyReadsIt()
    {
        Assert.AreEqual(5, RiddleCard.Poem.Length);
        CollectionAssert.AreEqual(StoryScript.RiddlePoem, RiddleCard.Poem);
        Assert.AreEqual(StoryScript.RiddleHint, RiddleCard.Hint);

        StoryDirector director = NewDirector();
        Assert.IsTrue(StoryDirector.BeginRiddle());
        Assert.IsNotNull(director.RiddleCard);
        Assert.IsFalse(director.Runner.IsActive, "The card first, the reading after.");
        Assert.IsTrue(StoryDirector.IsTalking, "The pause menu and the player wait.");
        Assert.IsTrue(Interactables.BlocksMovement);
        director.TickRiddle(0.1f, DialogueInput.Continue);
        Assert.IsNotNull(director.RiddleCard, "A press carried over from the statue does not skip it.");
        var press = DialogueInput.None;
        press.Typed = "e";
        director.TickRiddle(1f, press);
        Assert.IsNull(director.RiddleCard);
        Assert.AreEqual(StoryScript.RiddleRead[0].Text, director.Runner.Text);
        Assert.IsFalse(director.Runner.Escapable, "The reading ends in its choice.");
    }

    [Test]
    public void TheCardIsPutAwayByEEnterSpaceEscOrAClickAndFitsTheScreenCrisply()
    {
        Assert.IsTrue(Continues(DialogueInput.Continue));
        Assert.IsTrue(Continues(new DialogueInput { Choose = -1, Click = true }));
        Assert.IsTrue(Continues(new DialogueInput { Choose = -1, Escape = true }));
        Assert.IsTrue(Continues(new DialogueInput { Choose = -1, Typed = " " }));
        Assert.IsTrue(Continues(new DialogueInput { Choose = -1, Typed = "E" }));
        Assert.IsFalse(Continues(new DialogueInput { Choose = -1, Typed = "x" }));
        Assert.IsFalse(Continues(DialogueInput.None));

        Assert.AreEqual(4, RiddleCard.PoemScale(1280, 720));
        int widest = 0;
        foreach (string line in RiddleCard.Poem) widest = Mathf.Max(widest, PixelFont.Measure(line));
        foreach (Vector2Int screen in new[] { new Vector2Int(640, 360), new Vector2Int(800, 600), new Vector2Int(1920, 1080) })
            Assert.LessOrEqual(widest * RiddleCard.PoemScale(screen.x, screen.y), screen.x - 16, "The poem fits " + screen);
    }

    [Test]
    public void AtTheLighthouseOllieHasHisSayThenVanishesInABlueBlastAndOrcaLeaves()
    {
        StoryDirector director = NewDirector();
        typeof(StoryDirector).GetProperty("HasReadRiddle").SetValue(director, true);
        StoryDirector.SetFollowing(true);
        StoryDirector.OnFerryLanded(Vector3.zero, Vector3.forward, true);
        Assert.IsTrue(director.HasConfronted);
        Assert.IsNotNull(director.Orca, "Orca came across.");
        Assert.AreEqual(Speaker.OllieWithOrb, director.Runner.Npc);
        Assert.AreEqual(StoryScript.LighthouseConfrontation[0].Text, director.Runner.Text);
        Assert.IsFalse(director.Runner.Escapable);
        OllieFigure ollie = director.LighthouseOllie;
        Assert.IsNotNull(ollie);
        Assert.AreEqual(Speaker.OllieWithOrb, ollie.Look, "Holding the orb.");
        Assert.AreEqual(StoryDirector.OllieDistance, Vector3.Distance(Vector3.zero, ollie.Ground), 0.01f);

        string last = null;
        for (int i = 0; i < 40 && director.Runner.IsActive; i++)
        {
            last = director.Runner.Text;
            director.Runner.Tick(10f, DialogueInput.None);
            director.Runner.Tick(0f, DialogueInput.Continue);
        }
        Assert.AreEqual(StoryScript.OllieVanishLine, last);
        Assert.IsFalse(director.Runner.IsActive, "The box closes for the cutscene.");
        OllieVanish vanish = director.Vanish;
        Assert.IsNotNull(vanish);
        Assert.IsTrue(StoryDirector.IsTalking);
        Assert.IsTrue(Interactables.BlocksMovement, "The player watches.");
        Assert.IsTrue(Interactables.Busy);
        Assert.AreEqual(Speaker.Ollie, ollie.Look, "The orb leaves his hands.");
        Assert.IsNotNull(vanish.Orb);
        Assert.IsNotNull(vanish.Orb.GetComponentInChildren<ParticleSystem>(), "It glows with sparks.");
        Assert.Less(vanish.Orb.transform.position.y, vanish.OrbRest.y, "It starts at his hands.");

        Step(director, OllieVanish.RiseTime + 0.2f);
        Assert.AreEqual(vanish.OrbRest.y, vanish.Orb.transform.position.y, 0.1f, "Over his head.");
        Assert.Greater(vanish.Orb.transform.position.y, ollie.HeadTop.y);
        float early = vanish.Shake;
        Step(director, OllieVanish.BurstTime - 0.1f - vanish.Time);
        Assert.Greater(vanish.Shake, early * 4f, "It shakes more and more.");
        Assert.IsFalse(vanish.HasBurst);
        Assert.IsTrue(ollie != null);

        Step(director, 0.15f);
        Assert.IsTrue(vanish.HasBurst);
        Assert.IsTrue(ollie == null, "Ollie is gone at once.");
        Assert.IsTrue(vanish.Orb == null, "And the orb.");
        Assert.IsNotNull(vanish.Flash, "A flash of blue light.");
        Assert.IsTrue(System.Array.Exists(Object.FindObjectsByType<ParticleSystem>(),
            system => system.gameObject.name == "Orb burst"), "The blast.");
        Assert.IsFalse(director.Runner.IsActive);

        Step(director, OllieVanish.Length);
        Assert.IsNull(director.Vanish);
        Assert.IsTrue(vanish.Flash == null);
        Assert.AreEqual(Speaker.Orca, director.Runner.Npc);
        Assert.AreEqual("ALETHI!", director.Runner.Text);
        Assert.IsTrue(StoryDirector.OrcaFollowing, "Orca is still here to call out.");
        ReadToEnd(director.Runner);

        Assert.IsFalse(StoryDirector.IsTalking);
        Assert.IsTrue(director.OrcaHasLeft);
        Assert.IsFalse(StoryDirector.OrcaFollowing, "He no longer travels along.");
        Assert.AreEqual(OrcaSpirit.Mode.Vanishing, director.Orca.CurrentMode);
        Assert.IsFalse(director.TryGetDestination(out _), "Nowhere for him to lead.");
    }

    [Test]
    public void OrcaWhoLeftIsNotBroughtBackByTheFerryOrTheStatue()
    {
        StoryDirector director = NewDirector();
        typeof(StoryDirector).GetProperty("HasReadRiddle").SetValue(director, true);
        StoryDirector.SetFollowing(true);
        StoryDirector.OnFerryLanded(Vector3.zero, Vector3.forward, true);
        for (int i = 0; i < 40 && director.Runner.IsActive; i++)
        {
            director.Runner.Tick(10f, DialogueInput.None);
            director.Runner.Tick(0f, DialogueInput.Continue);
        }
        Step(director, OllieVanish.Length + 0.1f);
        ReadToEnd(director.Runner);
        Assert.IsTrue(director.OrcaHasLeft);
        OrcaSpirit orca = director.Orca;

        StoryDirector.OnFerryLanded(new Vector3(50f, 0f, 0f), Vector3.forward, false);
        Assert.AreSame(orca, director.Orca, "The ferry back does not bring him across.");
        Assert.AreEqual(OrcaSpirit.Mode.Vanishing, orca.CurrentMode);
        StoryDirector.OnFerryLanded(Vector3.zero, Vector3.forward, true);
        Assert.IsFalse(director.Runner.IsActive, "Ollie's scene plays once.");
        Assert.IsNull(director.LighthouseOllie);

        AddStatue(director);
        typeof(StoryDirector).GetProperty("HasArrived").SetValue(director, true);
        inventory.RevealClueWords("LOSS, AIR, THING, ADEGUI");
        typeof(StoryDirector).GetMethod("Update", Private).Invoke(director, null);
        Assert.IsFalse(director.OrcaWaitsAtStatue, "He does not come back to wait at the statue.");
        Assert.AreEqual(OrcaSpirit.Mode.Vanishing, orca.CurrentMode);
    }

    private static bool Continues(DialogueInput input) => new RiddleCard().Tick(RiddleCard.MinShow, input);

    private static void Step(StoryDirector director, float seconds)
    {
        for (float t = 0f; t < seconds; t += 0.05f) director.StepVanish(Mathf.Min(0.05f, seconds - t));
    }

    private StatueOllie ShowStatueOllie(StoryDirector director)
    {
        inventory.RevealClueWords(StoryScript.AntelopeWords);
        inventory.RevealClueWords(StoryScript.IguanaWord);
        director.RefreshStatueOllie();
        Assert.IsNotNull(director.StatueOllie);
        return director.StatueOllie;
    }

    private void AddStatue(StoryDirector director)
    {
        var statueObject = new GameObject("Orca statue");
        statueObject.transform.SetParent(root.transform);
        GameObject plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plinth.transform.SetParent(statueObject.transform);
        plinth.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        statue = statueObject.AddComponent<DolphinWordPuzzle>();
        typeof(DolphinWordPuzzle).GetMethod("Awake", Private).Invoke(statue, null);
        typeof(StoryDirector).GetField("statue", Private).SetValue(director, statue);
    }

    private StoryDirector NewDirector()
    {
        var host = new GameObject("Director");
        host.transform.SetParent(root.transform);
        StoryDirector director = host.AddComponent<StoryDirector>();
        typeof(StoryDirector).GetMethod("Awake", Private).Invoke(director, null);
        typeof(StoryDirector).GetField("player", Private).SetValue(director, player.transform);
        return director;
    }

    private static void ReadToEnd(DialogueRunner runner)
    {
        for (int i = 0; i < 40 && runner.IsActive; i++)
        {
            runner.Tick(10f, DialogueInput.None);
            runner.Tick(0f, DialogueInput.Continue);
        }
        Assert.IsFalse(runner.IsActive);
    }
}
