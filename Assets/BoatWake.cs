using UnityEngine;
using UnityEngine.Rendering;

// Sea foam round the boat while it is under way (the opening's crossing, the ferry): white pixel
// flecks thrown off the bow and peeling away along both sides on the sea's surface (its level plus
// the waves, OceanWaves, followed every frame), more the faster it goes, slowing, spreading and
// fading behind it. It watches the boat's own movement, so
// anything that moves the boat gets foam, and riding the waves at the dock makes none.
[DisallowMultipleComponent]
public sealed class BoatWake : MonoBehaviour
{
    // Speeds (m/s, flat) from which there is foam and at which there is the most; anything faster
    // is the boat being put somewhere, not sailing.
    public const float MinSpeed = 0.8f;
    public const float FullSpeed = 9f;
    private const float Teleport = 60f;
    // Flecks a second at full speed off the bow and along the two sides.
    private const float BowRate = 60f;
    private const float SideRate = 110f;
    private const int MaxParticles = 700;
    private static readonly Color Foam = new Color(0.82f, 0.9f, 0.98f, 0.7f);
    private static readonly string[] Fleck = { ".##.", "####", "####", ".##." };

    private ParticleSystem foam;
    private ParticleSystem.Particle[] flecks;
    private Material material;
    private Texture2D texture;
    private Vector3 lastPosition;
    private bool hasLast;
    private float bowCarry, sideCarry;
    private float length = 7f, beam = 2.6f;
    private float flatSea = float.NaN;

    public ParticleSystem Particles => foam;
    // How fast the boat went last frame, flat.
    public float Speed { get; private set; }

    // The hull's length and beam (BoatFit), for where the foam comes off.
    public void Configure(float boatLength, float boatBeam)
    {
        length = Mathf.Max(1f, boatLength);
        beam = Mathf.Max(0.5f, boatBeam);
    }

    private void OnDisable() => hasLast = false;

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        RideTheWaves();
        Vector3 at = transform.position;
        Vector3 moved = at - lastPosition;
        moved.y = 0f;
        bool had = hasLast;
        lastPosition = at;
        hasLast = true;
        Speed = had ? moved.magnitude / dt : 0f;
        if (Speed < MinSpeed || Speed > Teleport) return;
        float share = Mathf.InverseLerp(MinSpeed, FullSpeed, Speed);
        Vector3 ahead = moved.normalized;
        Vector3 side = Vector3.Cross(Vector3.up, ahead);
        EnsureFoam();
        bowCarry += BowRate * share * dt;
        sideCarry += SideRate * share * dt;
        for (; bowCarry >= 1f; bowCarry -= 1f)
        {
            float across = Random.Range(-1f, 1f);
            Vector3 point = at + ahead * (length * 0.5f) + side * (across * beam * 0.2f);
            Vector3 velocity = side * (across * Random.Range(1f, 2.4f)) - ahead * Random.Range(0.2f, 0.9f);
            Emit(point, velocity * (0.6f + share), Random.Range(0.1f, 0.2f), Random.Range(0.6f, 1.1f));
        }
        for (; sideCarry >= 1f; sideCarry -= 1f)
        {
            float outward = Random.value < 0.5f ? -1f : 1f;
            // Off the front half of the hull, peeling back along it.
            Vector3 point = at + ahead * (Random.Range(-0.1f, 0.45f) * length) + side * (outward * beam * 0.5f);
            Vector3 velocity = side * (outward * Random.Range(0.5f, 1.4f)) - ahead * Random.Range(0.4f, 1.2f);
            Emit(point, velocity * (0.6f + share), Random.Range(0.08f, 0.16f), Random.Range(0.9f, 1.6f));
        }
    }

    // Every fleck rides the waves under it, so none floats as a trough passes or sinks under a crest.
    private void RideTheWaves()
    {
        if (foam == null) return;
        int count = foam.particleCount;
        if (count == 0) return;
        if (flecks == null || flecks.Length < count) flecks = new ParticleSystem.Particle[Mathf.Max(count, MaxParticles)];
        count = foam.GetParticles(flecks, count);
        for (int i = 0; i < count; i++)
        {
            Vector3 at = flecks[i].position;
            at.y = OnWater(at, flecks[i].startSize);
            flecks[i].position = at;
        }
        foam.SetParticles(flecks, count);
    }

    private void Emit(Vector3 point, Vector3 velocity, float size, float life)
    {
        velocity.y = 0f;
        point.y = OnWater(point, size);
        foam.Emit(new ParticleSystem.EmitParams
        {
            position = point,
            velocity = velocity,
            startSize = size,
            startLifetime = life,
            startColor = Foam,
        }, 1);
    }

    // A white, round-cornered fleck, point filtered.
    private static Texture2D FleckTexture()
    {
        int size = Fleck.Length;
        var fleck = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Sea foam fleck",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave,
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[(size - 1 - y) * size + x] = Fleck[y][x] == '#' ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
        fleck.SetPixels32(pixels);
        fleck.Apply(false, true);
        return fleck;
    }

    // Where a fleck of size sits on the water at point: its billboard's middle a quarter of its size
    // over the surface, so it sits on it rather than half sunk.
    private float OnWater(Vector3 point, float size) => WaterAt(point) + size * 0.25f + 0.03f;

    // The sea's surface there: its level plus the waves (held down round the hull, as drawn), or the
    // flat ocean's top without the waves.
    private float WaterAt(Vector3 point)
    {
        OceanWaves sea = OceanWaves.Active;
        if (sea != null) return sea.Level + sea.SurfaceHeightAt(point);
        if (float.IsNaN(flatSea))
        {
            Renderer ocean = OceanHorizon.FindOcean(gameObject.scene);
            flatSea = ocean != null ? ocean.bounds.max.y : transform.position.y;
        }
        return flatSea;
    }

    private void EnsureFoam()
    {
        if (foam != null) return;
        texture = FleckTexture();
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        material = new Material(shader) { name = "Sea foam", hideFlags = HideFlags.DontSave, mainTexture = texture };
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent + 2;

        var holder = new GameObject("Sea foam");
        holder.transform.SetParent(transform, false);
        foam = holder.AddComponent<ParticleSystem>();
        foam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = foam.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        // The boat's own scale (BoatFit) must not blow the flecks up.
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = MaxParticles;
        main.startSpeed = 0f;
        main.gravityModifier = 0f;
        ParticleSystem.EmissionModule emission = foam.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = foam.shape;
        shape.enabled = false;
        // Thrown off fast, settling on the water.
        ParticleSystem.LimitVelocityOverLifetimeModule drag = foam.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 0f;
        drag.dampen = 0.06f;
        ParticleSystem.ColorOverLifetimeModule colour = foam.colorOverLifetime;
        colour.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colour.color = new ParticleSystem.MinMaxGradient(fade);
        ParticleSystem.SizeOverLifetimeModule grow = foam.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.5f));
        ParticleSystemRenderer renderer = holder.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        foam.Play();
    }

    private void OnDestroy()
    {
        Discard(material);
        Discard(texture);
    }

    private static void Discard(Object asset)
    {
        if (asset == null) return;
        if (Application.isPlaying) Destroy(asset);
        else DestroyImmediate(asset);
    }
}
