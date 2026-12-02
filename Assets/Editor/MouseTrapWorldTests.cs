using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MouseTrapWorldTests
{
    private Scene scene;
    private LighthouseMouseTrap trap;
    private PlayerController player;
    private Camera view;

    [SetUp]
    public void SetUp()
    {
        scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (trap == null) trap = root.GetComponentInChildren<LighthouseMouseTrap>(true);
            if (root.TryGetComponent(out PlayerController p)) player = p;
            foreach (Camera c in root.GetComponentsInChildren<Camera>(true))
                if (c.CompareTag("MainCamera")) view = c;
        }
        Assert.IsNotNull(trap, "Tools > Orca > Set Up Mouse Trap has been run on the scene.");
        Assert.IsNotNull(player);
        Assert.IsNotNull(view);
        trap.Seed = 12;
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        if (trap != null) trap.Abort();
        if (scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
    }

    private void Unlock() => LighthouseTestProgress.Solve(trap.gameObject);

    // Begins and runs the fade, the split and the settling until the player can aim. Unless asked
    // to keep his head start he runs from the first strike, and he never blunders (so each step
    // is the shortest way).
    private void Play(bool headStart = false)
    {
        Unlock();
        Assert.IsTrue(trap.Begin(player.transform, view));
        for (int i = 0; i < 80 && trap.CurrentPhase != LighthouseMouseTrap.Phase.Aiming; i++) trap.Tick(0.1f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Aiming, trap.CurrentPhase);
        trap.Board.BlunderChance = 0.0;
        if (!headStart) trap.Board.HeadStart = 0;
    }

    // Ticks until the spirits have charged and the lightning has struck (and the game has seen it).
    private void RunUntilImpact()
    {
        int before = trap.Lightning.Strikes;
        for (int i = 0; i < 60 && trap.Lightning.Strikes == before; i++) trap.Tick(0.05f);
        Assert.AreEqual(before + 1, trap.Lightning.Strikes, "The lightning has struck.");
        trap.Tick(0.05f);
    }

    private void AssertBoardInView()
    {
        Bounds b = trap.Island.BoardBounds;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z);
            Vector3 at = view.WorldToViewportPoint(corner);
            Assert.Greater(at.z, 0f, "In front of the view.");
            Assert.That(at.x, Is.InRange(-0.001f, 1.001f), "Corner " + corner + " of the island is in the picture.");
            Assert.That(at.y, Is.InRange(-0.001f, 1.001f), "Corner " + corner + " of the island is in the picture.");
        }
    }

    private void RunUntil(LighthouseMouseTrap.Phase phase, float limit = 20f)
    {
        for (float t = 0f; t < limit && trap.CurrentPhase != phase; t += 0.1f) trap.Tick(0.1f);
        Assert.AreEqual(phase, trap.CurrentPhase);
    }

    private Hex OpenAwayFromMouse()
    {
        Hex best = default;
        int far = -1;
        foreach (Hex cell in trap.Board.Cells)
        {
            if (!trap.Board.CanStrike(cell)) continue;
            int distance = Hex.Distance(cell, trap.Board.Mouse);
            if (distance > far) { far = distance; best = cell; }
        }
        return best;
    }

    [Test]
    public void TheGameIsLockedUntilTheAnagramIsSolved()
    {
        Assert.AreEqual("Lighthouse-aiStandardSurface6 12", trap.Trigger.name);
        Assert.AreEqual("pCylinder3", trap.Lookout.name);
        player.transform.position = trap.Entrance.position + Vector3.up;
        Assert.IsFalse(trap.IsUnlocked);
        Assert.AreEqual(float.MaxValue, trap.InteractDistanceSqr(), "No prompt before the anagram.");
        Assert.IsFalse(trap.Begin(player.transform, view));

        Unlock();
        Assert.Less(trap.InteractDistanceSqr(), 1f, "At the stair's foot, E starts it.");
        // Edit mode doesn't run OnEnable, which registers it in play.
        Interactables.Add(trap);
        try
        {
            Assert.IsTrue(Interactables.IsNearest(trap));
        }
        finally
        {
            Interactables.Remove(trap);
        }
    }

    [Test]
    public void BeginningFadesToBlackThenCarriesThePlayerIntoTheLanternWithTheLighthouseLighting()
    {
        Unlock();
        Light moon = RenderSettings.sun;
        if (moon == null)
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Light l in root.GetComponentsInChildren<Light>(true))
                    if (l.type == LightType.Directional) moon = l;
        float fog = RenderSettings.fogDensity;
        LighthouseBeam beam = trap.Lookout.parent.GetComponentInChildren<LighthouseBeam>(true);
        Assert.IsNotNull(beam);
        Assert.IsTrue(trap.Begin(player.transform, view));
        Assert.IsTrue(LighthouseMouseTrap.IsOpen);
        Assert.IsTrue(Interactables.Busy && Interactables.BlocksMovement);
        trap.Tick(0.3f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Entering, trap.CurrentPhase);
        Assert.AreEqual(0.5f, trap.Fade, 0.01f, "Fading to black first.");
        Assert.IsNull(trap.Island, "Nothing changes until the screen is black.");
        trap.Tick(0.4f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Splitting, trap.CurrentPhase);
        Assert.IsNotNull(trap.Island);

        Bounds lantern = trap.Lookout.GetComponent<Renderer>().bounds;
        Assert.IsTrue(lantern.Contains(player.transform.position + Vector3.up), "The player is carried up into the lantern.");
        Assert.Greater(view.transform.position.y, trap.Eye.y + 50f, "The eagle's view is far above the lantern.");
        Vector3 look = view.transform.forward;
        Assert.Greater(Vector3.Angle(look, Vector3.ProjectOnPlane(look, Vector3.up)), 50f, "Looking steeply down on the island.");
        AssertBoardInView();
        foreach (Renderer r in player.GetComponentsInChildren<Renderer>(true)) Assert.IsFalse(r.enabled, "First person: the player isn't seen.");
        Assert.IsFalse(beam.gameObject.activeInHierarchy, "The turning beam is out.");
        Assert.Less(RenderSettings.fogDensity, fog, "The fog thins so the island reads from up there.");
        Vector3 towardsIsland = trap.Island.BoardBounds.center - trap.LanternPosition;
        Vector3 fall = moon.transform.forward;
        Assert.Greater(Vector2.Dot(new Vector2(fall.x, fall.z).normalized, new Vector2(towardsIsland.x, towardsIsland.z).normalized), 0.99f,
            "The moonlight falls from the lighthouse.");
        Assert.Less(fall.y, 0f);

        for (int i = 0; i < 60 && trap.CurrentPhase != LighthouseMouseTrap.Phase.Aiming; i++) trap.Tick(0.1f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Aiming, trap.CurrentPhase);
        Assert.AreEqual(0f, trap.Fade);
        Assert.IsTrue(trap.AimBeam.gameObject.activeInHierarchy, "The beam shines on the aim.");
        Assert.IsTrue(trap.AimedLight.gameObject.activeInHierarchy);
        Assert.AreEqual(trap.LanternPosition, trap.AimBeam.GetComponent<MeshFilter>().sharedMesh.vertices[0], "From the lantern.");
        AssertLit(trap.Aim, 0.01f);
        AssertBoardInView();
    }

    // The beam lights exactly this hex: its six corners, on whatever it falls on.
    private void AssertLit(Hex hex, float tolerance)
    {
        for (int i = 0; i < 6; i++)
        {
            Vector2 corner = trap.Island.Grid.Corner(hex, i);
            Vector3 lit = trap.LitHex[i];
            Assert.AreEqual(corner.x, lit.x, tolerance, "Corner " + i + " of " + hex);
            Assert.AreEqual(corner.y, lit.z, tolerance, "Corner " + i + " of " + hex);
            Assert.AreEqual(trap.Island.LitHeight(lit.x, lit.z), lit.y, 0.01f, "On the ground or the water.");
        }
    }

    private Vector2 LitMiddle()
    {
        Vector2 sum = Vector2.zero;
        foreach (Vector3 corner in trap.LitHex) sum += new Vector2(corner.x, corner.z);
        return sum / 6f;
    }

    [Test]
    public void TheHousesAreWallsAndTheVillainStartsInTheHeartOfTheIsland()
    {
        Play();
        Assert.Greater(trap.Board.Cells.Count, 150);
        var houses = new Dictionary<string, Vector3>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "building1" && t.parent != null && t.parent.name == "world") houses["magician"] = Centre(t);
                if (t.name == "building3" && t.parent == null) houses["alchemist"] = Centre(t);
                if (t.name == "Roof" && t.parent != null && t.parent.name == "world") houses["cachud"] = Centre(t);
            }
        Assert.AreEqual(3, houses.Count);
        foreach (var house in houses)
        {
            Hex under = trap.Island.Grid.At(house.Value.x, house.Value.z);
            Assert.IsTrue(trap.Board.IsWall(under), "The " + house.Key + "'s house stands on a wall.");
        }
        Assert.IsTrue(trap.Board.IsOpen(trap.Board.Mouse));
        Assert.AreEqual(LighthouseMouseTrap.Spawn, trap.Board.Mouse, "He always starts on the same hex.");
        Assert.AreEqual(trap.Island.Surface(trap.Board.Mouse).y + LighthouseMouseTrap.MouseSize * 0.5f, trap.Mouse.position.y, 0.05f,
            "He stands on his hex.");
    }

    private static Vector3 Centre(Transform t)
    {
        Renderer[] all = t.GetComponentsInChildren<Renderer>(true);
        Bounds b = all[0].bounds;
        foreach (Renderer r in all) b.Encapsulate(r.bounds);
        return b.center;
    }

    [Test]
    public void AStruckHexRaisesAWallOfLightAndThenTheVillainTakesAStepTowardsTheShore()
    {
        Play();
        Hex target = OpenAwayFromMouse();
        float top = trap.Island.Surface(target).y;
        Hex before = trap.Board.Mouse;
        int distance = trap.Board.ShoreDistances()[before];
        Assert.IsTrue(trap.AimAt(target));
        Assert.IsTrue(trap.TryStrike());
        Assert.AreEqual(LighthouseMouseTrap.Phase.Striking, trap.CurrentPhase);
        trap.Tick(0.05f);
        Assert.Greater(trap.Charge, 0f, "Locked in, the spirits start to charge.");
        Assert.AreEqual(0, trap.Lightning.Strikes, "The lightning waits for them.");
        Assert.IsFalse(trap.Walls.Has(target), "So does the wall.");
        Assert.AreEqual(before, trap.Board.Mouse, "And so does he.");
        float charged = trap.Charge;
        trap.Tick(0.2f);
        Assert.Greater(trap.Charge, charged, "They charge up.");
        RunUntilImpact();
        Assert.IsTrue(trap.Lightning.Striking, "A bolt of lightning strikes the hex.");
        Vector3 foot = trap.Lightning.Bolt.position, hexTop = trap.Island.Top(target);
        Assert.AreEqual(hexTop.x, foot.x, 1e-3f);
        Assert.AreEqual(hexTop.y, foot.y, 1e-3f);
        Assert.AreEqual(hexTop.z, foot.z, 1e-3f);
        Assert.Greater(trap.Lightning.Brightness, 0f);
        Vector3 sky = view.WorldToViewportPoint(foot + Vector3.up * trap.Lightning.BoltHeight);
        Assert.Greater(sky.z, 0f, "Its top is in front of the view...");
        Assert.Greater(sky.y, 1f, "...off the top of the picture: it comes down out of the sky.");
        Assert.IsNotNull(trap.Lightning.Flash, "It flashes.");
        Assert.IsNotNull(trap.Lightning.Sparks, "Sparks fly.");
        Assert.Greater(trap.Lightning.Shake, 0f, "The view shakes.");
        Assert.AreEqual(0f, trap.Charge, "The spirits are spent.");
        Assert.IsTrue(trap.Walls.Has(target), "Then a wall of light shoots up round the hex.");
        Assert.IsTrue(trap.Walls.IsRising(target));
        Assert.IsFalse(trap.Island.IsSinking(target), "The hex itself stays.");
        Assert.AreEqual(LighthouseMouseTrap.Phase.Striking, trap.CurrentPhase, "He moves once it is up.");
        for (int i = 0; i < 14; i++) trap.Tick(0.05f);
        Assert.IsFalse(trap.Lightning.Striking, "The bolt fades in a moment...");
        Assert.IsNull(trap.Lightning.Flash, "...and so does its flash.");
        RunUntil(LighthouseMouseTrap.Phase.Aiming);
        Assert.IsTrue(trap.Board.IsSunk(target));
        Assert.AreEqual(1, Hex.Distance(before, trap.Board.Mouse), "He moved one hex.");
        Assert.AreEqual(distance - 1, trap.Board.ShoreDistances()[trap.Board.Mouse], "Nearer the shore.");
        for (int i = 0; i < 40; i++) trap.Tick(0.1f);
        Assert.AreEqual(MouseTrapWalls.WallHeight, trap.Walls.Height(target), 1e-3f, "Settled at its height.");
        Assert.LessOrEqual(MouseTrapWalls.WallHeight, LighthouseMouseTrap.MouseSize * LighthouseMouseTrap.VillainHeight * 0.5f,
            "Low: no taller than half of him, so it hides neither him nor the board.");
        Assert.AreEqual(1, trap.Walls.Count);
        Assert.AreEqual(0f, trap.Island.Sunk(target), "Still above the water.");
        Assert.AreEqual(top, trap.Island.Surface(target).y, 0.01f);

        Hex wall = default;
        foreach (Hex w in trap.Board.Walls) { wall = w; break; }
        Assert.IsTrue(trap.AimAt(wall));
        Assert.IsFalse(trap.TryStrike(), "A house can't be struck.");
        Assert.AreEqual(LighthouseMouseTrap.Phase.Aiming, trap.CurrentPhase);
    }

    [Test]
    public void AimingMovesHexByHexTheWayPressedOnScreen()
    {
        Play();
        for (int i = 0; i < 30; i++) trap.Tick(0.1f);
        Hex start = trap.Aim;
        Vector3 here = view.WorldToScreenPoint(trap.Island.Surface(start));
        foreach (var (key, axis, sign) in new[] { (Vector2Int.right, 0, 1f), (Vector2Int.left, 0, -1f), (Vector2Int.up, 1, 1f), (Vector2Int.down, 1, -1f) })
        {
            Assert.IsTrue(trap.AimAt(start));
            if (!trap.MoveAim(key)) continue;
            Assert.AreEqual(1, Hex.Distance(start, trap.Aim), "One hex at a time.");
            Vector3 there = view.WorldToScreenPoint(trap.Island.Surface(trap.Aim));
            Assert.Greater((there[axis] - here[axis]) * sign, 0f, "It moved the way pressed (" + key + ").");
        }
    }

    // No outline: the lighthouse's beam lights exactly the aimed hex (no round spot smearing
    // across the ground at the lantern's low angle) and swings across, quickly but smoothly, when
    // the aim moves.
    [Test]
    public void TheLighthouseBeamLightsExactlyTheAimedHexAndSwingsSmoothlyToTheNext()
    {
        Play();
        for (int i = 0; i < 10; i++) trap.Tick(0.1f);
        Transform beam = trap.AimBeam;
        Assert.IsNotNull(beam);
        Assert.IsTrue(beam.gameObject.activeInHierarchy, "The beam shines while aiming.");
        Assert.AreEqual("Orca/Hex Beam", beam.GetComponent<Renderer>().sharedMaterial.shader.name, "A six-sided shaft, not a soft cone.");
        Vector3[] shaft = beam.GetComponent<MeshFilter>().sharedMesh.vertices;
        Assert.AreEqual(trap.LanternPosition, shaft[0], "From the lantern.");
        for (int i = 0; i < 6; i++)
        {
            Vector3 along = (shaft[1 + i] - shaft[0]).normalized;
            Assert.Greater(Vector3.Dot(along, (trap.LitHex[i] - shaft[0]).normalized), 0.99999f, "Its edges run through the hex's corners.");
        }
        AssertLit(trap.Aim, 0.01f);
        // Where it is drawn, not just the numbers it was built from.
        Bounds drawn = trap.AimedLight.GetComponent<Renderer>().bounds;
        Vector2 middle = trap.Island.Grid.Centre(trap.Aim);
        Assert.AreEqual(middle.x, drawn.center.x, 0.5f, "The lit hex is drawn on the aimed hex.");
        Assert.AreEqual(middle.y, drawn.center.z, 0.5f);
        Assert.AreEqual(trap.Island.Grid.Width * 0.5f, drawn.extents.x, 0.5f);
        Assert.Less(Mathf.Abs(drawn.center.y - trap.Island.Top(trap.Aim).y), 6f, "On the ground.");
        Bounds shaftDrawn = beam.GetComponent<Renderer>().bounds;
        Assert.IsTrue(shaftDrawn.Contains(trap.LanternPosition + (trap.Island.Top(trap.Aim) - trap.LanternPosition) * 0.5f),
            "The shaft is drawn between the lantern and the hex.");
        foreach (Transform t in trap.Island.Root.GetComponentsInChildren<Transform>(true))
            Assert.IsFalse(t.name.Contains("utline"), "No outline any more.");
        foreach (Light l in beam.parent.GetComponentsInChildren<Light>(true))
            Assert.IsFalse(l.enabled, l.name + ": no round light spilling past the hex while aiming.");

        Hex from = trap.Aim, to = from;
        for (int d = 0; d < 6 && to == from; d++)
            if (trap.Board.Contains(from.Neighbour(d))) to = from.Neighbour(d);
        Assert.IsTrue(trap.AimAt(to));
        float apart = Vector2.Distance(trap.Island.Grid.Centre(from), trap.Island.Grid.Centre(to));
        trap.Tick(0.03f);
        float left = Vector2.Distance(LitMiddle(), trap.Island.Grid.Centre(to));
        Assert.Greater(left, apart * 0.2f, "It doesn't jump straight there...");
        Assert.Less(left, apart * 0.9f, "...but is already on its way.");
        for (int i = 0; i < 8; i++) trap.Tick(0.03f);
        Assert.Less(Vector2.Distance(LitMiddle(), trap.Island.Grid.Centre(to)), apart * 0.05f, "There within a quarter of a second.");
        for (int i = 0; i < 10; i++) trap.Tick(0.03f);
        AssertLit(to, 0.05f);
    }

    // No minimap: the island sits in the middle of the picture, the guardians' spirits wait in the
    // corner with their ghost heads, and a red beacon stands over the villain wherever he goes.
    [Test]
    public void TheIslandIsCentredTheSpiritsAreReadyAndARedBeaconFollowsTheVillain()
    {
        Play();
        for (int i = 0; i < 40; i++) trap.Tick(0.1f);
        Bounds b = trap.Island.BoardBounds;
        float left = float.MaxValue, right = float.MinValue, bottom = float.MaxValue, top = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z);
            Vector3 at = view.WorldToViewportPoint(corner);
            left = Mathf.Min(left, at.x);
            right = Mathf.Max(right, at.x);
            bottom = Mathf.Min(bottom, at.y);
            top = Mathf.Max(top, at.y);
        }
        Assert.AreEqual(0.5f, (left + right) * 0.5f, 0.02f, "Centred across the picture.");
        Assert.AreEqual(0.5f, (bottom + top) * 0.5f, 0.02f, "Centred up and down.");
        AssertBoardInView();

        Assert.AreEqual(3, LighthouseMouseTrap.Spirits.Length);
        foreach (Speaker spirit in LighthouseMouseTrap.Spirits)
            Assert.IsTrue(DialoguePortraits.Get(spirit).IsValid, spirit + "'s ghost head is there to draw.");

        void AssertOverHim()
        {
            Vector3 at = trap.VillainBeacon.position, him = trap.Mouse.position;
            Assert.AreEqual(him.x, at.x, 1e-3f, "The beacon stands on him.");
            Assert.AreEqual(him.z, at.z, 1e-3f, "The beacon stands on him.");
            Assert.AreEqual(him.y - LighthouseMouseTrap.MouseSize * 0.5f, at.y, 1e-3f, "At his feet.");
        }
        Assert.IsNotNull(trap.VillainBeacon);
        Assert.IsTrue(trap.VillainBeacon.gameObject.activeInHierarchy);
        Renderer column = trap.VillainBeacon.GetComponent<Renderer>();
        Assert.IsNotNull(column, "A column of light.");
        Color red = column.sharedMaterial.GetColor("_Color");
        Assert.Greater(red.r, red.g * 4f, "Red.");
        Assert.Greater(trap.BeaconLight.color.r, trap.BeaconLight.color.g * 4f, "A red glow round him.");
        Assert.Greater(trap.BeaconLight.intensity, 0f);
        AssertOverHim();

        // He runs: it goes with him, hop and all.
        Hex before = trap.Board.Mouse;
        Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.MouseMoving);
        trap.Tick(0.2f);
        AssertOverHim();
        RunUntil(LighthouseMouseTrap.Phase.Aiming);
        Assert.AreNotEqual(before, trap.Board.Mouse);
        AssertOverHim();
    }

    // After a strike the aim stays on the struck hex, and the beam keeps lighting that hex inside its
    // wall of light.
    [Test]
    public void OnAStruckHexTheBeamKeepsLightingThatHexNotTheOneInFront()
    {
        Play();
        Hex target = OpenAwayFromMouse();
        Assert.IsTrue(trap.AimAt(target));
        for (int i = 0; i < 10; i++) trap.Tick(0.1f);
        Vector3 top = trap.Island.Top(target);
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Aiming);
        for (int i = 0; i < 40; i++) trap.Tick(0.1f);
        Assert.AreEqual(target, trap.Aim);
        Assert.AreEqual(MouseTrapWalls.WallHeight, trap.Walls.Height(target), 1e-3f);
        Assert.AreEqual(top, trap.Island.Top(target), "Aimed at its top.");
        AssertLit(target, 0.01f);
        foreach (Vector3 corner in trap.LitHex)
            Assert.GreaterOrEqual(corner.y, trap.Island.SeaLevel - 0.01f, "Lit on the water, not down in the sea.");
    }

    // Part-hexes along the shore are on the board too: they can be aimed at and struck, and the
    // villain can stand on their land.
    [Test]
    public void PartHexesAlongTheShoreCanBeSelected()
    {
        Play();
        int parts = 0;
        Hex part = default;
        foreach (Hex cell in trap.Board.Cells)
        {
            Vector2 middle = trap.Island.Grid.Centre(cell);
            if (trap.Island.GroundHeight(middle.x, middle.y) > trap.Island.SeaLevel + 0.3f) continue;
            parts++;
            if (trap.Board.CanStrike(cell)) part = cell;
            Assert.IsTrue(trap.Board.IsShore(cell), "A part-hex is on the shore.");
            Vector2 stand = trap.Island.Stand(cell);
            Assert.Greater(trap.Island.GroundHeight(stand.x, stand.y), trap.Island.SeaLevel + 0.3f, "Its stand point is on its land.");
            Assert.AreEqual(cell, trap.Island.Grid.At(stand.x, stand.y), "And inside it.");
        }
        Assert.Greater(parts, 10, "The shore's part-hexes, whose middles are in the sea, are on the board.");
        trap.Board.PlaceMouse(part);
        trap.Tick(0.1f);
        Assert.Greater(trap.Mouse.position.y - LighthouseMouseTrap.MouseSize * 0.5f, trap.Island.SeaLevel, "He can stand on one.");
        Hex other = default;
        foreach (Hex cell in trap.Board.Cells)
            if (cell != part && trap.Board.CanStrike(cell) && trap.Board.IsShore(cell))
            {
                Vector2 m = trap.Island.Grid.Centre(cell);
                if (trap.Island.GroundHeight(m.x, m.y) <= trap.Island.SeaLevel + 0.3f) { other = cell; break; }
            }
        Assert.IsTrue(trap.AimAt(other));
        Assert.IsTrue(trap.TryStrike(), "A part-hex can be struck.");
    }

    [Test]
    public void FencesTheVillainRunsThroughFallFlatAwayFromHim()
    {
        Play();
        Transform fence = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == "fence9") fence = t;
        Assert.IsNotNull(fence);
        Transform picket = null;
        foreach (Transform t in fence.GetComponentsInChildren<Transform>(true))
            if (t.name == "Fence Picket") { picket = t; break; }
        Assert.IsNotNull(picket);
        Bounds b = picket.GetComponent<Renderer>().bounds;
        Assert.Greater(b.size.y, b.size.z * 2f, "Standing up to begin with.");
        // fence9 runs east-west at z = -72.9: a step from south to north crosses it.
        var from = new Vector3(b.center.x, 0f, b.center.z - 8f);
        var to = new Vector3(b.center.x, 0f, b.center.z + 8f);
        Assert.Greater(trap.Island.KnockDown(from, to), 0);
        for (int i = 0; i < 10; i++) trap.Tick(0.1f);
        Bounds fallen = picket.GetComponent<Renderer>().bounds;
        Assert.Less(fallen.size.y, b.size.y * 0.5f, "The picket lies flat.");
        Assert.Less(fallen.center.y, b.center.y - 1f);
        Assert.Greater(fallen.center.z, b.center.z + 1f, "It fell north, the way he ran.");
        Assert.AreEqual(0, trap.Island.KnockDown(from, to), "It only falls once.");
    }

    [Test]
    public void AConeOfViewOpensWhenSomethingStandsBetweenTheLanternAndTheVillain()
    {
        Play();
        bool foundHidden = false, foundOpen = false;
        foreach (Hex cell in trap.Board.Cells)
        {
            if (!trap.Board.IsOpen(cell)) continue;
            trap.Board.PlaceMouse(cell);
            for (int i = 0; i < 4; i++) trap.Tick(0.1f);
            if (trap.Sightline.Blocked && !foundHidden)
            {
                foundHidden = true;
                Assert.AreEqual(1f, trap.Sightline.Opacity, 1e-3f);
                Assert.Greater(trap.Sightline.Cleared, 0, "What is in the way is cleared from the cone.");
                Assert.IsTrue(trap.Sightline.View.enabled);
                Assert.IsFalse((trap.Sightline.View.cullingMask & (1 << MouseTrapSightline.HiddenLayer)) != 0);
                Assert.IsTrue((view.cullingMask & (1 << MouseTrapSightline.HiddenLayer)) != 0, "The player's own view still draws it.");
            }
            if (!trap.Sightline.Blocked && foundHidden && !foundOpen)
            {
                for (int i = 0; i < 4; i++) trap.Tick(0.1f);
                if (trap.Sightline.Blocked) continue;
                foundOpen = true;
                Assert.AreEqual(0f, trap.Sightline.Opacity, "In plain view, no cone.");
                Assert.IsFalse(trap.Sightline.View.enabled);
                Assert.AreEqual(0, trap.Sightline.Cleared);
            }
            if (foundHidden && foundOpen) break;
        }
        Assert.IsTrue(foundHidden, "Some hex lies behind a house or tree from the lantern.");
        Assert.IsTrue(foundOpen, "And some in plain view.");
    }

    [Test]
    public void ReachingTheShoreHeEscapesOntoTheWaterAndTheEndingSaysTheVillainGotAway()
    {
        Play();
        Hex shore = default;
        foreach (Hex cell in trap.Board.Cells)
            if (trap.Board.IsOpen(cell) && trap.Board.IsShore(cell)) { shore = cell; break; }
        trap.Board.PlaceMouse(shore);
        Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Escaped);
        for (int i = 0; i < 15; i++) trap.Tick(0.1f);
        Assert.AreEqual(trap.Island.SeaLevel, trap.Mouse.position.y, 1.5f, "Out on the water.");
        Assert.IsFalse(trap.Board.Contains(trap.Island.Grid.At(trap.Mouse.position.x, trap.Mouse.position.z)), "Off the island.");
        RunUntil(LighthouseMouseTrap.Phase.Lost);
        Assert.AreEqual(LighthouseMouseTrap.LoseText, trap.Ending);
        Assert.AreEqual("You solved the mystery, but the stranger got away...", trap.Ending);
        Assert.IsFalse(trap.Retry(), "TRY AGAIN can't be pressed the moment the line shows.");
        trap.Tick(0.3f);
        Assert.Greater(trap.Fade, 0f, "The island darkens behind the line...");
        Assert.Less(trap.Fade, 1f, "...but not to black.");
        for (int i = 0; i < 20; i++) trap.Tick(0.1f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Lost, trap.CurrentPhase, "It waits for the player: no going back to the title.");
    }

    [Test]
    public void TryAgainTakesTheWallsDownAndPutsHimBackOnHisHex()
    {
        Play();
        Hex target = OpenAwayFromMouse();
        Assert.IsTrue(trap.AimAt(target));
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Aiming);
        for (int i = 0; i < 40; i++) trap.Tick(0.1f);
        Assert.IsTrue(trap.Walls.Has(target));
        float top = trap.Island.Top(target).y;

        Hex shore = default;
        foreach (Hex cell in trap.Board.Cells)
            if (trap.Board.IsOpen(cell) && trap.Board.IsShore(cell) && cell != target) { shore = cell; break; }
        trap.Board.PlaceMouse(shore);
        Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Lost);
        trap.Tick(1f);
        // A press of E, Space, Enter or a click reaches Tick as a strike.
        trap.Tick(0.05f, default, true);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Retrying, trap.CurrentPhase);
        RunUntil(LighthouseMouseTrap.Phase.Aiming);
        Assert.AreEqual(1, trap.Retries);
        Assert.IsNull(trap.Ending);
        Assert.AreEqual(MouseTrapBoard.Outcome.Playing, trap.Board.State);
        Assert.AreEqual(LighthouseMouseTrap.Spawn, trap.Board.Mouse, "Back on his hex.");
        Assert.IsEmpty(trap.Board.Sunk, "Every hex is back.");
        Assert.AreEqual(0, trap.Board.Strikes);
        Assert.AreEqual(0, trap.Walls.Count, "Every wall of light is down.");
        Assert.IsFalse(trap.Walls.Has(target));
        Assert.AreEqual(trap.Board.Walls.Count, trap.Walls.Houses.Count, "The houses still glow.");
        Assert.AreEqual(top, trap.Island.Surface(target).y, 0.01f, "In its place.");

        Assert.AreEqual(0, trap.Island.FallenPanels, "The fences stand again.");
        Assert.AreEqual(trap.Island.Surface(trap.Board.Mouse).y + LighthouseMouseTrap.MouseSize * 0.5f, trap.Mouse.position.y, 0.05f,
            "He stands on his hex again.");
        Assert.IsFalse(trap.Lightning.Striking, "No lightning left about.");
        Assert.AreEqual(0, trap.Lightning.Strikes);
        Assert.IsTrue(trap.TryStrike(), "And the game goes on.");
    }

    // The hexes the houses stand on glow yellow from the start (floor, an outline showing through the
    // house and a low wall round the outside), so the board's walls are plain before the first strike.
    [Test]
    public void TheHousesHexesGlowYellowFromTheStart()
    {
        Play();
        CollectionAssert.AreEquivalent(trap.Board.Walls, trap.Walls.Houses);
        Assert.Greater(trap.Walls.HouseEdges, 6, "A wall of light runs round the outside of each house's hexes.");
        Color yellow = trap.Walls.HouseMaterial.GetColor("_Color");
        Assert.Greater(yellow.r, yellow.b * 3f, "Yellow.");
        Assert.Greater(yellow.g, yellow.b * 2f, "Yellow.");
        int outlines = 0, floors = 0;
        foreach (MeshRenderer drawn in trap.Walls.Root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (drawn.name.StartsWith("House hex outline")) outlines++;
            else if (drawn.name.StartsWith("House hex")) floors++;
        }
        Assert.AreEqual(trap.Board.Walls.Count, floors);
        Assert.AreEqual(trap.Board.Walls.Count, outlines);
        Color blue = trap.Walls.WallMaterial.GetColor("_Color");
        Assert.Greater(blue.b, blue.r, "The struck hexes' walls are the spirits' blue, not the houses' yellow.");
    }

    // The spirits hold him for the first walls: a card says so as the game starts, a ring of their
    // light stands round him and his outline is their blue; once the free walls are spent they let
    // go: the ring fades, his outline turns red and HE RUNS shows.
    [Test]
    public void TheSpiritsHoldHimForThreeFreeWallsAndSaySo()
    {
        Play(headStart: true);
        trap.Tick(0.5f);
        Assert.AreEqual(1f, trap.IntroAlpha, 1e-3f, "The card is up as the game starts.");
        StringAssert.Contains("SPIRITS", LighthouseMouseTrap.IntroTitle);
        Assert.AreEqual(LighthouseMouseTrap.HeadStartTurns, trap.FreeStrikes);
        Assert.AreEqual(LighthouseMouseTrap.Spirits.Length, LighthouseMouseTrap.HeadStartTurns, "One free wall for each spirit.");
        for (int i = 0; i < 20; i++) trap.Tick(0.1f);
        Assert.AreEqual(1f, trap.Walls.Bound, 1e-3f, "Their ring stands round him.");
        Color held = trap.Outline.sharedMaterial.GetColor("_Solid");
        Assert.Greater(held.b, held.r, "His outline is their blue.");

        Hex spawn = trap.Board.Mouse;
        var open = new List<Hex>();
        for (int d = 0; d < 6; d++)
            if (trap.Board.IsOpen(spawn.Neighbour(d))) open.Add(spawn.Neighbour(d));
        Assert.IsTrue(trap.AimAt(open[0]));
        Assert.IsTrue(trap.TryStrike());
        for (int i = 0; i < 10; i++) trap.Tick(0.1f);
        Assert.AreEqual(0f, trap.IntroAlpha, "The card goes once the first wall is in.");
        for (int n = 1; n < LighthouseMouseTrap.HeadStartTurns; n++)
        {
            RunUntil(LighthouseMouseTrap.Phase.Aiming);
            Assert.IsTrue(trap.AimAt(open[n]));
            Assert.IsTrue(trap.TryStrike());
        }
        RunUntil(LighthouseMouseTrap.Phase.Aiming);
        Assert.AreEqual(0, trap.FreeStrikes);
        Assert.AreEqual(spawn, trap.Board.Mouse, "Held until the last free wall.");
        for (int i = 0; i < 12; i++) trap.Tick(0.1f);
        Assert.AreEqual(0f, trap.Walls.Bound, "The ring fades as he breaks free.");
        Color loose = trap.Outline.sharedMaterial.GetColor("_Solid");
        Assert.Greater(loose.r, loose.b, "His outline turns red.");
    }

    // From high over the island he is small: he stands tall, leans back to the view so the steep
    // view doesn't squash him, and a spyglass keeps him in close-up, its copy of him drawn over
    // anything in the way.
    [Test]
    public void HeStandsTallAndTheSpyglassKeepsHimInCloseUp()
    {
        Play();
        for (int i = 0; i < 30; i++) trap.Tick(0.1f);
        Renderer him = trap.Mouse.GetComponentInChildren<SpriteRenderer>();
        Vector3 up = him.transform.up, toView = (view.transform.position - him.bounds.center).normalized;
        Assert.Greater(Vector3.Dot(up, Vector3.up), 0.8f, "Still standing...");
        float facing = Mathf.Min(Vector3.Angle(him.transform.forward, toView), Vector3.Angle(-him.transform.forward, toView));
        Assert.Less(facing, 45f, "...but leant back to face the view, which looks steeply down.");
        float height = Vector3.Dot(him.bounds.max - him.bounds.min, Vector3.up);
        Assert.Greater(height, LighthouseMouseTrap.MouseSize * 2f, "Taller than he was.");
        Assert.IsNotNull(trap.Outline, "His outline.");
        Assert.Greater(trap.Outline.transform.lossyScale.x, him.transform.lossyScale.x, "A little bigger than him...");

        MouseTrapSpyglass glass = trap.Spyglass;
        Assert.IsNotNull(glass);
        Assert.AreEqual(glass.Texture, glass.Camera.targetTexture, "It draws into its own picture.");
        Vector3 inLens = glass.Camera.WorldToViewportPoint(him.bounds.center);
        Assert.Greater(inLens.z, 0f);
        Assert.That(inLens.x, Is.InRange(0.4f, 0.6f), "He is in the middle of the lens.");
        Assert.That(inLens.y, Is.InRange(0.4f, 0.6f), "He is in the middle of the lens.");
        Assert.AreEqual(MouseTrapSpyglass.Distance, Vector3.Distance(glass.Camera.transform.position, him.bounds.center), 1f, "Close to him.");
        Assert.IsNotNull(glass.Copy, "His copy for the spyglass...");
        Assert.IsFalse(glass.Copy.enabled, "...off but while the spyglass draws.");

        // He hops away: the spyglass goes with him.
        Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Aiming);
        for (int i = 0; i < 30; i++) trap.Tick(0.1f);
        inLens = glass.Camera.WorldToViewportPoint(him.bounds.center);
        Assert.That(inLens.x, Is.InRange(0.4f, 0.6f), "Still in the middle after his hop.");
        Assert.That(inLens.y, Is.InRange(0.4f, 0.6f), "Still in the middle after his hop.");
    }

    // The fixed start is a nook against a house where he waits out his head start: striking his
    // open sides shuts him in, and a search of every way he could run proves four strikes do it.
    [Test]
    public void HeAlwaysStartsInTheSameNookAndFourStrikesShutHimIn()
    {
        Play(headStart: true);
        Assert.AreEqual(LighthouseMouseTrap.Spawn, trap.Board.Mouse);
        Assert.AreEqual(LighthouseMouseTrap.HeadStartTurns, trap.FreeStrikes);
        Assert.AreEqual(-1, new MouseTrapBoard(trap.Board.Cells, trap.Board.Walls, 1, LighthouseMouseTrap.Spawn).StrikesToTrap(3, 1),
            "Without the head start a few strikes wouldn't do.");
        Assert.AreEqual(4, trap.Board.StrikesToTrap(4, 1), "Four strikes are sure to shut him in, however he runs.");

        Hex spawn = trap.Board.Mouse;
        var open = new List<Hex>();
        for (int d = 0; d < 6; d++)
            if (trap.Board.IsOpen(spawn.Neighbour(d))) open.Add(spawn.Neighbour(d));
        Assert.AreEqual(4, open.Count, "Two of his sides are the house.");
        trap.Board.BlunderChance = MouseTrapBoard.DefaultBlunderChance;
        for (int i = 0; i < open.Count; i++)
        {
            Assert.IsTrue(trap.AimAt(open[i]));
            Assert.IsTrue(trap.TryStrike());
            if (i == open.Count - 1) break;
            RunUntil(LighthouseMouseTrap.Phase.Aiming);
            Assert.AreEqual(spawn, trap.Board.Mouse, "He waits out his head start.");
        }
        RunUntil(LighthouseMouseTrap.Phase.Caught);
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, trap.Board.State);
    }

    [Test]
    public void ShutInHeIsCaughtAndTheEndingSaysTheVillainWasCaptured()
    {
        Play();
        Hex mouse = trap.Board.Mouse;
        var open = new List<Hex>();
        for (int d = 0; d < 6; d++)
            if (trap.Board.IsOpen(mouse.Neighbour(d))) open.Add(mouse.Neighbour(d));
        Assert.IsNotEmpty(open);
        for (int i = 0; i < open.Count - 1; i++) Assert.IsTrue(trap.Board.Strike(open[i]));
        Assert.IsTrue(trap.AimAt(open[open.Count - 1]));
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Caught);
        Assert.AreEqual(mouse, trap.Board.Mouse, "He has nowhere to go.");
        RunUntil(LighthouseMouseTrap.Phase.Ending);
        Assert.AreEqual("You solved the mystery and captured the stranger", trap.Ending);
        RunUntil(LighthouseMouseTrap.Phase.Credits);
        Assert.IsTrue(EndCredits.IsShowing, "The credits roll after the winning line.");
        EndCredits.Finish();
        Assert.IsFalse(EndCredits.IsShowing);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Home, trap.CurrentPhase, "Then back to the title screen.");
    }

    // The ending reloads the scene: whatever the game made has to go with it. Objects marked
    // DontSave would outlive the reload and haunt the next game (they did: magenta strips over the
    // island once their scene's materials were gone).
    [Test]
    public void EverythingTheGameMakesBelongsToItsSceneSoTheEndingsReloadClearsIt()
    {
        Play();
        trap.Board.PlaceMouse(trap.Board.Mouse);
        Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        Assert.IsTrue(trap.TryStrike());
        RunUntilImpact();
        var made = new List<GameObject> { trap.Island.Root.gameObject, trap.Mouse.gameObject, trap.AimBeam.gameObject, trap.AimedLight.gameObject, trap.Sightline.View.gameObject,
            trap.VillainBeacon.gameObject, trap.Lightning.Bolt.gameObject };
        foreach (Transform t in trap.Island.Root.GetComponentsInChildren<Transform>(true)) made.Add(t.gameObject);
        foreach (Transform t in trap.Lightning.Root.GetComponentsInChildren<Transform>(true)) made.Add(t.gameObject);
        foreach (GameObject o in made)
        {
            Assert.AreEqual(scene, o.scene, o.name + " is in the game's scene.");
            Assert.AreEqual(HideFlags.None, o.hideFlags, o.name + " is not kept across scene loads.");
        }
    }

    [Test]
    public void LeavingWithoutAnEndingPutsTheIslandAndTheViewBack()
    {
        GameObject ground = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == MouseTrapIsland.GroundName) ground = t.gameObject;
        Vector3 cameraAt = view.transform.position;
        float fog = RenderSettings.fogDensity;
        Vector3 playerAt = player.transform.position;
        var drawn = new Dictionary<Renderer, bool>();
        foreach (Renderer r in player.GetComponentsInChildren<Renderer>(true)) drawn[r] = r.enabled;
        Play();
        Assert.IsFalse(ground.GetComponent<Renderer>().enabled, "The ground is drawn in pieces while the game runs.");
        trap.Abort();
        Assert.IsFalse(LighthouseMouseTrap.IsOpen);
        Assert.IsTrue(ground.GetComponent<Renderer>().enabled);
        Assert.AreEqual(cameraAt, view.transform.position);
        Assert.AreEqual(fog, RenderSettings.fogDensity);
        Assert.AreEqual(playerAt, player.transform.position);
        foreach (var pair in drawn) Assert.AreEqual(pair.Value, pair.Key.enabled, pair.Key.name + " is drawn as before.");
    }
}
