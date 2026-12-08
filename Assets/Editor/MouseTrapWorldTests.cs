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

    // Begins and runs the fade, the split and the settling until the player can aim. He never
    // blunders (so each step is the shortest way).
    private void Play()
    {
        Unlock();
        Assert.IsTrue(trap.Begin(player.transform, view));
        for (int i = 0; i < 80 && trap.CurrentPhase != LighthouseMouseTrap.Phase.Aiming; i++) trap.Tick(0.1f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Aiming, trap.CurrentPhase);
        trap.Board.BlunderChance = 0.0;
    }

    // Ticks until the spirits have charged and the lightning has struck (and the game has seen it).
    private void RunUntilImpact()
    {
        int before = trap.Lightning.Strikes;
        for (int i = 0; i < 60 && trap.Lightning.Strikes == before; i++) trap.Tick(0.05f);
        Assert.AreEqual(before + 1, trap.Lightning.Strikes, "The lightning has struck.");
        trap.Tick(0.05f);
    }

    private void AssertBoardInView() => AssertBoardInView(trap.Island.BoardBounds);

    private void AssertBoardInView(Bounds b)
    {
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z);
            Vector3 at = view.WorldToViewportPoint(corner);
            Assert.Greater(at.z, 0f, "In front of the view.");
            Assert.That(at.x, Is.InRange(-0.001f, 1.001f), "Corner " + corner + " of the board is in the picture.");
            Assert.That(at.y, Is.InRange(-0.001f, 1.001f), "Corner " + corner + " of the board is in the picture.");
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

    private Hex OpenShore()
    {
        foreach (Hex cell in trap.Board.Cells)
            if (trap.Board.IsOpen(cell) && trap.Board.IsShore(cell) && cell != trap.Board.Mouse) return cell;
        Assert.Fail("No open shore hex.");
        return default;
    }

    // Shuts him in where he stands: every way off his hex struck but the last, which is aimed at.
    private void AimToShutHimIn()
    {
        Hex mouse = trap.Board.Mouse;
        var open = new List<Hex>();
        for (int d = 0; d < 6; d++)
            if (trap.Board.IsOpen(mouse.Neighbour(d))) open.Add(mouse.Neighbour(d));
        Assert.IsNotEmpty(open);
        for (int i = 0; i < open.Count - 1; i++) Assert.IsTrue(trap.Board.Strike(open[i], true));
        Assert.IsTrue(trap.AimAt(open[open.Count - 1]));
    }

    // Ends stage one, shut in or got away, and runs the change of stage until the player can aim on
    // the sea. He never blunders there either.
    private void ToSea(bool caught)
    {
        if (caught) AimToShutHimIn();
        else
        {
            trap.Board.PlaceMouse(OpenShore());
            Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        }
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.StageBreak);
        RunUntil(LighthouseMouseTrap.Phase.Aiming);
        Assert.AreEqual(LighthouseMouseTrap.Stage.Sea, trap.CurrentStage);
        trap.Board.BlunderChance = 0.0;
    }

    // A water hex on the rim of the sea, open, not his.
    private Hex OpenExit()
    {
        foreach (Hex exit in trap.Sea.Exits)
            if (trap.Board.IsOpen(exit) && exit != trap.Board.Mouse) return exit;
        Assert.Fail("No open exit.");
        return default;
    }

    // Ticks until the power has landed and play is back with the player (or the phase given).
    private void RunUntilAiming() => RunUntil(LighthouseMouseTrap.Phase.Aiming);

    // Shuts him in on the sea and runs the change into the dark until the player can aim there. He
    // never blunders there either.
    private void ToDark()
    {
        AimToShutHimIn();
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Caught);
        RunUntil(LighthouseMouseTrap.Phase.DarkBreak);
        RunUntil(LighthouseMouseTrap.Phase.Aiming);
        Assert.AreEqual(LighthouseMouseTrap.Stage.Dark, trap.CurrentStage);
        trap.Board.BlunderChance = 0.0;
    }

    // Fires a flare on his hidden hex: he is found (and takes his first step for the rim).
    private void SpotHim()
    {
        Assert.IsFalse(trap.Spotted, "Still hiding.");
        Assert.IsTrue(trap.AimAt(trap.Board.Mouse));
        Assert.IsTrue(trap.TryStrike());
        RunUntilImpact();
        Assert.IsTrue(trap.Spotted, "Found.");
        RunUntilAiming();
    }

    // Shuts him in where he stands in the fog: put on a hex of the beam (so a neighbour is lit), every
    // way off it struck but a lit one, which is aimed at.
    private void ShutHimInInTheLight()
    {
        Hex at = default;
        Hex last = default;
        bool found = false;
        foreach (Hex cell in trap.Beam)
        {
            if (!trap.Board.IsOpen(cell) || trap.Board.IsShore(cell)) continue;
            for (int d = 0; d < 6 && !found; d++)
            {
                Hex next = cell.Neighbour(d);
                if (!trap.Board.IsOpen(next) || !trap.InBeam(next)) continue;
                at = cell;
                last = next;
                found = true;
            }
            if (found) break;
        }
        Assert.IsTrue(found, "A hex of the beam with a lit open neighbour.");
        trap.Board.PlaceMouse(at);
        for (int d = 0; d < 6; d++)
        {
            Hex next = at.Neighbour(d);
            if (next != last && trap.Board.IsOpen(next)) Assert.IsTrue(trap.Board.Strike(next, true));
        }
        Assert.IsTrue(trap.AimAt(last));
    }

    // Shut in on the sea he isn't done yet: he says so, the board grows DarkRings rings deeper, he
    // raises the orb and vanishes from his cage (whose walls stand on, dark), the fog rolls over the
    // sea, and the lighthouse's beam swings onto his empty cage. He hides deep in the fog; his orb
    // glimmers near him; Orca has a line before the first move.
    [Test]
    public void ShutInOnTheSeaHeIsNotDoneAndHidesInTheOrbsFog()
    {
        Play();
        ToSea(true);
        Hex cage = trap.Board.Mouse;
        AimToShutHimIn();
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Caught);
        var seaWalls = new List<Hex>(trap.SeaBoard.Sunk);
        RunUntil(LighthouseMouseTrap.Phase.DarkBreak);
        Assert.AreEqual(LighthouseMouseTrap.NotDoneText, trap.Speech, "He isn't done yet.");
        Assert.IsTrue(trap.VillainSeen, "Seen in his cage.");
        Assert.AreEqual(LighthouseMouseTrap.SeaRings + LighthouseMouseTrap.DarkRings, trap.DarkSea.MaxDepth);
        var grown = new HashSet<Hex>(trap.DarkSea.Cells);
        Assert.Greater(grown.Count, trap.Sea.Cells.Count, "The board is bigger.");
        foreach (Hex wall in seaWalls) Assert.IsTrue(trap.DarkBoard.IsWall(wall), "The sea's walls stand on: they still block him.");
        RunUntil(LighthouseMouseTrap.Phase.Aiming);
        Assert.AreEqual(LighthouseMouseTrap.Stage.Dark, trap.CurrentStage);
        Assert.AreSame(trap.DarkBoard, trap.Board);
        // Hidden where the orb took him: deep, a few hexes off, out of the light.
        Hex hidden = trap.Board.Mouse;
        Assert.AreEqual(trap.DarkStart, hidden);
        Assert.That(Hex.Distance(hidden, cage), Is.InRange(MouseTrapDark.HideNear, MouseTrapDark.HideFar));
        Assert.GreaterOrEqual(trap.Board.ShoreDistances()[hidden], MouseTrapDark.LurkDepth);
        Assert.IsFalse(trap.IsLit(hidden));
        Assert.IsFalse(trap.Spotted);
        Assert.IsFalse(trap.VillainSeen, "Hidden in the fog.");
        Assert.IsFalse(trap.VillainBeacon.gameObject.activeSelf, "His beacon goes with him.");
        Assert.IsEmpty(trap.DarkBoard.Glare, "Hiding, he slinks from the light rather than running round it.");
        // The beam: on his empty cage.
        Assert.AreEqual(1f, trap.BeamOn, 1e-4f);
        Assert.AreEqual(trap.StartNotch, trap.BeamNotch);
        Assert.IsTrue(trap.InBeam(cage), "The beam finds his cage empty.");
        Assert.Greater(trap.LighthouseBeams, 0, "The lighthouse's own beam is back on.");
        foreach (Hex cell in trap.Board.Cells)
        {
            bool lit = trap.InBeam(cell);
            Assert.AreEqual(lit, trap.IsLit(cell), "Only the beam's light.");
            Assert.AreEqual(lit ? 0f : 1f, trap.Fog.Amount(cell), 1e-4f);
        }
        // His orb's first glimmer, near him.
        Assert.AreEqual(1, trap.Glimmers.Count);
        Assert.LessOrEqual(Hex.Distance(trap.Glimmers[0], hidden), MouseTrapDark.GlimmerReach);
        Assert.AreEqual(1, trap.Marks.GlimmerCount);
        foreach (Hex wall in seaWalls) Assert.AreEqual(-1, trap.Countdown(wall), "No more countdowns.");
        Assert.AreEqual(0f, trap.WarningAlpha, "No card from Orca in the fog.");
        for (int i = 0; i < 40; i++) trap.Tick(0.1f);
        AssertBoardInView(trap.DarkSea.BoardBounds);
    }

    // In the hunt the light fires flares: anywhere, lighting the hex and its neighbours for good,
    // raising no wall. He slinks away from the light, staying deep; the beam turns a notch; his orb
    // glimmers again. The orca can't breach at what can't be seen.
    [Test]
    public void InTheHuntTheLightFiresFlaresAndHeSlinksAway()
    {
        Play();
        ToSea(true);
        ToDark();
        Hex hidden = trap.Board.Mouse;
        Hex far = default;
        int furthest = -1;
        foreach (Hex cell in trap.Board.Cells)
        {
            int away = Hex.Distance(cell, hidden);
            if (trap.Board.IsOpen(cell) && !trap.IsLit(cell) && away > furthest && away < 12) { furthest = away; far = cell; }
        }
        Assert.IsFalse(trap.CanCast(LighthouseMouseTrap.OrcaSpirit, hidden), "No breach at what can't be seen.");
        Assert.IsTrue(trap.AimAt(far));
        trap.Tick(0.05f);
        Assert.AreEqual(7, trap.Marks.PreviewCount, "The seven hexes a flare lights.");
        int notch = trap.BeamNotch;
        Assert.IsTrue(trap.TryStrike(), "A flare goes into the fog.");
        RunUntilImpact();
        CollectionAssert.Contains(trap.Flares, far);
        Assert.AreEqual(1, trap.Marks.FlareCount);
        Assert.AreEqual(0, trap.Walls.Count, "No wall.");
        Assert.IsTrue(trap.Board.IsOpen(far), "He could still sail through it.");
        Assert.IsTrue(trap.IsLit(far));
        for (int d = 0; d < 6; d++)
            if (trap.Board.Contains(far.Neighbour(d))) Assert.AreEqual(0f, trap.Fog.Target(far.Neighbour(d)), "The fog lifts round it.");
        Assert.IsFalse(trap.TryStrike(), "Once a strike.");
        RunUntilAiming();
        Assert.AreEqual(MouseTrapDark.NextNotch(notch), trap.BeamNotch, "The beam turned a notch clockwise.");
        if (!trap.Spotted)
        {
            Assert.IsFalse(trap.IsLit(trap.Board.Mouse), "Never into the light.");
            Assert.LessOrEqual(Hex.Distance(trap.Board.Mouse, hidden), 1);
            Assert.GreaterOrEqual(trap.Board.ShoreDistances()[trap.Board.Mouse], MouseTrapDark.LurkDepth, "Still deep.");
            Assert.IsFalse(trap.VillainSeen);
            Assert.AreEqual(2, trap.Glimmers.Count, "His orb glimmers again.");
        }
    }

    // A flare on him finds him: THERE HE IS! He is seen from now on, his orb lights the hexes round
    // him, he fears the beam, and he makes a beeline for the rim. From now on the light raises walls,
    // only where the light falls.
    [Test]
    public void AFlareOnHimFindsHimAndHeMakesABeelineForTheRim()
    {
        Play();
        ToSea(true);
        ToDark();
        Hex hidden = trap.Board.Mouse;
        int deep = trap.Board.ShoreDistances()[hidden];
        Assert.IsTrue(trap.AimAt(hidden));
        Assert.IsTrue(trap.TryStrike());
        RunUntilImpact();
        Assert.IsTrue(trap.Spotted);
        Assert.IsTrue(trap.VillainSeen);
        Assert.AreEqual(LighthouseMouseTrap.FoundText, trap.Notice);
        Assert.AreEqual(0, trap.Glimmers.Count, "No more glimmers: he's seen.");
        CollectionAssert.AreEquivalent(trap.Beam, trap.DarkBoard.Glare, "He fears the beam.");
        Hex expected = trap.Board.PredictStep();
        RunUntilAiming();
        Assert.AreEqual(expected, trap.Board.Mouse, "The shortest way out, holding his course.");
        Assert.AreEqual(deep - 1, trap.Board.ShoreDistances()[trap.Board.Mouse], "A beeline for the rim.");
        Assert.IsTrue(trap.VillainSeen);
        foreach (Hex cell in trap.Board.Cells)
            if (Hex.Distance(cell, trap.Board.Mouse) <= MouseTrapDark.OrbLight) Assert.IsTrue(trap.IsLit(cell), "His orb lights the hexes round him.");
        Hex dark = default;
        foreach (Hex cell in trap.Board.Cells)
            if (trap.Board.CanStrike(cell) && !trap.IsLit(cell)) { dark = cell; break; }
        Assert.IsFalse(trap.CanCast(-1, dark), "Walls only where the light falls.");
        Hex ahead = default;
        foreach (Hex cell in trap.Lit)
            if (trap.Board.CanStrike(cell) && Hex.Distance(cell, trap.Board.Mouse) == 2) { ahead = cell; break; }
        Assert.IsTrue(trap.AimAt(ahead));
        Assert.IsTrue(trap.TryStrike());
        RunUntilImpact();
        Assert.IsTrue(trap.Walls.Has(ahead), "A wall of light now.");
        Assert.IsTrue(trap.Board.IsSunk(ahead));
        Assert.AreEqual(-1, trap.Board.TurnsLeft(ahead), "Walls hold for good in the fog.");
    }

    // Let him reach the rim and TRY AGAIN starts the hunt again: him hidden where the orb took him,
    // the sea's walls still standing, no flares or walls, the beam back on its first notch.
    [Test]
    public void TryAgainInTheFogStartsTheHuntAgain()
    {
        Play();
        ToSea(true);
        ToDark();
        Hex start = trap.DarkStart;
        SpotHim();
        Hex exit = default;
        foreach (Hex cell in trap.DarkSea.Exits)
            if (trap.Board.IsOpen(cell)) { exit = cell; break; }
        trap.Board.PlaceMouse(exit);
        Hex lit = default;
        foreach (Hex cell in trap.Lit)
            if (trap.Board.CanStrike(cell) && Hex.Distance(cell, exit) > 2) { lit = cell; break; }
        Assert.IsTrue(trap.AimAt(lit));
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Lost);
        for (int i = 0; i < 10; i++) trap.Tick(0.1f);
        Assert.IsTrue(trap.Retry());
        RunUntil(LighthouseMouseTrap.Phase.Aiming);
        Assert.AreEqual(LighthouseMouseTrap.Stage.Dark, trap.CurrentStage);
        Assert.AreEqual(start, trap.Board.Mouse);
        Assert.IsFalse(trap.Spotted, "Hiding again.");
        Assert.IsFalse(trap.VillainSeen);
        Assert.AreEqual(trap.StartNotch, trap.BeamNotch, "The beam back where it began.");
        Assert.IsEmpty(trap.Flares);
        Assert.AreEqual(0, trap.Walls.Count);
        Assert.AreEqual(1, trap.Glimmers.Count);
        foreach (Hex wall in trap.SeaBoard.Sunk) Assert.IsTrue(trap.Board.IsWall(wall));
        foreach (Hex cell in trap.Board.Cells) Assert.AreEqual(trap.InBeam(cell), trap.IsLit(cell));
        Assert.AreEqual(1, trap.OrbBreaks, "TRY AGAIN in the fog doesn't play the orb's cutscene again.");
        Assert.IsTrue(trap.OrbBroken);
        Assert.AreSame(PortraitSprite(Speaker.Ollie), trap.VillainArt, "Still his plain sprite.");
        Assert.IsFalse(trap.HeldOrb.gameObject.activeSelf, "No orb in his hand.");
    }

    // Found and cornered, every way out running through the beam, he is caught in the light where he
    // stands: the beam swings onto him, the fog lifts round him, then the winning line.
    [Test]
    public void CorneredAgainstTheBeamHeIsCaughtInTheLight()
    {
        Play();
        ToSea(true);
        ToDark();
        SpotHim();
        Hex at = default, into = default;
        bool found = false;
        foreach (Hex cell in trap.Board.Cells)
        {
            if (found || !trap.Board.IsOpen(cell) || trap.InBeam(cell) || trap.Board.IsShore(cell) || cell == trap.Board.Mouse) continue;
            for (int d = 0; d < 6 && !found; d++)
            {
                Hex next = cell.Neighbour(d);
                if (!trap.InBeam(next) || !trap.Board.IsOpen(next) || trap.Board.IsShore(next)) continue;
                at = cell;
                into = next;
                found = true;
            }
        }
        Assert.IsTrue(found);
        trap.Board.PlaceMouse(at);
        for (int d = 0; d < 6; d++)
        {
            Hex next = at.Neighbour(d);
            if (next != into && trap.Board.IsOpen(next)) Assert.IsTrue(trap.Board.Strike(next, true));
        }
        Hex far = default;
        int furthest = -1;
        foreach (Hex cell in trap.Lit)
            if (trap.Board.CanStrike(cell) && Hex.Distance(cell, at) > furthest && cell != into) { furthest = Hex.Distance(cell, at); far = cell; }
        Assert.IsTrue(trap.AimAt(far));
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Caught);
        Assert.AreEqual(at, trap.Board.Mouse, "Caught where he stands.");
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, trap.Board.State);
        Assert.IsTrue(trap.VillainSeen, "The light finds him.");
        Assert.AreEqual(0f, trap.Fog.Target(at), "The fog lifts round him.");
        RunUntil(LighthouseMouseTrap.Phase.Ending);
        Assert.AreEqual(LighthouseMouseTrap.WinText, trap.Ending);
    }

    // Shut in while stuck in the potion, he is caught on that strike: pt2 is cued as it lands, and no
    // further strike is asked for.
    [Test]
    public void ShutInWhileStuckInThePotionHeIsCaughtOnThatStrike()
    {
        var music = new FakeMusic();
        trap.Music = music;
        Play();
        Assert.IsTrue(trap.Select(LighthouseMouseTrap.IguanaSpirit));
        Assert.IsTrue(trap.AimAt(trap.Board.Mouse));
        Assert.IsTrue(trap.TryStrike());
        RunUntilAiming();
        Assert.IsTrue(trap.Board.IsStuck, "He stepped into the potion.");
        music.Calls.Clear();
        AimToShutHimIn();
        Assert.IsTrue(trap.TryStrike());
        RunUntilImpact();
        CollectionAssert.Contains(music.Calls, "ToSea", "Pt2 as the strike that shuts him in lands.");
        RunUntil(LighthouseMouseTrap.Phase.Caught);
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, trap.IslandBoard.State);
        RunUntil(LighthouseMouseTrap.Phase.StageBreak);
        Assert.IsTrue(trap.CaughtOnIsland);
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
        CollectionAssert.Contains(LighthouseMouseTrap.Spawns, trap.Board.Mouse, "He starts on one of the hexes he can surely be caught from.");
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
    // corner (the three ghost heads and Antelope), and a red beacon stands over the villain wherever
    // he goes.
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

        CollectionAssert.AreEqual(new[] { Speaker.Orca, Speaker.Panther, Speaker.Iguana, Speaker.Antelope }, LighthouseMouseTrap.Spirits,
            "The three ghost heads, then Antelope.");
        foreach (Speaker spirit in LighthouseMouseTrap.Spirits)
            Assert.IsTrue(DialoguePortraits.Get(spirit).IsValid, spirit + "'s art is there to draw.");
        // Antelope is a ghost head like the others now, not his sprite.
        var set = Resources.Load<DialoguePortraitSet>(DialoguePortraits.SetResource);
        Assert.AreEqual("Assets/Sprites/Ghost_antelope_head.png", UnityEditor.AssetDatabase.GetAssetPath(set.Find(Speaker.Antelope).ghostHead));
        Assert.AreSame(set.Find(Speaker.Antelope).ghostHead, DialoguePortraits.Get(Speaker.Antelope).Texture, "Antelope's head is drawn bottom-left.");
        foreach (Speaker spirit in LighthouseMouseTrap.Spirits)
            Assert.AreEqual(FilterMode.Point, DialoguePortraits.Get(spirit).Texture.filterMode, spirit + "'s head is drawn crisply.");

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

    // Getting away from the island isn't the end: he takes to the water and the second stage begins
    // out on the sea, EscapeLead hexes further out than where he went in.
    [Test]
    public void ReachingTheIslandsShoreHeTakesToTheSeaAndTheSecondStageBegins()
    {
        Play();
        Assert.AreEqual(LighthouseMouseTrap.Stage.Island, trap.CurrentStage);
        Assert.AreEqual(0f, trap.Sea.Reveal, "The sea's outlines are hidden on stage one.");
        Assert.IsFalse(trap.Sea.Outlines.GetComponent<Renderer>().enabled);
        trap.Board.PlaceMouse(OpenShore());
        Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Escaped);
        for (int i = 0; i < 15; i++) trap.Tick(0.1f);
        Assert.AreEqual(trap.Island.SeaLevel, trap.Mouse.position.y, 1.5f, "Out on the water.");
        Assert.IsFalse(trap.Board.Contains(trap.Island.Grid.At(trap.Mouse.position.x, trap.Mouse.position.z)), "Off the island.");
        RunUntil(LighthouseMouseTrap.Phase.StageBreak);
        Assert.IsFalse(trap.CaughtOnIsland);
        Assert.IsNull(trap.Ending, "No ending: the chase goes on.");
        Assert.AreEqual(LighthouseMouseTrap.Stage.Sea, trap.CurrentStage);
        Assert.AreSame(trap.SeaBoard, trap.Board);
        Assert.AreSame(trap.Sea, trap.Field);
        trap.Tick(1.5f);
        Assert.IsFalse(trap.IslandWallsShowing, "The island's walls have gone.");
        RunUntilAiming();
        Assert.AreEqual(1f, trap.Sea.Reveal, "The sea's outlines are all out.");
        Assert.IsTrue(trap.Sea.Outlines.GetComponent<Renderer>().enabled);
        Assert.AreEqual(trap.SeaStart, trap.Board.Mouse);
        Assert.IsTrue(trap.Sea.IsWater(trap.SeaStart));
        Assert.GreaterOrEqual(trap.Sea.Depth(trap.SeaStart), 1 + LighthouseMouseTrap.EscapeLead, "A lead out to sea.");
        Assert.Less(trap.Sea.Depth(trap.SeaStart), LighthouseMouseTrap.SeaRings, "But not on the rim.");
        Assert.IsNotNull(trap.Boat);
        Assert.IsTrue(trap.Boat.gameObject.activeInHierarchy, "He is in his boat.");
        Assert.Less(Vector2.Distance(new Vector2(trap.Boat.position.x, trap.Boat.position.z), new Vector2(trap.Mouse.position.x, trap.Mouse.position.z)),
            trap.Sea.Grid.Width, "Under him.");
        for (int spirit = 0; spirit < LighthouseMouseTrap.Spirits.Length; spirit++)
            Assert.AreEqual(LighthouseMouseTrap.PowerUses[spirit], trap.UsesLeft(spirit), "The spirits are renewed.");
        for (int i = 0; i < 40; i++) trap.Tick(0.1f);
        AssertBoardInView(trap.Sea.BoardBounds);
        Vector3 look = view.transform.forward;
        Assert.Greater(Vector3.Angle(look, Vector3.ProjectOnPlane(look, Vector3.up)), 65f, "Looking down more steeply over the sea.");
    }

    // On the sea, reaching the rim he gets away: the losing line, and TRY AGAIN.
    [Test]
    public void OnTheSeaReachingTheRimHeGetsAwayAndTheEndingSaysSo()
    {
        Play();
        ToSea(true);
        trap.Board.PlaceMouse(OpenExit());
        Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Escaped);
        for (int i = 0; i < 15; i++) trap.Tick(0.1f);
        Assert.IsFalse(trap.Board.Contains(trap.Sea.Grid.At(trap.Mouse.position.x, trap.Mouse.position.z)), "Off the sea's board.");
        RunUntil(LighthouseMouseTrap.Phase.Lost);
        Assert.AreEqual(LighthouseMouseTrap.LoseText, trap.Ending);
        Assert.AreEqual("You solved the mystery, but Ollie got away...", trap.Ending);
        Assert.IsFalse(trap.Retry(), "TRY AGAIN can't be pressed the moment the line shows.");
        trap.Tick(0.3f);
        Assert.Greater(trap.Fade, 0f, "The sea darkens behind the line...");
        Assert.Less(trap.Fade, 1f, "...but not to black.");
        for (int i = 0; i < 20; i++) trap.Tick(0.1f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Lost, trap.CurrentPhase, "It waits for the player: no going back to the title.");
    }

    [Test]
    public void TryAgainStartsTheSeaAgainWithTheSpiritsRenewed()
    {
        Play();
        ToSea(true);
        Hex start = trap.SeaStart;
        Hex target = OpenAwayFromMouse();
        Assert.IsTrue(trap.AimAt(target));
        Assert.IsTrue(trap.TryStrike());
        RunUntilAiming();
        Assert.IsTrue(trap.Walls.Has(target));
        Assert.IsTrue(trap.Select(LighthouseMouseTrap.PantherSpirit));
        Hex reef = OpenAwayFromMouse();
        Assert.IsTrue(trap.AimAt(reef));
        Assert.IsTrue(trap.TryStrike());
        RunUntilAiming();
        Assert.AreEqual(1, trap.Marks.ReefCount);
        Assert.AreEqual(LighthouseMouseTrap.PowerUses[LighthouseMouseTrap.PantherSpirit] - 1, trap.UsesLeft(LighthouseMouseTrap.PantherSpirit));

        trap.Board.PlaceMouse(OpenExit());
        Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Lost);
        trap.Tick(1f);
        // A press of E, Space, Enter or a click reaches Tick as a strike.
        trap.Tick(0.05f, default, true);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Retrying, trap.CurrentPhase);
        RunUntilAiming();
        Assert.AreEqual(1, trap.Retries);
        Assert.IsNull(trap.Ending);
        Assert.AreEqual(1, trap.OrbBreaks, "TRY AGAIN on the sea doesn't play the orb's cutscene again.");
        Assert.IsTrue(trap.OrbBroken, "The orb stays broken...");
        Assert.AreSame(PortraitSprite(Speaker.Ollie), trap.VillainArt, "...his hand empty...");
        Assert.IsTrue(trap.Shard.gameObject.activeInHierarchy, "...the shard by it.");
        Assert.AreEqual(LighthouseMouseTrap.Stage.Sea, trap.CurrentStage, "Still on the sea: the island stays won.");
        Assert.AreEqual(MouseTrapBoard.Outcome.Playing, trap.Board.State);
        Assert.AreEqual(start, trap.Board.Mouse, "Back where he took to the water.");
        Assert.IsEmpty(trap.Board.Sunk, "Every wall and reef is gone.");
        Assert.AreEqual(0, trap.Walls.Count);
        Assert.AreEqual(0, trap.Marks.ReefCount);
        Assert.AreEqual(LighthouseMouseTrap.PowerUses[LighthouseMouseTrap.PantherSpirit], trap.UsesLeft(LighthouseMouseTrap.PantherSpirit), "The spirits are renewed.");
        Assert.IsFalse(trap.Lightning.Striking, "No lightning left about.");
        Assert.AreEqual(0, trap.Lightning.Strikes);
        Assert.IsTrue(trap.TryStrike(), "And the game goes on.");
    }

    // The hexes the houses stand on glow yellow from the start (floor, an outline showing through the
    // house and a low wall round the outside), so the board's walls are plain before the first strike.
    // The view zooms in on the aimed hex (the wheel, or Z and X) and back out over the whole board;
    // the mouse aims where it points, strikes where it clicks and calls on a spirit whose head it
    // clicks.
    [Test]
    public void TheViewZoomsOnTheAimAndTheMouseAimsStrikesAndCallsSpirits()
    {
        Play();
        for (int i = 0; i < 30; i++) trap.Tick(0.1f);
        Hex target = OpenAwayFromMouse();
        Assert.IsTrue(trap.AimAt(target));
        Vector3 top = trap.Field.Top(target);
        float whole = Vector3.Distance(view.transform.position, top);
        Assert.IsFalse(trap.HandlePointer(new Vector2(-5000f, -5000f), false, false, 120f), "The wheel only zooms.");
        Assert.AreEqual(LighthouseMouseTrap.ZoomStep, trap.ZoomTarget, 1e-4f, "One notch, one step in.");
        trap.ZoomBy(5f);
        Assert.AreEqual(1f, trap.ZoomTarget, "No further than all the way.");
        for (int i = 0; i < 40; i++) trap.Tick(0.1f);
        Assert.AreEqual(1f, trap.ZoomLevel, 1e-3f);
        Assert.Less(Vector3.Distance(view.transform.position, top), whole * 0.5f, "Close in on the aimed hex.");
        Vector3 inView = view.WorldToViewportPoint(top);
        Assert.That(inView.x, Is.InRange(0.35f, 0.65f), "The aimed hex in the middle.");
        Assert.That(inView.y, Is.InRange(0.35f, 0.65f), "The aimed hex in the middle.");
        trap.ZoomBy(-5f);
        for (int i = 0; i < 40; i++) trap.Tick(0.1f);
        Assert.AreEqual(0f, trap.ZoomLevel, 1e-3f);
        AssertBoardInView();

        Hex other = default;
        foreach (Hex cell in trap.Board.Cells)
            if (cell != target && trap.Board.CanStrike(cell) && Hex.Distance(cell, trap.Board.Mouse) > 2) { other = cell; break; }
        Vector2 at = view.WorldToScreenPoint(trap.Field.Top(other));
        Assert.IsTrue(trap.HexAt(at, out Hex found));
        Assert.AreEqual(other, found, "The hex under the pointer.");
        Assert.IsFalse(trap.HandlePointer(at, true, false, 0f), "Pointing only aims...");
        Assert.AreEqual(other, trap.Aim);
        Assert.IsTrue(trap.HandlePointer(at, false, true, 0f), "...a click strikes there.");

        Rect head = LighthouseMouseTrap.SpiritRect(1);
        var onHead = new Vector2(head.center.x, Screen.height - head.center.y);
        Assert.AreEqual(1, trap.SpiritAt(head.center));
        Assert.IsFalse(trap.HandlePointer(onHead, false, true, 0f), "A click on a spirit doesn't strike...");
        Assert.AreEqual(1, trap.Selected, "...it calls on that spirit.");
        trap.HandlePointer(onHead, false, true, 0f);
        Assert.AreEqual(-1, trap.Selected, "Again: back to the light.");
    }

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

    // From high over the island he is small: he stands tall, leans back to the view so the steep
    // view doesn't squash him, and his outline makes him stand out; there is no spyglass any more.
    [Test]
    public void HeStandsTallAndLeansBackToTheViewWithoutASpyglass()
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

        foreach (Camera camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            Assert.AreNotEqual("Spyglass", camera.name, "No spyglass camera.");
        Assert.IsNull(System.Type.GetType("MouseTrapSpyglass, Assembly-CSharp"), "The spyglass is gone.");
    }

    // He starts on a hex picked at random from Spawns, and from each of them the search finds strikes
    // sure to shut him in however he runs by the shortest way: every start can be won. He runs from
    // the first strike, his outline red, and played out against the real rules the search's strikes
    // do catch him.
    // He starts on a hex picked at random from Spawns, and from each of them the search finds strikes
    // sure to shut him in however he runs by the shortest way, the first of them the panther's two
    // bolts: every start can be won. He runs from the first strike, his outline red, and played out
    // against the real rules the search's strikes do catch him.
    [Test]
    public void HeStartsOnARandomHexFromWhichHeCanSurelyBeCaught()
    {
        Play();
        CollectionAssert.Contains(LighthouseMouseTrap.Spawns, trap.Board.Mouse);
        Assert.Greater(LighthouseMouseTrap.Spawns.Length, 1, "More than one start to pick from.");
        Assert.LessOrEqual(LighthouseMouseTrap.SpawnFreeStrikes, LighthouseMouseTrap.PowerUses[LighthouseMouseTrap.PantherSpirit],
            "The free strikes are the panther's bolts.");
        foreach (Hex spawn in LighthouseMouseTrap.Spawns)
        {
            var board = new MouseTrapBoard(trap.Board.Cells, trap.Board.Walls, 1, spawn);
            Assert.AreEqual(spawn, board.Mouse, spawn + " is open.");
            Assert.Greater(board.StrikesToTrap(LighthouseMouseTrap.SpawnStrikes, LighthouseMouseTrap.SpawnReach,
                LighthouseMouseTrap.SpawnBreadth, LighthouseMouseTrap.SpawnBudget, LighthouseMouseTrap.SpawnFreeStrikes), 0,
                "He can surely be caught from " + spawn + ".");
        }
        var picked = new HashSet<Hex>();
        var pick = typeof(LighthouseMouseTrap).GetMethod("PickSpawn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        for (int i = 0; i < 40; i++) picked.Add((Hex)pick.Invoke(trap, null));
        Assert.Greater(picked.Count, 1, "A different start now and then.");
        CollectionAssert.IsSubsetOf(picked, LighthouseMouseTrap.Spawns);

        Color rim = trap.Outline.sharedMaterial.GetColor("_Solid");
        Assert.Greater(rim.r, rim.b, "His outline is red from the start.");
        int free = LighthouseMouseTrap.SpawnFreeStrikes;
        int left = trap.Board.StrikesToTrap(LighthouseMouseTrap.SpawnStrikes, LighthouseMouseTrap.SpawnReach,
            LighthouseMouseTrap.SpawnBreadth, LighthouseMouseTrap.SpawnBudget, free);
        for (; left > 0 && trap.Board.State == MouseTrapBoard.Outcome.Playing; left--)
        {
            Assert.IsTrue(trap.Board.CanTrapWithin(left, out Hex strike, LighthouseMouseTrap.SpawnReach,
                LighthouseMouseTrap.SpawnBreadth, LighthouseMouseTrap.SpawnBudget * 4, free), "The plan still holds.");
            Hex before = trap.Board.Mouse;
            if (free > 0) Assert.IsTrue(trap.Select(LighthouseMouseTrap.PantherSpirit), "The panther's bolt for a free strike.");
            Assert.IsTrue(trap.AimAt(strike));
            Assert.IsTrue(trap.TryStrike());
            for (float t = 0f; t < 10f && (trap.CurrentPhase != LighthouseMouseTrap.Phase.Aiming || t == 0f) && trap.CurrentPhase != LighthouseMouseTrap.Phase.Caught; t += 0.1f)
                trap.Tick(0.1f);
            if (free > 0)
            {
                Assert.AreEqual(before, trap.Board.Mouse, "The bolt gives him no step.");
                free--;
            }
            else if (trap.Board.State == MouseTrapBoard.Outcome.Playing)
                Assert.AreNotEqual(before, trap.Board.Mouse, "No head start: he runs from the first wall of light.");
        }
        Assert.AreEqual(MouseTrapBoard.Outcome.Trapped, trap.Board.State);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Caught, trap.CurrentPhase);
    }

    // Shut in on the island he breaks free and dives for his boat, close by the coast; shut in again
    // on the sea he isn't done yet; shut in in the dark he is caught for good: the winning line and
    // the credits.
    [Test]
    public void ShutInOnTheIslandHeDivesForTheSeaAndShutInThereHeIsCaught()
    {
        Play();
        Hex mouse = trap.Board.Mouse;
        AimToShutHimIn();
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Caught);
        Assert.AreEqual(mouse, trap.Board.Mouse, "He has nowhere to go.");
        RunUntil(LighthouseMouseTrap.Phase.StageBreak);
        Assert.IsTrue(trap.CaughtOnIsland);
        Assert.IsNull(trap.Ending);
        Assert.AreEqual(1, trap.Sea.Depth(trap.SeaStart), "He dives in by the coast.");
        RunUntilAiming();
        trap.Board.BlunderChance = 0.0;
        ToDark();
        Assert.IsNull(trap.Ending, "Not over yet.");
        SpotHim();
        ShutHimInInTheLight();
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Caught);
        RunUntil(LighthouseMouseTrap.Phase.Ending);
        Assert.AreEqual("You solved the mystery and captured Ollie", trap.Ending);
        RunUntil(LighthouseMouseTrap.Phase.Credits);
        Assert.IsTrue(EndCredits.IsShowing, "The credits roll after the winning line.");
        EndCredits.Finish();
        Assert.IsFalse(EndCredits.IsShowing);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Home, trap.CurrentPhase, "Then back to the title screen.");
    }

    // The debug menu's button wins the final game outright, on either stage: the winning line, then
    // the credits.
    [Test]
    public void TheDebugMenuWinsTheFinalGameOutright()
    {
        // The player gets the menu as play starts (PlayerController.Awake); edit mode adds it here.
        GameplayDebugMenu menu = player.GetComponent<GameplayDebugMenu>();
        if (menu == null) menu = player.gameObject.AddComponent<GameplayDebugMenu>();
        Assert.IsFalse(menu.CompleteFinalGame(), "Nothing to win before the game starts.");
        Play();
        menu.SetOpen(true);
        Assert.IsTrue(menu.CompleteFinalGame());
        Assert.IsFalse(GameplayDebugMenu.IsOpen, "The window closes so the ending plays.");
        Assert.AreEqual(LighthouseMouseTrap.Phase.Ending, trap.CurrentPhase);
        Assert.IsFalse(trap.DebugComplete(), "Once is enough.");
        RunUntil(LighthouseMouseTrap.Phase.Credits, 30f);
        Assert.AreEqual(LighthouseMouseTrap.WinText, trap.Ending);
        Assert.IsTrue(EndCredits.IsShowing, "The credits roll.");
        EndCredits.Finish();
        Assert.AreEqual(LighthouseMouseTrap.Phase.Home, trap.CurrentPhase);
    }

    // The panther's bolt sinks the hex into the sea, so quick he gets no step.
    [Test]
    public void ThePanthersBoltSinksAHexAndHeGetsNoStep()
    {
        Play();
        Hex start = trap.Board.Mouse;
        Hex target = OpenAwayFromMouse();
        Assert.IsTrue(trap.Select(LighthouseMouseTrap.PantherSpirit));
        Assert.IsTrue(trap.AimAt(target));
        Assert.IsTrue(trap.TryStrike());
        Assert.AreEqual(-1, trap.Selected, "Back to the light after a cast.");
        RunUntilImpact();
        Assert.IsTrue(trap.Island.IsSinking(target), "The hex drops into the sea.");
        Assert.IsFalse(trap.Walls.Has(target), "No wall of light: the hex has gone.");
        RunUntilAiming();
        Assert.AreEqual(start, trap.Board.Mouse, "He got no step.");
        Assert.AreEqual(0, trap.Board.Turn);
        Assert.IsTrue(trap.Board.IsSunk(target));
        Assert.AreEqual(-1, trap.Board.TurnsLeft(target), "It never comes back this stage.");
        Assert.AreEqual(LighthouseMouseTrap.PowerUses[LighthouseMouseTrap.PantherSpirit] - 1, trap.UsesLeft(LighthouseMouseTrap.PantherSpirit));
    }

    // The iguana's potion splashes a hex and its neighbours; each step he takes into it costs a turn.
    [Test]
    public void TheIguanasPotionCostsHimATurnForAStepIntoIt()
    {
        Play();
        Hex at = trap.Board.Mouse;
        Assert.IsTrue(trap.Select(LighthouseMouseTrap.IguanaSpirit));
        Assert.IsTrue(trap.AimAt(at), "Thrown at his own hex: he stands in the middle of it.");
        Assert.IsTrue(trap.TryStrike());
        RunUntilAiming();
        Assert.Greater(trap.Board.Sticky.Count, 3);
        Assert.AreEqual(trap.Board.Sticky.Count, trap.Marks.StickyCount, "Every sticky hex is drawn.");
        Assert.AreNotEqual(at, trap.Board.Mouse, "He stepped...");
        Assert.IsTrue(trap.Board.IsStuck, "...into it.");
        Hex stuck = trap.Board.Mouse;
        Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        Assert.IsTrue(trap.TryStrike());
        RunUntilAiming();
        Assert.AreEqual(stuck, trap.Board.Mouse, "Stuck: that turn he can't move.");
        Assert.AreEqual(LighthouseMouseTrap.StuckText, trap.Notice);
    }

    // The orca's patrol: a shore hex and the shore beside it are no way out while she circles there.
    [Test]
    public void TheOrcasPatrolKeepsHimFromGettingAwayThere()
    {
        Play();
        Hex shore = OpenShore();
        trap.Board.PlaceMouse(shore);
        Assert.IsTrue(trap.Select(LighthouseMouseTrap.OrcaSpirit));
        Hex inland = default;
        foreach (Hex cell in trap.Board.Cells)
            if (trap.Board.IsOpen(cell) && !trap.Board.IsShore(cell)) { inland = cell; break; }
        Assert.IsTrue(trap.AimAt(inland));
        Assert.IsFalse(trap.TryStrike(), "Only on the shore.");
        Assert.IsTrue(trap.AimAt(shore));
        Assert.IsTrue(trap.TryStrike());
        // Her charge lands (no lightning for her), before he moves.
        for (float t = 0f; t < LighthouseMouseTrap.ChargeTime + 0.1f; t += 0.05f) trap.Tick(0.05f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Striking, trap.CurrentPhase);
        Assert.Greater(trap.Marks.GuardedCount, 0, "Her fins circle there.");
        RunUntilAiming();
        Assert.AreEqual(MouseTrapBoard.Outcome.Playing, trap.Board.State, "He didn't get away from the patrolled shore.");
        Assert.AreEqual(0, trap.UsesLeft(LighthouseMouseTrap.OrcaSpirit));
        Assert.IsFalse(trap.Select(LighthouseMouseTrap.OrcaSpirit), "Spent for this stage.");
    }

    // The antelope's foresight costs no turn: the best hex glows and an arrow shows his next step,
    // which he then takes without a blunder.
    [Test]
    public void TheAntelopesForesightShowsTheBestHexAndWhereHeWillRun()
    {
        Play();
        trap.Board.BlunderChance = 1.0;
        Assert.IsTrue(trap.Select(LighthouseMouseTrap.AntelopeSpirit));
        Assert.IsTrue(trap.TryStrike());
        RunUntilAiming();
        Assert.AreEqual(0, trap.Board.Turn, "No turn spent.");
        Assert.IsTrue(trap.Foresight.HasValue);
        Assert.IsTrue(trap.Marks.ForesightShowing);
        Assert.IsTrue(trap.Board.Foreseen);
        Hex strike = trap.Foresight.Value;
        Assert.IsTrue(trap.AimAt(strike));
        Hex expected = trap.Board.PredictStep(strike);
        Assert.IsTrue(trap.TryStrike());
        RunUntilAiming();
        Assert.AreEqual(expected, trap.Board.Mouse, "He ran where the arrow showed, blunder or not.");
        Assert.IsFalse(trap.Foresight.HasValue, "Spent with his turn.");
        Assert.IsFalse(trap.Marks.ForesightShowing);
    }

    // On the sea: the panther's reef never fades but a wall of light does, after SeaWallTurns of his turns.
    [Test]
    public void OnTheSeaAWallOfLightFadesButAReefStays()
    {
        Play();
        ToSea(true);
        Hex home = trap.Board.Mouse;
        trap.Board.GustEvery = 0;
        Hex light = OpenAwayFromMouse();
        Assert.IsTrue(trap.AimAt(light));
        Assert.IsTrue(trap.TryStrike());
        RunUntilAiming();
        trap.Board.PlaceMouse(home);
        Assert.IsTrue(trap.Select(LighthouseMouseTrap.PantherSpirit));
        Hex reef = default;
        foreach (Hex cell in trap.Board.Cells)
            if (trap.Board.CanStrike(cell) && cell != light && Hex.Distance(cell, home) > 2) { reef = cell; break; }
        Assert.IsTrue(trap.AimAt(reef));
        Assert.IsTrue(trap.TryStrike());
        RunUntilAiming();
        for (int turn = 2; turn <= LighthouseMouseTrap.SeaWallTurns; turn++)
        {
            trap.Board.PlaceMouse(home);
            Hex other = default;
            foreach (Hex cell in trap.Board.Cells)
                if (trap.Board.CanStrike(cell) && Hex.Distance(cell, home) > 4) { other = cell; break; }
            Assert.IsTrue(trap.AimAt(other));
            Assert.IsTrue(trap.TryStrike());
            RunUntilAiming();
        }
        Assert.IsFalse(trap.Board.IsSunk(light), "The light has faded off the water.");
        Assert.IsFalse(trap.Walls.Has(light));
        Assert.IsTrue(trap.Board.IsSunk(reef), "The reef stays.");
        Assert.AreEqual(1, trap.Marks.ReefCount);
    }

    // On the sea each wall of light shows how many of his turns it still holds, counting down to its
    // fade; a reef shows none. Orca warns of it as the sea's stage first begins, and only once.
    [Test]
    public void OnTheSeaWallsCountDownTheirTurnsAndOrcaWarnsOfIt()
    {
        Play();
        Assert.AreEqual(0f, trap.WarningAlpha, "No warning on the island.");
        ToSea(true);
        trap.Tick(1f);
        Assert.AreEqual(1f, trap.WarningAlpha, 1e-3f, "Orca's warning is up as the sea's stage begins.");
        StringAssert.Contains("OLLIE WEAKENED US", LighthouseMouseTrap.WeakenedText);
        StringAssert.Contains(LighthouseMouseTrap.SeaWallTurns + " TURNS", LighthouseMouseTrap.WeakenedText);
        Hex home = trap.Board.Mouse;
        trap.Board.GustEvery = 0;
        Hex light = OpenAwayFromMouse();
        Assert.AreEqual(-1, trap.Countdown(light), "No wall, no number.");
        Assert.IsTrue(trap.AimAt(light));
        Assert.IsTrue(trap.TryStrike());
        RunUntilImpact();
        Assert.AreEqual(LighthouseMouseTrap.SeaWallTurns, trap.Countdown(light), "A new wall holds for all its turns.");
        RunUntilAiming();
        Assert.AreEqual(LighthouseMouseTrap.SeaWallTurns - 1, trap.Countdown(light), "One of his turns gone.");

        trap.Board.PlaceMouse(home);
        Assert.IsTrue(trap.Select(LighthouseMouseTrap.PantherSpirit));
        Hex reef = default;
        foreach (Hex cell in trap.Board.Cells)
            if (trap.Board.CanStrike(cell) && cell != light && Hex.Distance(cell, home) > 2) { reef = cell; break; }
        Assert.IsTrue(trap.AimAt(reef));
        Assert.IsTrue(trap.TryStrike());
        RunUntilAiming();
        Assert.AreEqual(-1, trap.Countdown(reef), "A reef never fades: no number.");
        Assert.AreEqual(LighthouseMouseTrap.SeaWallTurns - 2, trap.Countdown(light));
        for (float t = 0f; t < LighthouseMouseTrap.WarningTime; t += 0.5f) trap.Tick(0.5f);
        Assert.AreEqual(0f, trap.WarningAlpha, "The warning goes after a while.");
    }

    // On the sea the orca breaches beside him and knocks him back towards the island, costing no turn.
    [Test]
    public void OnTheSeaTheOrcasBreachKnocksHimBackTowardsTheIsland()
    {
        Play();
        ToSea(false);
        Hex start = trap.Board.Mouse;
        Assert.IsTrue(trap.Select(LighthouseMouseTrap.OrcaSpirit));
        Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        Assert.IsFalse(trap.TryStrike(), "Only at him or beside him.");
        Assert.IsTrue(trap.AimAt(start));
        Assert.IsTrue(trap.TryStrike());
        RunUntilAiming();
        Assert.Less(trap.Sea.Depth(trap.Board.Mouse), trap.Sea.Depth(start), "Knocked back towards the island.");
        Assert.AreEqual(0, trap.Board.Turn, "No turn spent.");
    }

    // On the sea the antelope rolls his three-sided die: 1 and nothing comes of it; 2 or 3 and that
    // many walls of light go up before he moves.
    [Test]
    public void OnTheSeaTheAntelopesDieGivesFreeWallsOrNothing()
    {
        Play();
        ToSea(true);
        Assert.IsTrue(trap.Select(LighthouseMouseTrap.AntelopeSpirit));
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Rolling);
        Assert.That(trap.LastRoll, Is.InRange(1, 3));
        RunUntilAiming();
        if (trap.LastRoll == 1)
        {
            Assert.AreEqual(1, trap.Board.Turn, "Nothing: he simply goes on.");
            Assert.AreEqual(LighthouseMouseTrap.DratText, trap.Notice);
            return;
        }
        Assert.AreEqual(trap.LastRoll, trap.FreeWalls);
        Assert.IsFalse(trap.Select(LighthouseMouseTrap.PantherSpirit), "Free walls first.");
        for (int i = trap.LastRoll; i > 0; i--)
        {
            Assert.AreEqual(0, trap.Board.Turn, "He waits for every free wall.");
            Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
            Assert.IsTrue(trap.TryStrike());
            RunUntilAiming();
        }
        Assert.AreEqual(0, trap.FreeWalls);
        Assert.AreEqual(1, trap.Board.Turn, "Then he moves.");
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
            trap.VillainBeacon.gameObject, trap.Lightning.Bolt.gameObject, trap.Sea.Root.gameObject, trap.Marks.Root.gameObject, trap.Boat.gameObject };
        foreach (Transform t in trap.Sea.Root.GetComponentsInChildren<Transform>(true)) made.Add(t.gameObject);
        foreach (Transform t in trap.Boat.GetComponentsInChildren<Transform>(true)) made.Add(t.gameObject);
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

    // Stands in for MouseTrapMusic: notes what it is asked and says the drop is coming while told to
    // (and has been heard otherwise).
    private sealed class FakeMusic : IMouseTrapMusic
    {
        public readonly List<string> Calls = new List<string>();
        public bool DropComing;
        public float DropIn = -1f, Lead = -1f;
        public void Play() => Calls.Add("Play");
        public void ToSea(float dropIn)
        {
            Calls.Add("ToSea");
            if (DropIn < 0f) DropIn = dropIn;
        }
        public void ToEnding(float lead)
        {
            Calls.Add("ToEnding");
            Lead = lead;
        }
        public float SecondsToDrop => DropComing ? 1f : -0.01f;
        public void Dispose() => Calls.Add("Dispose");
    }

    // Without music, shut in on the island: TRAPPED! for CaughtBeat, the orb's cutscene for
    // OrbBreakTime, then the rest of StageTurnHold, then the view pulls out over the sea.
    [Test]
    public void WithoutMusicShutInOnTheIslandTheOrbBreaksThenTheHoldThenTheSea()
    {
        Play();
        AimToShutHimIn();
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Caught);
        float t = 0f;
        for (; t < LighthouseMouseTrap.CaughtBeat - 0.1f; t += 0.05f) trap.Tick(0.05f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.Caught, trap.CurrentPhase, "TRAPPED! first.");
        for (int i = 0; i < 4; i++, t += 0.05f) trap.Tick(0.05f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.OrbBreak, trap.CurrentPhase, "Then the orb's cutscene.");
        float total = LighthouseMouseTrap.StageTurnHold + LighthouseMouseTrap.OrbBreakTime;
        for (; t < total - 0.15f; t += 0.05f) trap.Tick(0.05f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.OrbBreak, trap.CurrentPhase, "Held through the cutscene and the hold after it.");
        for (int i = 0; i < 5; i++) trap.Tick(0.05f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.StageBreak, trap.CurrentPhase, "StageTurnHold + OrbBreakTime after he is shut in.");
    }

    // His sprite from the dialogue portraits (Ollie: plain; OllieWithOrb: holding the orb).
    private static Sprite PortraitSprite(Speaker speaker) =>
        Resources.Load<DialoguePortraitSet>(DialoguePortraits.SetResource).Find(speaker).sprite;

    // Shut in on the island, after TRAPPED!: the orb's cutscene. The view closes in on him while the
    // orb in his hand trembles harder and harder and cracks; nothing the player presses changes a
    // thing. It bursts in blue: his sprite (and his outline) turns plain and its shard is left glowing
    // by his hand, into the sea's stage.
    [Test]
    public void ShutInOnTheIslandHisOrbBreaksInACutsceneAndLeavesAShard()
    {
        Play();
        Sprite holding = PortraitSprite(Speaker.OllieWithOrb), plain = PortraitSprite(Speaker.Ollie);
        Assert.IsNotNull(holding);
        Assert.IsNotNull(plain);
        Assert.AreNotSame(holding, plain);
        Assert.AreSame(holding, trap.VillainArt, "Stage one: he holds the orb.");
        Assert.AreSame(holding, trap.Outline.sprite, "His outline follows his sprite.");
        Assert.IsFalse(trap.OrbBroken);
        Assert.IsFalse(trap.HeldOrb.gameObject.activeSelf, "The orb's own art only shows as it breaks.");
        Assert.IsFalse(trap.Shard.gameObject.activeSelf);
        float height = trap.Mouse.GetComponentInChildren<SpriteRenderer>().bounds.size.y;
        AimToShutHimIn();
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.Caught);
        float far = Vector3.Distance(view.transform.position, trap.Mouse.position);
        RunUntil(LighthouseMouseTrap.Phase.OrbBreak);
        Assert.AreEqual(1, trap.OrbBreaks);
        Hex aim = trap.Aim;
        float tremble = -1f;
        int cracks = 0;
        for (float t = 0f; t < LighthouseMouseTrap.OrbShatterAt - 0.15f; t += 0.1f)
        {
            // Every key and click is ignored.
            trap.Tick(0.1f, Vector2Int.up, true);
            Assert.IsFalse(trap.HandlePointer(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), true, true, 1f));
            Assert.AreEqual(LighthouseMouseTrap.Phase.OrbBreak, trap.CurrentPhase);
            Assert.IsFalse(trap.OrbBroken, "Not broken yet.");
            Assert.IsTrue(trap.HeldOrb.gameObject.activeInHierarchy, "The orb in his hand.");
            Assert.GreaterOrEqual(trap.OrbTremble, tremble, "Trembling harder and harder.");
            Assert.GreaterOrEqual(trap.OrbCracks, cracks, "Cracking more and more.");
            tremble = trap.OrbTremble;
            cracks = trap.OrbCracks;
        }
        Assert.Greater(tremble, 0.5f);
        Assert.AreEqual(3, cracks, "Cracked all over just before it bursts.");
        Assert.AreEqual(aim, trap.Aim, "The aim didn't move.");
        Assert.AreEqual(0f, trap.ZoomTarget, "No zooming.");
        float near = Vector3.Distance(view.transform.position, trap.Mouse.position);
        Assert.Less(near, far * 0.5f, "The view has closed in on him.");
        for (int i = 0; i < 4; i++) trap.Tick(0.1f);
        Assert.IsTrue(trap.OrbBroken, "It bursts.");
        Assert.Greater(trap.Flash, 0f, "In a blue flash.");
        Assert.AreSame(plain, trap.VillainArt, "His hand is empty now.");
        Assert.AreSame(plain, trap.Outline.sprite, "And his outline's.");
        Assert.AreEqual(height, trap.Mouse.GetComponentInChildren<SpriteRenderer>().bounds.size.y, height * 0.05f, "Just as tall.");
        Assert.IsFalse(trap.HeldOrb.gameObject.activeSelf);
        Assert.IsTrue(trap.Shard.gameObject.activeInHierarchy, "Its shard is left.");
        Assert.Less(Vector3.Distance(trap.Shard.position, trap.Mouse.position), LighthouseMouseTrap.MouseSize * LighthouseMouseTrap.VillainHeight, "By him.");
        Assert.Greater(trap.ShardLight.intensity, 0f, "Glowing.");
        Assert.Greater(trap.ShardLight.color.b, trap.ShardLight.color.r, "Blue.");
        RunUntil(LighthouseMouseTrap.Phase.StageBreak);
        Assert.IsTrue(trap.CaughtOnIsland);
        RunUntil(LighthouseMouseTrap.Phase.Aiming);
        Assert.AreEqual(LighthouseMouseTrap.Stage.Sea, trap.CurrentStage);
        Assert.IsTrue(trap.Shard.gameObject.activeInHierarchy, "The shard goes with him onto the sea.");
        Assert.AreSame(plain, trap.VillainArt);
        Assert.AreEqual(0f, trap.Flash);

        // Left and begun again: the orb whole in his hand once more, no shard, nothing left over.
        trap.Abort();
        Assert.IsNull(trap.Shard);
        Assert.IsNull(trap.HeldOrb);
        Play();
        Assert.AreSame(holding, trap.VillainArt);
        Assert.IsFalse(trap.OrbBroken);
        Assert.AreEqual(0, trap.OrbBreaks);
        Assert.IsFalse(trap.Shard.gameObject.activeSelf);
    }

    // Got away from the island, his orb stays whole: no cutscene, his sprite holding it on the sea.
    // Shut in on the sea, it bursts as the fog's break begins, and its shard rises instead.
    [Test]
    public void GotAwayFromTheIslandHisOrbBreaksOnlyAsTheFogBegins()
    {
        Play();
        trap.Board.PlaceMouse(OpenShore());
        Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        Assert.IsTrue(trap.TryStrike());
        for (float t = 0f; t < 20f && trap.CurrentPhase != LighthouseMouseTrap.Phase.StageBreak; t += 0.1f)
        {
            trap.Tick(0.1f);
            Assert.AreNotEqual(LighthouseMouseTrap.Phase.OrbBreak, trap.CurrentPhase, "No cutscene when he gets away.");
        }
        Assert.AreEqual(LighthouseMouseTrap.Phase.StageBreak, trap.CurrentPhase);
        RunUntilAiming();
        trap.Board.BlunderChance = 0.0;
        Assert.AreEqual(0, trap.OrbBreaks);
        Assert.IsFalse(trap.OrbBroken);
        Assert.AreSame(PortraitSprite(Speaker.OllieWithOrb), trap.VillainArt, "On the sea he still holds it.");
        Assert.IsFalse(trap.Shard.gameObject.activeSelf, "No shard yet.");
        AimToShutHimIn();
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.DarkBreak);
        trap.Tick(0.2f);
        Assert.IsFalse(trap.OrbBroken, "It trembles first...");
        Assert.IsTrue(trap.HeldOrb.gameObject.activeInHierarchy);
        Assert.Greater(trap.OrbTremble, 0f);
        for (int i = 0; i < 4; i++) trap.Tick(0.1f);
        Assert.IsTrue(trap.OrbBroken, "...then bursts as the fog's break begins.");
        Assert.AreSame(PortraitSprite(Speaker.Ollie), trap.VillainArt);
        Assert.AreSame(PortraitSprite(Speaker.Ollie), trap.Outline.sprite);
        Assert.IsTrue(trap.Shard.gameObject.activeInHierarchy, "The shard is what rises.");
        for (int i = 0; i < 8; i++) trap.Tick(0.1f);
        Assert.Greater(trap.ShardRaised, 0.5f);
        Assert.Greater(trap.Shard.position.y, trap.Mouse.position.y + LighthouseMouseTrap.MouseSize, "Over his head.");
        RunUntil(LighthouseMouseTrap.Phase.Aiming);
        Assert.AreEqual(0, trap.OrbBreaks, "Never the island's cutscene.");
    }

    // Stage three is in blues, not violets: the fog, its lit floors, the shard's glimmers, glow and
    // light, the screen's tint and the hunt's line (which names Ollie and his shard). The glimmers
    // stand out from the fog and from the pale lit floors.
    [Test]
    public void TheFogStageIsInShadesOfBlue()
    {
        void AssertBlue(Color c, string what)
        {
            Assert.Greater(c.b, c.r, what + " is blue, not violet.");
            Assert.GreaterOrEqual(c.g, c.r, what + " has no purple in it.");
        }
        AssertBlue(MouseTrapFog.FogColour, "The fog");
        AssertBlue(MouseTrapFog.LightColour, "The lit floors");
        AssertBlue(MouseTrapMarks.ShardBlue, "The glimmers");
        AssertBlue(LighthouseMouseTrap.ShardBlue, "The shard");
        AssertBlue(LighthouseMouseTrap.ShardIce, "The hunt's line");
        AssertBlue(LighthouseMouseTrap.DarkTint, "The tint");
        Assert.Less(MouseTrapFog.FogColour.maxColorComponent, 0.3f, "The fog is deep and dark...");
        Assert.Greater(MouseTrapMarks.ShardBlue.maxColorComponent, 0.9f, "...the glimmers bright over it...");
        Assert.Greater(MouseTrapFog.LightColour.r - MouseTrapMarks.ShardBlue.r, 0.2f, "...and bluer than the pale lit floors.");
        StringAssert.Contains("OLLIE", LighthouseMouseTrap.HuntText);
        StringAssert.Contains("SHARD", LighthouseMouseTrap.HuntText);

        Play();
        ToSea(true);
        ToDark();
        AssertBlue(trap.Fog.Material.GetColor("_Color"), "The fog's veil");
        AssertBlue(trap.ShardLight.color, "The shard's light");
    }

    [Test]
    public void OutsidePlayModeTheGameMakesNoMusicOfItsOwn()
    {
        Play();
        Assert.IsNull(trap.Music);
    }

    // Aiming at the hex that would shut him in gives nothing away; the strike turns the music to pt2
    // as it lands, not on the click.
    [Test]
    public void TheStrikeThatShutsHimInOnTheIslandTurnsToPt2AsItLandsAndTheViewWaitsForItsDrop()
    {
        var music = new FakeMusic();
        trap.Music = music;
        Play();
        CollectionAssert.AreEqual(new[] { "Play" }, music.Calls, "pt1 from the moment the island splits.");
        AimToShutHimIn();
        for (int i = 0; i < 20; i++) trap.Tick(0.05f);
        CollectionAssert.AreEqual(new[] { "Play" }, music.Calls, "Aiming at the winning hex cues nothing.");
        music.DropComing = true;
        Assert.IsTrue(trap.TryStrike());
        CollectionAssert.DoesNotContain(music.Calls, "ToSea", "Not on the click.");
        RunUntilImpact();
        CollectionAssert.Contains(music.Calls, "ToSea", "As the lightning lands.");
        Assert.AreEqual(LighthouseMouseTrap.StrikeDelay + LighthouseMouseTrap.OrbBreakTime + LighthouseMouseTrap.StageTurnHold, music.DropIn, 1e-4f,
            "The drop asked for StageTurnHold after he is shut in and the orb's cutscene.");
        RunUntil(LighthouseMouseTrap.Phase.Caught);
        RunUntil(LighthouseMouseTrap.Phase.OrbBreak);
        for (int i = 0; i < 60; i++) trap.Tick(0.1f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.OrbBreak, trap.CurrentPhase, "Held after the cutscene while pt2 builds to its drop.");
        Assert.IsTrue(trap.OrbBroken);
        music.DropComing = false;
        trap.Tick(0.1f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.StageBreak, trap.CurrentPhase, "The view pulls out over the sea on the drop.");
        CollectionAssert.DoesNotContain(music.Calls, "ToEnding");
    }

    // The cutscene always plays out in full, even should the drop come early; then the view pulls
    // out at once. A drop that never comes is waited for at most MaxDropWait after the cutscene.
    [Test]
    public void TheOrbsCutsceneIsNeverCutShortByTheDropAndTheDropIsNotWaitedForForever()
    {
        var music = new FakeMusic { DropComing = true };
        trap.Music = music;
        Play();
        AimToShutHimIn();
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.OrbBreak);
        trap.Tick(0.5f);
        music.DropComing = false;
        float t = 0.5f;
        for (; t < LighthouseMouseTrap.OrbBreakTime - 0.15f; t += 0.1f)
        {
            trap.Tick(0.1f);
            Assert.AreEqual(LighthouseMouseTrap.Phase.OrbBreak, trap.CurrentPhase, "The cutscene plays out.");
        }
        for (int i = 0; i < 3; i++) trap.Tick(0.1f);
        Assert.AreEqual(LighthouseMouseTrap.Phase.StageBreak, trap.CurrentPhase, "Then straight out over the sea.");

        trap.Abort();
        music = new FakeMusic { DropComing = true };
        trap.Music = music;
        Play();
        AimToShutHimIn();
        Assert.IsTrue(trap.TryStrike());
        RunUntil(LighthouseMouseTrap.Phase.OrbBreak, 30f);
        RunUntil(LighthouseMouseTrap.Phase.StageBreak, 30f);
        Assert.IsTrue(trap.CaughtOnIsland, "A drop that never comes doesn't hold the game up.");
    }

    [Test]
    public void LettingHimGetAwayFromTheIslandAlsoTurnsToPt2AsTheStrikeLands()
    {
        var music = new FakeMusic();
        trap.Music = music;
        Play();
        trap.Board.PlaceMouse(OpenShore());
        Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        Assert.IsTrue(trap.TryStrike());
        CollectionAssert.DoesNotContain(music.Calls, "ToSea", "Not on the click.");
        RunUntilImpact();
        CollectionAssert.Contains(music.Calls, "ToSea");
        Assert.AreEqual(LighthouseMouseTrap.StrikeDelay + LighthouseMouseTrap.EscapeHopTime + LighthouseMouseTrap.StageTurnHold,
            music.DropIn, 1e-4f, "After his leap onto the water.");
    }

    [Test]
    public void AStrikeThatDoesNotEndTheStageLeavesTheMusicAlone()
    {
        var music = new FakeMusic();
        trap.Music = music;
        Play();
        Assert.IsTrue(trap.AimAt(OpenAwayFromMouse()));
        Assert.IsTrue(trap.TryStrike());
        RunUntilAiming();
        CollectionAssert.AreEqual(new[] { "Play" }, music.Calls);
    }

    [Test]
    public void TheStrikeThatShutsHimInOnTheSeaLeavesTheMusicPlayingAndTheFogsBringsTheFinalChord()
    {
        var music = new FakeMusic();
        trap.Music = music;
        Play();
        ToSea(true);
        music.Calls.Clear();
        ToDark();
        CollectionAssert.DoesNotContain(music.Calls, "ToEnding", "He isn't done yet: the music plays on.");
        SpotHim();
        music.Calls.Clear();
        ShutHimInInTheLight();
        Assert.IsTrue(trap.TryStrike());
        CollectionAssert.IsEmpty(music.Calls, "Nothing on the click.");
        RunUntilImpact();
        CollectionAssert.AreEqual(new[] { "ToEnding" }, music.Calls, "As the lightning lands.");
        Assert.AreEqual(0f, music.Lead, "With the lightning.");
        trap.Abort();
        CollectionAssert.Contains(music.Calls, "Dispose", "Let go with the game.");
        Assert.IsNull(trap.Music);
    }
}
