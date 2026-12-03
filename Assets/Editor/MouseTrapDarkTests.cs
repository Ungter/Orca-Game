using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class MouseTrapDarkTests
{
    private static readonly Hex Middle = new Hex(0, 0);
    private static readonly HexGrid Grid = new HexGrid(Vector2.zero, 10f);
    // The lantern for these boards: out past the east side, as the lighthouse stands off the island.
    private static readonly Vector2 Lantern = new Vector2(30f, 5f);

    // Every hex within radius steps of the middle.
    private static List<Hex> Disc(int radius)
    {
        var cells = new List<Hex>();
        for (int q = -radius; q <= radius; q++)
            for (int r = -radius; r <= radius; r++)
                if (Hex.Distance(new Hex(q, r), Middle) <= radius) cells.Add(new Hex(q, r));
        return cells;
    }

    private static List<Hex> Cage(Hex hex)
    {
        var walls = new List<Hex>();
        for (int d = 0; d < 6; d++) walls.Add(hex.Neighbour(d));
        return walls;
    }

    [Test]
    public void TheBeamLightsTheHexesInItsWedgeAndTurnsANotchClockwise()
    {
        var board = new MouseTrapBoard(Disc(9), null, 1, Middle);
        for (int notch = 0; notch < MouseTrapDark.BeamNotches; notch++)
        {
            HashSet<Hex> beam = MouseTrapDark.Beam(board, Grid, Lantern, notch);
            float bearing = MouseTrapDark.NotchBearing(notch);
            foreach (Hex cell in board.Cells)
            {
                float off = Mathf.Abs(Mathf.DeltaAngle(MouseTrapDark.Bearing(Lantern, Grid.Centre(cell)), bearing));
                Assert.AreEqual(off <= MouseTrapDark.BeamWidth * 0.5f, beam.Contains(cell));
            }
        }
        Assert.AreEqual(MouseTrapDark.BeamNotches - 1, MouseTrapDark.NextNotch(0), "Clockwise: the bearing goes down.");
        Assert.AreEqual(MouseTrapDark.BeamWidth * 3f, MouseTrapDark.NotchBearing(3), 1e-4f);
        Assert.AreEqual(360f, MouseTrapDark.BeamWidth * MouseTrapDark.BeamNotches, 1e-3f, "Round in whole notches.");
    }

    [Test]
    public void TheLightIsTheBeamAndEachWallRaisedInTheFogWithItsNeighbours()
    {
        var board = new MouseTrapBoard(Disc(8), null, 1, Middle);
        var beam = new[] { new Hex(-5, 0) };
        var beacon = new Hex(5, 0);
        HashSet<Hex> lit = MouseTrapDark.Lit(board, beam, new[] { beacon });
        Assert.AreEqual(1 + 7, lit.Count);
        Assert.IsTrue(lit.Contains(beam[0]));
        Assert.IsTrue(lit.Contains(beacon));
        for (int d = 0; d < 6; d++) Assert.IsTrue(lit.Contains(beacon.Neighbour(d)));
        Assert.IsFalse(lit.Contains(Middle), "He gives no light of his own.");
    }

    [Test]
    public void AWallGoesOnlyOnALitOpenHexThatIsNotHis()
    {
        var wall = new Hex(0, 1);
        var board = new MouseTrapBoard(Disc(8), new[] { wall }, 1, Middle);
        var lit = new HashSet<Hex> { new Hex(2, 0), Middle, wall };
        Assert.IsTrue(MouseTrapDark.CanPlace(board, lit, new Hex(2, 0)));
        Assert.IsFalse(MouseTrapDark.CanPlace(board, lit, new Hex(3, 0)), "In the fog.");
        Assert.IsFalse(MouseTrapDark.CanPlace(board, lit, Middle), "His own hex.");
        Assert.IsFalse(MouseTrapDark.CanPlace(board, lit, wall), "Already blocked.");
    }

    // The orb takes him from his cage to a hidden hex: four to eight hexes off, deep (LurkDepth from the
    // exits) and out of the light; the same dice give the same hex.
    [Test]
    public void TheOrbHidesHimDeepAndOutOfTheLight()
    {
        var cage = new Hex(5, 0);
        var board = new MouseTrapBoard(Disc(12), Cage(cage), 1, Middle);
        var beam = new HashSet<Hex>();
        foreach (Hex cell in board.Cells) if (cell.R == 0) beam.Add(cell);
        Hex hidden = MouseTrapDark.Hide(board, cage, beam, new System.Random(3));
        Dictionary<Hex, int> toExit = board.ShoreDistances();
        Dictionary<Hex, int> fromLight = MouseTrapDark.LightDistances(board, beam);
        Assert.IsTrue(board.IsOpen(hidden));
        Assert.That(Hex.Distance(hidden, cage), Is.InRange(MouseTrapDark.HideNear, MouseTrapDark.HideFar));
        Assert.GreaterOrEqual(toExit[hidden], MouseTrapDark.LurkDepth);
        Assert.GreaterOrEqual(fromLight[hidden], MouseTrapDark.HideFromLight);
        Assert.AreEqual(hidden, MouseTrapDark.Hide(board, cage, beam, new System.Random(3)), "The same dice, the same hex.");
    }

    // Hiding, he slinks to the dark neighbour furthest from the light, never into it and never nearer
    // the exits than LurkDepth.
    [Test]
    public void HidingHeSlinksAwayFromTheLightAndStaysDeep()
    {
        var board = new MouseTrapBoard(Disc(12), null, 1, new Hex(0, 0)) { HoldsCourse = true, StartCourse = 0 };
        var lit = new HashSet<Hex>();
        foreach (Hex cell in board.Cells) if (cell.Q >= 2) lit.Add(cell);
        Hex next = MouseTrapDark.Lurk(board, lit);
        Assert.AreEqual(1, Hex.Distance(next, board.Mouse));
        Assert.IsFalse(lit.Contains(next));
        Dictionary<Hex, int> fromLight = MouseTrapDark.LightDistances(board, lit);
        Assert.Greater(fromLight[next], fromLight[board.Mouse], "Away from the light.");
        for (int turn = 0; turn < 20; turn++)
        {
            board.SneakTo(MouseTrapDark.Lurk(board, lit));
            Assert.IsFalse(lit.Contains(board.Mouse));
            Assert.GreaterOrEqual(board.ShoreDistances()[board.Mouse], MouseTrapDark.LurkDepth, "Never nearer the rim than that.");
        }
        Assert.AreEqual(MouseTrapBoard.Outcome.Playing, board.State, "Hiding, he never runs for it.");
    }

    [Test]
    public void HisOrbGlimmersWithinReachOfHim()
    {
        var board = new MouseTrapBoard(Disc(10), null, 1, Middle);
        var dice = new System.Random(5);
        var seen = new HashSet<Hex>();
        for (int i = 0; i < 60; i++)
        {
            Hex glimmer = MouseTrapDark.Glimmer(board, new Hex(2, -1), dice);
            Assert.LessOrEqual(Hex.Distance(glimmer, new Hex(2, -1)), MouseTrapDark.GlimmerReach);
            Assert.IsTrue(board.IsOpen(glimmer), "On the water, as he is.");
            seen.Add(glimmer);
        }
        Assert.Greater(seen.Count, 10, "Not always the same hex.");
    }

    [Test]
    public void FoundHisOrbLightsTheHexesRoundHim()
    {
        var board = new MouseTrapBoard(Disc(8), null, 1, Middle);
        HashSet<Hex> lit = MouseTrapDark.Lit(board, null, null, Middle);
        foreach (Hex cell in board.Cells) Assert.AreEqual(Hex.Distance(cell, Middle) <= MouseTrapDark.OrbLight, lit.Contains(cell));
    }

    [Test]
    public void TheNotchOfAHexIsTheWedgeItLiesIn()
    {
        var board = new MouseTrapBoard(Disc(9), null, 1, Middle);
        foreach (Hex cell in board.Cells)
        {
            int notch = MouseTrapDark.NotchOf(Lantern, Grid.Centre(cell));
            Assert.IsTrue(MouseTrapDark.Beam(board, Grid, Lantern, notch).Contains(cell));
        }
    }

    [Test]
    public void WithNowhereDeepEnoughHeStaysPut()
    {
        var walls = new List<Hex>();
        foreach (Hex cell in Disc(3)) if (Hex.Distance(cell, Middle) == 3) walls.Add(cell);
        var board = new MouseTrapBoard(Disc(3), walls, 1, Middle);
        Assert.AreEqual(Middle, MouseTrapDark.Hide(board, Middle, null, new System.Random(1)));
    }
}
