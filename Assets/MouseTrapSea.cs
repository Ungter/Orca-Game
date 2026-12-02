using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// The sea the lighthouse's final game moves out onto for stage two (LighthouseMouseTrap). When the
// island is lost the villain takes to the sea in a boat and the eagle's view zooms out: the board
// becomes a band of bigger hexes (about twice the island's) all round the island, Rings hexes deep.
//
// - Seeds: the sea hexes with any dry land in them over the island. Cells are the seeds and every
//   hex within `rings` steps of one, so the board is the island's shape swollen by that much.
// - Walls: the cells that are land (the seeds, and any other land in the band, such as the
//   lighthouse's islet). Everything else is water, which he sails over.
// - Exits: the water cells with a neighbour off the board. Reaching one gets him out to the open
//   sea: the rim of the band.
// - Outlines: the hexes' edges drawn as soft ribbons of light flat on the waves, pale blue for the
//   edges between water cells and along the coast, a broader orange for the rim he runs for. They
//   ripple out from the coast as Reveal goes from 0 to 1.
//
// It reads the island for the ground (MouseTrapIsland.SurfaceHeight) and the scene's colliders for
// the rest (islet, docks, rocks); it never changes either. Dispose throws everything it made away.
public sealed class MouseTrapSea : IHexField, IDisposable
{
    public const string RootName = "Mouse trap sea";
    public const string OutlinesName = "Sea hex outlines";
    // Width of the ribbon along an ordinary edge and along the rim, in metres.
    public const float LineWidth = 1.2f;
    public const float RimWidth = 2.6f;
    // How far past the sea level the ground must stand to count as land, in metres.
    private const float LandHeight = 0.3f;
    // Where the land test's ray starts above the sea.
    private const float CastHeight = 400f;
    // How many steps of depth an edge takes to fade fully in once the ripple reaches it.
    private const float RippleWidth = 1.5f;
    private const float DefaultAmplitude = 0.8f;
    // How far above the highest wave marks and lines are laid.
    private const float WaterClearance = 0.2f;
    // A ribbon's end is lengthened by half its width times this (tan 30 degrees), so the ribbons
    // meeting at a hex corner join without a gap.
    private const float Mitre = 0.5774f;
    private static readonly Color LineLight = new Color(0.55f, 0.9f, 1f) * 0.8f;
    // Kept under 1 in green and blue, so added over the dark sea it stays red rather than washing white.
    private static readonly Color RimLight = new Color(1.3f, 0.22f, 0.1f);
    // Points across a hex, as shares of its radius (as MouseTrapIsland uses): the middle and three
    // hexagonal rings, for telling whether any of it is land.
    private static readonly Vector2[] Samples = BuildSamples();

    private struct Edge
    {
        public Vector2 A;
        public Vector2 B;
        public int Depth;
    }

    public HexGrid Grid { get; }
    public float SeaLevel { get; }
    public IReadOnlyCollection<Hex> Cells => cells;
    public IReadOnlyCollection<Hex> Walls => walls;
    public IReadOnlyCollection<Hex> Exits => exits;
    public Bounds BoardBounds { get; private set; }
    public Transform Root => root;
    // The object carrying the outlines (null without a line material).
    public Transform Outlines => outlines != null ? outlines.transform : null;
    // The deepest a cell lies from the seeds, in steps.
    public int MaxDepth { get; private set; }
    // Ribbons drawn in all (the rim's among them), and how many of those are the rim's.
    public int EdgeCount { get; private set; }
    public int RimEdgeCount { get; private set; }

    // The height marks and lines sit at: over the top of the waves.
    public float WaterTop =>
        SeaLevel + (OceanWaves.Active != null ? OceanWaves.Active.Amplitude : DefaultAmplitude) + WaterClearance;

    // 0..1: how far the outlines have rippled out from the coast. Hidden at 0.
    public float Reveal
    {
        get => reveal;
        set
        {
            float next = Mathf.Clamp01(value);
            if (next == reveal) return;
            reveal = next;
            ApplyReveal();
        }
    }

    private readonly MouseTrapIsland island;
    private readonly Scene scene;
    private readonly HashSet<Hex> cells = new HashSet<Hex>();
    private readonly HashSet<Hex> walls = new HashSet<Hex>();
    private readonly List<Hex> exits = new List<Hex>();
    private readonly List<Hex> water = new List<Hex>();
    private readonly Dictionary<Hex, int> depths = new Dictionary<Hex, int>();
    private readonly Dictionary<Hex, bool> landCache = new Dictionary<Hex, bool>();
    private readonly RaycastHit[] hits = new RaycastHit[128];
    private Transform root;
    private GameObject outlines;
    private MeshRenderer outlineRenderer;
    private Mesh outlineMesh;
    private Material lineMaterial;
    private Material rimMaterial;
    private int[] edgeDepths = new int[0];
    private Color[] colours = new Color[0];
    private float reveal;
    private bool disposed;

    private MouseTrapSea(Scene scene, MouseTrapIsland island, float hexRadius)
    {
        this.scene = scene;
        this.island = island;
        Grid = new HexGrid(island.Grid.Origin, hexRadius);
        SeaLevel = island.SeaLevel;
    }

    // Lays out the sea round the island: hexRadius is a sea hex's size (centre to corner), rings how
    // many hexes deep the band is, lineTemplate the glow material the outlines copy (null for no
    // outlines). Null without an island.
    public static MouseTrapSea Build(Scene scene, MouseTrapIsland island, float hexRadius, int rings, Material lineTemplate)
    {
        if (island == null) return null;
        var sea = new MouseTrapSea(scene, island, hexRadius);
        sea.root = new GameObject(RootName).transform;
        if (scene.IsValid() && scene.isLoaded) SceneManager.MoveGameObjectToScene(sea.root.gameObject, scene);
        sea.FindCells(Mathf.Max(0, rings));
        sea.FindBounds();
        sea.BuildOutlines(lineTemplate);
        return sea;
    }

    private static Vector2[] BuildSamples()
    {
        var samples = new List<Vector2> { Vector2.zero };
        foreach (var (scale, perEdge) in new[] { (0.33f, 1), (0.66f, 2), (0.95f, 3) })
            for (int corner = 0; corner < 6; corner++)
            {
                Vector2 a = Polar(60f * corner - 30f, scale), b = Polar(60f * corner + 30f, scale);
                for (int k = 0; k < perEdge; k++) samples.Add(Vector2.Lerp(a, b, k / (float)perEdge));
            }
        return samples.ToArray();
    }

    private static Vector2 Polar(float degrees, float length) =>
        new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * length;

    // ---- Board -----------------------------------------------------------------------------

    // Seeds are the land hexes over the island (a scan of the hexes covering its board, two sea
    // hexes further out each way); the cells spread from them ring by ring, which also gives each
    // its depth: the steps to the nearest seed, since the hex steps between two hexes all lie
    // inside the band.
    private void FindCells(int rings)
    {
        Bounds area = island.BoardBounds;
        float margin = Grid.Width * 2f;
        float pitch = 1.5f * Grid.Radius;
        int rMin = Mathf.FloorToInt((area.min.z - margin - Grid.Origin.y) / pitch) - 1;
        int rMax = Mathf.CeilToInt((area.max.z + margin - Grid.Origin.y) / pitch) + 1;
        var queue = new List<Hex>();
        for (int r = rMin; r <= rMax; r++)
        {
            int qMin = Mathf.FloorToInt((area.min.x - margin - Grid.Origin.x) / Grid.Width - r * 0.5f) - 1;
            int qMax = Mathf.CeilToInt((area.max.x + margin - Grid.Origin.x) / Grid.Width - r * 0.5f) + 1;
            for (int q = qMin; q <= qMax; q++)
            {
                var hex = new Hex(q, r);
                if (!IsLand(hex)) continue;
                depths[hex] = 0;
                queue.Add(hex);
            }
        }
        for (int i = 0; i < queue.Count; i++)
        {
            int depth = depths[queue[i]];
            if (depth >= rings) continue;
            for (int d = 0; d < 6; d++)
            {
                Hex next = queue[i].Neighbour(d);
                if (depths.ContainsKey(next)) continue;
                depths[next] = depth + 1;
                queue.Add(next);
            }
        }
        foreach (var pair in depths)
        {
            cells.Add(pair.Key);
            MaxDepth = Mathf.Max(MaxDepth, pair.Value);
        }
        foreach (Hex hex in cells)
        {
            if (IsLand(hex)) walls.Add(hex);
            else water.Add(hex);
        }
        foreach (Hex hex in water)
            for (int d = 0; d < 6; d++)
                if (!cells.Contains(hex.Neighbour(d)))
                {
                    exits.Add(hex);
                    break;
                }
    }

    // Whether any of the hex's sample points is land (worked out once per hex).
    private bool IsLand(Hex hex)
    {
        if (landCache.TryGetValue(hex, out bool known)) return known;
        Vector2 c = Grid.Centre(hex);
        bool land = false;
        foreach (Vector2 s in Samples)
        {
            Vector2 p = c + s * Grid.Radius;
            if (!IsLandAt(p.x, p.y)) continue;
            land = true;
            break;
        }
        landCache[hex] = land;
        return land;
    }

    // Land at a point: the island's ground there stands clear of the sea, or so does anything the
    // scene's colliders put there (the lighthouse's islet, docks, rocks). The island's own pieces
    // and the player don't count.
    private bool IsLandAt(float x, float z)
    {
        float limit = SeaLevel + LandHeight;
        if (island.SurfaceHeight(x, z) > limit) return true;
        if (!scene.IsValid()) return false;
        var origin = new Vector3(x, SeaLevel + CastHeight, z);
        int count = scene.GetPhysicsScene().Raycast(origin, Vector3.down, hits, CastHeight,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Transform islandRoot = island.Root;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].point.y <= limit) continue;
            Collider collider = hits[i].collider;
            if (collider == null) continue;
            if (islandRoot != null && collider.transform.IsChildOf(islandRoot)) continue;
            if (collider.GetComponentInParent<PlayerController>() != null) continue;
            return true;
        }
        return false;
    }

    private void FindBounds()
    {
        Bounds bounds = island.BoardBounds;
        foreach (Hex hex in cells)
            for (int corner = 0; corner < 6; corner++)
            {
                Vector2 p = Grid.Corner(hex, corner);
                bounds.Encapsulate(new Vector3(p.x, SeaLevel, p.y));
            }
        // A hair over, so points right on its faces still count as inside after rounding.
        bounds.Expand(0.05f);
        BoardBounds = bounds;
    }

    // Steps from the seeds over the cells: 0 on a seed, -1 off the board.
    public int Depth(Hex hex) => depths.TryGetValue(hex, out int depth) ? depth : -1;

    // A cell that isn't land.
    public bool IsWater(Hex hex) => cells.Contains(hex) && !walls.Contains(hex);

    // The water cell whose centre is nearest the point (the first by Q then R among equals).
    public Hex Nearest(Vector3 world)
    {
        Hex best = default;
        float bestDistance = float.PositiveInfinity;
        foreach (Hex hex in water)
        {
            float distance = (Grid.Centre(hex) - new Vector2(world.x, world.z)).sqrMagnitude;
            bool nearer = distance < bestDistance ||
                distance == bestDistance && (hex.Q < best.Q || hex.Q == best.Q && hex.R < best.R);
            if (!nearer) continue;
            best = hex;
            bestDistance = distance;
        }
        return best;
    }

    // ---- Heights ---------------------------------------------------------------------------

    // Where the villain's boat sits on a hex: the top of the waves over its middle (or the ground,
    // where a hex's middle is land).
    public Vector3 Surface(Hex hex)
    {
        Vector2 c = Grid.Centre(hex);
        return new Vector3(c.x, LitHeight(c.x, c.y), c.y);
    }

    public Vector3 Top(Hex hex) => Surface(hex);

    // The height light lands at at a point: the island's ground, or the top of the waves.
    public float LitHeight(float x, float z) => Mathf.Max(WaterTop, island.SurfaceHeight(x, z));

    // ---- Outlines --------------------------------------------------------------------------

    // Every edge between two water cells (once), between a water cell and a wall (the coast), and
    // every edge of an exit facing off the board (the rim), as flat ribbons on the waves in two
    // submeshes: the lines, then the rim.
    private void BuildOutlines(Material template)
    {
        if (template == null) return;
        var lines = new List<Edge>();
        var rim = new List<Edge>();
        foreach (Hex hex in water)
            for (int side = 0; side < 6; side++)
            {
                Hex next = hex.Neighbour(side);
                var edge = new Edge { A = Grid.Corner(hex, side), B = Grid.Corner(hex, side + 1), Depth = Depth(hex) };
                if (!cells.Contains(next)) rim.Add(edge);
                else if (walls.Contains(next))
                {
                    edge.Depth = Mathf.Min(edge.Depth, Depth(next));
                    lines.Add(edge);
                }
                else if (hex.Q < next.Q || hex.Q == next.Q && hex.R < next.R) lines.Add(edge);
            }
        EdgeCount = lines.Count + rim.Count;
        RimEdgeCount = rim.Count;

        float y = WaterTop;
        var vertices = new List<Vector3>(EdgeCount * 6);
        var lineTriangles = new List<int>(lines.Count * 12);
        var rimTriangles = new List<int>(rim.Count * 12);
        var depthList = new List<int>(EdgeCount);
        foreach (Edge edge in lines) Ribbon(edge, LineWidth, y, vertices, lineTriangles, depthList);
        foreach (Edge edge in rim) Ribbon(edge, RimWidth, y, vertices, rimTriangles, depthList);
        edgeDepths = depthList.ToArray();
        colours = new Color[vertices.Count];

        outlineMesh = new Mesh { name = OutlinesName, indexFormat = IndexFormat.UInt32 };
        outlineMesh.SetVertices(vertices);
        outlineMesh.subMeshCount = 2;
        outlineMesh.SetTriangles(lineTriangles, 0);
        outlineMesh.SetTriangles(rimTriangles, 1);
        outlineMesh.SetColors(colours);
        outlineMesh.RecalculateBounds();

        lineMaterial = Added(template, "Sea hex lines", LineLight);
        rimMaterial = Added(template, "Sea hex rim", RimLight);
        outlines = new GameObject(OutlinesName);
        outlines.transform.SetParent(root, false);
        outlines.AddComponent<MeshFilter>().sharedMesh = outlineMesh;
        outlineRenderer = outlines.AddComponent<MeshRenderer>();
        outlineRenderer.sharedMaterials = new[] { lineMaterial, rimMaterial };
        outlineRenderer.shadowCastingMode = ShadowCastingMode.Off;
        outlineRenderer.receiveShadows = false;
        outlineRenderer.lightProbeUsage = LightProbeUsage.Off;
        outlineRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        ApplyReveal();
    }

    // A ribbon along the edge: three vertices across at each end (the middle one the bright one),
    // six in all, with four triangles. The materials draw both faces.
    private static void Ribbon(Edge edge, float width, float y, List<Vector3> vertices, List<int> triangles, List<int> depths)
    {
        Vector2 along = (edge.B - edge.A).normalized;
        Vector2 across = new Vector2(-along.y, along.x) * (width * 0.5f);
        Vector2 a = edge.A - along * (width * 0.5f * Mitre), b = edge.B + along * (width * 0.5f * Mitre);
        int first = vertices.Count;
        foreach (Vector2 p in new[] { a - across, a, a + across, b - across, b, b + across })
            vertices.Add(new Vector3(p.x, y, p.y));
        triangles.AddRange(new[]
        {
            first, first + 1, first + 3, first + 1, first + 4, first + 3,
            first + 1, first + 2, first + 4, first + 2, first + 5, first + 4
        });
        depths.Add(edge.Depth);
    }

    // The ripple: an edge shows once Reveal has spread out as far as its depth from the coast, over
    // a short stretch of it. Colours are only rewritten here, when Reveal changes.
    private void ApplyReveal()
    {
        if (outlineMesh == null) return;
        outlineRenderer.enabled = reveal > 0f;
        if (reveal <= 0f) return;
        float spread = reveal * (MaxDepth + 2);
        for (int edge = 0; edge < edgeDepths.Length; edge++)
        {
            float shown = Mathf.Clamp01((spread - edgeDepths[edge]) / RippleWidth);
            for (int k = 0; k < 6; k++)
                colours[edge * 6 + k] = new Color(1f, 1f, 1f, k % 3 == 1 ? shown : 0f);
        }
        outlineMesh.SetColors(colours);
    }

    private static Material Added(Material template, string name, Color colour)
    {
        var material = new Material(template) { name = name };
        material.SetFloat("_SrcBlend", (float)BlendMode.One);
        material.SetFloat("_DstBlend", (float)BlendMode.One);
        material.SetColor("_Color", colour);
        return material;
    }

    private static void Release(Object owned)
    {
        if (owned == null) return;
        if (Application.isPlaying) Object.Destroy(owned);
        else Object.DestroyImmediate(owned);
    }

    // Throws away the outlines (mesh, materials) and the sea's object.
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Release(outlineMesh);
        Release(lineMaterial);
        Release(rimMaterial);
        if (root != null) Release(root.gameObject);
        outlines = null;
        outlineRenderer = null;
    }
}
