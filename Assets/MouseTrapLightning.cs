using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// The lighthouse's final game strikes with lightning (LighthouseMouseTrap): once the guardians'
// spirits have charged up, a big pixel-art bolt cracks down out of the sky onto the aimed hex.
// The bolt is an upright quad standing on the hex, turned to the camera about the vertical and
// tall enough to run off the top of the picture. Its texture is drawn in code at a coarse pixel
// size (a jagged white core in cyan and violet glow, with a few forks) and redrawn for every
// strike; it flickers between three shapes for a moment, then fades. Where it lands, a flash of
// cold light, a burst of sparks, a crackle of arcs over the hex, a spray of pixel embers and a
// puff of dust go off and fade quickly, and the view shakes. The game sinks the hex right then.
//
// Everything is ticked by the game with its own frame time (Time.timeScale is never touched),
// lives under one object in the game's scene and is thrown away as it finishes, on Clear (a
// retry) or on Dispose.
public sealed class MouseTrapLightning : IDisposable
{
    // The bolt flickers this long, then fades out over FadeTime.
    public const float FlickerTime = 0.24f;
    public const float FadeTime = 0.3f;
    // The bolt's art, in pixels across and up. Its quad is HeightPerDistance of the camera's
    // distance tall (so it leaves the picture at the top), within MinHeight and MaxHeight.
    public const int ArtWidth = 40;
    public const int ArtHeight = 160;
    private const float HeightPerDistance = 0.65f;
    private const float MinHeight = 60f;
    private const float MaxHeight = 700f;
    // Each of the three shapes shows this long while it flickers.
    private const float FrameTime = 0.06f;
    private const float FlashTime = 0.45f;
    private const float FlashRange = 90f;
    private const float FlashIntensity = 70f;
    private const float ShakeTime = 0.5f;
    private const float EffectLife = 1.6f;
    private static readonly Color32 Core = new Color32(255, 255, 255, 255);
    private static readonly Color32 Inner = new Color32(196, 240, 255, 255);
    private static readonly Color32 Outer = new Color32(96, 160, 255, 230);
    private static readonly Color32 Haze = new Color32(132, 96, 255, 110);
    private static readonly Color Cold = new Color(0.72f, 0.86f, 1f);
    private static readonly Color Spark = new Color(0.55f, 0.9f, 1f);
    private static readonly Color Violet = new Color(0.55f, 0.42f, 1f);
    private static readonly Color Dust = new Color(0.34f, 0.36f, 0.44f, 0.55f);

    private sealed class Leftover
    {
        public GameObject Owner;
        public float Life;
        public Light Light;
        public float Age;
    }

    private readonly Transform root;
    private readonly Camera view;
    private readonly System.Random dice;
    private readonly List<Leftover> leftovers = new List<Leftover>();
    private readonly List<Object> made = new List<Object>();
    private readonly Texture2D[] frames = new Texture2D[3];
    private Material boltMaterial, squares, puff;
    private Mesh boltMesh;
    private GameObject bolt;
    private MeshRenderer boltRenderer;
    private Vector3 to;
    private float time = -1f;
    private int shown;
    private Color boltTint = Color.white;

    // The bolt is showing: from the strike until it has faded.
    public bool Striking => time >= 0f && time < FlickerTime + FadeTime;
    // Strikes so far (back to none on Clear).
    public int Strikes { get; private set; }
    public Transform Bolt => bolt != null ? bolt.transform : null;
    public float BoltHeight { get; private set; }
    // How strongly the bolt shows now (0 to 1).
    public float Brightness { get; private set; }
    public Vector3 Target => to;
    // How hard the view shakes now (0 to 1), from the last strike.
    public float Shake { get; private set; }
    // The strike's light, while it flashes.
    public Light Flash { get; private set; }
    public ParticleSystem Sparks { get; private set; }
    public Transform Root => root;

    public MouseTrapLightning(Scene scene, Camera view, int seed)
    {
        this.view = view;
        dice = new System.Random(seed);
        root = new GameObject("Mouse trap lightning").transform;
        if (scene.IsValid() && scene.isLoaded) SceneManager.MoveGameObjectToScene(root.gameObject, scene);
    }

    // Strikes a point on the ground (a hex's top) whose hex reaches radius from it: the bolt, the
    // flash and the burst (sized to the hex) all at once.
    // A tint (the magician's deep blue, say) multiplies the bolt's, the flash's and the sparks' and
    // embers' colours; without one the strike looks as ever.
    public void Strike(Vector3 ground, float radius, Color? tint = null)
    {
        EnsureArt();
        boltTint = tint ?? Color.white;
        to = ground;
        time = 0f;
        Strikes++;
        Shake = 1f;
        float distance = view != null ? Vector3.Distance(view.transform.position, ground) : 300f;
        BoltHeight = Mathf.Clamp(distance * HeightPerDistance, MinHeight, MaxHeight);
        foreach (Texture2D frame in frames) DrawBolt(frame, dice.Next());
        ShapeBolt(BoltHeight * ArtWidth / ArtHeight, BoltHeight);
        bolt.transform.position = ground;
        Face();
        Show(0, 1f);
        Burst(ground, Mathf.Max(1f, radius), tint);
    }

    public void Tick(float deltaTime)
    {
        deltaTime = Mathf.Max(0f, deltaTime);
        Shake = Mathf.MoveTowards(Shake, 0f, deltaTime / ShakeTime);
        if (time >= 0f)
        {
            time += deltaTime;
            if (time < FlickerTime)
            {
                // The three shapes in turn, the third a little dimmer: a flicker.
                int step = Mathf.FloorToInt(time / FrameTime);
                Show(step % frames.Length, step % 3 == 2 ? 0.55f : 1f);
            }
            else if (time < FlickerTime + FadeTime)
            {
                float left = 1f - (time - FlickerTime) / FadeTime;
                Show(shown, left * left);
            }
            else
            {
                time = -1f;
                Show(shown, 0f);
            }
            Face();
        }
        for (int i = leftovers.Count - 1; i >= 0; i--)
        {
            Leftover left = leftovers[i];
            left.Age += deltaTime;
            if (left.Light != null)
            {
                float strength = left.Age < FlickerTime
                    ? (Mathf.FloorToInt(left.Age / FrameTime) % 3 == 2 ? 0.45f : 1f)
                    : Mathf.Exp(-(left.Age - FlickerTime) * 9f);
                left.Light.intensity = FlashIntensity * strength;
                left.Light.enabled = left.Age < FlickerTime + FlashTime;
                if (left.Light == Flash && !left.Light.enabled) Flash = null;
            }
            if (left.Age < left.Life) continue;
            if (left.Owner != null) DestroyNow(left.Owner);
            leftovers.RemoveAt(i);
        }
    }

    private void Show(int frame, float alpha)
    {
        shown = frame;
        Brightness = Mathf.Clamp01(alpha);
        if (boltRenderer == null) return;
        boltRenderer.enabled = Brightness > 0.001f;
        if (boltMaterial.mainTexture != frames[frame]) boltMaterial.mainTexture = frames[frame];
        boltMaterial.color = new Color(boltTint.r, boltTint.g, boltTint.b, Brightness);
    }

    // Turned to the camera about the vertical, so the bolt stands upright and never edge-on.
    private void Face()
    {
        if (bolt == null) return;
        Vector3 towards = view != null ? view.transform.position - bolt.transform.position : Vector3.back;
        towards.y = 0f;
        if (towards.sqrMagnitude < 1e-4f) towards = Vector3.back;
        bolt.transform.rotation = Quaternion.LookRotation(-towards.normalized, Vector3.up);
    }

    // The flash, and the burst where the bolt lands.
    private void Burst(Vector3 at, float radius, Color? tint)
    {
        var strike = new GameObject("Lightning strike");
        strike.transform.SetParent(root, false);
        strike.transform.position = at + Vector3.up * 0.5f;
        var glow = new GameObject("Flash");
        glow.transform.SetParent(strike.transform, false);
        glow.transform.localPosition = Vector3.up * 8f;
        Light light = glow.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = tint.HasValue ? Cold * tint.Value : Cold;
        light.range = FlashRange;
        light.intensity = FlashIntensity;
        light.shadows = LightShadows.None;
        Flash = light;

        // Sparks: bright streaks thrown out over the hex and falling.
        ParticleSystem sparks = MakeParticles("Sparks", strike.transform, squares, 0.3f, 110);
        ParticleSystem.MainModule main = sparks.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 1.6f, radius * 4.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.12f, radius * 0.24f);
        main.gravityModifier = 3f;
        Throw(sparks, radius * 0.15f);
        ParticleSystemRenderer streaks = sparks.GetComponent<ParticleSystemRenderer>();
        streaks.renderMode = ParticleSystemRenderMode.Stretch;
        streaks.velocityScale = 0.05f;
        streaks.lengthScale = 1.5f;
        if (tint.HasValue) main.startColor = tint.Value;
        Colour(sparks, Color.white, Spark, Violet);
        Shrink(sparks, 0.2f);
        sparks.Play();
        Sparks = sparks;

        // Arcs: tiny white flecks crackling all over the hex for a moment.
        ParticleSystem arcs = MakeParticles("Arcs", strike.transform, squares, 0.3f, 0);
        main = arcs.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, radius * 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.15f, radius * 0.3f);
        ParticleSystem.EmissionModule emission = arcs.emission;
        emission.rateOverTime = 260f;
        Lay(arcs, radius * 0.8f);
        Colour(arcs, Color.white, Color.white, Spark);
        arcs.Play();

        // Embers: chunky pixel squares tossed up, shrinking as they fade.
        ParticleSystem embers = MakeParticles("Embers", strike.transform, squares, 0.3f, 40);
        main = embers.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 0.6f, radius * 2f);
        main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.25f, radius * 0.45f);
        main.gravityModifier = 1.2f;
        Throw(embers, radius * 0.25f);
        if (tint.HasValue) main.startColor = tint.Value;
        Colour(embers, Inner, Spark, Violet);
        Shrink(embers, 0f);
        embers.Play();

        // Dust: a soft puff off the ground.
        ParticleSystem dust = MakeParticles("Dust", strike.transform, puff, 0.3f, 18);
        main = dust.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 0.2f, radius * 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.7f, radius * 1.2f);
        Lay(dust, radius * 0.6f);
        ParticleSystem.SizeOverLifetimeModule size = dust.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(1f, 1.8f)));
        ParticleSystem.ColorOverLifetimeModule colour = dust.colorOverLifetime;
        colour.enabled = true;
        colour.color = Fade(Dust, Dust, Dust.a, 0f);
        dust.Play();

        leftovers.Add(new Leftover { Owner = strike, Life = EffectLife, Light = light });
    }

    // Takes the bolt and every burst away at once (a retry).
    public void Clear()
    {
        foreach (Leftover left in leftovers) if (left.Owner != null) DestroyNow(left.Owner);
        leftovers.Clear();
        Flash = null;
        Sparks = null;
        Shake = 0f;
        Strikes = 0;
        time = -1f;
        Brightness = 0f;
        if (boltRenderer != null) boltRenderer.enabled = false;
    }

    public void Dispose()
    {
        Clear();
        if (root != null) DestroyNow(root.gameObject);
        foreach (Object o in made) if (o != null) DestroyNow(o);
        made.Clear();
    }

    // ---- The art -----------------------------------------------------------------------------

    private int? drawOrder;

    private void EnsureArt()
    {
        if (bolt != null) return;
        Shader sprites = Shader.Find("Sprites/Default");
        for (int i = 0; i < frames.Length; i++)
            frames[i] = Keep(new Texture2D(ArtWidth, ArtHeight, TextureFormat.RGBA32, false)
            {
                name = "Lightning bolt " + i,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            });
        Texture2D square = Keep(Square());
        Texture2D soft = Keep(SoftDot(32));
        boltMaterial = Keep(new Material(sprites) { name = "Lightning bolt" });
        squares = Keep(new Material(sprites) { name = "Lightning sparks", mainTexture = square });
        puff = Keep(new Material(sprites) { name = "Lightning dust", mainTexture = soft });
        boltMesh = Keep(new Mesh { name = "Lightning bolt" });
        bolt = new GameObject("Lightning bolt");
        bolt.transform.SetParent(root, false);
        bolt.AddComponent<MeshFilter>().sharedMesh = boltMesh;
        boltRenderer = bolt.AddComponent<MeshRenderer>();
        boltRenderer.sharedMaterial = boltMaterial;
        boltRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        boltRenderer.receiveShadows = false;
        boltRenderer.enabled = false;
        ApplyDrawOrder();
    }

    // Draws the bolt, its sparks and its dust at this render queue from now on (over the third
    // stage's fog).
    public void DrawOver(int queue)
    {
        drawOrder = queue;
        ApplyDrawOrder();
    }

    private void ApplyDrawOrder()
    {
        if (!drawOrder.HasValue) return;
        foreach (Material material in new[] { boltMaterial, squares, puff })
            if (material != null) material.renderQueue = drawOrder.Value;
    }

    private T Keep<T>(T o) where T : Object
    {
        made.Add(o);
        return o;
    }

    // Base in the middle of its bottom edge, x across, y up.
    private void ShapeBolt(float width, float height)
    {
        float half = width * 0.5f;
        boltMesh.Clear();
        boltMesh.vertices = new[]
        {
            new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f),
            new Vector3(half, height, 0f), new Vector3(-half, height, 0f),
        };
        boltMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        boltMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        boltMesh.RecalculateBounds();
    }

    // A bolt from above the top of the art down to the middle of its bottom edge: a jagged trunk,
    // thicker low down, and two or three thinner forks off it. Each pixel takes a band of colour
    // by how far it is from the nearest stroke (no smoothing: pixel art), and the top sixth fades
    // out in steps, into the sky.
    private static void DrawBolt(Texture2D texture, int seed)
    {
        var rolls = new System.Random(seed);
        float Range(float a, float b) => a + (float)rolls.NextDouble() * (b - a);
        const int W = ArtWidth, H = ArtHeight;
        var trunk = new List<Vector2>();
        float x = W * 0.5f + Range(-6f, 6f);
        for (float y = H + 4f; y > 10f; y -= Range(9f, 17f))
        {
            trunk.Add(new Vector2(x, y));
            x = Mathf.Clamp(x + Range(-7f, 7f), 7f, W - 7f);
        }
        trunk.Add(new Vector2(W * 0.5f, 0f));
        var forks = new List<List<Vector2>>();
        int forkCount = 2 + rolls.Next(2);
        for (int f = 0; f < forkCount && trunk.Count > 3; f++)
        {
            Vector2 at = trunk[1 + rolls.Next(trunk.Count - 3)];
            float side = rolls.NextDouble() < 0.5 ? -1f : 1f;
            var fork = new List<Vector2> { at };
            int steps = 2 + rolls.Next(3);
            for (int s = 0; s < steps && at.y > 6f; s++)
            {
                at += new Vector2(side * Range(3f, 8f), -Range(6f, 12f));
                at.x = Mathf.Clamp(at.x, 2f, W - 3f);
                fork.Add(at);
            }
            forks.Add(fork);
        }
        var pixels = new Color32[W * H];
        for (int py = 0; py < H; py++)
        {
            float up = py / (float)H;
            float sky = up > 0.94f ? 0.25f : up > 0.88f ? 0.5f : up > 0.82f ? 0.75f : 1f;
            for (int px = 0; px < W; px++)
            {
                var p = new Vector2(px + 0.5f, py + 0.5f);
                float d = Distance(p, trunk) / (0.85f + 0.35f * (1f - up));
                foreach (List<Vector2> fork in forks) d = Mathf.Min(d, Distance(p, fork) / 0.6f);
                Color32 c = d <= 1f ? Core : d <= 2f ? Inner : d <= 3.2f ? Outer : d <= 4.6f ? Haze : default;
                c.a = (byte)(c.a * sky);
                pixels[py * W + px] = c;
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
    }

    private static float Distance(Vector2 p, List<Vector2> line)
    {
        float best = float.MaxValue;
        for (int i = 0; i + 1 < line.Count; i++)
        {
            Vector2 a = line[i], ab = line[i + 1] - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
        }
        return best;
    }

    private ParticleSystem MakeParticles(string name, Transform parent, Material material, float duration, int burst)
    {
        var holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        ParticleSystem system = holder.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = system.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = duration;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        if (burst > 0) emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burst) });
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.4f;
        ParticleSystemRenderer drawn = holder.GetComponent<ParticleSystemRenderer>();
        drawn.sharedMaterial = material;
        drawn.renderMode = ParticleSystemRenderMode.Billboard;
        drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        drawn.receiveShadows = false;
        return system;
    }

    // Thrown up and out from a small dome on the ground.
    private static void Throw(ParticleSystem system, float radius)
    {
        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = radius;
        shape.rotation = new Vector3(-90f, 0f, 0f);
    }

    // Born across a flat disc on the ground.
    private static void Lay(ParticleSystem system, float radius)
    {
        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.rotation = new Vector3(90f, 0f, 0f);
    }

    private static void Colour(ParticleSystem system, Color start, Color middle, Color end)
    {
        ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
        colour.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(start, 0f), new GradientColorKey(middle, 0.3f), new GradientColorKey(end, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
        colour.color = gradient;
    }

    private static void Shrink(ParticleSystem system, float to)
    {
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, to)));
    }

    private static Gradient Fade(Color a, Color b, float alphaA, float alphaB)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
            new[] { new GradientAlphaKey(alphaA, 0f), new GradientAlphaKey(alphaB, 1f) });
        return gradient;
    }

    // A hard white square: the sparks, arcs and embers are pixels.
    private static Texture2D Square()
    {
        var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false)
        {
            name = "Lightning pixel",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[16];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    // A round soft dot for the dust.
    private static Texture2D SoftDot(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Lightning dust", wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                float a = Mathf.Clamp01(1f - d);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    private static void DestroyNow(Object o)
    {
        if (Application.isPlaying) Object.Destroy(o);
        else Object.DestroyImmediate(o);
    }
}
