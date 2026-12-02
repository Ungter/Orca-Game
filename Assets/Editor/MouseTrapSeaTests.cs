using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MouseTrapSeaTests
{
    private const int Rings = 7;

    private Scene scene;
    private Material seam;
    private MouseTrapIsland island;
    private MouseTrapSea sea;

    [SetUp]
    public void SetUp()
    {
        scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        Physics.SyncTransforms();
        seam = Resources.Load<Material>("MouseTrap/MouseTrapSeam");
        Assert.IsNotNull(seam, "Tools > Orca > Set Up Mouse Trap has been run.");
        island = MouseTrapIsland.Build(scene, 7.5f, 12, seam);
        Assert.IsNotNull(island);
        sea = MouseTrapSea.Build(scene, island, 15f, Rings, seam);
        Assert.IsNotNull(sea);
    }

    [TearDown]
    public void TearDown()
    {
        sea?.Dispose();
        island?.Dispose();
        if (scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
    }

    private List<Hex> WaterCells()
    {
        var water = new List<Hex>();
        foreach (Hex hex in sea.Cells)
            if (sea.IsWater(hex)) water.Add(hex);
        return water;
    }

    private static float ExpectedWaterTop(MouseTrapSea board) =>
        board.SeaLevel + (OceanWaves.Active != null ? OceanWaves.Active.Amplitude : 0.8f) + 0.2f;

    private Color[] OutlineColours()
    {
        Mesh mesh = sea.Outlines.GetComponent<MeshFilter>().sharedMesh;
        var colours = new List<Color>();
        mesh.GetColors(colours);
        return colours.ToArray();
    }

    [Test]
    public void NullIslandGivesNoSea()
    {
        Assert.IsNull(MouseTrapSea.Build(scene, null, 15f, Rings, seam));
    }

    [Test]
    public void TheHexOverTheMiddleOfTheIslandIsAWall()
    {
        Vector3 middle = island.BoardBounds.center;
        Hex hex = sea.Grid.At(middle.x, middle.z);
        Assert.IsTrue(sea.Walls.Contains(hex), hex + " is land");
        Assert.IsFalse(sea.IsWater(hex));
        Assert.AreEqual(0, sea.Depth(hex));
    }

    [Test]
    public void TheSeaIsBiggerHexesOnTheIslandsOrigin()
    {
        Assert.AreEqual(15f, sea.Grid.Radius, 0.0001f);
        Assert.AreEqual(island.Grid.Origin, sea.Grid.Origin);
        Assert.AreEqual(island.SeaLevel, sea.SeaLevel);
        foreach (Hex wall in sea.Walls) Assert.IsTrue(sea.Cells.Contains(wall));
    }

    // The band is Rings hexes deep from the land, so a cell on its rim is exactly Rings steps from
    // the nearest seed, however irregular the coast: a neighbour off the board is more than Rings
    // from every seed, so the cell can't be nearer than Rings itself.
    [Test]
    public void EveryExitIsWaterOnTheRimWithANeighbourOffTheBoard()
    {
        Assert.Greater(sea.Exits.Count, 0);
        foreach (Hex exit in sea.Exits)
        {
            Assert.IsTrue(sea.IsWater(exit), exit + " is water");
            Assert.AreEqual(Rings, sea.Depth(exit), exit + " is on the rim");
            bool open = false;
            for (int d = 0; d < 6; d++) open |= !sea.Cells.Contains(exit.Neighbour(d));
            Assert.IsTrue(open, exit + " has a neighbour off the board");
        }
    }

    [Test]
    public void EveryWaterCellWithANeighbourOffTheBoardIsAnExit()
    {
        var exits = new HashSet<Hex>(sea.Exits);
        foreach (Hex hex in WaterCells())
        {
            bool open = false;
            for (int d = 0; d < 6; d++) open |= !sea.Cells.Contains(hex.Neighbour(d));
            Assert.AreEqual(open, exits.Contains(hex), hex.ToString());
        }
    }

    [Test]
    public void NoCellIsDeeperThanTheRings()
    {
        Assert.AreEqual(Rings, sea.MaxDepth);
        foreach (Hex hex in sea.Cells)
        {
            Assert.GreaterOrEqual(sea.Depth(hex), 0);
            Assert.LessOrEqual(sea.Depth(hex), Rings, hex.ToString());
        }
        Assert.AreEqual(-1, sea.Depth(new Hex(10000, 10000)));
    }

    [Test]
    public void TheWaterIsOnePieceReachableFromEveryExit()
    {
        List<Hex> water = WaterCells();
        var seen = new HashSet<Hex>();
        var queue = new List<Hex>();
        foreach (Hex exit in sea.Exits)
        {
            seen.Add(exit);
            queue.Add(exit);
            break;
        }
        for (int i = 0; i < queue.Count; i++)
            for (int d = 0; d < 6; d++)
            {
                Hex next = queue[i].Neighbour(d);
                if (sea.IsWater(next) && seen.Add(next)) queue.Add(next);
            }
        Assert.AreEqual(water.Count, seen.Count, "every water cell is reached from one exit");
        foreach (Hex exit in sea.Exits) Assert.IsTrue(seen.Contains(exit), exit + " is reached");
    }

    [Test]
    public void TheBoardIsADecentSize()
    {
        Assert.Greater(WaterCells().Count, 150);
    }

    [Test]
    public void NearestGivesTheWaterCellNearAPoint()
    {
        List<Hex> water = WaterCells();
        foreach (Hex hex in new[] { water[0], water[water.Count / 2], water[water.Count - 1] })
        {
            Vector2 c = sea.Grid.Centre(hex);
            Assert.AreEqual(hex, sea.Nearest(new Vector3(c.x, 0f, c.y)));
            Assert.AreEqual(hex, sea.Nearest(new Vector3(c.x + 1f, 50f, c.y - 1f)), "height is ignored");
        }
        Vector3 middle = island.BoardBounds.center;
        Hex near = sea.Nearest(middle);
        Assert.IsTrue(sea.IsWater(near), "from the middle of the island the nearest water cell is still water");
        Vector2 nc = sea.Grid.Centre(near);
        Assert.Less(Vector2.Distance(nc, new Vector2(middle.x, middle.z)), 15f * 1.74f * (Rings + 1));
    }

    [Test]
    public void WaterSitsOnTopOfTheWaves()
    {
        float top = ExpectedWaterTop(sea);
        Assert.AreEqual(top, sea.WaterTop, 0.0001f);
        Assert.Greater(sea.WaterTop, sea.SeaLevel);
        foreach (Hex exit in sea.Exits)
        {
            Vector3 surface = sea.Surface(exit);
            Vector2 c = sea.Grid.Centre(exit);
            Assert.AreEqual(top, surface.y, 0.0001f);
            Assert.AreEqual(c.x, surface.x, 0.0001f);
            Assert.AreEqual(c.y, surface.z, 0.0001f);
            Assert.AreEqual(surface, sea.Top(exit));
            break;
        }
        Assert.AreEqual(top, sea.LitHeight(sea.Grid.Origin.x + 5000f, sea.Grid.Origin.y), 0.0001f);
    }

    [Test]
    public void LightOnTheIslandLandsOnTheGround()
    {
        float best = float.NegativeInfinity;
        Vector2 at = default;
        foreach (Hex hex in island.Cells)
        {
            Vector2 s = island.Stand(hex);
            float h = island.SurfaceHeight(s.x, s.y);
            if (h <= best) continue;
            best = h;
            at = s;
        }
        Assert.Greater(best, sea.WaterTop, "the island stands over the waves somewhere");
        Assert.AreEqual(best, sea.LitHeight(at.x, at.y), 0.0001f);
    }

    [Test]
    public void OutlinesAreHiddenUntilTheyAreRevealed()
    {
        Assert.IsNotNull(sea.Outlines);
        Assert.AreEqual("Sea hex outlines", sea.Outlines.name);
        Assert.AreEqual(sea.Root, sea.Outlines.parent);
        Assert.AreEqual("Mouse trap sea", sea.Root.name);
        var drawn = sea.Outlines.GetComponent<MeshRenderer>();
        Assert.AreEqual(0f, sea.Reveal);
        Assert.IsFalse(drawn.enabled);
        sea.Reveal = 0.2f;
        Assert.IsTrue(drawn.enabled);
        sea.Reveal = 0f;
        Assert.IsFalse(drawn.enabled);
        sea.Reveal = 7f;
        Assert.AreEqual(1f, sea.Reveal);
    }

    [Test]
    public void OutlinesDrawEveryEdgeOnceAndTheRimBesides()
    {
        Assert.Greater(sea.EdgeCount, sea.RimEdgeCount);
        Assert.GreaterOrEqual(sea.RimEdgeCount, sea.Exits.Count, "each exit has an edge on the rim");
        Mesh mesh = sea.Outlines.GetComponent<MeshFilter>().sharedMesh;
        Assert.AreEqual(sea.EdgeCount * 6, mesh.vertexCount);
        Assert.AreEqual(2, mesh.subMeshCount);
        Assert.AreEqual(2, sea.Outlines.GetComponent<MeshRenderer>().sharedMaterials.Length);

        // Edges between two water cells (once), the coast, and the rim, counted by the cells.
        int expected = 0, rim = 0;
        foreach (Hex hex in WaterCells())
            for (int d = 0; d < 6; d++)
            {
                Hex next = hex.Neighbour(d);
                if (!sea.Cells.Contains(next)) { expected++; rim++; }
                else if (sea.Walls.Contains(next)) expected++;
                else if (hex.Q < next.Q || hex.Q == next.Q && hex.R < next.R) expected++;
            }
        Assert.AreEqual(expected, sea.EdgeCount);
        Assert.AreEqual(rim, sea.RimEdgeCount);

        foreach (Vector3 v in mesh.vertices) Assert.AreEqual(sea.WaterTop, v.y, 0.0001f);
    }

    [Test]
    public void FullyRevealedEveryRibbonIsFullInTheMiddleAndSoftAtTheSides()
    {
        sea.Reveal = 1f;
        Color[] colours = OutlineColours();
        Assert.AreEqual(sea.EdgeCount * 6, colours.Length);
        for (int i = 0; i < colours.Length; i++)
            Assert.AreEqual(i % 3 == 1 ? 1f : 0f, colours[i].a, 0.0001f, "vertex " + i);
        Assert.IsTrue(sea.Outlines.GetComponent<MeshRenderer>().enabled);
    }

    [Test]
    public void HalfRevealedTheCoastShowsAndTheRimDoesNot()
    {
        sea.Reveal = 0.5f;
        Color[] colours = OutlineColours();
        int lineVertices = (sea.EdgeCount - sea.RimEdgeCount) * 6;
        float brightest = 0f;
        for (int i = 0; i < lineVertices; i++) brightest = Mathf.Max(brightest, colours[i].a);
        Assert.AreEqual(1f, brightest, 0.0001f, "the edges at the coast are fully shown");
        for (int i = lineVertices; i < colours.Length; i++)
            Assert.AreEqual(0f, colours[i].a, 0.0001f, "rim vertex " + i + " waits for the ripple");
        // Edges further out show later than those on the coast.
        sea.Reveal = 0.2f;
        Color[] early = OutlineColours();
        float earlySum = 0f, halfSum = 0f;
        foreach (Color c in early) earlySum += c.a;
        foreach (Color c in colours) halfSum += c.a;
        Assert.Less(earlySum, halfSum);
    }

    [Test]
    public void TheBoardBoundsTakeInTheIslandsAndEveryCell()
    {
        Bounds island_ = island.BoardBounds;
        Assert.IsTrue(sea.BoardBounds.Contains(island_.min));
        Assert.IsTrue(sea.BoardBounds.Contains(island_.max));
        foreach (Hex hex in sea.Cells)
            for (int corner = 0; corner < 6; corner++)
            {
                Vector2 p = sea.Grid.Corner(hex, corner);
                Assert.IsTrue(sea.BoardBounds.Contains(new Vector3(p.x, sea.SeaLevel, p.y)), hex + " corner " + corner);
            }
    }

    [Test]
    public void WithoutALineMaterialThereAreNoOutlinesAndTheBoardStillWorks()
    {
        MouseTrapSea bare = MouseTrapSea.Build(scene, island, 15f, Rings, null);
        try
        {
            Assert.IsNotNull(bare);
            Assert.IsNull(bare.Outlines);
            Assert.AreEqual(0, bare.EdgeCount);
            Assert.AreEqual(sea.Cells.Count, bare.Cells.Count);
            Assert.AreEqual(sea.Exits.Count, bare.Exits.Count);
            bare.Reveal = 1f;
            Assert.AreEqual(1f, bare.Reveal);
        }
        finally
        {
            bare?.Dispose();
        }
    }

    [Test]
    public void DisposeLeavesNothingBehind()
    {
        Assert.IsTrue(HasSeaObject());
        sea.Dispose();
        Assert.IsFalse(HasSeaObject());
        sea.Dispose();
    }

    private bool HasSeaObject()
    {
        foreach (GameObject top in scene.GetRootGameObjects())
            if (top.name == "Mouse trap sea") return true;
        return false;
    }
}
