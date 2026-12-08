using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public class TwentyOneGameTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject root;
    private Transform player;
    private CachudCallout actor;
    private TwentyOneGame game;
    private InventorySystem inventory;
    private InventorySystem previousInventory;
    private CameraFollow follow;
    private Camera testCamera;
    private bool followWasEnabled;
    private Random.State randomState;
    private readonly string[] animals = { "Orca", "Panther", "Gazelle", "Iguana" };

    [SetUp]
    public void SetUp()
    {
        randomState = Random.state;
        Random.InitState(21);
        root = new GameObject("Twenty-one test");
        player = new GameObject("Test player").transform;
        player.SetParent(root.transform);
        previousInventory = InventorySystem.instance;
        inventory = root.AddComponent<InventorySystem>();
        Call(inventory, "Awake");
        var npc = new GameObject("Antelope test");
        npc.transform.SetParent(root.transform);
        npc.transform.position = Vector3.up * 1000f;
        actor = npc.AddComponent<CachudCallout>();
        actor.GetComponent<SpriteRenderer>().sprite = (Sprite)System.Array.Find(AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Antelope_Sprite.png"),
            asset => asset is Sprite sprite && sprite.name == "Antelope_Sprite_0");
        Set(actor, "<HasDice>k__BackingField", true);
        Set(actor, "player", player);
        player.position = npc.transform.position + Vector3.back * 2f;
        game = npc.AddComponent<TwentyOneGame>();
        var sprites = new Sprite[4];
        for (int i = 0; i < sprites.Length; i++)
            sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/" + animals[i] + "_tile_mono.png");
        Set(game, "tileSprites", sprites);
        var cameraObject = new GameObject("Test camera");
        cameraObject.transform.SetParent(root.transform);
        testCamera = cameraObject.AddComponent<Camera>();
        follow = cameraObject.AddComponent<CameraFollow>();
        Set(follow, "target", player);
        Call(follow, "Awake");
        Set(actor, "view", testCamera);
        followWasEnabled = follow.enabled;
    }

    [TearDown]
    public void TearDown()
    {
        game.Close();
        actor.Cancel();
        Object.DestroyImmediate(root);
        InventorySystem.instance = previousInventory;
        if (follow != null) follow.enabled = followWasEnabled;
        Random.state = randomState;
    }

    [Test]
    public void GameWaitsForDiceAndAsksPermissionBeforeAnyRoll()
    {
        Set(actor, "<HasDice>k__BackingField", false);
        Assert.IsFalse(game.Begin(actor, player, testCamera));
        Set(actor, "<HasDice>k__BackingField", true);
        Assert.IsTrue(game.Begin(actor, player, testCamera));
        Assert.AreEqual(TwentyOneGame.Phase.ChoosingOrder, game.CurrentPhase);
        Assert.IsFalse(game.Match.Started);
        Assert.IsTrue(Interactables.Busy);
        Assert.IsTrue(Interactables.BlocksMovement);
        Assert.AreEqual(0, game.SelectedOrder);
        game.Tick(10f, true);
        Assert.AreEqual(0, game.Match.Total);
        Assert.IsTrue(game.ChooseOrder(true));
        Assert.AreEqual(TwentyOneMatch.Side.Player, game.Match.Turn);
        Assert.IsFalse(game.ChooseOrder(false));
    }

    [Test]
    public void RefusingLetsThePlayerGoSecond()
    {
        Assert.IsTrue(game.Begin(actor, player, testCamera));
        Assert.IsTrue(game.ChooseOrder(false));
        Assert.AreEqual(TwentyOneMatch.Side.Opponent, game.Match.Turn);
        game.Tick(TwentyOneGame.RulesDuration);
        Assert.AreEqual(TwentyOneGame.Phase.OpponentRolling, game.CurrentPhase);
    }

    [Test]
    public void SpaceStopsTheDisplayedFaceAndCannotStealTheOpponentsTurn()
    {
        Start(true, 21);
        game.Tick(TwentyOneGame.FaceDuration);
        Assert.AreEqual(2, game.Face);
        game.Tick(TwentyOneGame.FaceDuration, true);
        Assert.AreEqual(2, game.Match.LastRoll);
        Assert.AreEqual(2, game.Match.Total);
        game.Tick(0.01f, true);
        Assert.AreEqual(2, game.Match.Total);
        Until(TwentyOneGame.Phase.OpponentRolling);
        game.Tick(0.01f, true);
        Assert.AreEqual(2, game.Match.Total);
        int decision = (int)typeof(TwentyOneGame).GetField("opponentDecision", Private).GetValue(game);
        Until(TwentyOneGame.Phase.TakingTiles);
        Assert.AreEqual(2 + decision, game.Match.Total);
        Assert.AreEqual(decision, game.Match.LastRoll);
    }

    [Test]
    public void EachDieNumberLeavesHalfASecondToReactBeforeCycling()
    {
        Start(true);
        for (int expected = 1; expected <= 3; expected++)
        {
            Assert.AreEqual(expected, game.Face);
            game.Tick(0.5f);
            Assert.AreEqual(expected, game.Face, "The number changed before the reaction window ended.");
            game.Tick(0.11f);
        }
        Assert.AreEqual(1, game.Face, "The die should cycle back to one.");
    }

    [Test]
    public void LosingGivesNoKeywordAndRetryAsksForTurnOrderAgain()
    {
        Play(false);
        Assert.AreEqual(TwentyOneGame.Phase.Lost, game.CurrentPhase);
        Assert.IsFalse(inventory.HasRevealedWord(TwentyOneGame.Keyword));
        TryAgain();
        Assert.AreEqual(TwentyOneGame.Phase.ChoosingOrder, game.CurrentPhase);
        Assert.IsFalse(game.Match.Started);
        Assert.AreEqual(0, game.Match.Total);
        Assert.IsTrue(game.View.IsVisible);
    }

    [Test]
    public void EveryNewMatchDrawsItsLastTileFromTwentyToThirty()
    {
        var drawn = new HashSet<int>();
        int previous = 0;
        for (int i = 0; i < 300; i++)
        {
            Assert.IsTrue(game.Begin(actor, player, testCamera));
            Assert.AreEqual(TwentyOneGame.Phase.ChoosingOrder, game.CurrentPhase);
            Assert.AreNotEqual(previous, game.Match.Limit, "Coming back dealt the same last tile.");
            previous = game.Match.Limit;
            drawn.Add(previous);
            game.Close();
        }
        CollectionAssert.AreEquivalent(new[] { 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30 }, drawn);
    }

    [Test]
    public void ANewLastTileIsAnyOfTheOtherTenAndNeverThePreviousOne()
    {
        for (int previous = TwentyOneMatch.MinLimit; previous <= TwentyOneMatch.MaxLimit; previous++)
        {
            var drawn = new HashSet<int>();
            for (int i = 0; i < 1000; i++)
            {
                int limit = TwentyOneGame.NextLimit(previous);
                Assert.AreNotEqual(previous, limit);
                drawn.Add(limit);
            }
            Assert.That(drawn, Is.All.InRange(TwentyOneMatch.MinLimit, TwentyOneMatch.MaxLimit));
            Assert.AreEqual(10, drawn.Count, "After " + previous);
        }
        var first = new HashSet<int>();
        for (int i = 0; i < 1000; i++) first.Add(TwentyOneGame.NextLimit(0));
        Assert.AreEqual(11, first.Count, "The first match can be any last tile.");
    }

    [Test]
    public void EachRetryAfterALossDealsADifferentLastTile()
    {
        for (int retry = 0; retry < 30; retry++)
        {
            Play(false);
            Assert.AreEqual(TwentyOneGame.Phase.Lost, game.CurrentPhase);
            TwentyOneMatch lost = game.Match;
            TryAgain();
            Assert.AreEqual(TwentyOneGame.Phase.ChoosingOrder, game.CurrentPhase);
            Assert.AreNotSame(lost, game.Match);
            Assert.AreNotEqual(lost.Limit, game.Match.Limit, "Try again kept the last tile.");
            Assert.That(game.Match.Limit, Is.InRange(20, 30));
            Assert.AreEqual(game.Match.Limit, game.View.Table.ShownTiles, "The table kept the previous match's tiles.");
        }
    }

    [Test]
    public void TheTopLeftRulesPanelShowsOnlyWhileHeAsksToGoSecond()
    {
        Assert.IsTrue(game.Begin(actor, player, testCamera));
        GameObject rules = ViewField<GameObject>("rulesPanel");
        Assert.IsTrue(rules.activeSelf);
        Assert.IsTrue(game.ChooseOrder(true));
        Assert.IsFalse(rules.activeSelf, "The rules panel should go once the game starts.");
        game.Tick(TwentyOneGame.RulesDuration);
        Assert.IsFalse(rules.activeSelf);
        Assert.IsTrue(ViewField<GameObject>("diePanel").activeSelf);
        game.Close();
        Play(false);
        Assert.AreEqual(TwentyOneGame.Phase.Lost, game.CurrentPhase);
        Assert.IsFalse(rules.activeSelf);
        TryAgain();
        Assert.IsTrue(rules.activeSelf, "Each new round's rules show while he asks again.");
        Assert.AreEqual("COUNT 0 / " + game.Match.Limit, ViewField<PixelText>("count").text);
    }

    [TestCase(21, "4, 8, 12, 16 or 20")]
    [TestCase(23, "2, 6, 10, 14, 18 or 22")]
    [TestCase(30, "1, 5, 9, 13, 17, 21, 25 or 29")]
    public void TheStrategyHintListsTheBoardsActualStoppingTiles(int limit, string spoken)
    {
        var match = new TwentyOneMatch(limit);
        string line = TwentyOneGame.OrcaHintFor(match)[1].Text;
        StringAssert.Contains("End every turn on " + spoken + ".", line);
        var said = new List<string>(spoken.Split(new[] { ", ", " or " }, System.StringSplitOptions.None));
        for (int tile = 1; tile < limit; tile++)
            Assert.AreEqual(match.IsOptimalStoppingTile(tile), said.Contains(tile.ToString()), "Tile " + tile);
    }

    [Test]
    public void AfterTheFirstLossOrcaWhispersTheStrategyOnceBeforeHeAsksAgain()
    {
        Play(false);
        Assert.AreEqual(1, game.Losses);
        Assert.IsFalse(game.HintGiven, "No hint before the player tries again.");
        game.Tick(0f, false, true);
        Assert.AreEqual(TwentyOneGame.Phase.Hint, game.CurrentPhase);
        Assert.IsTrue(game.HintGiven);
        Assert.AreEqual(Speaker.Orca, game.Runner.Npc);
        Assert.AreEqual(Speaker.Orca, game.Runner.CurrentSpeaker);
        DialogueLine[] hint = TwentyOneGame.OrcaHintFor(game.Match);
        Assert.AreEqual(hint[0].Text, game.Runner.RawText);
        Assert.AreEqual(hint.Length, game.Runner.LineCount);
        Assert.That(hint.Length, Is.InRange(1, 2), "Keep the hint short.");
        Assert.IsFalse(ViewField<GameObject>("resultPanel").activeSelf, "The dialogue box replaces the result panel.");
        Assert.IsFalse(ViewField<GameObject>("orderPanel").activeSelf);
        Assert.IsFalse(ViewField<GameObject>("diePanel").activeSelf);
        Assert.IsFalse(game.GlowsOrcaTiles, "The tiles only glow from the third try.");
        TryAgain();
        Assert.AreEqual(TwentyOneGame.Phase.ChoosingOrder, game.CurrentPhase, "The hint leads into the new round.");
        for (int i = 0; i < game.Match.Limit; i++) Assert.IsFalse(game.View.Table.TileGlows(i), "Tile " + (i + 1));
    }

    [Test]
    public void FromTheThirdTryTheOrcaTilesAheadGlowAndOrcaAnnouncesItOnce()
    {
        Play(false);
        TryAgain();
        Play(false);
        Assert.AreEqual(2, game.Losses);
        Assert.IsTrue(game.GlowsOrcaTiles);
        game.Tick(0f, false, true);
        Assert.AreEqual(TwentyOneGame.Phase.Hint, game.CurrentPhase, "Orca speaks up when the glow first appears.");
        Assert.AreEqual(TwentyOneGame.GlowLine[0].Text, game.Runner.RawText);
        Assert.AreEqual(TwentyOneGame.GlowLine.Length, game.Runner.LineCount, "The strategy is not repeated.");
        TryAgain();
        Assert.AreEqual(TwentyOneGame.Phase.ChoosingOrder, game.CurrentPhase);

        TwentyOneTable table = game.View.Table;
        int limit = game.Match.Limit;
        int glowing = 0;
        for (int i = 0; i < limit; i++)
        {
            bool safe = game.Match.IsOptimalStoppingTile(i + 1);
            Assert.AreEqual(safe, table.TileGlows(i), "Tile " + (i + 1) + " of " + limit);
            Assert.AreEqual(safe, table.TileAnimal(i) == 0, "Only the orca tiles glow.");
            Assert.AreEqual(safe, table.TileHalo(i).gameObject.activeSelf);
            Assert.AreEqual(safe, table.TileArt(i).sharedMaterial == table.GlowingOrcaArt);
            if (safe) glowing++;
        }
        Assert.Greater(glowing, 3);
        Assert.IsFalse(table.TileGlows(limit - 1), "The losing tile never glows.");

        // Tiles behind the counter stop glowing; the ones ahead keep showing the way.
        Assert.IsTrue(game.ChooseOrder(true));
        int firstOrca = 1;
        while (!game.Match.IsOptimalStoppingTile(firstOrca)) firstOrca++;
        while (game.Match.Total < firstOrca + 1) Assert.IsTrue(game.Match.Take(game.Match.Turn, 1));
        game.Tick(0f);
        for (int i = 0; i < limit; i++)
            Assert.AreEqual(game.Match.IsOptimalStoppingTile(i + 1) && i >= game.VisibleTotal, table.TileGlows(i), "Tile " + (i + 1));
        Assert.IsFalse(table.TileGlows(firstOrca - 1));
        Assert.AreNotSame(table.GlowingOrcaArt, table.TileArt(firstOrca - 1).sharedMaterial, "A passed orca goes back to its lamp-lit art.");

        game.Close();
        Play(false);
        Assert.AreEqual(3, game.Losses);
        game.Tick(0f, false, true);
        Assert.AreEqual(TwentyOneGame.Phase.ChoosingOrder, game.CurrentPhase, "Later retries need no more hints.");
        Assert.IsTrue(game.GlowsOrcaTiles, "The glow stays on for every try after.");
    }

    [Test]
    public void TheOrcaGlowPulsesGentlyOncePerPeriod()
    {
        Assert.AreEqual(0.5f, TwentyOneTable.GlowPulse(0f), 0.0001f);
        Assert.AreEqual(1f, TwentyOneTable.GlowPulse(TwentyOneTable.GlowPeriod * 0.25f), 0.0001f);
        Assert.AreEqual(0f, TwentyOneTable.GlowPulse(TwentyOneTable.GlowPeriod * 0.75f), 0.0001f);
        Assert.AreEqual(TwentyOneTable.GlowPulse(0.3f), TwentyOneTable.GlowPulse(0.3f + TwentyOneTable.GlowPeriod), 0.0001f);
        Assert.That(TwentyOneTable.GlowPeriod, Is.InRange(1f, 3f), "A gentle pulse, not a flicker.");
    }

    [Test]
    public void AFavourableOrderAndOptimalPlayerRollsStillWinWithTheCasualOpening(
        [NUnit.Framework.Range(TwentyOneMatch.MinLimit, TwentyOneMatch.MaxLimit)] int limit)
    {
        // Yes is right exactly when whoever rolls first can force a win.
        bool yesIsRight = TwentyOneMatchTests.Solve(limit)[0];
        Play(true, limit);
        Assert.AreEqual(TwentyOneGame.Phase.Talking, game.CurrentPhase, "The right answer and rolls should win.");
        Assert.AreEqual(yesIsRight, game.OpponentGoesSecond);
    }

    [Test]
    public void EveryOptimalSpaceKeepsItsOrcaAndOtherAnimalsAreEvenlySpacedThroughoutTheRound(
        [NUnit.Framework.Range(TwentyOneMatch.MinLimit, TwentyOneMatch.MaxLimit)] int limit)
    {
        Assert.IsTrue(game.Begin(actor, player, testCamera));
        UseLimit(limit);
        TwentyOneTable table = game.View.Table;
        bool[] wins = TwentyOneMatchTests.Solve(limit);
        var layout = new int[limit];
        var materials = new Material[limit];
        var counts = new int[animals.Length];
        for (int i = 0; i < limit; i++)
        {
            layout[i] = table.TileAnimal(i);
            materials[i] = table.TileArt(i).sharedMaterial;
            counts[layout[i]]++;
            bool optimalStop = i + 1 < limit && !wins[i + 1];
            Assert.AreEqual(optimalStop, layout[i] == 0, "Tile " + (i + 1));
            StringAssert.StartsWith(animals[layout[i]] + "_tile_mono", materials[i].mainTexture.name);
            if (i >= 4) Assert.AreEqual(layout[i - 4], layout[i], "Animals must be evenly spaced, not clumped.");
        }
        Assert.LessOrEqual(Mathf.Max(counts) - Mathf.Min(counts), 1, "Animal counts should differ by at most one.");
        Assert.AreNotEqual(0, layout[limit - 1], "The losing tile must never be labelled optimal.");
        Assert.IsTrue(game.ChooseOrder(true));
        game.Tick(TwentyOneGame.RulesDuration);
        for (int total = 0; total < limit; total++)
        {
            if (total > 0) Assert.IsTrue(game.Match.Take(game.Match.Turn, 1));
            game.View.Refresh(game);
            for (int i = 0; i < limit; i++)
            {
                Assert.AreEqual(layout[i], table.TileAnimal(i), "Total " + total + ", tile " + (i + 1));
                Assert.AreSame(materials[i], table.TileArt(i).sharedMaterial, "Moving must not replace tile art.");
            }
            Assert.AreEqual("TAKE 1-3 TILES. DON'T TAKE TILE " + limit + ".",
                ViewField<PixelText>("rulesReminder").text, "Only basic rules, not tactical advice, should be shown.");
        }
        Assert.IsTrue(game.Match.Take(game.Match.Turn, 1));
        game.View.Refresh(game);
        for (int i = 0; i < limit; i++)
        {
            Assert.AreEqual(layout[i], table.TileAnimal(i), "Finishing must not erase the Orcas.");
            Assert.AreSame(materials[i], table.TileArt(i).sharedMaterial);
        }
    }

    [Test]
    public void NewMatchesVaryTheOtherAnimalsOrderButKeepTheSameOptimalOrcaSpaces()
    {
        var layouts = new HashSet<string>();
        var kinds = new HashSet<int>();
        for (int deal = 0; deal < 20; deal++)
        {
            Assert.IsTrue(game.Begin(actor, player, testCamera));
            UseLimit(21);
            var layout = new List<int>();
            for (int i = 0; i < 21; i++)
            {
                layout.Add(game.View.Table.TileAnimal(i));
                kinds.Add(layout[i]);
            }
            layouts.Add(string.Join(",", layout));
            game.Close();
        }
        Assert.Greater(layouts.Count, 1);
        Assert.LessOrEqual(layouts.Count, 6, "Only the order of the three evenly spaced animals varies.");
        CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, kinds);
    }

    [Test]
    public void AnimalLabelsStayFixedDuringThrowsHopsAndTheFollowingTurn()
    {
        Start(true, 21);
        var materials = new Material[21];
        for (int i = 0; i < materials.Length; i++) materials[i] = game.View.Table.TileArt(i).sharedMaterial;
        for (int roll = 0; roll < 6; roll++)
        {
            if (game.CurrentPhase == TwentyOneGame.Phase.PlayerRolling) game.Tick(0f, true);
            else Until(TwentyOneGame.Phase.Throwing);
            for (int frame = 0; frame < 100 && !game.IsRolling; frame++)
            {
                for (int i = 0; i < materials.Length; i++)
                    Assert.AreSame(materials[i], game.View.Table.TileArt(i).sharedMaterial,
                        "Tile " + (i + 1) + " changed during " + game.CurrentPhase);
                game.Tick(0.04f);
            }
            Assert.IsTrue(game.IsRolling);
        }
    }

    [Test]
    public void LiveOpponentTurnsUseRandomOpeningRollsThenTheOptimalRoll(
        [NUnit.Framework.Range(TwentyOneMatch.MinLimit, TwentyOneMatch.MaxLimit)] int limit)
    {
        Start(true, limit);
        for (int total = 0; total < limit; total++)
        {
            game.Match.Start(total % 2 == 1);
            for (int i = 0; i < total; i++) Assert.IsTrue(game.Match.Take(game.Match.Turn, 1));
            var decisions = new HashSet<int>();
            for (int sample = 0; sample < 100; sample++)
            {
                Call(game, "BeginTurn");
                Assert.AreEqual(TwentyOneGame.Phase.OpponentRolling, game.CurrentPhase);
                decisions.Add((int)typeof(TwentyOneGame).GetField("opponentDecision", Private).GetValue(game));
            }
            if ((double)total / limit < 0.4) CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, decisions);
            else CollectionAssert.AreEquivalent(new[] { game.Match.BestRoll }, decisions);
        }
    }

    [TestCase(20, "TWENTY")]
    [TestCase(21, "TWENTY-ONE")]
    [TestCase(22, "TWENTY-TWO")]
    [TestCase(23, "TWENTY-THREE")]
    [TestCase(24, "TWENTY-FOUR")]
    [TestCase(25, "TWENTY-FIVE")]
    [TestCase(26, "TWENTY-SIX")]
    [TestCase(27, "TWENTY-SEVEN")]
    [TestCase(28, "TWENTY-EIGHT")]
    [TestCase(29, "TWENTY-NINE")]
    [TestCase(30, "THIRTY")]
    public void TheTableShowsEveryTileUpToTheLastOneOnThePlayersSideOfTheFelt(int limit, string name)
    {
        Assert.IsTrue(game.Begin(actor, player, testCamera));
        UseLimit(limit);
        Assert.AreEqual(name, ViewField<PixelText>("title").text);
        Assert.AreEqual("TAKE 1-3 TILES.\nDON'T TAKE TILE " + limit + ".", ViewField<PixelText>("rules").text);
        Assert.AreEqual("COUNT 0 / " + limit, ViewField<PixelText>("count").text);
        TwentyOneTable table = game.View.Table;
        Transform room = table.Room;
        float half = table.TileSize * 0.5f;
        Canvas.ForceUpdateCanvases();
        Rect[] blockers =
        {
            ScreenRect(ViewField<GameObject>("diePanel").GetComponent<RectTransform>()),
            ScreenRect(ViewField<GameObject>("rulesPanel").GetComponent<RectTransform>()),
            ScreenRect(ViewField<PixelText>("rulesReminder").rectTransform),
            ScreenRect(ViewField<PixelText>("controls").rectTransform)
        };
        Assert.AreEqual(limit, table.ShownTiles);
        for (int i = 0; i < limit; i++)
        {
            Vector3 local = room.InverseTransformPoint(table.Tile(i).position);
            Assert.AreEqual(TwentyOneTable.Surface, local.y, 0.001f, "Tile " + (i + 1) + " is not on the felt.");
            Assert.LessOrEqual(Mathf.Abs(local.x) + half, TwentyOneTable.FeltHalfWidth, "Tile " + (i + 1));
            Assert.Less(local.z + half, 0f, "Tile " + (i + 1) + " is not on the player's side of the table.");
            Assert.Greater(local.z - half, -TwentyOneTable.FeltHalfDepth, "Tile " + (i + 1));
            Assert.Greater(Vector3.Dot(table.TileArt(i).transform.forward, Vector3.down), 0.99f, "Tile " + (i + 1) + " is not flat.");
            Assert.AreEqual(i == limit - 1, table.FrameColor(i) == TwentyOneTable.Red, "Only the last tile is red.");
            Rect onScreen = TileOnScreen(table, i);
            Assert.IsTrue(testCamera.pixelRect.Contains(onScreen.min) && testCamera.pixelRect.Contains(onScreen.max),
                "Tile " + (i + 1) + " is off screen.");
            foreach (Rect blocker in blockers) Assert.IsFalse(onScreen.Overlaps(blocker), "Tile " + (i + 1) + " is covered.");
            for (int j = 0; j < i; j++)
            {
                Vector3 other = room.InverseTransformPoint(table.Tile(j).position);
                Assert.IsTrue(Mathf.Abs(other.x - local.x) >= half * 2f || Mathf.Abs(other.z - local.z) >= half * 2f,
                    "Tiles " + (j + 1) + " and " + (i + 1) + " overlap.");
            }
            if (i == 0) continue;
            Vector3 step = local - room.InverseTransformPoint(table.Tile(i - 1).position);
            Assert.IsTrue((Mathf.Abs(step.x) < 0.001f) != (Mathf.Abs(step.z) < 0.001f) &&
                step.magnitude < half * 2f * 1.3f, "The queue breaks before tile " + (i + 1));
        }
    }

    [Test]
    public void AntelopeSitsAcrossTheTableAndTheCameraSeesOnlyTheRoom()
    {
        Assert.IsTrue(game.Begin(actor, player, testCamera));
        TwentyOneTable table = game.View.Table;
        Transform room = table.Room;
        Assert.IsTrue(table.IsVisible);
        Assert.AreEqual(1 << TwentyOneTable.Layer, testCamera.cullingMask);
        Assert.AreEqual(CameraClearFlags.SolidColor, testCamera.clearFlags);
        Assert.AreEqual(table.SeatPosition, testCamera.transform.position);
        Assert.Less(room.InverseTransformPoint(testCamera.transform.position).z, -TwentyOneTable.FeltHalfDepth);
        SpriteRenderer opponent = table.Opponent;
        Assert.AreSame(actor.GetComponent<SpriteRenderer>().sprite, opponent.sprite);
        Vector3 seat = room.InverseTransformPoint(opponent.transform.position);
        Assert.Greater(seat.z, TwentyOneTable.FeltHalfDepth, "He should sit across the table.");
        Assert.AreEqual(0f, seat.x, 0.01f);
        Bounds body = opponent.bounds;
        Assert.Greater(body.max.y - room.position.y, TwentyOneTable.TableTop + 0.9f, "He should show above the table.");
        Vector3 head = testCamera.WorldToViewportPoint(new Vector3(body.center.x, body.max.y - body.size.y * 0.15f, body.center.z));
        Assert.That(head.x, Is.InRange(0.3f, 0.7f));
        Assert.That(head.y, Is.InRange(0.5f, 0.92f), "His face should be in the upper part of the view.");
        Assert.Greater(head.z, 0f);
        // Nothing in the room collides with the world or is lit by its lights.
        Assert.AreEqual(0, room.GetComponentsInChildren<Collider>(true).Length);
        foreach (Renderer part in room.GetComponentsInChildren<Renderer>(true))
        {
            Assert.AreEqual(TwentyOneTable.Layer, part.gameObject.layer, part.name);
            if (part is MeshRenderer) Assert.AreEqual(1u << TwentyOneTable.LightLayer, part.renderingLayerMask, part.name);
        }
        Light[] lamps = room.GetComponentsInChildren<Light>(true);
        Assert.AreEqual(1, lamps.Length);
        Assert.AreEqual(1 << TwentyOneTable.Layer, lamps[0].cullingMask);
    }

    [Test]
    public void StoppingTheDieThrowsItAcrossTheTableThenTheDolphinHopsAlongTheTakenTiles()
    {
        Start(true, 21);
        TwentyOneTable table = game.View.Table;
        Transform room = table.Room;
        Assert.IsFalse(table.Die.gameObject.activeSelf, "No die is on the table before the first roll.");
        Assert.AreEqual("Dolphin counter", table.Token.name);
        Assert.IsNull(table.Token.GetComponent<MeshFilter>(), "No cylinder remains.");
        MeshFilter statue = table.Token.GetComponentInChildren<MeshFilter>();
        Assert.AreEqual("Assets/Sprites/DolphinStatue.fbx", AssetDatabase.GetAssetPath(statue.sharedMesh));
        Bounds statueBounds = table.Token.GetComponentInChildren<Renderer>().bounds;
        Assert.AreEqual(TwentyOneTable.Surface + 0.006f, statueBounds.min.y - room.position.y, 0.001f);
        Assert.That(statueBounds.size.y, Is.InRange(0.15f, 0.181f));
        Assert.LessOrEqual(Mathf.Max(statueBounds.size.x, statueBounds.size.z), 0.121f);
        Vector3 start = room.TransformPoint(table.Spot(0));
        AssertOnSpot(table.Token, start);
        game.Tick(TwentyOneGame.FaceDuration);
        Assert.AreEqual(2, game.Face);
        Assert.IsTrue(ViewField<GameObject>("diePanel").activeSelf, "The cycling die still shows.");
        Assert.AreEqual("Counting die 2", ViewField<Image>("die").sprite.texture.name);
        game.Tick(0f, true);
        Assert.AreEqual(TwentyOneGame.Phase.Throwing, game.CurrentPhase);
        Assert.AreEqual(2, game.Match.Total);
        Assert.AreEqual(0, game.VisibleTotal);
        Assert.IsTrue(table.Die.gameObject.activeSelf);
        Vector3 thrownFrom = room.TransformPoint(TwentyOneTable.DieStart(true));
        Assert.Less(Vector3.Distance(thrownFrom, table.Die.position), 0.001f);
        Vector3 rest = room.TransformPoint(table.DieRest(game.Match.TurnCount, true));
        game.Tick(TwentyOneGame.ThrowDuration * 0.3f);
        Vector3 flying = table.Die.position;
        Quaternion spin = table.Die.rotation;
        Assert.Greater(Vector3.Distance(flying, thrownFrom), 0.1f, "The die did not leave the player's hand.");
        Assert.Greater(flying.y, rest.y + 0.05f, "The die should be in the air.");
        game.Tick(TwentyOneGame.ThrowDuration * 0.15f);
        Assert.Greater(Quaternion.Angle(spin, table.Die.rotation), 20f, "The die should tumble.");
        AssertOnSpot(table.Token, start);
        game.Tick(TwentyOneGame.ThrowDuration * 0.55f + 0.001f);
        Assert.AreEqual(TwentyOneGame.Phase.TakingTiles, game.CurrentPhase);
        Assert.Less(Vector3.Distance(rest, table.Die.position), 0.001f);
        Assert.AreEqual(2, table.DieUpFace, "The die should land on the roll.");
        Vector3 landed = room.InverseTransformPoint(table.Die.position);
        Assert.Less(Mathf.Abs(landed.x), TwentyOneTable.FeltHalfWidth);
        Assert.Greater(landed.z - TwentyOneTable.DieSize, room.InverseTransformPoint(table.Tile(0).position).z + table.TileSize * 0.5f,
            "The die should land clear of the tiles.");
        game.Tick(TwentyOneGame.TileDuration * 0.5f);
        Vector3 hop = table.Token.position;
        Assert.Greater(hop.y, start.y + 0.04f, "The dolphin should hop.");
        game.Tick(TwentyOneGame.TileDuration * 0.5f + 0.001f);
        Assert.AreEqual(1, game.VisibleTotal);
        AssertOnSpot(table.Token, table.Tile(0).position);
        game.Tick(TwentyOneGame.TileDuration);
        Assert.AreEqual(2, game.VisibleTotal);
        AssertOnSpot(table.Token, table.Tile(1).position);
        Until(TwentyOneGame.Phase.OpponentRolling);
        Until(TwentyOneGame.Phase.Throwing);
        Assert.Greater(room.InverseTransformPoint(table.Die.position).z, TwentyOneTable.FeltHalfDepth,
            "Antelope throws from his side.");
        Until(TwentyOneGame.Phase.TakingTiles);
        Assert.AreEqual(game.Match.LastRoll, table.DieUpFace);
        Until(TwentyOneGame.Phase.PlayerRolling);
        AssertOnSpot(table.Token, table.Tile(game.Match.Total - 1).position);
    }

    [Test]
    public void LeavingTheTableGivesTheCameraBackExactly()
    {
        testCamera.transform.SetPositionAndRotation(new Vector3(3f, 1004f, 5f), Quaternion.Euler(10f, 20f, 0f));
        testCamera.fieldOfView = 70f;
        testCamera.nearClipPlane = 0.3f;
        testCamera.cullingMask = ~(1 << 4);
        testCamera.clearFlags = CameraClearFlags.Skybox;
        testCamera.backgroundColor = Color.cyan;
        for (int visit = 0; visit < 2; visit++)
        {
            Assert.IsTrue(game.Begin(actor, player, testCamera));
            Assert.AreEqual(TwentyOneTable.FieldOfViewFor(testCamera.aspect), testCamera.fieldOfView, 0.001f);
            Assert.GreaterOrEqual(testCamera.fieldOfView, TwentyOneTable.FieldOfView);
            Play(visit == 0);
            game.Close();
            Assert.IsFalse(game.View.Table.IsVisible);
            Assert.AreEqual(new Vector3(3f, 1004f, 5f), testCamera.transform.position);
            Assert.Less(Quaternion.Angle(Quaternion.Euler(10f, 20f, 0f), testCamera.transform.rotation), 0.01f);
            Assert.AreEqual(70f, testCamera.fieldOfView);
            Assert.AreEqual(0.3f, testCamera.nearClipPlane);
            Assert.AreEqual(~(1 << 4), testCamera.cullingMask);
            Assert.AreEqual(CameraClearFlags.Skybox, testCamera.clearFlags);
            Assert.AreEqual(Color.cyan, testCamera.backgroundColor);
        }
    }
    [Test]
    public void AfterAWinAntelopeTalksOverTheTableAndHisLastLineRevealsLossAndAir()
    {
        inventory.RevealClueWords("THING");
        Play(true);
        Assert.AreEqual(TwentyOneGame.Phase.Talking, game.CurrentPhase);
        Assert.IsTrue(game.IsSolved);
        Assert.IsTrue(TwentyOneGame.IsOpen, "The table stays up behind the conversation.");
        Assert.AreEqual(Speaker.Antelope, game.Runner.Npc);
        Assert.AreEqual(StoryScript.AntelopeBeaten().Lead[0].Text, game.Runner.RawText);
        Assert.IsFalse(ViewField<GameObject>("diePanel").activeSelf);
        Assert.IsFalse(inventory.HasRevealedWord(TwentyOneGame.Keyword));
        for (int i = 0; i < 30 && game.Runner.RawText != StoryScript.AntelopeClueLine; i++)
        {
            game.Tick(0f, false, true);
            game.Tick(0f, false, true);
        }
        Assert.AreEqual(StoryScript.AntelopeClueLine, game.Runner.RawText);
        Assert.IsFalse(inventory.HasRevealedWord(TwentyOneGame.Keyword), "Not before the line is out.");
        game.Tick(10f);
        Assert.IsTrue(inventory.HasRevealedWord("LOSS"));
        Assert.IsTrue(inventory.HasRevealedWord("AIR"));
        Assert.IsTrue(inventory.HasRevealedWord("THING"));
        Assert.AreEqual(3, inventory.RevealedWords.Count);
        game.Tick(10f);
        Assert.AreEqual(3, inventory.RevealedWords.Count);
        for (int i = 0; i < 20 && TwentyOneGame.IsOpen; i++) game.Tick(0f, false, true);
        Assert.IsFalse(TwentyOneGame.IsOpen);
        Assert.IsFalse(Interactables.BlocksMovement);
    }

    [Test]
    public void LeavingTheWinConversationEarlyStillKeepsLossAndAirAndALaterWinIsShort()
    {
        Play(true);
        game.Close();
        Assert.IsTrue(inventory.HasRevealedWord("LOSS"));
        Assert.IsTrue(inventory.HasRevealedWord("AIR"));
        Play(true);
        Assert.AreEqual(TwentyOneGame.Phase.Talking, game.CurrentPhase);
        Assert.AreEqual(StoryScript.AntelopeBeatenAgain[0].Text, game.Runner.RawText);
        Assert.AreEqual(1, game.Runner.LineCount);
    }

    [Test]
    public void LeavingDuringVictoryKeepsTheEarnedClue()
    {
        Play(true);
        game.Close();
        Assert.IsTrue(inventory.HasRevealedWord(TwentyOneGame.Keyword));
        Assert.IsFalse(TwentyOneGame.IsOpen);
        Assert.IsFalse(game.View.IsVisible);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ClosingRestoresTheOriginalCameraEnabledState(bool enabled)
    {
        Assert.IsNotNull(follow);
        follow.enabled = enabled;
        Assert.IsTrue(game.Begin(actor, player, testCamera));
        Assert.IsFalse(follow.enabled);
        game.enabled = false;
        // EditMode fixtures do not receive the Play Mode lifecycle callback.
        Call(game, "OnDisable");
        Assert.IsFalse(TwentyOneGame.IsOpen);
        Assert.AreEqual(enabled, follow.enabled);
        Assert.IsFalse(inventory.HasRevealedWord(TwentyOneGame.Keyword));
    }

    [Test]
    public void BothOrderChoicesHaveMouseHitAreasAndPixelArtDoesNotModifyImportedTextures()
    {
        var source = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Orca_tile_mono.png");
        FilterMode original = source.texture.filterMode;
        Assert.IsTrue(game.Begin(actor, player, testCamera));
        Canvas.ForceUpdateCanvases();
        Assert.AreEqual(0, game.View.OrderChoiceAt(game.View.OrderChoiceCentre(0)));
        Assert.AreEqual(1, game.View.OrderChoiceAt(game.View.OrderChoiceCentre(1)));
        Assert.AreEqual(-1, game.View.OrderChoiceAt(new Vector2(-10f, -10f)));
        Assert.AreEqual(original, source.texture.filterMode);
        Assert.IsNotNull(game.View.Table.Tile(TwentyOneMatch.MaxLimit - 1));
        Texture tile = game.View.Table.TileArt(0).sharedMaterial.mainTexture;
        Assert.AreEqual(FilterMode.Point, tile.filterMode);
        Assert.AreNotSame(source.texture, tile);
    }

    [Test]
    public void ExistingDiceReturnConversationStartsTheConfiguredGameAfterCameraHandoff()
    {
        Set(actor, "diceGame", game);
        Assert.IsTrue(actor.TryTalk());
        actor.Tick(CachudCallout.PanDuration);
        Assert.AreEqual(StoryScript.AntelopeRematch[0].Text, actor.CurrentLine);
        actor.Tick(0f, true);
        actor.Tick(0f, true);
        Assert.IsFalse(TwentyOneGame.IsOpen);
        actor.Tick(CachudCallout.ReturnDuration);
        Assert.IsFalse(CachudCallout.IsOpen);
        Assert.IsTrue(TwentyOneGame.IsOpen);
        Assert.AreEqual(TwentyOneGame.Phase.ChoosingOrder, game.CurrentPhase);
    }

    [Test]
    public void SceneConnectsTheReturnedDiceAndAllFourSuppliedAnimalTiles()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        try
        {
            TwentyOneGame found = null;
            CachudCallout npc = null;
            foreach (GameObject sceneRoot in scene.GetRootGameObjects())
                if (sceneRoot.TryGetComponent(out CachudCallout candidate))
                {
                    npc = candidate;
                    found = sceneRoot.GetComponent<TwentyOneGame>();
                }
            Assert.IsNotNull(found);
            Assert.AreSame(found, new SerializedObject(npc).FindProperty("diceGame").objectReferenceValue);
            var art = new SerializedObject(found).FindProperty("tileSprites");
            Assert.AreEqual(4, art.arraySize);
            for (int i = 0; i < animals.Length; i++)
                Assert.AreEqual("Assets/Sprites/" + animals[i] + "_tile_mono.png",
                    AssetDatabase.GetAssetPath(art.GetArrayElementAtIndex(i).objectReferenceValue));
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    private void Start(bool opponentSecond, int limit = 0)
    {
        Assert.IsTrue(game.Begin(actor, player, testCamera));
        if (limit != 0) UseLimit(limit);
        Assert.IsTrue(game.ChooseOrder(opponentSecond));
        game.Tick(TwentyOneGame.RulesDuration);
    }

    // Winning games use the favourable order and optimal player rolls. Loss tests begin at the
    // forced final-tile position, because Al's casual opening no longer guarantees a loss.
    private void Play(bool playerWins, int limit = 0)
    {
        if (!TwentyOneGame.IsOpen) Assert.IsTrue(game.Begin(actor, player, testCamera));
        if (limit != 0) UseLimit(limit);
        if (!playerWins)
        {
            Assert.IsTrue(game.ChooseOrder((game.Match.Limit - 1) % 2 == 0));
            while (game.Match.Total < game.Match.Limit - 1) Assert.IsTrue(game.Match.Take(game.Match.Turn, 1));
            Call(game, "BeginTurn");
            Assert.AreEqual(TwentyOneGame.Phase.PlayerRolling, game.CurrentPhase);
            game.Tick(0f, true);
            Until(TwentyOneGame.Phase.Lost);
            return;
        }
        bool[] wins = TwentyOneMatchTests.Solve(game.Match.Limit);
        Assert.IsTrue(game.ChooseOrder(playerWins == wins[0]));
        game.Tick(TwentyOneGame.RulesDuration);
        for (int i = 0; i < 5000; i++)
        {
            if (game.CurrentPhase == TwentyOneGame.Phase.Lost || game.CurrentPhase == TwentyOneGame.Phase.Talking) return;
            int best = TwentyOneMatchTests.WinningRoll(wins, game.Match.Total);
            int desired = best > 0 ? best : 1;
            bool stop = game.CurrentPhase == TwentyOneGame.Phase.PlayerRolling && game.Face == desired;
            game.Tick(stop ? 0f : 0.04f, stop);
        }
        Assert.Fail("The game did not end.");
    }

    // Replaces the drawn last tile while the order question is still up.
    private void UseLimit(int limit)
    {
        Assert.AreEqual(TwentyOneGame.Phase.ChoosingOrder, game.CurrentPhase);
        Set(game, "<Match>k__BackingField", new TwentyOneMatch(limit));
        game.Tick(0f);
    }

    // Try again after a loss, listening through any hint Orca gives first.
    private void TryAgain()
    {
        game.Tick(0f, false, true);
        for (int i = 0; i < 20 && game.CurrentPhase == TwentyOneGame.Phase.Hint; i++) game.Tick(10f, false, true);
        Assert.AreNotEqual(TwentyOneGame.Phase.Hint, game.CurrentPhase, "Orca's hint did not end.");
    }

    private void Until(TwentyOneGame.Phase phase)
    {
        for (int i = 0; i < 200 && game.CurrentPhase != phase; i++) game.Tick(0.04f);
        Assert.AreEqual(phase, game.CurrentPhase);
    }

    private static void AssertOnSpot(Transform token, Vector3 spot)
    {
        Vector3 offset = token.position - spot;
        Assert.Less(new Vector2(offset.x, offset.z).magnitude, 0.01f, "The dolphin is not on its spot.");
        Assert.That(offset.y, Is.InRange(0f, 0.07f), "The dolphin should stand on the table.");
    }

    // A tile's outline on screen, from its four corners.
    private Rect TileOnScreen(TwentyOneTable table, int index)
    {
        Transform tile = table.Tile(index);
        float half = table.TileSize * 0.5f;
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        for (int x = -1; x <= 1; x += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            Vector3 point = testCamera.WorldToScreenPoint(tile.position + new Vector3(x * half, 0f, z * half));
            Assert.Greater(point.z, 0f);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    // Overlay canvas corners are already in screen pixels.
    private static Rect ScreenRect(RectTransform rect)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }

    private T ViewField<T>(string name) => (T)typeof(TwentyOneView).GetField(name, Private).GetValue(game.View);

    private static void Set(object target, string name, object value) =>
        target.GetType().GetField(name, Private).SetValue(target, value);

    private static void Call(object target, string name) =>
        target.GetType().GetMethod(name, Private).Invoke(target, null);
}
