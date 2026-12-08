using UnityEngine;
using UnityEngine.SceneManagement;

// Ollie's orb and its blue magic, shared by the lighthouse confrontation (the orb over his head
// as he vanishes) and the final game (the orb breaking, its shard): Resources/Story/Orb.png's
// four frames (a 2x2 sheet, cycled as an animation) and white pixel sparks from Unity particle
// systems, tinted in shades of blue.
public static class OrbMagic
{
    public const string SheetResource = "Story/Orb";
    public const float FramesPerSecond = 6f;
    public const int FrameCount = 4;

    // Shades of blue for the sparks, deepest first.
    public static readonly Color[] Blues =
    {
        new Color(0.07f, 0.2f, 0.72f),
        new Color(0.13f, 0.4f, 0.95f),
        new Color(0.42f, 0.68f, 1f),
        new Color(0.8f, 0.91f, 1f),
    };

    private static readonly string[] Spark =
    {
        "..w..",
        ".www.",
        "wwwww",
        ".www.",
        "..w..",
    };

    private static Sprite[] frames;
    private static Material sparkMaterial;

    public static Texture2D Sheet => Resources.Load<Texture2D>(SheetResource);

    // The frame's UV rect in the sheet, in reading order (top left, top right, bottom left, bottom right).
    public static Rect FrameUV(int index)
    {
        index = ((index % FrameCount) + FrameCount) % FrameCount;
        return new Rect((index % 2) * 0.5f, index < 2 ? 0.5f : 0f, 0.5f, 0.5f);
    }

    // The frame as a sprite one metre across, pivot in the middle; null without the sheet.
    public static Sprite Frame(int index)
    {
        // Play-mode script reloads can leave the array empty rather than null.
        if (frames == null || frames.Length != FrameCount || frames[0] == null)
        {
            Texture2D sheet = Sheet;
            if (sheet == null) return null;
            frames = new Sprite[FrameCount];
            for (int i = 0; i < FrameCount; i++)
            {
                Rect uv = FrameUV(i);
                var rect = new Rect(uv.x * sheet.width, uv.y * sheet.height, uv.width * sheet.width, uv.height * sheet.height);
                frames[i] = Sprite.Create(sheet, rect, Vector2.one * 0.5f, rect.width);
                frames[i].name = "Orb_" + i;
                frames[i].hideFlags = HideFlags.HideAndDontSave;
            }
        }
        return frames[((index % FrameCount) + FrameCount) % FrameCount];
    }

    public static int FrameIndexAt(float time) => Mathf.FloorToInt(Mathf.Max(0f, time) * FramesPerSecond) % FrameCount;
    public static Sprite FrameAt(float time) => Frame(FrameIndexAt(time));

    // A loop of blue sparks drifting up round the parent's origin (radius in metres). Stop or
    // destroy it with its game object.
    public static ParticleSystem Glow(Transform parent, float radius)
    {
        var holder = new GameObject("Orb glow");
        holder.transform.SetParent(parent, false);
        ParticleSystem system = NewSystem(holder, true, 64);
        ParticleSystem.MainModule main = system.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f * radius, 0.4f * radius);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f * radius, 0.14f * radius);
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 28f;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        ParticleSystem.VelocityOverLifetimeModule rise = system.velocityOverLifetime;
        rise.enabled = true;
        rise.space = ParticleSystemSimulationSpace.World;
        rise.x = new ParticleSystem.MinMaxCurve(0f);
        rise.y = new ParticleSystem.MinMaxCurve(0.3f * radius, 0.8f * radius);
        rise.z = new ParticleSystem.MinMaxCurve(0f);
        system.Play();
        return system;
    }

    // A one-shot blast of blue sparks flying out from at (radius: about how far they fly, in
    // metres). In play mode its game object destroys itself once the sparks are gone.
    public static ParticleSystem Burst(Scene scene, Vector3 at, float radius)
    {
        var holder = new GameObject("Orb burst");
        if (scene.IsValid() && scene.isLoaded) SceneManager.MoveGameObjectToScene(holder, scene);
        holder.transform.position = at;
        ParticleSystem system = NewSystem(holder, false, 400);
        ParticleSystem.MainModule main = system.main;
        main.duration = 0.3f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f * radius, 4.5f * radius);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f * radius, 0.2f * radius);
        main.gravityModifier = 0.15f;
        main.stopAction = ParticleSystemStopAction.Destroy;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, 180),
            new ParticleSystem.Burst(0.08f, 90),
        });
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.15f * radius;
        ParticleSystem.LimitVelocityOverLifetimeModule drag = system.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.drag = 2.5f;
        system.Play();
        return system;
    }

    // A particle system on holder with the shared look: blue-tinted pixel sparks, world space,
    // shrinking and fading out over their lives.
    private static ParticleSystem NewSystem(GameObject holder, bool loop, int maxParticles)
    {
        ParticleSystem system = holder.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = system.main;
        main.loop = loop;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles;
        main.gravityModifier = 0f;
        var blues = new Gradient();
        blues.SetKeys(
            new[]
            {
                new GradientColorKey(Blues[0], 0f), new GradientColorKey(Blues[1], 0.35f),
                new GradientColorKey(Blues[2], 0.7f), new GradientColorKey(Blues[3], 1f),
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        main.startColor = new ParticleSystem.MinMaxGradient(blues) { mode = ParticleSystemGradientMode.RandomColor };

        ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
        fade.enabled = true;
        var alpha = new Gradient();
        alpha.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = new ParticleSystem.MinMaxGradient(alpha);
        ParticleSystem.SizeOverLifetimeModule shrink = system.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

        var drawn = holder.GetComponent<ParticleSystemRenderer>();
        drawn.renderMode = ParticleSystemRenderMode.Billboard;
        drawn.sharedMaterial = SparkMaterial();
        drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        drawn.receiveShadows = false;
        return system;
    }

    private static Material SparkMaterial()
    {
        if (sparkMaterial != null) return sparkMaterial;
        sparkMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Orb spark", hideFlags = HideFlags.HideAndDontSave };
        sparkMaterial.mainTexture = InventoryPixelArt.Build(Spark, "orb_spark");
        return sparkMaterial;
    }
}
