using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// The visible marks of the four guardian spirits' powers on one stage's field (LighthouseMouseTrap
// makes one of these for the island and one for the sea):
//
// - The iguana's potion: green puddles and slicks on hexes (SetSticky), and the potion itself,
//   thrown in an arc to its hex where it splashes in a ring (Throw).
// - The orca's patrol: teal floors with a dark fin circling each hex's middle (SetGuarded), and the
//   breach, a dark orca leaping out of the water in a ring of foam (Breach).
// - The panther's reef: a rough dark rock rising out of the water on a hex, a blue glowing rim
//   round its foot (AddReef).
// - The antelope's foresight: a pulsing gold floor on the hex to strike and a gold arrow along
//   the villain's next step (ShowForesight).
// - A faint tinted preview of what the chosen power would cover at the aim (SetPreview).
//
// Everything is laid over the field in world space (IHexField.LitHeight) under one object in the
// game's scene, large and bright enough to read from the eagle's view several hundred metres up.
// The floors are added light copied from the island's seam material (Orca/Mouse Trap Glow); without
// that material they are skipped and the rest still works. The game ticks it with its own frame
// time (Time.timeScale and Time.time are never used). Clear throws everything away (a retry) and
// so does Dispose, with the materials and meshes.
public sealed class MouseTrapMarks : IDisposable
{
    public static readonly Color PantherBlue = new Color(0.45f, 0.5f, 1f);
    public static readonly Color IguanaGreen = new Color(0.45f, 1f, 0.35f);
    public static readonly Color OrcaTeal = new Color(0.3f, 0.95f, 0.9f);
    public static readonly Color AntelopeGold = new Color(1f, 0.8f, 0.3f);

    public const float FadeInTime = 0.4f;
    public const float ReefRiseTime = 0.5f;
    // How far above the hex's lit height a reef stands, and how far under the water it starts.
    public const float ReefHeight = 4f;
    private const float ReefDepth = 8f;
    public const float SplashTime = 0.6f;
    public const float BreachTime = 1f;
    private const float FoamTime = 1.2f;
    // A fin circles its hex once in this long, this far out from the middle (as a share of the hex's width).
    public const float FinLap = 3f;
    private const float FinReach = 0.45f;
    private const float FloorLift = 0.3f;
    private const int Segments = 20;
    // A floor's rings out from the middle (shares of the way to the edge) as in MouseTrapWalls, and how
    // bright each is for the different kinds of floor.
    private static readonly float[] Rings = { 0f, 0.25f, 0.5f, 0.72f, 0.88f, 0.94f, 1f };
    private static readonly float[] Puddle = { 0.3f, 0.3f, 0.3f, 0.34f, 0.5f, 0.9f, 1f };
    private static readonly float[] Strong = { 0.5f, 0.5f, 0.5f, 0.55f, 0.7f, 1f, 1f };
    private static readonly float[] Faint = { 0.1f, 0.1f, 0.1f, 0.14f, 0.25f, 0.5f, 0.6f };
    private static readonly float[] Rim = { 0.1f, 0.1f, 0.1f, 0.15f, 0.4f, 0.9f, 1f };
    private static readonly Color RockColour = new Color(0.24f, 0.22f, 0.21f);

    // One laid floor (or flat shape): its object, its mesh when it owns one, and how it is lit.
    private sealed class Mark
    {
        public GameObject Owner;
        public Mesh Mesh;
        public MeshRenderer Renderer;
        public readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
        public Color Colour;
        public float Intensity = 1.5f;
        public float Age;
        public float Phase;
    }

    private sealed class Fin
    {
        public GameObject Owner;
        public Mesh Mesh;
        public float Phase;
    }

    private sealed class Reef
    {
        public GameObject Owner;
        public Mesh Mesh;
        public Mark Rim;
        public float Age, Bottom, EndTop, Top;
    }

    private sealed class Flight
    {
        public Mark Blob;
        public Vector3 From, To;
        public Hex Hex;
        public float Time, Age;
    }

    // A ring on the ground expanding and fading: the potion's splash and the breach's foam.
    private sealed class Ring
    {
        public Mark Mark;
        public Vector3 Centre;
        public float Life, Age, FromRadius, ToRadius;
    }

    private sealed class Jump
    {
        public GameObject Owner;
        public Mesh Mesh;
        public Vector3 Centre, Direction;
        public float Age;
    }

    private readonly IHexField field;
    private readonly Camera view;
    private readonly Transform root;
    private readonly Material glow;
    private readonly Material rock;
    private readonly Material dark;
    private readonly Dictionary<Hex, Mark> sticky = new Dictionary<Hex, Mark>();
    private readonly Dictionary<Hex, Mark> guarded = new Dictionary<Hex, Mark>();
    private readonly Dictionary<Hex, Mark> preview = new Dictionary<Hex, Mark>();
    private readonly Dictionary<Hex, Fin> fins = new Dictionary<Hex, Fin>();
    private readonly Dictionary<Hex, Reef> reefs = new Dictionary<Hex, Reef>();
    private readonly List<Flight> flights = new List<Flight>();
    private readonly List<Ring> rings = new List<Ring>();
    private readonly List<Jump> breaches = new List<Jump>();
    private Mark foresightStrike, foresightArrow;
    private Mesh blobMesh, ringMesh;
    private float clock;

    public Transform Root => root;
    public int StickyCount => sticky.Count;
    public int GuardedCount => guarded.Count;
    public int ReefCount => reefs.Count;
    public int PreviewCount => preview.Count;
    public bool ForesightShowing => foresightStrike != null || foresightArrow != null;
    // Potions in the air, and the splashes and foam rings still spreading; breaching orcas.
    public int InFlight => flights.Count;
    public int Splashing => rings.Count;
    public int Breaching => breaches.Count;

    // glowTemplate: the island's seam material (Orca/Mouse Trap Glow); null skips the floors.
    public MouseTrapMarks(Scene scene, IHexField field, Camera view, Material glowTemplate)
    {
        this.field = field;
        this.view = view;
        root = new GameObject("Mouse trap marks").transform;
        if (scene.IsValid() && scene.isLoaded) SceneManager.MoveGameObjectToScene(root.gameObject, scene);
        if (glowTemplate != null)
        {
            glow = new Material(glowTemplate) { name = "Spirit marks" };
            glow.SetFloat("_SrcBlend", (float)BlendMode.One);
            glow.SetFloat("_DstBlend", (float)BlendMode.One);
        }
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit != null)
        {
            rock = new Material(lit) { name = "Reef rock" };
            rock.SetColor("_BaseColor", RockColour);
            rock.color = RockColour;
            rock.SetFloat("_Smoothness", 0.1f);
        }
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlit == null) unlit = Shader.Find("Unlit/Color");
        if (unlit != null)
        {
            dark = new Material(unlit) { name = "Orca black" };
            dark.SetColor("_BaseColor", Color.black);
            dark.color = Color.black;
        }
    }

    // ---- The potion ----------------------------------------------------------------------------

    // The hexes with puddles and slicks (green floors); new ones fade in, removed ones vanish.
    public void SetSticky(IEnumerable<Hex> hexes) => Replace(sticky, hexes, "Sticky floor ", Puddle, IguanaGreen, 1.5f, true);

    // Throws the potion from a point to the hex's top over time seconds, then it splashes.
    public float Throw(Vector3 from, Hex to, float time)
    {
        var flight = new Flight { From = from, To = field.Top(to), Hex = to, Time = Mathf.Max(0.01f, time) };
        flight.Blob = glow == null ? new Mark() : Lay("Potion", Blob(), false, IguanaGreen, 2.2f);
        flights.Add(flight);
        Fly(flight);
        return time;
    }

    private void Fly(Flight flight)
    {
        float t = Mathf.Clamp01(flight.Age / flight.Time);
        Vector3 flat = flight.To - flight.From;
        flat.y = 0f;
        float arc = 3f + flat.magnitude * 0.2f;
        Vector3 at = Vector3.Lerp(flight.From, flight.To, t) + Vector3.up * (arc * 4f * t * (1f - t));
        if (flight.Blob.Owner == null) return;
        flight.Blob.Owner.transform.SetPositionAndRotation(at, view != null ? view.transform.rotation : Quaternion.identity);
    }

    // ---- The orca -----------------------------------------------------------------------------

    // The hexes the orca patrols (teal floors, a fin circling each); the set is replaced.
    public void SetGuarded(IEnumerable<Hex> hexes)
    {
        Replace(guarded, hexes, "Guarded floor ", Puddle, OrcaTeal, 1.5f, true);
        var gone = new List<Hex>();
        foreach (Hex hex in fins.Keys) if (!guarded.ContainsKey(hex)) gone.Add(hex);
        foreach (Hex hex in gone)
        {
            Release(fins[hex].Owner);
            Release(fins[hex].Mesh);
            fins.Remove(hex);
        }
        foreach (Hex hex in guarded.Keys)
        {
            if (fins.ContainsKey(hex)) continue;
            float size = field.Grid.Radius;
            var mesh = new Mesh { name = "Orca fin " + hex };
            mesh.SetVertices(new[] { new Vector3(-size * 0.18f, 0f, 0f), new Vector3(size * 0.18f, 0f, 0f), new Vector3(-size * 0.1f, size * 0.5f, 0f) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 1 }, 0);
            mesh.RecalculateBounds();
            var fin = new Fin { Owner = Make("Orca fin " + hex, mesh, dark, false), Mesh = mesh, Phase = PhaseOf(hex) };
            fins[hex] = fin;
            PlaceFin(hex, fin);
        }
    }

    // The fin of a guarded hex (null without one).
    public Transform FinOf(Hex hex) => fins.TryGetValue(hex, out Fin fin) && fin.Owner != null ? fin.Owner.transform : null;

    // Round and round the hex's middle, bobbing a little, pointing the way it swims.
    private void PlaceFin(Hex hex, Fin fin)
    {
        if (fin.Owner == null) return;
        Vector2 middle = field.Grid.Centre(hex);
        float angle = fin.Phase + clock * Mathf.PI * 2f / FinLap;
        float x = middle.x + Mathf.Cos(angle) * FinReach * field.Grid.Width, z = middle.y + Mathf.Sin(angle) * FinReach * field.Grid.Width;
        float y = field.LitHeight(x, z) + FloorLift + 0.25f * Mathf.Sin(clock * 3f + fin.Phase);
        Vector3 along = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        fin.Owner.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), Vector3.up));
    }

    // An orca leaps out of the water at the hex and dives back, foam spreading round it.
    public void Breach(Hex at)
    {
        float size = field.Grid.Radius, angle = PhaseOf(at);
        Vector2 middle = field.Grid.Centre(at);
        var breach = new Jump
        {
            Centre = new Vector3(middle.x, field.LitHeight(middle.x, middle.y), middle.y),
            Direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle))
        };
        breach.Mesh = OrcaBody(size * 1.2f, size * 0.2f);
        breach.Owner = Make("Orca breach", breach.Mesh, dark, false);
        breaches.Add(breach);
        Leap(breach);
        AddRing(new Ring
        {
            Mark = glow == null ? new Mark() : Lay("Breach foam", RingMesh(), false, Color.white, 1.4f),
            Centre = breach.Centre, Life = FoamTime, FromRadius = size * 0.4f, ToRadius = size * 1.5f
        });
    }

    private void AddRing(Ring ring)
    {
        rings.Add(ring);
        PlaceRing(ring);
    }

    // The ring laid on the ground at its age: grown (fast at first) and faded.
    private void PlaceRing(Ring ring)
    {
        if (ring.Mark.Owner == null) return;
        float t = Mathf.Clamp01(ring.Age / ring.Life);
        float radius = Mathf.Lerp(ring.FromRadius, ring.ToRadius, 1f - (1f - t) * (1f - t));
        Transform ground = ring.Mark.Owner.transform;
        ground.position = new Vector3(ring.Centre.x, field.LitHeight(ring.Centre.x, ring.Centre.z) + FloorLift + 0.1f, ring.Centre.z);
        ground.localScale = new Vector3(radius, 1f, radius);
        Paint(ring.Mark, 1f - t);
    }

    // On the jump's arc: up out of the sea and down again, its nose along the way it is going.
    private void Leap(Jump breach)
    {
        float size = field.Grid.Radius, t = Mathf.Clamp01(breach.Age / BreachTime), height = size * 1.9f;
        Vector3 at = breach.Centre + breach.Direction * ((t - 0.5f) * size)
            + Vector3.up * (height * 4f * t * (1f - t) - size * 0.65f);
        Vector3 way = breach.Direction * size + Vector3.up * (4f * height * (1f - 2f * t));
        breach.Owner.transform.SetPositionAndRotation(at, Quaternion.LookRotation(way, Vector3.up));
    }

    // ---- The reef -----------------------------------------------------------------------------

    // A rough rock rising out of the water on the hex (once), with a blue glowing rim round its foot.
    public void AddReef(Hex hex)
    {
        if (reefs.ContainsKey(hex)) return;
        Vector2 middle = field.Grid.Centre(hex);
        float ground = field.LitHeight(middle.x, middle.y);
        var reef = new Reef { Bottom = Mathf.Min(field.SeaLevel, ground) - ReefDepth, EndTop = ground + ReefHeight };
        reef.Mesh = RockMesh(hex);
        reef.Owner = Make("Reef " + hex, reef.Mesh, rock, true);
        reef.Owner.transform.position = new Vector3(middle.x, reef.Bottom, middle.y);
        reef.Rim = LayFloor("Reef rim " + hex, hex, Rim, PantherBlue, 1.6f);
        reefs[hex] = reef;
        Raise(reef);
    }

    // Where the reef's top stands now (NaN without a reef).
    public float ReefTop(Hex hex) => reefs.TryGetValue(hex, out Reef reef) ? reef.Top : float.NaN;

    private void Raise(Reef reef)
    {
        float t = Mathf.Clamp01(reef.Age / ReefRiseTime);
        reef.Top = Mathf.Lerp(reef.Bottom + 0.01f, reef.EndTop, 1f - (1f - t) * (1f - t));
        if (reef.Owner != null) reef.Owner.transform.localScale = new Vector3(1f, reef.Top - reef.Bottom, 1f);
        Paint(reef.Rim, t);
    }

    // A hex prism of unit height (scaled up to the reef's), its top jittered the same way for the same hex.
    private Mesh RockMesh(Hex hex)
    {
        var dice = new System.Random(unchecked(hex.Q * 73856093) ^ (hex.R * 19349663));
        float radius = field.Grid.Radius * 0.85f;
        var foot = new Vector3[6];
        var top = new Vector3[6];
        for (int i = 0; i < 6; i++)
        {
            float angle = (60f * i - 30f) * Mathf.Deg2Rad;
            var way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            foot[i] = way * radius;
            top[i] = way * radius * (0.82f + 0.2f * (float)dice.NextDouble()) + Vector3.up * (1f + 0.08f * ((float)dice.NextDouble() - 0.5f));
        }
        Vector3 peak = Vector3.up * (1f + 0.04f * (float)dice.NextDouble());
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int i = 0; i < 6; i++)
        {
            int j = (i + 1) % 6, first = vertices.Count;
            vertices.AddRange(new[] { foot[i], top[i], top[j], foot[j] });
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            first = vertices.Count;
            vertices.AddRange(new[] { peak, top[j], top[i] });
            triangles.AddRange(new[] { first, first + 1, first + 2 });
        }
        var mesh = new Mesh { name = "Reef rock " + hex };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---- The antelope's hint and the preview ----------------------------------------------------

    // A pulsing gold floor on the hex to strike and an arrow from one hex's middle towards another's;
    // a null hex leaves that part out.
    public void ShowForesight(Hex? strike, Hex? from, Hex? to)
    {
        Release(foresightStrike);
        Release(foresightArrow);
        foresightStrike = foresightArrow = null;
        if (strike.HasValue) foresightStrike = LayFloor("Foresight floor", strike.Value, Strong, AntelopeGold, 1.8f);
        if (from.HasValue && to.HasValue) foresightArrow = LayArrow(from.Value, to.Value);
    }

    // A flat chevron on the field from one hex's middle towards the other's: a shaft and a broad head.
    private Mark LayArrow(Hex from, Hex to)
    {
        var mark = new Mark { Colour = AntelopeGold, Intensity = 1.8f };
        if (glow == null) return mark;
        Vector2 a = field.Grid.Centre(from), d = field.Grid.Centre(to) - a;
        float length = d.magnitude, size = field.Grid.Radius;
        if (length < 1e-3f) return mark;
        Vector2 u = d / length, p = new Vector2(-u.y, u.x);
        Vector3 At(float along, float across)
        {
            Vector2 q = a + u * along + p * across;
            return new Vector3(q.x, field.LitHeight(q.x, q.y) + 0.5f, q.y);
        }
        var mesh = new Mesh { name = "Foresight arrow" };
        mesh.SetVertices(new[]
        {
            At(0.12f * length, -0.14f * size), At(0.12f * length, 0.14f * size), At(0.58f * length, 0.14f * size), At(0.58f * length, -0.14f * size),
            At(0.5f * length, -0.42f * size), At(0.5f * length, 0.42f * size), At(0.88f * length, 0f)
        });
        mesh.SetColors(new List<Color>(new[] { Color.white, Color.white, Color.white, Color.white, Color.white, Color.white, Color.white }));
        mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 0, 2, 1, 0, 3, 2, 4, 6, 5 }, 0);
        mesh.RecalculateBounds();
        Attach(mark, "Foresight arrow", mesh, true);
        return mark;
    }

    // What the chosen power would cover at the aim, as faint floors in its colour; none clears it.
    public void SetPreview(IEnumerable<Hex> hexes, Color colour)
    {
        Replace(preview, hexes, "Preview floor ", Faint, colour, 1f, false);
        foreach (Mark mark in preview.Values)
        {
            mark.Colour = colour;
            Paint(mark, 1f);
        }
    }

    // ---- Ticking ---------------------------------------------------------------------------------

    public void Tick(float deltaTime)
    {
        deltaTime = Mathf.Max(0f, deltaTime);
        clock += deltaTime;
        foreach (Mark mark in sticky.Values) Pulse(mark, deltaTime);
        foreach (Mark mark in guarded.Values) Pulse(mark, deltaTime);
        foreach (KeyValuePair<Hex, Fin> fin in fins) PlaceFin(fin.Key, fin.Value);
        float strong = 0.65f + 0.35f * Mathf.Sin(clock * 9f);
        if (foresightStrike != null) Paint(foresightStrike, strong);
        if (foresightArrow != null) Paint(foresightArrow, 0.75f + 0.25f * Mathf.Sin(clock * 9f + 1f));
        foreach (Reef reef in reefs.Values)
        {
            reef.Age += deltaTime;
            Raise(reef);
        }
        // Rings first, so one laid down this tick (a splash) starts at its smallest.
        for (int i = rings.Count - 1; i >= 0; i--)
        {
            Ring ring = rings[i];
            ring.Age += deltaTime;
            if (ring.Age >= ring.Life)
            {
                Release(ring.Mark);
                rings.RemoveAt(i);
                continue;
            }
            PlaceRing(ring);
        }
        for (int i = flights.Count - 1; i >= 0; i--)
        {
            Flight flight = flights[i];
            flight.Age += deltaTime;
            if (flight.Age < flight.Time)
            {
                Fly(flight);
                continue;
            }
            Release(flight.Blob);
            flights.RemoveAt(i);
            float size = field.Grid.Radius;
            AddRing(new Ring
            {
                Mark = glow == null ? new Mark() : Lay("Potion splash", RingMesh(), false, IguanaGreen, 2f),
                Centre = flight.To, Life = SplashTime, FromRadius = size * 0.3f, ToRadius = size * 1.3f
            });
        }
        for (int i = breaches.Count - 1; i >= 0; i--)
        {
            Jump breach = breaches[i];
            breach.Age += deltaTime;
            if (breach.Age < BreachTime)
            {
                Leap(breach);
                continue;
            }
            Release(breach.Owner);
            Release(breach.Mesh);
            breaches.RemoveAt(i);
        }
    }

    // A puddle's floor fades in over FadeInTime, then breathes gently.
    private void Pulse(Mark mark, float deltaTime)
    {
        mark.Age += deltaTime;
        Paint(mark, Mathf.Clamp01(mark.Age / FadeInTime) * (0.85f + 0.15f * Mathf.Sin(clock * 3.5f + mark.Phase)));
    }

    // ---- Building ------------------------------------------------------------------------------

    // Makes the set of floors match the hexes: new ones laid, others kept, removed ones thrown away.
    private void Replace(Dictionary<Hex, Mark> marks, IEnumerable<Hex> hexes, string name, float[] shape, Color colour, float intensity, bool fadeIn)
    {
        var wanted = new HashSet<Hex>(hexes ?? new Hex[0]);
        var gone = new List<Hex>();
        foreach (Hex hex in marks.Keys) if (!wanted.Contains(hex)) gone.Add(hex);
        foreach (Hex hex in gone)
        {
            Release(marks[hex]);
            marks.Remove(hex);
        }
        foreach (Hex hex in wanted)
        {
            if (marks.ContainsKey(hex)) continue;
            Mark mark = LayFloor(name + hex, hex, shape, colour, intensity);
            if (!fadeIn) mark.Age = FadeInTime;
            Paint(mark, fadeIn ? 0f : 1f);
            marks[hex] = mark;
        }
    }

    // The hex's floor laid over its ground, lit as the shape says from the middle out to the rim.
    private Mark LayFloor(string name, Hex hex, float[] shape, Color colour, float intensity)
    {
        var mark = new Mark { Colour = colour, Intensity = intensity, Phase = PhaseOf(hex) };
        if (glow == null) return mark;
        Vector2 middle = field.Grid.Centre(hex);
        int steps = Rings.Length - 1;
        var positions = new List<Vector3>();
        var colours = new List<Color>();
        var triangles = new List<int>();
        for (int side = 0; side < 6; side++)
        {
            Vector2 a = field.Grid.Corner(hex, side) - middle, b = field.Grid.Corner(hex, side + 1) - middle;
            int first = positions.Count;
            for (int ring = 0; ring <= steps; ring++)
                for (int along = 0; along <= ring; along++)
                {
                    Vector2 p = middle + (ring == 0 ? Vector2.zero : Vector2.Lerp(a, b, along / (float)ring) * (Rings[ring] * 0.95f));
                    positions.Add(new Vector3(p.x, field.LitHeight(p.x, p.y) + FloorLift, p.y));
                    colours.Add(new Color(1f, 1f, 1f, shape[ring]));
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
        Attach(mark, name, mesh, true);
        return mark;
    }

    // A mark drawn with a mesh shared between marks (the blob, the ring), which it does not own.
    private Mark Lay(string name, Mesh mesh, bool owned, Color colour, float intensity)
    {
        var mark = new Mark { Colour = colour, Intensity = intensity };
        Attach(mark, name, mesh, owned);
        return mark;
    }

    private void Attach(Mark mark, string name, Mesh mesh, bool owned)
    {
        mark.Mesh = owned ? mesh : null;
        mark.Owner = Make(name, mesh, glow, false);
        mark.Renderer = mark.Owner.GetComponent<MeshRenderer>();
        Paint(mark, 1f);
    }

    private GameObject Make(string name, Mesh mesh, Material material, bool shadows)
    {
        var owner = new GameObject(name);
        owner.transform.SetParent(root, false);
        owner.AddComponent<MeshFilter>().sharedMesh = mesh;
        if (material == null) return owner;
        MeshRenderer drawn = owner.AddComponent<MeshRenderer>();
        drawn.sharedMaterial = material;
        drawn.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        drawn.receiveShadows = shadows;
        drawn.lightProbeUsage = shadows ? LightProbeUsage.BlendProbes : LightProbeUsage.Off;
        drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return owner;
    }

    private static void Paint(Mark mark, float fade)
    {
        if (mark == null || mark.Renderer == null) return;
        Color colour = mark.Colour * mark.Intensity;
        mark.Block.SetColor("_Color", new Color(colour.r, colour.g, colour.b, Mathf.Clamp01(fade)));
        mark.Renderer.SetPropertyBlock(mark.Block);
    }

    // A steady phase for a hex (0 to 2 pi), so neighbours don't pulse or circle together.
    private static float PhaseOf(Hex hex) => (unchecked((hex.Q * 73856093) ^ (hex.R * 19349663)) & 0xFFFF) / 65535f * Mathf.PI * 2f;

    // The potion: a disc about 2 m across standing in the XY plane (turned to the camera as it flies), solid in the middle.
    private Mesh Blob() => blobMesh != null ? blobMesh : blobMesh = Disc("Potion", new[] { 0f, 0.5f, 0.8f, 1f }, new[] { 1f, 1f, 0.6f, 0f }, true);

    // A soft ring on the ground of radius 1 (the splash and the foam), scaled up as it spreads.
    private Mesh RingMesh() => ringMesh != null ? ringMesh : ringMesh = Disc("Ring", new[] { 0.55f, 0.8f, 1f }, new[] { 0f, 1f, 0f }, false);

    private static Mesh Disc(string name, float[] radii, float[] alphas, bool upright)
    {
        var vertices = new List<Vector3>();
        var colours = new List<Color>();
        var triangles = new List<int>();
        for (int ring = 0; ring < radii.Length; ring++)
            for (int i = 0; i < Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                float x = Mathf.Cos(angle) * radii[ring], y = Mathf.Sin(angle) * radii[ring];
                vertices.Add(upright ? new Vector3(x, y, 0f) : new Vector3(x, 0f, y));
                colours.Add(new Color(1f, 1f, 1f, alphas[ring]));
            }
        for (int ring = 0; ring + 1 < radii.Length; ring++)
            for (int i = 0; i < Segments; i++)
            {
                int a = ring * Segments + i, b = ring * Segments + (i + 1) % Segments, c = a + Segments, d = b + Segments;
                triangles.AddRange(new[] { a, c, d, a, d, b });
            }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetColors(colours);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // An orca's body: a tapering tube of length along +Z (its nose), arched a little, drawn both sides.
    private static Mesh OrcaBody(float length, float girth)
    {
        const int along = 10, around = 6;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int k = 0; k <= along; k++)
        {
            float s = k / (float)along, r = girth * Mathf.Max(0.12f, Mathf.Pow(Mathf.Sin(Mathf.PI * s), 0.6f));
            float z = (s - 0.5f) * length, y = length * 0.12f * (1f - (2f * s - 1f) * (2f * s - 1f));
            for (int j = 0; j < around; j++)
            {
                float angle = j * Mathf.PI * 2f / around;
                vertices.Add(new Vector3(Mathf.Cos(angle) * r, y + Mathf.Sin(angle) * r, z));
            }
        }
        for (int k = 0; k < along; k++)
            for (int j = 0; j < around; j++)
            {
                int a = k * around + j, b = k * around + (j + 1) % around, c = a + around, d = b + around;
                triangles.AddRange(new[] { a, c, d, a, d, b, a, d, c, a, b, d });
            }
        var mesh = new Mesh { name = "Orca body" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---- Clearing ------------------------------------------------------------------------------

    // Every mark, fin, reef, potion, splash and orca away at once (a retry).
    public void Clear()
    {
        foreach (Mark mark in sticky.Values) Release(mark);
        foreach (Mark mark in guarded.Values) Release(mark);
        foreach (Mark mark in preview.Values) Release(mark);
        sticky.Clear();
        guarded.Clear();
        preview.Clear();
        foreach (Fin fin in fins.Values)
        {
            Release(fin.Owner);
            Release(fin.Mesh);
        }
        fins.Clear();
        foreach (Reef reef in reefs.Values)
        {
            Release(reef.Owner);
            Release(reef.Mesh);
            Release(reef.Rim);
        }
        reefs.Clear();
        Release(foresightStrike);
        Release(foresightArrow);
        foresightStrike = foresightArrow = null;
        foreach (Flight flight in flights) Release(flight.Blob);
        flights.Clear();
        foreach (Ring ring in rings) Release(ring.Mark);
        rings.Clear();
        foreach (Jump breach in breaches)
        {
            Release(breach.Owner);
            Release(breach.Mesh);
        }
        breaches.Clear();
    }

    public void Dispose()
    {
        Clear();
        foreach (Object o in new Object[] { blobMesh, ringMesh, glow, rock, dark }) Release(o);
        blobMesh = ringMesh = null;
        if (root != null) Release(root.gameObject);
    }

    private static void Release(Mark mark)
    {
        if (mark == null) return;
        Release(mark.Owner);
        Release(mark.Mesh);
    }

    private static void Release(Object owned)
    {
        if (owned == null) return;
        if (Application.isPlaying) Object.Destroy(owned);
        else Object.DestroyImmediate(owned);
    }
}
