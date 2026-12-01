using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Orca's way about the island: straight walks over the survey (ClueMap.Line), the taut way
// round obstacles (SidewalkRoute.Steer) and leading the player round a building.
public class OrcaPathTests
{
    // Far from the open scene's own island so its colliders can't get in the way.
    private static readonly Vector3 O = new Vector3(4000f, 300f, 4000f);
    private readonly List<GameObject> created = new List<GameObject>();
    private Collider ground;
    private GameObject player;

    [SetUp]
    public void SetUp()
    {
        // A 120 x 60 m island (5 m cells, 0.625 m spots) with its top at O.y.
        ground = Box("Orca path ground", O + new Vector3(0f, -0.5f, 0f), new Vector3(120f, 1f, 60f));
        player = new GameObject("Orca path player");
        CapsuleCollider body = player.AddComponent<CapsuleCollider>();
        body.height = 1.8f;
        player.transform.position = O + new Vector3(-50f, 1f, -25f);
        created.Add(player);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject item in created) if (item != null) Object.DestroyImmediate(item);
        created.Clear();
    }

    [Test]
    public void AStraightWalkIsClearBesideABuildingButNotThroughIt()
    {
        Box("building9", O + new Vector3(0f, 3f, 0f), new Vector3(10f, 6f, 10f));
        ClueMap map = Survey();
        var crossed = new List<int>();
        Assert.IsTrue(map.Line(O + new Vector3(-20f, 0f, -20f), O + new Vector3(20f, 0f, -18f), crossed));
        Assert.Greater(crossed.Count, 60, "Every spot along the walk is listed.");
        for (int i = 1; i < crossed.Count; i++)
        {
            Vector2Int a = new Vector2Int(crossed[i - 1] % map.SamplesX, crossed[i - 1] / map.SamplesX);
            Vector2Int b = new Vector2Int(crossed[i] % map.SamplesX, crossed[i] / map.SamplesX);
            Assert.AreEqual(1, Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y), "Four-way steps only.");
        }
        Assert.IsFalse(map.Line(O + new Vector3(-20f, 0f, 0f), O + new Vector3(20f, 0f, 1f)));
        Assert.IsFalse(map.Line(O + new Vector3(-20f, 0f, -20f), O + new Vector3(500f, 0f, -20f)), "Off the survey.");
    }

    [Test]
    public void OnOpenGroundTheWayIsPulledTautIntoOneStraightRun()
    {
        ClueMap map = Survey();
        var route = new SidewalkRoute(map);
        Vector3 from = O + new Vector3(-30f, 0f, -15f);
        int goal = map.SampleAt(O + new Vector3(-10f, 0f, 5f));
        var field = new int[map.SampleCount];
        map.StepDistances(goal, field);
        var way = new List<int>();
        int aim = route.Steer(from, field, goal, 24, 0.4f, false, way);
        Assert.AreEqual(25, way.Count);
        Assert.AreEqual(way[way.Count - 1], aim, "Nothing in the way: he heads for the far end of the stretch, not the next spot.");
    }

    [Test]
    public void LeadingOrcaGoesRoundABuildingInSmoothLinesWithoutEnteringIt()
    {
        // A long block across the middle with room to walk round either end.
        Box("building9", O + new Vector3(0f, 3f, 0f), new Vector3(6f, 6f, 40f));
        ClueMap map = Survey();
        Vector3 start = O + new Vector3(-20f, 0f, 0f), goal = O + new Vector3(20f, 0f, 0f);
        player.transform.position = start + Vector3.left * 2f + Vector3.up;
        OrcaSpirit orca = OrcaSpirit.Create(player.scene, start, player.transform);
        created.Add(orca.gameObject);
        orca.Map = map;
        orca.Lead(goal);
        float walked = 0f;
        Vector3 last = orca.Anchor;
        for (int i = 0; i < 2000 && !orca.HasArrived; i++)
        {
            orca.StepLead(0.05f);
            Vector3 at = orca.Anchor;
            walked += new Vector2(at.x - last.x, at.z - last.z).magnitude;
            last = at;
            int s = map.SampleAt(at);
            Assert.GreaterOrEqual(s, 0);
            Assert.IsTrue(map.Walkable[s], "He keeps to walkable ground, step " + i + " at " + (at - O));
            Assert.IsFalse(Mathf.Abs(at.x - O.x) < 3.2f && Mathf.Abs(at.z - O.z) < 20.2f, "Never inside the building.");
            // The player keeps up, a couple of metres behind.
            Vector3 back = new Vector3(at.x - orca.Goal.x, 0f, at.z - orca.Goal.z).normalized;
            player.transform.position = at + back * 2f + Vector3.up;
        }
        Assert.IsTrue(orca.HasArrived);
        // Round the end of the block the taut way is about 2 x 26 m + 6 m; a four-way staircase is 80 m.
        Assert.Less(walked, 68f, "He takes the short way round, not a staircase.");
    }

    [Test]
    public void LeadingIsFasterThanThePlayersWalk()
    {
        Assert.Greater(OrcaSpirit.LeadPace, 1.25f);
        Assert.Greater(OrcaSpirit.CatchUpPace, OrcaSpirit.LeadPace);
    }

    private ClueMap Survey()
    {
        Physics.SyncTransforms();
        var map = new ClueMap(ground, null, player.GetComponentsInChildren<Collider>());
        Assert.IsTrue(map.Advance(int.MaxValue));
        return map;
    }

    private Collider Box(string name, Vector3 centre, Vector3 size)
    {
        var box = new GameObject(name);
        box.transform.position = centre;
        BoxCollider collider = box.AddComponent<BoxCollider>();
        collider.size = size;
        created.Add(box);
        Physics.SyncTransforms();
        return collider;
    }
}
