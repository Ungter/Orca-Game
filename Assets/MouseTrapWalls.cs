using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// The lighthouse final game's marks on the hexes the villain can't cross (LighthouseMouseTrap):
//
// - Each struck hex raises a wall of light round its six edges (the potion hunt's light walls,
//   Orca/Clue Grid Light, in the spirits' pale blue) with its floor lit faintly inside. It shoots up
//   as the lightning lands, a little past its height, and settles at WallHeight: kept low (a
//   quarter of a hex across) so it never hides the board or the villain from the eagle's view.
// - The hexes the houses stand on glow yellow from the start, floor and bright rim (Orca/Mouse Trap
//   Glow, added light), their outlines faintly showing through the houses themselves, and a low
//   yellow wall of light runs round the outside of each house's hexes (HouseWallHeight), so it is
//   plain before the first strike which hexes are walls already.
//
// All of it is meshes laid over the island's ground in world space (MouseTrapIsland.LitHeight)
// under one object in the game's scene. Clear takes the struck walls down for a retry; Dispose
// throws everything away.
public sealed class MouseTrapWalls : IDisposable
{
    public const float WallHeight = 5f;
    public const float HouseWallHeight = 4f;
    public const float RiseTime = 0.4f;
    // How far past its height a new wall shoots before it settles, as a share of WallHeight.
    private const float Overshoot = 0.35f;
    // The walls and floors sit this far in from a hex's edge, so neighbours' don't overlap.
    private const float Inset = 0.95f;
    private const int EdgeSteps = 6;
    public static readonly Color SpiritLight = new Color(0.55f, 0.9f, 1f);
    public static readonly Color HouseLight = new Color(1f, 0.72f, 0.18f);
    // A floor's rings out from the middle (shares of the way to the edge, the last ones close
    // together for a crisp rim) and how bright each is, for the walls' floors and the houses'.
    private static readonly float[] Rings = { 0f, 0.25f, 0.5f, 0.72f, 0.88f, 0.94f, 1f };
    private static readonly float[] WallFloor = { 0.16f, 0.16f, 0.16f, 0.2f, 0.32f, 0.55f, 0.75f };
    private static readonly float[] HouseFloor = { 0.3f, 0.3f, 0.3f, 0.34f, 0.5f, 0.9f, 1f };
    // Just the rim, drawn through the house standing on the hex.
    private static readonly float[] HouseOutline = { 0f, 0f, 0f, 0f, 0f, 0.6f, 0.85f };

    private sealed class Wall
    {
        public Hex Hex;
        public GameObject Owner;
        public Mesh Sides;
        public Mesh Floor;
        public Color[] FloorColours;
        public Vector3[] Feet;
        public float Age;
        // While lowering: the height it started from, and how far down it has come (seconds).
        public float StartHeight;
        public float LowerAge;
    }

    private readonly IHexField field;
    private readonly List<Wall> lowering = new List<Wall>();
    private readonly Dictionary<Material, Color> baseColours = new Dictionary<Material, Color>();
    private readonly Transform root;
    private readonly Material wallMaterial;
    private readonly Material wallFloorMaterial;
    private readonly Material houseMaterial;
    private readonly Material houseWallMaterial;
    private readonly Material houseOutlineMaterial;
    private readonly Dictionary<Hex, Wall> walls = new Dictionary<Hex, Wall>();
    private readonly List<Mesh> houseMeshes = new List<Mesh>();
    private readonly HashSet<Hex> houses = new HashSet<Hex>();

    public int Count => walls.Count;
    public IReadOnlyCollection<Hex> Houses => houses;
    public Transform Root => root;
    public Material WallMaterial => wallMaterial;
    public Material HouseMaterial => houseMaterial;

    // glowTemplate: the island's seam material (Orca/Mouse Trap Glow), copied for the floors.
    public MouseTrapWalls(Scene scene, IHexField field, IEnumerable<Hex> houseHexes, Material glowTemplate)
    {
        this.field = field;
        root = new GameObject("Mouse trap walls").transform;
        if (scene.IsValid() && scene.isLoaded) SceneManager.MoveGameObjectToScene(root.gameObject, scene);
        Shader light = Resources.Load<Shader>("ClueMap/ClueGridLight");
        if (light != null)
        {
            wallMaterial = new Material(light) { name = "Light walls" };
            wallMaterial.SetColor("_Color", SpiritLight * 1.6f);
            wallMaterial.SetFloat("_Intensity", 2f);
            wallMaterial.SetFloat("_FadePower", 1.3f);
            wallMaterial.SetFloat("_UseCells", 0f);
            wallMaterial.SetFloat("_Fade", 1f);
            houseWallMaterial = new Material(wallMaterial) { name = "House walls" };
            houseWallMaterial.SetColor("_Color", HouseLight * 1.8f);
            houseWallMaterial.SetFloat("_Intensity", 2f);
            baseColours[wallMaterial] = SpiritLight * 1.6f;
            baseColours[houseWallMaterial] = HouseLight * 1.8f;
        }
        if (glowTemplate != null)
        {
            wallFloorMaterial = Added(glowTemplate, "Light wall floors", SpiritLight * 1.2f);
            houseMaterial = Added(glowTemplate, "House hexes", HouseLight * 1.6f);
            houseOutlineMaterial = Added(glowTemplate, "House hex outlines", HouseLight * 0.5f);
            houseOutlineMaterial.SetFloat("_ZTest", (float)CompareFunction.Always);
            baseColours[wallFloorMaterial] = SpiritLight * 1.2f;
            baseColours[houseMaterial] = HouseLight * 1.6f;
            baseColours[houseOutlineMaterial] = HouseLight * 0.5f;
        }
        if (houseHexes == null) return;
        foreach (Hex hex in houseHexes) houses.Add(hex);
        foreach (Hex hex in houses)
        {
            if (houseMaterial != null)
            {
                Mesh floor = Floor(hex, HouseFloor, "House hex " + hex);
                houseMeshes.Add(floor);
                Draw("House hex " + hex, root, floor, houseMaterial);
                Mesh outline = Floor(hex, HouseOutline, "House hex outline " + hex);
                houseMeshes.Add(outline);
                Draw("House hex outline " + hex, root, outline, houseOutlineMaterial);
            }
            if (houseWallMaterial == null) continue;
            // Only the edges facing hexes that aren't the house's: a wall round the outside of it.
            for (int side = 0; side < 6; side++)
            {
                if (houses.Contains(hex.Neighbour(side))) continue;
                var feet = new List<Vector3>();
                Vector2 a = Inward(hex, side), b = Inward(hex, side + 1);
                for (int step = 0; step <= EdgeSteps; step++) feet.Add(Ground(Vector2.Lerp(a, b, step / (float)EdgeSteps), -0.15f));
                Mesh edge = Posts(feet, HouseWallHeight, "House wall " + hex + " " + side);
                houseMeshes.Add(edge);
                Draw("House wall " + hex + " " + side, root, edge, houseWallMaterial);
                HouseEdges++;
            }
        }
    }

    // Edges of the houses' hexes walled in yellow (those facing hexes that aren't the house's).
    public int HouseEdges { get; private set; }

    private static Material Added(Material template, string name, Color colour)
    {
        var material = new Material(template) { name = name };
        material.SetFloat("_SrcBlend", (float)BlendMode.One);
        material.SetFloat("_DstBlend", (float)BlendMode.One);
        material.SetColor("_Color", colour);
        return material;
    }

    // Scales every material this class owns (walls, floors, houses) from its base colour, to fade
    // the lot out (0) and back in (1).
    public void SetAlpha(float alpha)
    {
        alpha = Mathf.Clamp01(alpha);
        foreach (KeyValuePair<Material, Color> pair in baseColours)
            if (pair.Key != null) pair.Key.SetColor("_Color", pair.Value * alpha);
    }

    public bool Has(Hex hex) => walls.ContainsKey(hex);
    public bool IsLowering(Hex hex) => lowering.Exists(wall => wall.Hex == hex);

    // Takes the hex's standing wall down: it sinks back to the ground over RiseTime, its floor fading,
    // and is then released. The hex is no longer Has from now on.
    public void Lower(Hex hex)
    {
        if (!walls.TryGetValue(hex, out Wall wall)) return;
        walls.Remove(hex);
        wall.StartHeight = HeightAt(wall.Age);
        wall.LowerAge = 0f;
        lowering.Add(wall);
    }
    public bool IsRising(Hex hex) => walls.TryGetValue(hex, out Wall wall) && wall.Age < RiseTime;

    // How tall the hex's wall stands now (0 without one).
    public float Height(Hex hex) => walls.TryGetValue(hex, out Wall wall) ? HeightAt(wall.Age) : 0f;

    // Shoots up from the ground past WallHeight and settles back onto it.
    public static float HeightAt(float age)
    {
        float t = Mathf.Clamp01(age / RiseTime);
        return WallHeight * (1f - Mathf.Pow(1f - t, 3f) + Overshoot * Mathf.Sin(t * Mathf.PI));
    }

    // A new wall of light on the hex (once).
    public void Raise(Hex hex)
    {
        if (walls.ContainsKey(hex)) return;
        var wall = new Wall { Hex = hex, Owner = new GameObject("Light wall " + hex) };
        wall.Owner.transform.SetParent(root, false);
        var feet = new List<Vector3>();
        for (int side = 0; side < 6; side++)
        {
            Vector2 a = Inward(hex, side), b = Inward(hex, side + 1);
            for (int step = 0; step < EdgeSteps; step++) feet.Add(Ground(Vector2.Lerp(a, b, step / (float)EdgeSteps), -0.15f));
        }
        feet.Add(feet[0]);
        wall.Feet = feet.ToArray();
        wall.Sides = Posts(wall.Feet, 0f, "Light wall " + hex);
        if (wallMaterial != null) Draw("Wall", wall.Owner.transform, wall.Sides, wallMaterial);
        if (wallFloorMaterial != null)
        {
            wall.Floor = Floor(hex, WallFloor, "Light wall floor " + hex);
            wall.FloorColours = wall.Floor.colors;
            Draw("Floor", wall.Owner.transform, wall.Floor, wallFloorMaterial);
        }
        walls[hex] = wall;
    }

    // Every struck wall down (a retry); the houses' glow stays.
    public void Clear()
    {
        foreach (Wall wall in walls.Values) Release(wall);
        walls.Clear();
        foreach (Wall wall in lowering) Release(wall);
        lowering.Clear();
    }

    public void Tick(float deltaTime)
    {
        deltaTime = Mathf.Max(0f, deltaTime);
        for (int i = lowering.Count - 1; i >= 0; i--)
        {
            Wall wall = lowering[i];
            wall.LowerAge += deltaTime;
            float t = Mathf.Clamp01(wall.LowerAge / RiseTime);
            if (t >= 1f)
            {
                Release(wall);
                lowering.RemoveAt(i);
                continue;
            }
            float ease = t * t * (3f - 2f * t);
            SetHeight(wall.Sides, wall.Feet, wall.StartHeight * (1f - ease));
            if (wall.Floor == null) continue;
            var faded = new Color[wall.FloorColours.Length];
            for (int c = 0; c < faded.Length; c++)
            {
                faded[c] = wall.FloorColours[c];
                faded[c].a *= 1f - ease;
            }
            wall.Floor.colors = faded;
        }
        foreach (Wall wall in walls.Values)
        {
            if (wall.Age >= RiseTime) continue;
            wall.Age = Mathf.Min(RiseTime, wall.Age + deltaTime);
            SetHeight(wall.Sides, wall.Feet, HeightAt(wall.Age));
        }
    }

    // A hex's corner, pulled a little in towards its middle.
    private Vector2 Inward(Hex hex, int corner)
    {
        Vector2 middle = field.Grid.Centre(hex);
        return middle + (field.Grid.Corner(hex, corner % 6) - middle) * Inset;
    }

    private Vector3 Ground(Vector2 p, float lift) => new Vector3(p.x, field.LitHeight(p.x, p.y) + lift, p.y);

    // A strip of wall through the feet, each post height tall: UV y 0 at the foot and 1 at the top
    // for the light-wall shader, UV x 0.5 so it runs on unbroken.
    private static Mesh Posts(IReadOnlyList<Vector3> feet, float height, string name)
    {
        var vertices = new List<Vector3>(feet.Count * 2);
        var uvs = new List<Vector2>(feet.Count * 2);
        var colours = new List<Color>(feet.Count * 2);
        var triangles = new List<int>((feet.Count - 1) * 6);
        for (int i = 0; i < feet.Count; i++)
        {
            vertices.Add(feet[i]);
            vertices.Add(feet[i] + Vector3.up * height);
            uvs.Add(new Vector2(0.5f, 0f));
            uvs.Add(new Vector2(0.5f, 1f));
            colours.Add(Color.white);
            colours.Add(Color.white);
            if (i == 0) continue;
            int a = (i - 1) * 2, b = i * 2;
            triangles.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colours);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void SetHeight(Mesh mesh, Vector3[] feet, float height)
    {
        if (mesh == null) return;
        var vertices = new Vector3[feet.Length * 2];
        for (int i = 0; i < feet.Length; i++)
        {
            vertices[i * 2] = feet[i];
            vertices[i * 2 + 1] = feet[i] + Vector3.up * height;
        }
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
    }

    // The hex's floor laid over its ground: each of its six triangles cut into rings (Rings), lit
    // as brightness says from the middle out to the rim.
    private Mesh Floor(Hex hex, float[] brightness, string name)
    {
        Vector2 middle = field.Grid.Centre(hex);
        int steps = Rings.Length - 1;
        var positions = new List<Vector3>();
        var colours = new List<Color>();
        var triangles = new List<int>();
        for (int side = 0; side < 6; side++)
        {
            Vector2 a = Inward(hex, side) - middle, b = Inward(hex, side + 1) - middle;
            int first = positions.Count;
            for (int ring = 0; ring <= steps; ring++)
                for (int along = 0; along <= ring; along++)
                {
                    Vector2 p = middle + (ring == 0 ? Vector2.zero : Vector2.Lerp(a, b, along / (float)ring) * Rings[ring]);
                    positions.Add(Ground(p, 0.3f));
                    colours.Add(new Color(1f, 1f, 1f, brightness[ring]));
                }
            for (int ring = 0; ring < steps; ring++)
            {
                int row = first + ring * (ring + 1) / 2, next = first + (ring + 1) * (ring + 2) / 2;
                for (int along = 0; along <= ring; along++)
                {
                    triangles.AddRange(new[] { row + along, next + along, next + along + 1 });
                    if (along < ring) triangles.AddRange(new[] { row + along, next + along + 1, row + along + 1 });
                }
            }
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(positions);
        mesh.SetColors(colours);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static GameObject Draw(string name, Transform parent, Mesh mesh, Material material)
    {
        var owner = new GameObject(name);
        owner.transform.SetParent(parent, false);
        owner.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer drawn = owner.AddComponent<MeshRenderer>();
        drawn.sharedMaterial = material;
        drawn.shadowCastingMode = ShadowCastingMode.Off;
        drawn.receiveShadows = false;
        drawn.lightProbeUsage = LightProbeUsage.Off;
        drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return owner;
    }

    private static void Release(Wall wall)
    {
        Release(wall.Sides);
        Release(wall.Floor);
        Release(wall.Owner);
    }

    private static void Release(Object owned)
    {
        if (owned == null) return;
        if (Application.isPlaying) Object.Destroy(owned);
        else Object.DestroyImmediate(owned);
    }

    public void Dispose()
    {
        Clear();
        foreach (Mesh mesh in houseMeshes) Release(mesh);
        houseMeshes.Clear();
        foreach (Object o in new Object[] { wallMaterial, wallFloorMaterial, houseMaterial, houseWallMaterial, houseOutlineMaterial }) Release(o);
        if (root != null) Release(root.gameObject);
    }
}
