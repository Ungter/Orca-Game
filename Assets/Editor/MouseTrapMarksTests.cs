using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// The spirits' marks (MouseTrapMarks) on a tiny flat field, and the two classes adapted for them:
// the walls of light (lowering, fading) and the lightning (tinted strikes).
public class MouseTrapMarksTests
{
    // Flat ground at height 0, the sea at -1, a small disc of hexes of radius 10.
    private sealed class FlatField : IHexField
    {
        private readonly HashSet<Hex> cells = new HashSet<Hex>();
        public HexGrid Grid { get; } = new HexGrid(Vector2.zero, 10f);
        public IReadOnlyCollection<Hex> Cells => cells;
        public IReadOnlyCollection<Hex> Walls { get; } = new HashSet<Hex>();
        public Bounds BoardBounds => new Bounds(Vector3.zero, new Vector3(100f, 10f, 100f));
        public float SeaLevel => -1f;
        public Vector3 Surface(Hex hex) => Grid.Centre(hex, 0f);
        public Vector3 Top(Hex hex) => Grid.Centre(hex, 0f);
        public float LitHeight(float x, float z) => 0f;

        public FlatField(int radius)
        {
            for (int q = -radius; q <= radius; q++)
                for (int r = -radius; r <= radius; r++)
                    if (Hex.Distance(new Hex(0, 0), new Hex(q, r)) <= radius) cells.Add(new Hex(q, r));
        }
    }

    private static readonly Hex A = new Hex(0, 0), B = new Hex(1, 0), C = new Hex(0, 1), D = new Hex(-1, 1);

    private Scene scene;
    private FlatField field;
    private Material glow;
    private MouseTrapMarks marks;

    [SetUp]
    public void SetUp()
    {
        glow = Resources.Load<Material>("MouseTrap/MouseTrapSeam");
        if (glow == null)
        {
            Shader shader = Shader.Find("Orca/Mouse Trap Glow");
            if (shader == null) Assert.Ignore("The mouse trap glow shader is not available.");
            glow = new Material(shader) { name = "Test glow" };
        }
        // The test runner's own scene: an additive new scene can't be made beside its unsaved one.
        scene = SceneManager.GetActiveScene();
        field = new FlatField(3);
        marks = new MouseTrapMarks(scene, field, null, glow);
    }

    [TearDown]
    public void TearDown()
    {
        marks?.Dispose();
        scene = default;
    }

    private Transform Child(string name) => marks.Root.Find(name);

    private Bounds MeshBounds(string name) => Child(name).GetComponent<MeshFilter>().sharedMesh.bounds;

    private static void AssertColour(Color expected, Color actual)
    {
        Assert.AreEqual(expected.r, actual.r, 1e-3f, "red");
        Assert.AreEqual(expected.g, actual.g, 1e-3f, "green");
        Assert.AreEqual(expected.b, actual.b, 1e-3f, "blue");
        Assert.AreEqual(expected.a, actual.a, 1e-3f, "alpha");
    }

    private Vector2 Flat(Transform t) => new Vector2(t.position.x, t.position.z);

    [Test]
    public void StickyHexesAreCountedAndReplacedByTheNextSet()
    {
        marks.SetSticky(new[] { A, B });
        Assert.AreEqual(2, marks.StickyCount);
        Assert.IsNotNull(Child("Sticky floor " + A));
        marks.SetSticky(new[] { B, C });
        Assert.AreEqual(2, marks.StickyCount);
        Assert.IsNull(Child("Sticky floor " + A), "a hex left out vanishes");
        Assert.IsNotNull(Child("Sticky floor " + B));
        Assert.IsNotNull(Child("Sticky floor " + C));
        marks.SetSticky(null);
        Assert.AreEqual(0, marks.StickyCount);
        Assert.AreEqual(0, marks.Root.childCount);
    }

    // The potion's goo is blended (not added light like the walls), green with a dark rim, and
    // bubbles swell and pop in it; the bubbles go with it.
    [Test]
    public void PuddlesAreDarkRimmedGreenGooWithBubblesNotGlowingLikeTheWalls()
    {
        marks.SetSticky(new[] { A, B });
        Assert.AreEqual(2 * MouseTrapMarks.BubblesPerHex, marks.BubbleCount);
        MeshRenderer drawn = Child("Sticky floor " + A).GetComponent<MeshRenderer>();
        Assert.AreSame(marks.GooMaterial, drawn.sharedMaterial);
        Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.SrcAlpha, marks.GooMaterial.GetFloat("_SrcBlend"));
        Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha, marks.GooMaterial.GetFloat("_DstBlend"));
        float darkest = 1f, lightest = 0f;
        foreach (Color c in Child("Sticky floor " + A).GetComponent<MeshFilter>().sharedMesh.colors)
        {
            darkest = Mathf.Min(darkest, c.r);
            lightest = Mathf.Max(lightest, c.r);
        }
        Assert.Less(darkest, 0.4f, "A dark rim.");
        Assert.AreEqual(1f, lightest, 1e-3f);
        Assert.Greater(MouseTrapMarks.PoisonGreen.g, MouseTrapMarks.PoisonGreen.b * 3f, "Green, not the walls' blue.");
        Transform bubble = Child("Bubble " + A + " 0");
        Assert.IsNotNull(bubble);
        var sizes = new List<float>();
        for (int i = 0; i < 7; i++)
        {
            marks.Tick(0.2f);
            sizes.Add(bubble.localScale.x);
            Assert.Less(Vector2.Distance(Flat(bubble), field.Grid.Centre(A)), field.Grid.Radius, "In its hex.");
        }
        sizes.Sort();
        Assert.Greater(sizes[sizes.Count - 1] - sizes[0], 0.5f, "They swell and pop.");
        marks.SetSticky(new[] { B });
        Assert.AreEqual(MouseTrapMarks.BubblesPerHex, marks.BubbleCount);
        Assert.IsNull(Child("Bubble " + A + " 0"));
    }

    // In the fog: his orb's glimmers (replaced as a set, drawn over the fog) and the flares hanging
    // over their hexes; Clear takes both away.
    [Test]
    public void GlimmersAndFlaresShowOverTheFog()
    {
        marks.ShowGlimmers(new[] { A, B, C });
        Assert.AreEqual(3, marks.GlimmerCount);
        MeshRenderer glimmer = marks.Root.Find("Glimmer 2 " + C).GetComponent<MeshRenderer>();
        Assert.Greater(glimmer.sharedMaterial.renderQueue, MouseTrapFog.DrawOrder, "Over the fog.");
        marks.ShowGlimmers(new[] { D });
        Assert.AreEqual(1, marks.GlimmerCount);
        Assert.IsNull(marks.Root.Find("Glimmer 0 " + A));
        marks.AddFlare(B);
        marks.AddFlare(B);
        Assert.AreEqual(1, marks.FlareCount, "Once a hex.");
        Transform flare = marks.Root.Find("Flare " + B);
        marks.Tick(0.1f);
        Assert.AreEqual(field.Grid.Centre(B).x, flare.position.x, 0.01f);
        Assert.Greater(flare.position.y, 4f, "Hanging over its hex.");
        Assert.Greater(flare.GetComponent<MeshRenderer>().sharedMaterial.renderQueue, MouseTrapFog.DrawOrder);
        marks.Clear();
        Assert.AreEqual(0, marks.GlimmerCount + marks.FlareCount);
    }

    [Test]
    public void AFloorLiesOverItsHexAtTheFieldsHeight()
    {
        marks.SetSticky(new[] { B });
        Bounds bounds = MeshBounds("Sticky floor " + B);
        Vector2 centre = field.Grid.Centre(B);
        Assert.AreEqual(centre.x, bounds.center.x, 0.01f);
        Assert.AreEqual(centre.y, bounds.center.z, 0.01f);
        Assert.AreEqual(0.3f, bounds.center.y, 1e-3f);
        Assert.AreEqual(0f, bounds.size.y, 1e-3f);
        Assert.Less(bounds.size.x, field.Grid.Width + 0.01f, "it stays inside its hex");
    }

    [Test]
    public void NewPuddlesFadeInOverAboutFourTenthsOfASecond()
    {
        marks.SetSticky(new[] { A });
        var block = new MaterialPropertyBlock();
        MeshRenderer drawn = Child("Sticky floor " + A).GetComponent<MeshRenderer>();
        drawn.GetPropertyBlock(block);
        Assert.AreEqual(0f, block.GetColor("_Color").a, 1e-3f);
        marks.Tick(MouseTrapMarks.FadeInTime);
        drawn.GetPropertyBlock(block);
        Assert.Greater(block.GetColor("_Color").a, 0.6f);
    }

    [Test]
    public void GuardedHexesAreCountedAndEachHasAFinCirclingInsideIt()
    {
        marks.SetGuarded(new[] { A, B });
        Assert.AreEqual(2, marks.GuardedCount);
        Assert.IsNotNull(Child("Guarded floor " + A));
        Transform fin = marks.FinOf(A);
        Assert.IsNotNull(fin);
        Vector2 middle = field.Grid.Centre(A);
        var seen = new List<Vector3> { fin.position };
        for (int i = 0; i < 6; i++)
        {
            marks.Tick(0.4f);
            seen.Add(fin.position);
        }
        for (int i = 1; i < seen.Count; i++) Assert.Greater(Vector3.Distance(seen[i - 1], seen[i]), 0.5f, "it moves every tick");
        foreach (Vector3 p in seen)
        {
            float away = Vector2.Distance(new Vector2(p.x, p.z), middle);
            Assert.AreEqual(0.45f * field.Grid.Width, away, 0.01f);
            Assert.Less(away, field.Grid.Radius);
        }
        // A whole lap later it is back where it began.
        Vector3 start = fin.position;
        marks.Tick(MouseTrapMarks.FinLap);
        Assert.AreEqual(start.x, fin.position.x, 0.01f);
        Assert.AreEqual(start.z, fin.position.z, 0.01f);
    }

    [Test]
    public void TheGuardedSetIsReplacedAndTakesItsFinsAway()
    {
        marks.SetGuarded(new[] { A, B });
        marks.SetGuarded(new[] { B, C });
        Assert.AreEqual(2, marks.GuardedCount);
        Assert.IsNull(marks.FinOf(A));
        Assert.IsNull(Child("Guarded floor " + A));
        Assert.IsNotNull(marks.FinOf(C));
        marks.SetGuarded(new Hex[0]);
        Assert.AreEqual(0, marks.GuardedCount);
        Assert.AreEqual(0, marks.Root.childCount);
    }

    [Test]
    public void ThePreviewIsCountedReplacedAndClearedAndTakesItsColour()
    {
        marks.SetPreview(new[] { A, B, C }, MouseTrapMarks.PantherBlue);
        Assert.AreEqual(3, marks.PreviewCount);
        marks.SetPreview(new[] { B, D }, Color.red);
        Assert.AreEqual(2, marks.PreviewCount);
        var block = new MaterialPropertyBlock();
        Child("Preview floor " + B).GetComponent<MeshRenderer>().GetPropertyBlock(block);
        Assert.AreEqual(1f, block.GetColor("_Color").r, 1e-3f);
        Assert.AreEqual(0f, block.GetColor("_Color").g, 1e-3f);
        marks.SetPreview(new Hex[0], Color.red);
        Assert.AreEqual(0, marks.PreviewCount);
        marks.SetPreview(new[] { A }, Color.red);
        marks.SetPreview(null, Color.red);
        Assert.AreEqual(0, marks.PreviewCount);
        Assert.AreEqual(0, marks.Root.childCount);
    }

    [Test]
    public void AReefRisesFromUnderTheSeaToFourMetresAboveTheGround()
    {
        marks.AddReef(B);
        marks.AddReef(B);
        Assert.AreEqual(1, marks.ReefCount);
        Assert.Less(marks.ReefTop(B), field.SeaLevel, "it starts out of sight under the water");
        marks.Tick(MouseTrapMarks.ReefRiseTime * 0.5f);
        float half = marks.ReefTop(B);
        Assert.Greater(half, field.SeaLevel);
        Assert.Less(half, 4f);
        marks.Tick(1f);
        Assert.AreEqual(4f, marks.ReefTop(B), 1e-3f);
        Transform rock = Child("Reef " + B);
        Assert.AreEqual(4f, rock.position.y + rock.localScale.y, 1e-3f, "the drawn rock reaches it");
        Assert.IsNotNull(Child("Reef rim " + B), "with its glowing rim round the foot");
        Assert.True(float.IsNaN(marks.ReefTop(A)));
    }

    [Test]
    public void TheSameHexAlwaysGetsTheSameRockyShape()
    {
        marks.AddReef(B);
        Vector3[] first = Child("Reef " + B).GetComponent<MeshFilter>().sharedMesh.vertices;
        marks.AddReef(C);
        Vector3[] other = Child("Reef " + C).GetComponent<MeshFilter>().sharedMesh.vertices;
        using (var again = new MouseTrapMarks(scene, field, null, glow))
        {
            again.AddReef(B);
            Vector3[] second = again.Root.Find("Reef " + B).GetComponent<MeshFilter>().sharedMesh.vertices;
            CollectionAssert.AreEqual(first, second);
        }
        CollectionAssert.AreNotEqual(first, other);
    }

    [Test]
    public void ForesightShowsAGoldFloorAndAnArrowAndHidesAgain()
    {
        Assert.IsFalse(marks.ForesightShowing);
        marks.ShowForesight(A, null, null);
        Assert.IsTrue(marks.ForesightShowing);
        Assert.IsNotNull(Child("Foresight floor"));
        Assert.IsNull(Child("Foresight arrow"));
        marks.ShowForesight(null, A, B);
        Assert.IsTrue(marks.ForesightShowing);
        Assert.IsNull(Child("Foresight floor"));
        Bounds arrow = MeshBounds("Foresight arrow");
        Assert.Greater(arrow.center.x, field.Grid.Centre(A).x);
        Assert.Less(arrow.center.x, field.Grid.Centre(B).x);
        Assert.AreEqual(0.5f, arrow.center.y, 1e-3f);
        marks.ShowForesight(A, B, null);
        Assert.IsNull(Child("Foresight arrow"), "without a target there is no arrow");
        marks.ShowForesight(null, null, null);
        Assert.IsFalse(marks.ForesightShowing);
        Assert.AreEqual(0, marks.Root.childCount);
    }

    [Test]
    public void ThePotionLandsOnItsHexAfterTheTimeAndThenSplashes()
    {
        Vector3 from = new Vector3(-30f, 20f, 0f), top = field.Top(B);
        Assert.AreEqual(1f, marks.Throw(from, B, 1f), 1e-5f);
        Assert.AreEqual(1, marks.InFlight);
        Transform potion = Child("Potion");
        Assert.IsNotNull(potion);
        Assert.AreEqual(from.x, potion.position.x, 1e-3f);
        marks.Tick(0.5f);
        Assert.AreEqual(1, marks.InFlight);
        Assert.Greater(potion.position.y, (from.y + top.y) * 0.5f, "it flies in an arc");
        marks.Tick(0.5f);
        Assert.AreEqual(0, marks.InFlight);
        Assert.IsNull(Child("Potion"));
        Assert.AreEqual(1, marks.Splashing);
        Transform splash = Child("Potion splash");
        Assert.IsNotNull(splash);
        Assert.AreEqual(top.x, splash.position.x, 1e-3f);
        Assert.AreEqual(top.z, splash.position.z, 1e-3f);
        marks.Tick(MouseTrapMarks.SplashTime * 0.5f);
        float middle = splash.localScale.x;
        marks.Tick(MouseTrapMarks.SplashTime);
        Assert.AreEqual(0, marks.Splashing);
        Assert.IsNull(Child("Potion splash"));
        Assert.Greater(middle, field.Grid.Radius * 0.3f, "the ring spread while it lasted");
    }

    [Test]
    public void ABreachLeapsOutOfTheWaterAndDivesBackLeavingNothingAfterClear()
    {
        marks.Breach(B);
        Assert.AreEqual(1, marks.Breaching);
        Transform orca = Child("Orca breach");
        Assert.IsNotNull(orca);
        Assert.IsNotNull(Child("Breach foam"));
        Assert.Less(orca.position.y, 0f, "it starts under the water");
        marks.Tick(MouseTrapMarks.BreachTime * 0.5f);
        Assert.Greater(orca.position.y, 5f, "at the top of its leap it is well out of the water");
        marks.Tick(MouseTrapMarks.BreachTime * 0.6f);
        Assert.AreEqual(0, marks.Breaching);
        Assert.IsNull(Child("Orca breach"));
        marks.Breach(A);
        marks.Clear();
        Assert.AreEqual(0, marks.Root.childCount);
        Assert.AreEqual(0, marks.Breaching);
        Assert.AreEqual(0, marks.Splashing);
    }

    [Test]
    public void ClearThrowsEverythingAwayAndTheMarksWorkAgainAfterwards()
    {
        marks.SetSticky(new[] { A });
        marks.SetGuarded(new[] { B });
        marks.SetPreview(new[] { C }, Color.white);
        marks.AddReef(D);
        marks.ShowForesight(A, B, C);
        marks.Throw(Vector3.up * 10f, A, 1f);
        marks.Breach(C);
        marks.Tick(0.1f);
        marks.Clear();
        Assert.AreEqual(0, marks.Root.childCount);
        Assert.AreEqual(0, marks.StickyCount + marks.GuardedCount + marks.PreviewCount + marks.ReefCount);
        Assert.IsFalse(marks.ForesightShowing);
        Assert.AreEqual(0, marks.InFlight);
        marks.SetSticky(new[] { A });
        Assert.AreEqual(1, marks.StickyCount);
    }

    [Test]
    public void DisposeDestroysTheRoot()
    {
        marks.SetSticky(new[] { A });
        marks.AddReef(B);
        Transform root = marks.Root;
        marks.Dispose();
        Assert.IsTrue(root == null);
        Assert.AreEqual(0, marks.StickyCount);
    }

    [Test]
    public void WithoutAGlowMaterialTheFloorsAreSkippedAndTheRestStillWorks()
    {
        using (var bare = new MouseTrapMarks(scene, field, null, null))
        {
            bare.SetSticky(new[] { A, B });
            bare.SetPreview(new[] { A }, Color.white);
            bare.ShowForesight(A, A, B);
            Assert.AreEqual(2, bare.StickyCount);
            Assert.AreEqual(1, bare.PreviewCount);
            Assert.IsTrue(bare.ForesightShowing);
            Assert.AreEqual(0, bare.Root.childCount, "no floors, arrows or foam without the material");
            bare.SetGuarded(new[] { A });
            Assert.IsNotNull(bare.FinOf(A), "the fins don't need it");
            bare.AddReef(B);
            Assert.AreEqual(1, bare.ReefCount);
            bare.Throw(Vector3.up * 5f, C, 0.5f);
            bare.Breach(D);
            bare.Tick(0.6f);
            bare.Tick(1.5f);
            Assert.AreEqual(0, bare.InFlight + bare.Splashing + bare.Breaching);
        }
    }

    // ---- The walls of light ------------------------------------------------------------------------

    [Test]
    public void ALoweredWallSinksOverRiseTimeAndIsThenReleased()
    {
        using (var walls = new MouseTrapWalls(scene, field, new Hex[0], glow))
        {
            walls.Raise(A);
            walls.Tick(MouseTrapWalls.RiseTime);
            Assert.IsTrue(walls.Has(A));
            walls.Lower(A);
            Assert.IsFalse(walls.Has(A), "it is no longer a wall from the moment it starts to lower");
            Assert.IsTrue(walls.IsLowering(A));
            Assert.AreEqual(0, walls.Count);
            Transform owner = walls.Root.Find("Light wall " + A);
            Assert.IsNotNull(owner);
            Transform sides = owner.Find("Wall");
            if (sides != null)
            {
                float standing = sides.GetComponent<MeshFilter>().sharedMesh.bounds.max.y;
                walls.Tick(MouseTrapWalls.RiseTime * 0.5f);
                float half = sides.GetComponent<MeshFilter>().sharedMesh.bounds.max.y;
                // The wall's feet sit 0.15 m under the lit height.
                Assert.AreEqual(MouseTrapWalls.WallHeight - 0.15f, standing, 0.05f);
                Assert.Less(half, standing * 0.8f);
                Assert.Greater(half, 0.5f);
            }
            else walls.Tick(MouseTrapWalls.RiseTime * 0.5f);
            Assert.IsTrue(walls.IsLowering(A));
            walls.Tick(MouseTrapWalls.RiseTime * 0.5f + 0.01f);
            Assert.IsFalse(walls.IsLowering(A));
            Assert.IsNull(walls.Root.Find("Light wall " + A), "the lowered wall is released");
            Assert.AreEqual(0, walls.Root.childCount);
        }
    }

    [Test]
    public void LoweringAWallThatIsStillRisingAndRaisingItAgainBringsAFreshWallUp()
    {
        using (var walls = new MouseTrapWalls(scene, field, new Hex[0], glow))
        {
            walls.Raise(A);
            walls.Tick(MouseTrapWalls.RiseTime * 0.25f);
            walls.Lower(A);
            walls.Raise(A);
            Assert.IsTrue(walls.Has(A));
            Assert.IsTrue(walls.IsRising(A));
            Assert.IsTrue(walls.IsLowering(A));
            Assert.AreEqual(2, walls.Root.childCount, "the old one still sinks beside the new one");
            walls.Tick(MouseTrapWalls.RiseTime);
            Assert.IsTrue(walls.Has(A));
            Assert.IsFalse(walls.IsLowering(A));
            Assert.AreEqual(1, walls.Root.childCount);
            walls.Lower(B);
            Assert.IsFalse(walls.IsLowering(B), "lowering a hex without a wall does nothing");
        }
    }

    [Test]
    public void SetAlphaScalesEveryColourTheWallsOwnFromTheirBaseColours()
    {
        using (var walls = new MouseTrapWalls(scene, field, new[] { A }, glow))
        {
            Color house = MouseTrapWalls.HouseLight * 1.6f;
            AssertColour(house, walls.HouseMaterial.GetColor("_Color"));
            walls.SetAlpha(0.5f);
            AssertColour(house * 0.5f, walls.HouseMaterial.GetColor("_Color"));
            if (walls.WallMaterial != null) AssertColour(MouseTrapWalls.SpiritLight * 1.6f * 0.5f, walls.WallMaterial.GetColor("_Color"));
            walls.SetAlpha(0.25f);
            AssertColour(house * 0.25f, walls.HouseMaterial.GetColor("_Color"));
            walls.SetAlpha(0f);
            AssertColour(Color.clear, walls.HouseMaterial.GetColor("_Color"));
            walls.SetAlpha(1f);
            AssertColour(house, walls.HouseMaterial.GetColor("_Color"));
        }
    }

    // ---- The lightning -----------------------------------------------------------------------------

    [Test]
    public void ATintedStrikeTintsTheFlashLightTheBoltAndTheSparks()
    {
        var tint = new Color(0.45f, 0.5f, 1f);
        using (var lightning = new MouseTrapLightning(scene, null, 1))
        {
            lightning.Strike(Vector3.zero, 5f);
            Color plain = lightning.Flash.color;
            Assert.AreEqual(Color.white.r, lightning.Sparks.main.startColor.color.r, 1e-3f, "untinted sparks keep the default start colour");
            Color boltPlain = lightning.Bolt.GetComponent<MeshRenderer>().sharedMaterial.color;
            Assert.AreEqual(1f, boltPlain.r, 1e-3f);
            lightning.Clear();

            lightning.Strike(Vector3.zero, 5f, tint);
            Color tinted = lightning.Flash.color;
            Assert.AreEqual(plain.r * tint.r, tinted.r, 1e-3f);
            Assert.AreEqual(plain.g * tint.g, tinted.g, 1e-3f);
            Assert.AreEqual(plain.b * tint.b, tinted.b, 1e-3f);
            Color startColour = lightning.Sparks.main.startColor.color;
            Assert.AreEqual(tint.r, startColour.r, 1e-3f);
            Assert.AreEqual(tint.b, startColour.b, 1e-3f);
            Color bolt = lightning.Bolt.GetComponent<MeshRenderer>().sharedMaterial.color;
            Assert.AreEqual(tint.r, bolt.r, 1e-3f);
            Assert.AreEqual(tint.g, bolt.g, 1e-3f);
            lightning.Tick(0.1f);
            Assert.AreEqual(tint.r, lightning.Bolt.GetComponent<MeshRenderer>().sharedMaterial.color.r, 1e-3f, "the tint holds while the bolt flickers");
        }
    }

    [Test]
    public void AStrikeWithoutATintAfterATintedOneIsPlainAgain()
    {
        using (var lightning = new MouseTrapLightning(scene, null, 1))
        {
            lightning.Strike(Vector3.zero, 5f, new Color(0.45f, 0.5f, 1f));
            lightning.Strike(Vector3.zero, 5f);
            Assert.AreEqual(1f, lightning.Bolt.GetComponent<MeshRenderer>().sharedMaterial.color.r, 1e-3f);
            Assert.AreEqual(0.72f, lightning.Flash.color.r, 1e-3f);
        }
    }
}
