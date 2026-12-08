using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// The fog of the final game's third stage (LighthouseMouseTrap, MouseTrapDark), the mana of Ollie's
// broken orb: a misty deep-blue veil
// over every hex of the board that isn't lit, laid a little over the walls of light (Lift) so it
// dims whatever stands in a fogged hex (old walls, reefs, the grid's outlines, which still show
// faintly through it), and a soft pale light on the floor of every lit hex, brightest at its rim,
// so the light round him and round each beacon reads at a glance. Two meshes: each hex a flat fan
// of its own in each, the veil's vertex alpha its fog, the light's what is left.
//
// - SetLit: the lit hexes clear and the rest fog over, each fading over FadeTime.
// - Roll: the opening, the fog rolling out over the board from a hex: a hex fogs over as the roll
//   (0 to 1) passes its distance from there; lit hexes stay clear.
//
// Drawn over the board's other marks (DrawOrder), blended, unlit (a copy of the island's seam
// material, Orca/Mouse Trap Glow). Dispose throws it away.
public sealed class MouseTrapFog : IDisposable
{
    public const string RootName = "Mouse trap fog";
    public const float FadeTime = 0.2f;
    // How high over the board's lit height the veil lies: over the walls of light.
    public const float Lift = MouseTrapWalls.WallHeight + 2f;
    // How dark a fogged hex is (its alpha), and its colour: a deep night blue, dark enough that the
    // pale walls of light, the warm beam and the shard's bright blue glimmers all read over it.
    public const float Thickness = 0.8f;
    public static readonly Color FogColour = new Color(0.04f, 0.09f, 0.22f, Thickness);
    // The lit hexes' floor light: added, a pale icy blue, a little over the ground; how strong at the
    // middle and at the rim.
    public static readonly Color LightColour = new Color(0.72f, 0.88f, 1f) * 0.9f;
    private const float LightLift = 0.35f;
    private const float LightMiddle = 0.06f;
    private const float LightRim = 0.32f;
    // After the board's own transparent marks (walls, outlines, marks), before what stands over the fog.
    public const int DrawOrder = (int)RenderQueue.Transparent + 50;
    // How many steps of distance the rolling edge takes to fog a hex fully.
    private const float RollWidth = 1.5f;

    private readonly IHexField field;
    private readonly Hex[] hexes;
    private readonly Dictionary<Hex, int> index = new Dictionary<Hex, int>();
    private readonly float[] amount;
    private readonly float[] target;
    private readonly Color[] colours;
    private readonly Transform root;
    private readonly Mesh mesh;
    private readonly Material material;
    private readonly MeshRenderer drawn;
    private readonly Mesh lightMesh;
    private readonly Material lightMaterial;
    private readonly Color[] lightColours;
    private bool dirty;

    public Transform Root => root;
    public Material Material => material;
    public int Count => hexes.Length;

    // glowTemplate: the island's seam material (null: nothing is drawn, the fog still counts).
    public MouseTrapFog(Scene scene, IHexField field, IEnumerable<Hex> cells, Material glowTemplate)
    {
        this.field = field;
        var list = new List<Hex>(cells);
        list.Sort((a, b) => a.Q != b.Q ? a.Q.CompareTo(b.Q) : a.R.CompareTo(b.R));
        hexes = list.ToArray();
        for (int i = 0; i < hexes.Length; i++) index[hexes[i]] = i;
        amount = new float[hexes.Length];
        target = new float[hexes.Length];
        colours = new Color[hexes.Length * 7];
        lightColours = new Color[hexes.Length * 7];
        root = new GameObject(RootName).transform;
        if (scene.IsValid() && scene.isLoaded) SceneManager.MoveGameObjectToScene(root.gameObject, scene);
        if (glowTemplate == null) return;
        mesh = BuildMesh(Lift, colours);
        material = new Material(glowTemplate) { name = "Mouse trap fog", renderQueue = DrawOrder };
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetColor("_Color", FogColour);
        drawn = Draw("Fog", mesh, material);
        lightMesh = BuildMesh(LightLift, lightColours);
        lightMaterial = new Material(glowTemplate) { name = "Mouse trap lit hexes" };
        lightMaterial.SetFloat("_SrcBlend", (float)BlendMode.One);
        lightMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
        lightMaterial.SetColor("_Color", LightColour);
        Draw("Lit hexes", lightMesh, lightMaterial);
        Apply();
    }

    // How fogged a hex is now (0 clear to 1 fogged); 0 off the board.
    public float Amount(Hex hex) => index.TryGetValue(hex, out int i) ? amount[i] : 0f;
    public float Target(Hex hex) => index.TryGetValue(hex, out int i) ? target[i] : 0f;
    public bool IsFogged(Hex hex) => Amount(hex) >= 0.5f;

    // The lit hexes clear, every other one fogs over (at once with snap, else over FadeTime).
    public void SetLit(ICollection<Hex> lit, bool snap = false)
    {
        for (int i = 0; i < hexes.Length; i++)
        {
            target[i] = lit != null && lit.Contains(hexes[i]) ? 0f : 1f;
            if (snap) amount[i] = target[i];
        }
        dirty = true;
        Apply();
    }

    // The fog rolling out from a hex: progress 0 has nothing fogged, 1 every unlit hex.
    public void Roll(Hex from, ICollection<Hex> lit, float progress)
    {
        int furthest = 0;
        foreach (Hex hex in hexes) furthest = Mathf.Max(furthest, Hex.Distance(hex, from));
        float edge = Mathf.Clamp01(progress) * (furthest + RollWidth);
        for (int i = 0; i < hexes.Length; i++)
        {
            bool clear = lit != null && lit.Contains(hexes[i]);
            target[i] = clear ? 0f : 1f;
            amount[i] = clear ? 0f : Mathf.Clamp01((edge - Hex.Distance(hexes[i], from)) / RollWidth);
        }
        dirty = true;
        Apply();
    }

    public void Tick(float deltaTime)
    {
        float step = Mathf.Max(0f, deltaTime) / FadeTime;
        for (int i = 0; i < hexes.Length; i++)
        {
            if (amount[i] == target[i]) continue;
            amount[i] = Mathf.MoveTowards(amount[i], target[i], step);
            dirty = true;
        }
        Apply();
    }

    public void SetVisible(bool visible)
    {
        if (root != null) root.gameObject.SetActive(visible);
    }

    private MeshRenderer Draw(string name, Mesh shape, Material paint)
    {
        var owner = new GameObject(name);
        owner.transform.SetParent(root, false);
        owner.AddComponent<MeshFilter>().sharedMesh = shape;
        MeshRenderer renderer = owner.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = paint;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return renderer;
    }

    // Each hex a fan, lift over the lit height: its middle and its six corners.
    private Mesh BuildMesh(float lift, Color[] shades)
    {
        var positions = new Vector3[hexes.Length * 7];
        var triangles = new int[hexes.Length * 18];
        for (int i = 0; i < hexes.Length; i++)
        {
            Vector2 middle = field.Grid.Centre(hexes[i]);
            positions[i * 7] = At(middle, lift);
            for (int corner = 0; corner < 6; corner++) positions[i * 7 + 1 + corner] = At(field.Grid.Corner(hexes[i], corner), lift);
            for (int side = 0; side < 6; side++)
            {
                triangles[i * 18 + side * 3] = i * 7;
                triangles[i * 18 + side * 3 + 1] = i * 7 + 1 + (side + 1) % 6;
                triangles[i * 18 + side * 3 + 2] = i * 7 + 1 + side;
            }
        }
        var built = new Mesh { name = "Mouse trap fog", indexFormat = IndexFormat.UInt32 };
        built.vertices = positions;
        built.triangles = triangles;
        built.colors = shades;
        built.RecalculateBounds();
        return built;
    }

    private Vector3 At(Vector2 p, float lift) => new Vector3(p.x, field.LitHeight(p.x, p.y) + lift, p.y);

    private void Apply()
    {
        if (!dirty) return;
        dirty = false;
        if (mesh == null) return;
        for (int i = 0; i < hexes.Length; i++)
        {
            var colour = new Color(1f, 1f, 1f, amount[i]);
            for (int k = 0; k < 7; k++) colours[i * 7 + k] = colour;
            // The light shows only where there is fog to set it off.
            float clear = 1f - amount[i];
            lightColours[i * 7] = new Color(1f, 1f, 1f, clear * LightMiddle);
            for (int k = 1; k < 7; k++) lightColours[i * 7 + k] = new Color(1f, 1f, 1f, clear * LightRim);
        }
        mesh.colors = colours;
        bool foggy = Array.Exists(amount, a => a > 0f);
        if (drawn != null) drawn.enabled = foggy;
        if (lightMesh != null)
        {
            lightMesh.colors = lightColours;
        }
        if (lightMaterial != null) lightMaterial.SetColor("_Color", foggy ? LightColour : Color.clear);
    }

    private static void Release(Object owned)
    {
        if (owned == null) return;
        if (Application.isPlaying) Object.Destroy(owned);
        else Object.DestroyImmediate(owned);
    }

    public void Dispose()
    {
        Release(mesh);
        Release(material);
        Release(lightMesh);
        Release(lightMaterial);
        if (root != null) Release(root.gameObject);
    }
}
