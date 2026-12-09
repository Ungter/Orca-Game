using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class MouseTrapBoardTests
{
    // Every hex within reach steps of the middle: a round island.
    private static List<Hex> Disk(int reach)
    {
        var cells = new List<Hex>();
        for (int q = -reach; q <= reach; q++)
            for (int r = -reach; r <= reach; r++)
            {
                var hex = new Hex(q, r);
                if (Hex.Distance(hex, new Hex(0, 0)) <= reach) cells.Add(hex);
            }
        return cells;
    }

    [Test]
    public void HexesSitWhereTheGridSaysAndEachEdgeFacesItsNeighbour()
    {
        var grid = new HexGrid(new Vector2(9f, 34f), 10f);
        foreach (Hex hex in Disk(3))
        {
            Vector2 c = grid.Centre(hex);
            Assert.AreEqual(hex, grid.At(c.x, c.y), "A hex's own middle is in it.");
            Assert.AreEqual(hex, grid.At(c.x + 6f, c.y - 4f), "So is a point well inside it.");
            for (int d = 0; d < 6; d++)
            {
                Vector2 next = grid.Centre(hex.Neighbour(d));
                Assert.AreEqual(grid.Width, Vector2.Distance(c, next), 1e-3f, "Neighbours are a hex width apart.");
                Assert.AreEqual(10f, Vector2.Distance(c, grid.Corner(hex, d)), 1e-3f, "Corners are a radius out.");
                Vector2 edgeMiddle = (grid.Corner(hex, d) + grid.Corner(hex, d + 1)) * 0.5f;
                Assert.Greater(Vector2.Dot((edgeMiddle - c).normalized, (next - c).normalized), 0.999f, "Edge d faces neighbour d.");
                Assert.AreEqual(1, Hex.Distance(hex, hex.Neighbour(d)));
            }
        }
    }

    [Test]
    public void TheVillainRunsTheShortestWayToTheShoreAndGetsAwayFromIt()
    {
        var board = new MouseTrapBoard(Disk(4), null, 3) { BlunderChance = 0.0 };
        board.PlaceMouse(new Hex(0, 0));
        Dictionary<Hex, int> toShore = board.ShoreDistances();
        Assert.AreEqual(4, toShore[board.Mouse]);
        for (int step = 3; step >= 0; step--)
        {
            MouseTrapBoard.Step move = board.MouseTurn();
            Assert.AreEqual(MouseTrapBoard.StepKind.Moved, move.Kind);
            Assert.AreEqual(1, Hex.Distance(move.From, move.To), "One hex at a time.");
            Assert.AreEqual(step, toShore[board.Mouse], "Each step is one nearer the shore.");
        }
        Assert.IsTrue(board.IsShore(board.Mouse));
        MouseTrapBoard.Step away = board.MouseTurn();
        Assert.AreEqual(MouseTrapBoard.StepKind.Escaped, away.Kind, "From the shore he gets away into the sea.");
        Assert.IsFalse(board.Contains(away.To), "Off the island.");
        Assert.AreEqual(MouseTrapBoard.Outcome.Escaped, board.State);
        Assert.IsFalse(board.CanStrike(new Hex(0, 0)), "Nothing more to strike once the game is over.");
    }

    [Test]
    public void ShuttingHimInCatchesHimEvenWithRoomLeftToRunAbout()
    {
        var board = new MouseTrapBoard(Disk(5), null, 4) { BlunderChance = 0.0 };
        board.PlaceMouse(new Hex(0, 0));
        var ring = new List<Hex>();
        foreach (Hex hex in Disk(2))
            if (Hex.Distance(hex, new Hex(0, 0)) == 2) ring.Add(hex);
        for (int i = 0; i < ring.Count - 1; i++)
        {
            Assert.IsTrue(board.Strike(ring[i]));
            Assert.AreEqual(MouseTrapBoard.StepKind.Moved, board.MouseTurn().Kind, "A gap is left, so he still runs.");
            board.PlaceMouse(new Hex(0, 0));
        }
        Assert.IsTrue(board.Strike(ring[ring.Count - 1]));
        Assert.IsFalse(board.CanReachShore());
        Assert.AreEqual(MouseTrapBoard.StepKind.Trapped, board.MouseTurn().Kind, "No way to the shore: caught.");
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, board.State);
    }

    [Test]
    public void NextTurnTellsHowHisTurnWouldEndWithoutTakingIt()
    {
        var middle = new Hex(0, 0);
        var board = new MouseTrapBoard(Disk(4), null, 6) { BlunderChance = 0.0 };
        board.PlaceMouse(middle);
        Assert.AreEqual(MouseTrapBoard.Outcome.Playing, board.NextTurn(), "Room to run.");
        for (int d = 0; d < 5; d++) Assert.IsTrue(board.Strike(middle.Neighbour(d)));
        Assert.AreEqual(MouseTrapBoard.Outcome.Playing, board.NextTurn(), "One way out left.");
        Assert.IsTrue(board.Strike(middle.Neighbour(5)));
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, board.NextTurn());
        Assert.AreEqual(MouseTrapBoard.Outcome.Playing, board.State, "Nothing is changed by asking.");
        Assert.AreEqual(0, board.Turn);
        Assert.AreEqual(MouseTrapBoard.StepKind.Trapped, board.MouseTurn().Kind, "And so it goes.");

        var shore = new MouseTrapBoard(Disk(4), null, 6);
        shore.PlaceMouse(new Hex(4, 0));
        Assert.AreEqual(MouseTrapBoard.Outcome.Escaped, shore.NextTurn(), "From the shore he would get away.");
        Assert.AreEqual(MouseTrapBoard.StepKind.Escaped, shore.MouseTurn().Kind);

        // Stuck in the potion, his next turn is lost; shut in as well, it ends the game instead.
        var sticky = new MouseTrapBoard(Disk(4), null, 6) { BlunderChance = 0.0 };
        sticky.PlaceMouse(middle);
        Assert.IsTrue(sticky.Splash(middle));
        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, sticky.MouseTurn().Kind);
        Assert.IsTrue(sticky.IsStuck);
        Assert.AreEqual(MouseTrapBoard.Outcome.Playing, sticky.NextTurn(), "Stuck with room to run: a lost turn.");
        for (int d = 0; d < 6; d++) sticky.Strike(sticky.Mouse.Neighbour(d));
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, sticky.NextTurn(), "Shut in while stuck: caught now.");
        Assert.AreEqual(MouseTrapBoard.StepKind.Trapped, sticky.MouseTurn().Kind);
    }

    [Test]
    public void OnlyOpenHexesOtherThanHisCanBeStruck()
    {
        var wall = new Hex(1, 0);
        var board = new MouseTrapBoard(Disk(3), new[] { wall }, 5);
        board.PlaceMouse(new Hex(0, 0));
        Assert.IsFalse(board.CanStrike(wall), "The houses can't be struck.");
        Assert.IsFalse(board.CanStrike(new Hex(0, 0)), "Nor the hex he stands on.");
        Assert.IsFalse(board.CanStrike(new Hex(9, 9)), "Nor the sea.");
        Assert.IsTrue(board.Strike(new Hex(-1, 0)));
        Assert.IsFalse(board.Strike(new Hex(-1, 0)), "A sunk hex is gone.");
        Assert.AreEqual(1, board.Strikes);
        Assert.IsFalse(board.IsOpen(wall));
        Assert.IsFalse(board.IsOpen(new Hex(-1, 0)));
    }

    // The clue letter's map turns half round for the lighthouse's game: the same island, seen
    // from the other side.
    [Test]
    public void TheLettersMapTurnsHalfRoundForTheLighthouse()
    {
        var frame = new ClueMapArt.Frame(new Bounds(new Vector3(9f, 0f, 34f), new Vector3(220f, 40f, 390f)), ClueMapArt.MapArea);
        ClueMapArt.Frame turned = frame.Turn();
        Assert.IsFalse(frame.Turned);
        Assert.IsTrue(turned.Turned);
        foreach (Vector3 p in new[] { new Vector3(9f, 0f, 34f), new Vector3(100f, 0f, -120f), new Vector3(-60f, 0f, 180f) })
        {
            Vector2 a = frame.ToLetter(p), b = turned.ToLetter(p);
            Assert.AreEqual(frame.Centre.x * 2f - a.x, b.x, 1e-3f, "Mirrored through the map's middle.");
            Assert.AreEqual(frame.Centre.y * 2f - a.y, b.y, 1e-3f);
            Vector3 back = turned.ToWorld(b.x, b.y);
            Assert.AreEqual(p.x, back.x, 1e-3f, "And back again.");
            Assert.AreEqual(p.z, back.z, 1e-3f);
        }
        Assert.Less(turned.ToLetter(new Vector3(-100f, 0f, 34f)).y, turned.ToLetter(new Vector3(100f, 0f, 34f)).y, "Turned, west (-x) is up.");
    }

    [Test]
    public void HeAlwaysStartsOnTheSameHexWhateverTheSeed()
    {
        var walls = new[] { new Hex(0, 0), new Hex(1, -1) };
        var board = new MouseTrapBoard(Disk(5), walls, 11);
        Dictionary<Hex, int> depth = board.Depths();
        int deepest = 0;
        foreach (var pair in depth)
            if (board.IsOpen(pair.Key)) deepest = Mathf.Max(deepest, pair.Value);
        List<Hex> heart = board.CentralCells();
        Assert.IsNotEmpty(heart);
        foreach (Hex hex in heart)
        {
            Assert.IsTrue(board.IsOpen(hex), "Never on a house.");
            Assert.GreaterOrEqual(depth[hex], deepest - 1, "Only towards the middle.");
        }
        CollectionAssert.Contains(heart, board.Mouse, "Without a fixed start, a fixed hex in the heart.");
        Assert.AreEqual(board.Start, board.Mouse);
        for (int seed = 0; seed < 20; seed++)
            Assert.AreEqual(board.Mouse, new MouseTrapBoard(Disk(5), walls, seed).Mouse, "Any seed, same start.");

        var start = new Hex(2, -1);
        Assert.AreEqual(start, new MouseTrapBoard(Disk(5), walls, 3, start).Mouse, "The caller's fixed start.");
        Assert.AreEqual(board.Mouse, new MouseTrapBoard(Disk(5), walls, 3, new Hex(0, 0)).Mouse, "Never on a house, even if asked.");
    }

    [Test]
    public void NowAndThenHeBlundersOffEveryShortestWay()
    {
        var board = new MouseTrapBoard(Disk(4), null, 7) { BlunderChance = 1.0 };
        // Off the middle, so some neighbours lie off every shortest way.
        board.PlaceMouse(new Hex(1, 0));
        Dictionary<Hex, int> toShore = board.ShoreDistances();
        MouseTrapBoard.Step step = board.MouseTurn();
        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, step.Kind);
        Assert.IsTrue(step.Blunder);
        Assert.AreEqual(1, Hex.Distance(step.From, step.To), "Still one open hex at a time.");
        Assert.GreaterOrEqual(toShore[step.To], toShore[step.From], "Not a step nearer the shore.");

        // From the middle of a tiny island every neighbour is on a shortest way: no blunder to make.
        var tiny = new MouseTrapBoard(Disk(1), null, 7) { BlunderChance = 1.0 };
        tiny.PlaceMouse(new Hex(0, 0));
        MouseTrapBoard.Step plain = tiny.MouseTurn();
        Assert.IsFalse(plain.Blunder, "With no way off the shortest ones he takes the shortest.");
        Assert.IsTrue(tiny.IsShore(plain.To));

        // About one step in three by default, and the same dice give the same game.
        int blunders = 0, steps = 0;
        var a = new MouseTrapBoard(Disk(6), null, 0) { Random = new System.Random(42) };
        var b = new MouseTrapBoard(Disk(6), null, 0) { Random = new System.Random(42) };
        Assert.AreEqual(MouseTrapBoard.DefaultBlunderChance, a.BlunderChance, 1e-9);
        for (int game = 0; game < 60; game++)
        {
            a.Reset();
            b.Reset();
            while (a.State == MouseTrapBoard.Outcome.Playing)
            {
                MouseTrapBoard.Step sa = a.MouseTurn(), sb = b.MouseTurn();
                Assert.AreEqual(sa.To, sb.To, "Same dice, same steps.");
                if (sa.Kind != MouseTrapBoard.StepKind.Moved) continue;
                steps++;
                if (sa.Blunder) blunders++;
            }
        }
        Assert.That(blunders / (float)steps, Is.InRange(0.15f, 0.45f));
    }

    [Test]
    public void ResetPutsTheBoardBackAsItBeganOrOnANewStart()
    {
        var board = new MouseTrapBoard(Disk(4), null, 2, new Hex(1, 0));
        Assert.IsTrue(board.Strike(new Hex(-1, 0)));
        Assert.IsTrue(board.Strike(new Hex(0, 1)));
        while (board.State == MouseTrapBoard.Outcome.Playing) board.MouseTurn();
        board.Reset();
        Assert.AreEqual(MouseTrapBoard.Outcome.Playing, board.State);
        Assert.AreEqual(new Hex(1, 0), board.Mouse);
        Assert.IsEmpty(board.Sunk);
        Assert.AreEqual(0, board.Strikes);
        Assert.IsTrue(board.IsOpen(new Hex(-1, 0)));

        board.Reset(new Hex(-2, 1));
        Assert.AreEqual(new Hex(-2, 1), board.Mouse, "A new start...");
        board.MouseTurn();
        board.Reset();
        Assert.AreEqual(new Hex(-2, 1), board.Mouse, "...that later resets keep.");
        board.Reset(new Hex(9, 9));
        Assert.AreEqual(new Hex(-2, 1), board.Mouse, "Never off the board.");
    }

    [Test]
    public void FromTheFirstStrikeHeRuns()
    {
        var board = new MouseTrapBoard(Disk(4), null, 1, new Hex(0, 0)) { BlunderChance = 0.0 };
        Assert.IsTrue(board.Strike(new Hex(3, 0)));
        MouseTrapBoard.Step step = board.MouseTurn();
        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, step.Kind, "No head start.");
        Assert.AreNotEqual(new Hex(0, 0), board.Mouse);
    }

    // The search behind his starts: whether some strikes are sure to shut him in however he runs.
    // In the open a few never do; in a dead end against the houses one does; out of a nook with two
    // open sides he slips away from two; in a yard with two gates two do. A narrow, quick search may
    // miss a run, but a run it finds is sure: played out against the real rules it shuts him in
    // whichever way he breaks ties.
    [Test]
    public void TheSearchFindsARunOfStrikesThatIsSureToShutHimIn()
    {
        var open = new MouseTrapBoard(Disk(4), null, 1, new Hex(0, 0));
        Assert.AreEqual(-1, open.StrikesToTrap(3, 2), "In the open, three strikes never do.");

        var hub = new Hex(0, 0);
        var deadEnd = new[] { hub.Neighbour(0), hub.Neighbour(1), hub.Neighbour(2), hub.Neighbour(3), hub.Neighbour(4) };
        var end = new MouseTrapBoard(Disk(4), deadEnd, 1, hub);
        Assert.IsTrue(end.CanTrapWithin(1, out Hex shut, 1), "A dead end: one strike shuts it.");
        Assert.AreEqual(hub.Neighbour(5), shut);

        var nook = new[] { hub.Neighbour(0), hub.Neighbour(1), hub.Neighbour(2), hub.Neighbour(3) };
        Assert.AreEqual(-1, new MouseTrapBoard(Disk(4), nook, 1, hub).StrikesToTrap(2, 2), "Two open sides: he slips out.");

        // A walled yard with a gate on either side: one strike can't shut both, but the search
        // finds two that do, however he runs.
        var yard = new List<Hex>();
        foreach (Hex hex in Disk(2))
            if (Hex.Distance(hex, hub) == 2 && hex != new Hex(2, 0) && hex != new Hex(-2, 0)) yard.Add(hex);
        Assert.AreEqual(-1, new MouseTrapBoard(Disk(5), yard, 1, hub).StrikesToTrap(1, 3));
        for (int seed = 0; seed < 6; seed++)
        {
            var board = new MouseTrapBoard(Disk(5), yard, seed, hub) { BlunderChance = 0.0 };
            int left = board.StrikesToTrap(8, 3, 6, 4000);
            Assert.AreEqual(2, left, "Found by the narrow search.");
            for (; board.State == MouseTrapBoard.Outcome.Playing; left--)
            {
                Assert.IsTrue(board.CanTrapWithin(left, out Hex strike, 3, 6, 16000), "The plan still holds.");
                Assert.IsTrue(board.Strike(strike));
                board.MouseTurn();
            }
            Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, board.State, "Seed " + seed);
        }
    }

    // ---- The second stage: fading strikes, the potion, the orca, gusts and the hint ----------

    // A round island with no blunders, so every step he takes is a shortest one.
    private static MouseTrapBoard Quiet(int reach, Hex? start = null, int seed = 1, IEnumerable<Hex> walls = null)
        => new MouseTrapBoard(Disk(reach), walls, seed, start) { BlunderChance = 0.0 };

    // The same seed must give the game it always did when none of the new rules is used: his steps
    // are played out again here by the first-stage rules, with the same dice.
    [Test]
    public void WithoutTheSecondStageRulesTheSeededGameIsTheOldOne()
    {
        var board = new MouseTrapBoard(Disk(5), new[] { new Hex(1, 0), new Hex(-1, 2) }, 77);
        var dice = new System.Random(77);
        Dictionary<Hex, int> toShore = board.ShoreDistances();
        for (int game = 0; game < 40; game++)
        {
            board.Reset();
            Hex at = board.Start;
            while (board.State == MouseTrapBoard.Outcome.Playing)
            {
                Hex expected;
                if (board.IsShore(at))
                {
                    var ways = new List<int>();
                    for (int d = 0; d < 6; d++)
                        if (!board.Contains(at.Neighbour(d))) ways.Add(d);
                    expected = at.Neighbour(ways[dice.Next(ways.Count)]);
                }
                else
                {
                    var best = new List<Hex>();
                    for (int d = 0; d < 6; d++)
                    {
                        Hex next = at.Neighbour(d);
                        if (board.IsOpen(next) && toShore.TryGetValue(next, out int distance) && distance == toShore[at] - 1) best.Add(next);
                    }
                    expected = default;
                    bool blunder = dice.NextDouble() < board.BlunderChance;
                    var astray = new List<Hex>();
                    for (int d = 0; d < 6; d++)
                    {
                        Hex next = at.Neighbour(d);
                        if (board.IsOpen(next) && !best.Contains(next)) astray.Add(next);
                    }
                    if (blunder && astray.Count > 0) expected = astray[dice.Next(astray.Count)];
                    else expected = best[dice.Next(best.Count)];
                }
                MouseTrapBoard.Step step = board.MouseTurn();
                Assert.AreEqual(expected, step.To, "Game " + game);
                Assert.IsFalse(step.Gusted);
                Assert.AreEqual(step.From, step.Start);
                Assert.AreEqual(step.From, step.Via);
                at = step.To;
            }
        }
    }

    [Test]
    public void AStrikeBlocksForExactlyItsLifeAndALastingOneNeverFades()
    {
        var board = Quiet(4, new Hex(0, 0));
        board.StrikeLife = 2;
        var fading = new Hex(3, 0);
        var lasting = new Hex(-3, 0);
        Assert.IsTrue(board.Strike(fading));
        Assert.IsTrue(board.Strike(lasting, true));
        Assert.AreEqual(2, board.TurnsLeft(fading));
        Assert.AreEqual(-1, board.TurnsLeft(lasting), "A lasting strike never fades.");
        Assert.AreEqual(-1, board.TurnsLeft(new Hex(1, 1)), "Nor does a hex that is not sunk.");

        board.MouseTurn();
        Assert.AreEqual(1, board.Turn);
        Assert.IsTrue(board.IsSunk(fading));
        Assert.AreEqual(1, board.TurnsLeft(fading));
        Assert.IsEmpty(board.Faded);

        // Struck during turn 1, this one blocks turns 2 and 3.
        var later = new Hex(0, 3);
        Assert.IsTrue(board.Strike(later));
        Assert.AreEqual(2, board.TurnsLeft(later));

        board.MouseTurn();
        Assert.IsFalse(board.IsSunk(fading), "Gone at the end of turn 2 (struck at 0, life 2).");
        Assert.IsTrue(board.IsOpen(fading));
        CollectionAssert.AreEqual(new[] { fading }, board.Faded);
        Assert.AreEqual(-1, board.TurnsLeft(fading));
        Assert.IsTrue(board.IsSunk(later));
        Assert.AreEqual(1, board.TurnsLeft(later));

        board.MouseTurn();
        CollectionAssert.AreEqual(new[] { later }, board.Faded);
        Assert.IsFalse(board.IsSunk(later));

        board.MouseTurn();
        Assert.AreEqual(4, board.Turn);
        Assert.IsEmpty(board.Faded, "Faded is only what went at the end of the last turn.");
        Assert.IsTrue(board.IsSunk(lasting));
        Assert.AreEqual(3, board.Strikes, "Strikes still counts every strike made.");
    }

    [Test]
    public void ASplashMakesAHexAndItsNeighboursStickyButNeverAHouse()
    {
        var wall = new Hex(1, 0);
        var board = Quiet(4, new Hex(-3, 0), 1, new[] { wall });
        Assert.IsFalse(board.Splash(new Hex(9, 9)), "Not on the sea.");
        Assert.IsTrue(board.Splash(new Hex(0, 0)));
        Assert.AreEqual(6, board.Sticky.Count, "The middle and its five neighbours that are not houses.");
        CollectionAssert.Contains(board.Sticky, new Hex(0, 0));
        CollectionAssert.DoesNotContain(board.Sticky, wall);

        var wide = Quiet(4, new Hex(-3, 0), 1, new[] { wall });
        Assert.IsTrue(wide.Splash(new Hex(0, 0), 2));
        Assert.AreEqual(18, wide.Sticky.Count, "Nineteen hexes within two, less the house.");

        var edge = Quiet(4, new Hex(0, 0));
        Assert.IsTrue(edge.Splash(new Hex(4, 0)));
        Assert.AreEqual(4, edge.Sticky.Count, "Only the hexes that are on the board.");

        // Once the game is over nothing more can be poured, guarded or pushed.
        var over = Quiet(1, new Hex(1, 0));
        over.MouseTurn();
        Assert.AreEqual(MouseTrapBoard.Outcome.Escaped, over.State);
        Assert.IsFalse(over.Splash(new Hex(0, 0)));
        Assert.IsFalse(over.Spill(new Hex(0, 0)));
        Assert.IsFalse(over.Guard(new Hex(1, 0)));
        Assert.AreEqual(0, over.Push());
    }

    [Test]
    public void SteppingOntoAStickyHexCostsExactlyOneTurn()
    {
        var board = Quiet(4, new Hex(0, 0));
        board.Splash(new Hex(0, 0), 1);
        Assert.IsFalse(board.IsStuck);
        MouseTrapBoard.Step first = board.MouseTurn();
        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, first.Kind);
        Assert.IsTrue(board.IsStuck, "Every neighbour is sticky.");
        Hex held = board.Mouse;

        MouseTrapBoard.Step lost = board.MouseTurn();
        Assert.AreEqual(MouseTrapBoard.StepKind.Stuck, lost.Kind);
        Assert.AreEqual(held, lost.From);
        Assert.AreEqual(held, lost.To);
        Assert.AreEqual(held, board.Mouse);
        Assert.AreEqual(2, board.Turn, "A lost turn still counts.");
        Assert.IsFalse(board.IsStuck);

        MouseTrapBoard.Step free = board.MouseTurn();
        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, free.Kind);
        Assert.AreNotEqual(held, board.Mouse);
        Assert.AreEqual(3, board.Turn);
        Assert.IsFalse(board.IsStuck, "Beyond the splash the ground is clean.");
    }

    // Shut in while stuck in a puddle, he is trapped on the turn he loses: not a strike later.
    [Test]
    public void ShutInWhileStuckHeIsTrappedOnTheTurnHeLoses()
    {
        var board = new MouseTrapBoard(Disk(5), null, 3, new Hex(0, 0)) { BlunderChance = 0.0 };
        Assert.IsTrue(board.Splash(new Hex(0, 0), 1));
        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, board.MouseTurn().Kind);
        Assert.IsTrue(board.IsStuck);
        Hex mouse = board.Mouse;
        for (int d = 0; d < 6; d++) board.Strike(mouse.Neighbour(d), true);
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, board.NextTurn(), "Shut in: caught, stuck or not.");
        MouseTrapBoard.Step step = board.MouseTurn();
        Assert.AreEqual(MouseTrapBoard.StepKind.Trapped, step.Kind);
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, board.State);
        Assert.IsFalse(board.IsStuck);
    }

    // The glare (the third stage's beam): he keeps out of it while he has another way out, and when
    // every way out runs through it he is caught in the light where he stands.
    [Test]
    public void HeKeepsOutOfTheGlareAndIsCaughtWhenEveryWayOutRunsThroughIt()
    {
        var board = new MouseTrapBoard(Disk(5), null, 3, new Hex(0, 0)) { BlunderChance = 0.0 };
        var eastRing = new List<Hex>();
        foreach (Hex cell in Disk(5))
            if (Hex.Distance(cell, new Hex(0, 0)) == 2 && cell.Q > 0) eastRing.Add(cell);
        board.Glare = eastRing;
        for (int turn = 0; turn < 10 && board.State == MouseTrapBoard.Outcome.Playing; turn++)
        {
            board.MouseTurn();
            Assert.IsFalse(board.IsGlare(board.Mouse) && board.State == MouseTrapBoard.Outcome.Playing, "Never into the light while there is another way.");
        }
        Assert.AreEqual(MouseTrapBoard.Outcome.Escaped, board.State, "Round it and away.");

        var cornered = new MouseTrapBoard(Disk(5), null, 3, new Hex(0, 0)) { BlunderChance = 0.0 };
        var ring = new List<Hex>();
        foreach (Hex cell in Disk(5))
            if (Hex.Distance(cell, new Hex(0, 0)) == 2) ring.Add(cell);
        cornered.Glare = ring;
        Assert.IsFalse(cornered.CanStrike(new Hex(0, 0)));
        Assert.IsTrue(cornered.CanStrike(ring[0]), "The light's hexes can still take a wall.");
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, cornered.NextTurn(), "Every way out runs through the light.");
        MouseTrapBoard.Step step = cornered.MouseTurn();
        Assert.AreEqual(MouseTrapBoard.StepKind.Snared, step.Kind);
        Assert.AreEqual(new Hex(0, 0), cornered.Mouse, "Caught where he stands.");
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, cornered.State);
        cornered.Reset();
        Assert.AreEqual(ring.Count, cornered.Glare.Count, "Reset keeps the glare.");
    }

    // Holding his course, he takes the equally short step that turns him least, then the first in the
    // board's order; PredictStep knows it.
    [Test]
    public void HoldingHisCourseHeTurnsAsLittleAsHeCan()
    {
        var board = new MouseTrapBoard(Disk(5), null, 3, new Hex(0, 0)) { BlunderChance = 0.0, HoldsCourse = true, StartCourse = 0 };
        Assert.AreEqual(new Hex(1, 0), board.PredictStep());
        board.MouseTurn();
        Assert.AreEqual(new Hex(1, 0), board.Mouse, "Straight on.");
        board.MouseTurn();
        Assert.AreEqual(new Hex(2, 0), board.Mouse);
        Assert.IsTrue(board.Strike(new Hex(3, 0)));
        Assert.AreEqual(new Hex(2, 1), board.PredictStep(), "Blocked ahead: a sixth of a turn either way, the first in order.");
        board.MouseTurn();
        Assert.AreEqual(new Hex(2, 1), board.Mouse);
        Assert.AreEqual(1, board.Course);
        board.Reset(new Hex(0, 0));
        Assert.AreEqual(0, board.Course, "A reset puts him back on his first course.");
    }

    // His turn the caller's way (lurking in the fog): a step to the neighbour given (or a wait), the
    // turn clock and his course kept, a lost turn when stuck, and trapped when no exit can be reached.
    [Test]
    public void SneakingHeStepsWhereHeIsToldAndTheTurnRunsAsAnyOther()
    {
        var board = new MouseTrapBoard(Disk(5), null, 3, new Hex(0, 0));
        MouseTrapBoard.Step step = board.SneakTo(new Hex(0, 1));
        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, step.Kind);
        Assert.AreEqual(new Hex(0, 1), board.Mouse);
        Assert.AreEqual(1, board.Course);
        Assert.AreEqual(1, board.Turn);
        Assert.AreEqual(MouseTrapBoard.StepKind.Waited, board.SneakTo(new Hex(3, 3)).Kind, "Not a neighbour: he waits.");
        Assert.AreEqual(MouseTrapBoard.StepKind.Waited, board.SneakTo(board.Mouse).Kind);
        Assert.IsTrue(board.Splash(new Hex(1, 1), 0));
        board.SneakTo(new Hex(1, 1));
        Assert.IsTrue(board.IsStuck);
        Assert.AreEqual(MouseTrapBoard.StepKind.Stuck, board.SneakTo(new Hex(2, 1)).Kind);
        Assert.AreEqual(new Hex(1, 1), board.Mouse);
        for (int d = 0; d < 6; d++) board.Strike(board.Mouse.Neighbour(d), true);
        Assert.AreEqual(MouseTrapBoard.StepKind.Trapped, board.SneakTo(new Hex(2, 1)).Kind);
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, board.State);
    }

    [Test]
    public void APushIntoTheGlareCatchesHim()
    {
        var board = new MouseTrapBoard(Disk(5), null, 3, new Hex(2, 0)) { Glare = new[] { new Hex(1, 0) } };
        Assert.AreEqual(1, board.Push(2), "Pushed inland once, into the light.");
        Assert.AreEqual(new Hex(1, 0), board.Mouse);
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, board.State);
    }

    [Test]
    public void StuckAndCorneredInTheLightHeIsCaughtOnTheTurnHeLoses()
    {
        var board = new MouseTrapBoard(Disk(5), null, 3, new Hex(0, 0)) { BlunderChance = 0.0 };
        Assert.IsTrue(board.Splash(new Hex(0, 0), 1));
        board.MouseTurn();
        Assert.IsTrue(board.IsStuck);
        var ring = new List<Hex>();
        foreach (Hex cell in Disk(5))
            if (Hex.Distance(cell, board.Mouse) == 2) ring.Add(cell);
        board.Glare = ring;
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, board.NextTurn());
        Assert.AreEqual(MouseTrapBoard.StepKind.Snared, board.MouseTurn().Kind);
    }

    [Test]
    public void HeCannotEscapeFromTheShoreWhileStuck()
    {
        var board = Quiet(4, new Hex(3, 0));
        // All three shore hexes beside him are sticky.
        board.Splash(new Hex(4, 0), 0);
        board.Splash(new Hex(4, -1), 0);
        board.Splash(new Hex(3, 1), 0);
        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, board.MouseTurn().Kind);
        Assert.IsTrue(board.IsShore(board.Mouse));
        Assert.IsTrue(board.IsStuck);
        Assert.AreEqual(MouseTrapBoard.StepKind.Stuck, board.MouseTurn().Kind, "On the shore, but held fast.");
        Assert.AreEqual(MouseTrapBoard.Outcome.Playing, board.State);
        Assert.AreEqual(MouseTrapBoard.StepKind.Escaped, board.MouseTurn().Kind);
        Assert.AreEqual(MouseTrapBoard.Outcome.Escaped, board.State);
    }

    [Test]
    public void ASpillGrowsOneRingEachTurnAndEachSpillGrowsOnItsOwn()
    {
        var board = Quiet(4, new Hex(0, 0));
        Assert.IsTrue(board.Spill(new Hex(0, 0), 2));
        Assert.AreEqual(1, board.Sticky.Count);
        board.MouseTurn();
        Assert.AreEqual(6, board.Spread.Count);
        foreach (Hex hex in board.Spread) Assert.AreEqual(1, Hex.Distance(hex, new Hex(0, 0)));
        Assert.AreEqual(7, board.Sticky.Count);
        Assert.IsFalse(board.IsStuck, "He left before it grew.");
        board.MouseTurn();
        Assert.AreEqual(12, board.Spread.Count);
        foreach (Hex hex in board.Spread) Assert.AreEqual(2, Hex.Distance(hex, new Hex(0, 0)));
        Assert.AreEqual(19, board.Sticky.Count);
        board.MouseTurn();
        Assert.IsEmpty(board.Spread, "Two turns of growth, then it stays.");
        Assert.AreEqual(19, board.Sticky.Count);

        // Growth leaves the houses clear.
        var wall = new Hex(1, 0);
        var walled = Quiet(4, new Hex(-3, 0), 1, new[] { wall });
        walled.Spill(new Hex(0, 0), 1);
        walled.MouseTurn();
        Assert.AreEqual(5, walled.Spread.Count);
        CollectionAssert.DoesNotContain(walled.Sticky, wall);

        // Two spills, each with its own number of turns.
        var two = Quiet(6, new Hex(0, 0));
        two.Spill(new Hex(-3, 0), 1);
        two.Spill(new Hex(3, 0), 2);
        two.MouseTurn();
        Assert.AreEqual(12, two.Spread.Count);
        Assert.AreEqual(14, two.Sticky.Count);
        two.MouseTurn();
        Assert.AreEqual(12, two.Spread.Count, "Only the second keeps growing.");
        Assert.AreEqual(26, two.Sticky.Count);
    }

    [Test]
    public void AGuardedShoreBlocksTheEscapeSoHeGoesRoundToAnExit()
    {
        var board = Quiet(3, new Hex(2, 0));
        Assert.IsFalse(board.Guard(new Hex(0, 0)), "Only the shore can be guarded.");
        Assert.IsFalse(board.Guard(new Hex(9, 9)));
        Assert.IsTrue(board.Guard(new Hex(3, 0), 3));
        CollectionAssert.AreEquivalent(new[] { new Hex(3, 0), new Hex(2, 1), new Hex(3, -1) }, board.Guarded);
        Assert.IsTrue(board.IsGuarded(new Hex(2, 1)));
        Assert.IsFalse(board.IsExit(new Hex(3, 0)));
        Assert.IsTrue(board.IsExit(new Hex(3, -2)));
        Assert.IsFalse(board.IsExit(new Hex(0, 0)), "Inland hexes are no exit.");

        // Unguarded he would run to the shore and be gone on his second turn; now the shore beside him is
        // guarded, so he goes round to an exit and only escapes on the third.
        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, board.MouseTurn().Kind);
        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, board.MouseTurn().Kind);
        Assert.AreEqual(MouseTrapBoard.Outcome.Playing, board.State);
        Assert.IsTrue(board.IsExit(board.Mouse));
        Assert.AreEqual(MouseTrapBoard.StepKind.Escaped, board.MouseTurn().Kind);
    }

    [Test]
    public void WithOnlyGuardedShoreInReachHeWaitsThereAndEscapesWhenTheGuardLeaves()
    {
        var board = Quiet(1, new Hex(0, 0));
        board.Strike(new Hex(-1, 0));
        board.Strike(new Hex(-1, 1));
        board.Strike(new Hex(0, -1));
        Assert.IsTrue(board.Guard(new Hex(1, 0), 3));
        Assert.AreEqual(3, board.Guarded.Count, "The hex and the two shore hexes beside it.");

        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, board.MouseTurn().Kind, "He makes for the guarded shore.");
        Assert.IsTrue(board.IsGuarded(board.Mouse));
        Hex post = board.Mouse;
        for (int turn = 2; turn <= 3; turn++)
        {
            MouseTrapBoard.Step wait = board.MouseTurn();
            Assert.AreEqual(MouseTrapBoard.StepKind.Waited, wait.Kind, "Turn " + turn);
            Assert.AreEqual(post, wait.From);
            Assert.AreEqual(post, wait.To);
            Assert.AreEqual(MouseTrapBoard.Outcome.Playing, board.State);
        }
        Assert.AreEqual(3, board.Turn);
        Assert.IsEmpty(board.Guarded, "The guard leaves at the end of the third turn.");
        Assert.AreEqual(MouseTrapBoard.StepKind.Escaped, board.MouseTurn().Kind);
    }

    [Test]
    public void HeIsTrappedOnlyWhenNoShoreAtAllCanBeReached()
    {
        var board = Quiet(1, new Hex(0, 0));
        board.Guard(new Hex(1, 0), 5);
        foreach (Hex hex in Disk(1))
            if (hex != new Hex(0, 0)) Assert.IsTrue(board.Strike(hex));
        Assert.IsFalse(board.CanReachShore());
        Assert.AreEqual(MouseTrapBoard.StepKind.Trapped, board.MouseTurn().Kind);
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, board.State);

        // The guarded shore alone is still shore, so he is not trapped while he can reach it.
        var open = Quiet(1, new Hex(0, 0));
        open.Guard(new Hex(1, 0), 5);
        foreach (Hex hex in new[] { new Hex(-1, 0), new Hex(-1, 1), new Hex(0, -1) }) open.Strike(hex);
        Assert.IsTrue(open.CanReachShore());
        Assert.AreNotEqual(MouseTrapBoard.StepKind.Trapped, open.MouseTurn().Kind);
    }

    [Test]
    public void GuardsExpireAtTheEndOfTheirLastTurnAndALaterGuardExtendsThem()
    {
        var board = Quiet(3, new Hex(0, 0));
        var post = new Hex(3, 0);
        Assert.IsTrue(board.Guard(post, 2));
        board.MouseTurn();
        Assert.IsTrue(board.IsGuarded(post));
        board.MouseTurn();
        Assert.IsFalse(board.IsGuarded(post), "Gone at the end of the second turn.");
        Assert.IsEmpty(board.Guarded);

        var again = Quiet(3, new Hex(0, 0));
        again.Guard(post, 3);
        again.Guard(post, 1);
        again.MouseTurn();
        again.MouseTurn();
        Assert.IsTrue(again.IsGuarded(post), "A shorter guard never cuts a longer one.");
        again.MouseTurn();
        Assert.IsFalse(again.IsGuarded(post));
    }

    [Test]
    public void APushThrowsHimBackInlandWithoutTakingATurn()
    {
        var board = Quiet(4, new Hex(3, 0));
        Assert.AreEqual(2, board.Push(2));
        CollectionAssert.AreEqual(new[] { new Hex(2, 0), new Hex(1, 0) }, board.Pushed);
        Assert.AreEqual(new Hex(1, 0), board.Mouse);
        Assert.AreEqual(0, board.Turn, "A push is no turn of his.");

        Assert.AreEqual(1, board.Push(5), "Stops at the middle, where no neighbour is further.");
        CollectionAssert.AreEqual(new[] { new Hex(0, 0) }, board.Pushed, "Pushed is only the last push.");
        Assert.AreEqual(0, board.Push());
        Assert.IsEmpty(board.Pushed);
        Assert.AreEqual(new Hex(0, 0), board.Mouse);
    }

    [Test]
    public void EveryGustEveryNthTurnGivesHimASecondStep()
    {
        var board = Quiet(6, new Hex(0, 0));
        board.GustEvery = 3;
        Assert.IsFalse(board.GustNext);
        for (int turn = 1; turn <= 4; turn++)
        {
            Assert.AreEqual(turn % 3 == 0, board.GustNext, "Before turn " + turn);
            Hex before = board.Mouse;
            int toShore = board.ShoreDistances()[before];
            MouseTrapBoard.Step step = board.MouseTurn();
            Assert.AreEqual(MouseTrapBoard.StepKind.Moved, step.Kind);
            Assert.AreEqual(turn % 3 == 0, step.Gusted);
            Assert.AreEqual(before, step.Start);
            Assert.AreEqual(toShore - (step.Gusted ? 2 : 1), board.ShoreDistances()[board.Mouse]);
            if (step.Gusted)
            {
                Assert.AreEqual(1, Hex.Distance(step.Start, step.Via));
                Assert.AreEqual(step.Via, step.From, "From and To are the last step.");
                Assert.AreEqual(1, Hex.Distance(step.From, step.To));
                Assert.AreEqual(step.To, board.Mouse);
            }
            else Assert.AreEqual(step.Start, step.Via, "No gust: Via is the start.");
        }
        Assert.AreEqual(4, board.Turn);
    }

    [Test]
    public void OnAGustFromNextToTheShoreTheSecondStepIsTheEscape()
    {
        var board = Quiet(4, new Hex(3, 0));
        board.GustEvery = 1;
        MouseTrapBoard.Step step = board.MouseTurn();
        Assert.AreEqual(MouseTrapBoard.StepKind.Escaped, step.Kind);
        Assert.IsTrue(step.Gusted);
        Assert.AreEqual(new Hex(3, 0), step.Start);
        Assert.AreEqual(step.Via, step.From, "He leaves from the shore hex the first step reached.");
        Assert.IsTrue(board.IsShore(step.From));
        Assert.IsFalse(board.Contains(step.To));
        Assert.AreEqual(step.From.Neighbour(step.Direction), step.To);
        Assert.AreEqual(MouseTrapBoard.Outcome.Escaped, board.State);

        // With the shore beside him guarded, no exit is within one step: the gust cannot carry him out.
        var guarded = Quiet(4, new Hex(3, 0));
        guarded.GustEvery = 1;
        guarded.Guard(new Hex(4, 0), 3);
        guarded.Guard(new Hex(3, 1), 3);
        guarded.Guard(new Hex(4, -1), 3);
        Assert.AreNotEqual(MouseTrapBoard.StepKind.Escaped, guarded.MouseTurn().Kind);
        Assert.AreEqual(MouseTrapBoard.Outcome.Playing, guarded.State);
    }

    [Test]
    public void AStickyFirstStepCancelsTheGust()
    {
        var board = Quiet(4, new Hex(0, 0));
        board.GustEvery = 1;
        board.Splash(new Hex(0, 0), 1);
        MouseTrapBoard.Step first = board.MouseTurn();
        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, first.Kind);
        Assert.IsFalse(first.Gusted, "Stuck by the first step: no second.");
        Assert.AreEqual(first.Start, first.Via);
        Assert.AreEqual(1, Hex.Distance(first.Start, first.To));
        Assert.IsTrue(board.IsStuck);
        Assert.AreEqual(MouseTrapBoard.StepKind.Stuck, board.MouseTurn().Kind, "A gust turn lost to the stickiness is just lost.");
        MouseTrapBoard.Step free = board.MouseTurn();
        Assert.IsTrue(free.Gusted, "Free again, the next gust blows.");
        Assert.AreEqual(1, board.ShoreDistances()[board.Mouse]);
    }

    [Test]
    public void ForeseenHeNeverBlundersAndBreaksTiesByTheBoardsOrder()
    {
        var board = new MouseTrapBoard(Disk(4), null, 7) { BlunderChance = 1.0 };
        board.PlaceMouse(new Hex(1, 0));
        Dictionary<Hex, int> toShore = board.ShoreDistances();
        board.Foresee();
        Assert.IsTrue(board.Foreseen);
        MouseTrapBoard.Step step = board.MouseTurn();
        Assert.IsFalse(step.Blunder, "Even with every step a blunder.");
        Assert.AreEqual(toShore[step.From] - 1, toShore[step.To]);
        Assert.IsFalse(board.Foreseen, "The hint lasts one turn.");

        // Of the three equally short ways from (1, 0) the first in order is the lowest q.
        for (int seed = 0; seed < 10; seed++)
        {
            var tied = new MouseTrapBoard(Disk(4), null, seed) { BlunderChance = 1.0 };
            tied.PlaceMouse(new Hex(1, 0));
            tied.Foresee();
            Assert.AreEqual(new Hex(1, 1), tied.MouseTurn().To, "Seed " + seed);
        }
    }

    [Test]
    public void PredictStepMatchesTheActualStepAndChangesNothing()
    {
        var board = new MouseTrapBoard(Disk(4), null, 5) { BlunderChance = 1.0 };
        board.PlaceMouse(new Hex(1, 0));
        Assert.AreEqual(new Hex(1, 1), board.PredictStep());
        Hex withStrike = board.PredictStep(new Hex(1, 1));
        Assert.AreEqual(new Hex(2, -1), withStrike, "With the first choice struck, the next in order.");
        Assert.IsEmpty(board.Sunk, "The extra strike is only supposed.");
        Assert.AreEqual(0, board.Turn);
        Assert.AreEqual(new Hex(1, 0), board.Mouse);
        Assert.AreEqual(new System.Random(5).NextDouble(), board.Random.NextDouble(), 0.0, "No dice were rolled.");

        board = new MouseTrapBoard(Disk(4), null, 5) { BlunderChance = 1.0 };
        board.PlaceMouse(new Hex(1, 0));
        Assert.IsTrue(board.Strike(new Hex(1, 1)));
        board.Foresee();
        Assert.AreEqual(withStrike, board.MouseTurn().To);

        // He would escape, so there is no step; and no step while stuck.
        var shore = Quiet(4, new Hex(0, 0));
        shore.PlaceMouse(new Hex(4, 0));
        Assert.AreEqual(new Hex(4, 0), shore.PredictStep());
        var sticky = Quiet(4, new Hex(0, 0));
        sticky.Splash(new Hex(0, 0), 1);
        sticky.MouseTurn();
        Assert.IsTrue(sticky.IsStuck);
        Assert.AreEqual(sticky.Mouse, sticky.PredictStep());
    }

    [Test]
    public void SuggestStrikeGivesASureStrikeWhereTheBoardCanBeWon()
    {
        var hub = new Hex(0, 0);
        var deadEnd = new[] { hub.Neighbour(0), hub.Neighbour(1), hub.Neighbour(2), hub.Neighbour(3), hub.Neighbour(4) };
        var end = new MouseTrapBoard(Disk(4), deadEnd, 1, hub);
        Assert.IsTrue(end.SuggestStrike(out Hex strike));
        Assert.AreEqual(hub.Neighbour(5), strike);
        Assert.AreEqual(0, end.Strikes, "A suggestion strikes nothing.");

        // In the open no strike is sure: the best is the first of the hexes beside him.
        var open = new MouseTrapBoard(Disk(4), null, 1, hub);
        Assert.IsFalse(open.SuggestStrike(out Hex guess, 3, 2));
        Assert.IsTrue(open.CanStrike(guess));
        Assert.AreEqual(new Hex(-1, 0), guess);

        // Nowhere to strike: he is shut in by houses already.
        var shut = new MouseTrapBoard(Disk(1), new[] { new Hex(1, 0), new Hex(0, 1), new Hex(-1, 1), new Hex(-1, 0), new Hex(0, -1), new Hex(1, -1) }, 1, hub);
        Assert.IsFalse(shut.SuggestStrike(out Hex none));
        Assert.AreEqual(shut.Mouse, none);
    }

    [Test]
    public void FreeStrikesFindATrapThatNeedsThem()
    {
        var hub = new Hex(0, 0);
        var nook = new[] { hub.Neighbour(0), hub.Neighbour(1), hub.Neighbour(2), hub.Neighbour(3) };
        var board = new MouseTrapBoard(Disk(4), nook, 1, hub);
        Assert.AreEqual(-1, board.StrikesToTrap(2, 2), "Without free strikes he slips out of the second gap.");
        Assert.AreEqual(2, board.StrikesToTrap(2, 2, int.MaxValue, int.MaxValue, 2));
        Assert.IsTrue(board.CanTrapWithin(2, out Hex first, 2, int.MaxValue, int.MaxValue, 2));
        CollectionAssert.Contains(new[] { hub.Neighbour(4), hub.Neighbour(5) }, first);
        Assert.IsTrue(board.CanTrapWithin(2, out _, 2, int.MaxValue, int.MaxValue, 1), "One free strike is enough: the second gap closes before he moves.");
        Assert.IsEmpty(board.Sunk, "The search changes nothing.");
        Assert.AreEqual(0, board.Turn);
        Assert.AreEqual(hub, board.Mouse);

        // The search counts only unguarded shore as an exit: with one side guarded, three free
        // strikes shut the rest, which on an unguarded island would take six.
        var island = new MouseTrapBoard(Disk(1), null, 3, hub);
        Assert.IsFalse(island.CanTrapWithin(3, out _, 1, int.MaxValue, int.MaxValue, 3));
        Assert.IsTrue(island.Guard(new Hex(1, 0), 3));
        Assert.IsTrue(island.CanTrapWithin(3, out Hex bolt, 1, int.MaxValue, int.MaxValue, 3));
        Assert.IsFalse(island.IsGuarded(bolt), "The strikes go to the exits.");
        Assert.IsEmpty(island.Sunk);
        Assert.AreEqual(new System.Random(3).NextDouble(), island.Random.NextDouble(), 0.0, "The search rolls no dice.");
    }

    // A wall whose last turn is the one that shuts him in stays up: he is checked first, and only
    // when he still has a way out do the walls whose time is up fade.
    [Test]
    public void TheWallsThatShutHimInStayUpEvenOnTheirLastTurn()
    {
        var hub = new Hex(0, 0);
        var board = new MouseTrapBoard(Disk(4), null, 1, hub) { StrikeLife = 1 };
        var ring = new Hex[6];
        for (int d = 0; d < 6; d++) ring[d] = hub.Neighbour(d);
        for (int d = 0; d < 6; d++) Assert.IsTrue(board.Strike(ring[d]));
        Assert.AreEqual(1, board.TurnsLeft(ring[0]), "Each wall holds for this one turn of his.");
        Assert.AreEqual(MouseTrapBoard.StepKind.Trapped, board.MouseTurn().Kind);
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, board.State);
        Assert.IsEmpty(board.Faded, "Shut in: nothing fades...");
        foreach (Hex wall in ring) Assert.IsTrue(board.IsSunk(wall), "...every wall round him stays.");

        // With a way out left, the walls whose time is up fade as before.
        var open = new MouseTrapBoard(Disk(4), null, 1, hub) { StrikeLife = 1 };
        for (int d = 0; d < 5; d++) Assert.IsTrue(open.Strike(ring[d]));
        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, open.MouseTurn().Kind);
        Assert.AreEqual(5, open.Faded.Count);
        foreach (Hex wall in ring) Assert.IsFalse(open.IsSunk(wall));
    }

    [Test]
    public void ResetClearsEveryNewRuleButKeepsTheSettings()
    {
        var board = Quiet(4, new Hex(0, 0));
        board.StrikeLife = 1;
        board.GustEvery = 3;
        board.Splash(new Hex(0, 0), 1);
        Assert.IsTrue(board.Strike(new Hex(3, 0)));
        board.Spill(new Hex(0, 3), 2);
        board.Guard(new Hex(4, 0), 5);
        board.MouseTurn();
        board.Foresee();
        Assert.AreEqual(1, board.Push(1));
        Assert.AreEqual(1, board.Turn);
        Assert.IsNotEmpty(board.Faded);
        Assert.IsNotEmpty(board.Spread);
        Assert.IsNotEmpty(board.Pushed);
        Assert.IsNotEmpty(board.Sticky);
        Assert.IsNotEmpty(board.Guarded);
        Assert.IsTrue(board.IsStuck);
        Assert.IsTrue(board.Foreseen);

        board.Reset();
        Assert.AreEqual(0, board.Turn);
        Assert.IsEmpty(board.Faded);
        Assert.IsEmpty(board.Spread);
        Assert.IsEmpty(board.Pushed);
        Assert.IsEmpty(board.Sticky);
        Assert.IsEmpty(board.Guarded);
        Assert.IsEmpty(board.Sunk);
        Assert.IsFalse(board.IsStuck);
        Assert.IsFalse(board.Foreseen);
        Assert.AreEqual(-1, board.TurnsLeft(new Hex(3, 0)));
        Assert.AreEqual(1, board.StrikeLife, "Settings stay.");
        Assert.AreEqual(3, board.GustEvery);
        Assert.AreEqual(board.Start, board.Mouse);

        Assert.AreEqual(MouseTrapBoard.StepKind.Moved, board.MouseTurn().Kind, "Not stuck any more.");
        Assert.AreEqual(1, board.Turn);
        Assert.IsEmpty(board.Sticky, "The spill does not grow after a reset.");
        Assert.IsEmpty(board.Spread);
        Assert.IsEmpty(board.Faded);
    }
}
