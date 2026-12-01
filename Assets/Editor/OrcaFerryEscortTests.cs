using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Orca following the player across the ferry's crossing: he travels beside the boat, never
// teleporting (no frame moves him more than a boat's speed allows), and carries on following
// from where he is after landing or a cancel.
public class OrcaFerryEscortTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const float Step = 0.05f;
    // A frame's move: the boat's fastest stretch is ~2.3 m per step; a teleport is 30 m or more.
    private const float MaxFrameMove = 4f;
    private Scene scene;
    private PlayerController player;
    private Transform map;
    private LighthouseIsland lighthouse;
    private OpeningVoyage voyage;
    private LighthouseFerry ferry;
    private OrcaSpirit orca;

    [SetUp]
    public void SetUp()
    {
        scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.TryGetComponent(out PlayerController p)) player = p;
            if (root.TryGetComponent(out LighthouseIsland s)) lighthouse = s;
            if (root.name == "IslanddemoV3") map = root.transform;
        }
        Assert.IsNotNull(lighthouse);
        typeof(PlayerController).GetMethod("Awake", Private).Invoke(player, null);
        Assert.IsTrue(OpeningVoyage.TryCreate(map, player, out voyage));
        voyage.Dispose();
        ferry = voyage.Boat.GetComponent<LighthouseFerry>();
        Assert.IsTrue(ferry.IsReady);
        Physics.SyncTransforms();
        LighthouseTestProgress.Solve(lighthouse.gameObject);
        Vector3 start = player.transform.position;
        orca = OrcaSpirit.Create(scene, start + new Vector3(1.5f, 0f, -1.5f), player.transform);
        orca.Follow();
        for (int i = 0; i < 40; i++) orca.Step(Step);
    }

    [TearDown]
    public void TearDown()
    {
        ferry?.Cancel();
        if (orca != null) Object.DestroyImmediate(orca.gameObject);
        voyage?.Dispose();
        if (voyage != null && voyage.Boat != null) Object.DestroyImmediate(voyage.Boat);
        if (scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
    }

    [Test]
    public void OrcaSailsBesideTheBoatWithoutTeleportingAndFollowsAgainAfterLanding()
    {
        Assert.IsTrue(ferry.Begin(Camera.main));
        float biggest = Run(() => ferry.CurrentPhase != LighthouseFerry.Phase.Moored, true, out bool escorted);
        Assert.IsTrue(escorted, "He travelled beside the boat while it sailed.");
        Assert.IsFalse(LighthouseFerry.IsSailing);
        Assert.Less(biggest, MaxFrameMove, "He never jumped during the crossing or the landing.");
        float settle = 0f;
        for (int i = 0; i < 200; i++) settle = Mathf.Max(settle, StepOrca());
        Assert.Less(settle, MaxFrameMove);
        Assert.IsFalse(orca.IsEscorting);
        Assert.IsFalse(orca.IsRejoining);
        Assert.Less(Flat(orca.Anchor - player.transform.position), OrcaSpirit.WaitDistance, "He is back by the player.");
        Assert.Less(Flat(orca.Anchor - player.transform.position), 4f);
    }

    [Test]
    public void OrcaStaysAlongsideTheBoatAtAFixedSideWhileItSails()
    {
        Assert.IsTrue(ferry.Begin(Camera.main));
        float side = 0f;
        int checks = 0;
        for (int i = 0; i < 4000 && ferry.CurrentPhase != LighthouseFerry.Phase.Moored; i++)
        {
            ferry.Tick(Step);
            StepOrca();
            if (ferry.CurrentPhase != LighthouseFerry.Phase.Sailing || orca.IsEscorting == false) continue;
            Vector3 off = orca.Anchor - ferry.transform.position;
            off.y = 0f;
            Assert.Less(off.magnitude, ferry.EscortDistance + 6f, "Never left behind at step " + i);
            if (i * Step < 2f) continue;
            float s = Mathf.Sign(Vector3.Dot(off, ferry.transform.right));
            if (side == 0f) side = s;
            Assert.AreEqual(side, s, "He keeps to one side of the boat.");
            checks++;
        }
        Assert.Greater(checks, 20);
    }

    [Test]
    public void CancellingMidCrossingGlidesOrcaBackInsteadOfSnapping()
    {
        Assert.IsTrue(ferry.Begin(Camera.main));
        float biggest = 0f;
        for (int i = 0; i < 4000 && ferry.CurrentPhase != LighthouseFerry.Phase.Sailing; i++)
        {
            ferry.Tick(Step);
            biggest = Mathf.Max(biggest, StepOrca());
        }
        float half = ferry.CrossingDuration * 0.5f;
        for (float t = 0f; t < half; t += Step)
        {
            ferry.Tick(Step);
            biggest = Mathf.Max(biggest, StepOrca());
        }
        Assert.Less(biggest, MaxFrameMove);
        ferry.Cancel();
        Assert.IsFalse(LighthouseFerry.IsSailing);
        float after = 0f;
        for (int i = 0; i < 300; i++) after = Mathf.Max(after, StepOrca());
        Assert.Less(after, MaxFrameMove, "He glides back, never a 30 m teleport in one frame.");
        Assert.Less(Flat(orca.Anchor - player.transform.position), 4f);
    }

    // Drives ferry and Orca frame by frame while running(); returns the biggest single-frame move.
    private float Run(System.Func<bool> running, bool track, out bool escorted)
    {
        float biggest = 0f;
        escorted = false;
        for (int i = 0; i < 4000 && running(); i++)
        {
            ferry.Tick(Step);
            biggest = Mathf.Max(biggest, StepOrca());
            if (track && ferry.CurrentPhase == LighthouseFerry.Phase.Sailing && orca.IsEscorting) escorted = true;
        }
        return biggest;
    }

    // One Orca frame; how far he moved on screen (the drawn position, bob included).
    private float StepOrca()
    {
        Vector3 before = orca.transform.position;
        orca.Step(Step);
        return Vector3.Distance(before, orca.transform.position);
    }

    private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
}
