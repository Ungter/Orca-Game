using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// The lighthouse's final game strikes with missiles (LighthouseMouseTrap): each strike fires one
// from the lantern in a high arc onto the aimed hex. The missile is built in code (a white body,
// a cone nose, four fins and a glowing exhaust), trails flame and a short plume of smoke, and on
// landing bursts into an explosion (a flash of light, a ball of sparks and smoke) and shakes the
// view; only then does the hex sink.
//
// Everything is ticked by the game with its own frame time (Time.timeScale is never touched),
// lives under one object in the game's scene and is thrown away as it finishes, on Clear (a
// retry) or on Dispose.
public sealed class MouseTrapMissile : IDisposable
{
    public const float FlightTime = 1.15f;
    public const float Length = 9f;
    public const float Radius = 0.7f;
    private const float NoseShare = 0.22f;
    private const float FinShare = 0.28f;
    private const float FinSpan = 1.6f;
    // The arc's top above the straight line, at least this, and this share of the way.
    private const float MinArc = 25f;
    private const float ArcShare = 0.18f;
    private const float TrailTime = 0.35f;
    private const float SmokeLife = 1.6f;
    private const float ExplosionLife = 1.8f;
    private const float FlashTime = 0.6f;
    private const float FlashRange = 70f;
    private const float FlashIntensity = 60f;
    private const int Sparks = 70;
    private const float ShakeTime = 0.6f;
    private static readonly Color Flame = new Color(1f, 0.62f, 0.18f);
    private static readonly Color Smoke = new Color(0.32f, 0.3f, 0.29f, 0.75f);

    private sealed class Leftover
    {
        public GameObject Owner;
        public float Life;
        public Light Light;
        public float Age;
    }

    private readonly Transform root;
    private readonly List<Leftover> leftovers = new List<Leftover>();
    private readonly List<Object> made = new List<Object>();
    private Mesh mesh;
    private Material body, trim, glow, puff;
    private Texture2D soft;
    private GameObject missile;
    private TrailRenderer trail;
    private ParticleSystem smoke;
    private Vector3 from, to;
    private float arc;
    private float time = -1f;

    // In the air.
    public bool Flying => missile != null && time >= 0f && time < FlightTime;
    // Down: true from the impact until the next shot.
    public bool Landed { get; private set; }
    public Transform Missile => missile != null ? missile.transform : null;
    public Vector3 Target => to;
    // How hard the view shakes now (0 to 1), from the last impact.
    public float Shake { get; private set; }
    // The impact's light, while it flashes.
    public Light Flash { get; private set; }
    public Transform Root => root;

    public MouseTrapMissile(Scene scene)
    {
        root = new GameObject("Mouse trap missiles").transform;
        if (scene.IsValid() && scene.isLoaded) SceneManager.MoveGameObjectToScene(root.gameObject, scene);
    }

    // Fires a missile from one point in an arc onto another; it lands FlightTime later.
    public void Fire(Vector3 start, Vector3 end)
    {
        DropMissile();
        EnsureArt();
        from = start;
        to = end;
        arc = Mathf.Max(MinArc, Vector3.Distance(start, end) * ArcShare);
        time = 0f;
        Landed = false;

        missile = new GameObject("Missile");
        missile.transform.SetParent(root, false);
        missile.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer drawn = missile.AddComponent<MeshRenderer>();
        drawn.sharedMaterials = new[] { body, trim, glow };
        drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        trail = missile.AddComponent<TrailRenderer>();
        trail.sharedMaterial = glow;
        trail.time = TrailTime;
        trail.minVertexDistance = 0.5f;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, Radius * 1.6f), new Keyframe(1f, 0f));
        trail.colorGradient = Fade(new Color(1f, 0.92f, 0.6f), Flame, 1f, 0f);
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;

        smoke = MakeParticles("Smoke", missile.transform, Smoke);
        smoke.transform.localPosition = Vector3.back * (Length * 0.5f);
        ParticleSystem.MainModule main = smoke.main;
        main.loop = true;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
        ParticleSystem.EmissionModule emission = smoke.emission;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 1.2f;
        ParticleSystem.SizeOverLifetimeModule size = smoke.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 2.2f)));
        ParticleSystem.ColorOverLifetimeModule colour = smoke.colorOverLifetime;
        colour.enabled = true;
        colour.color = Fade(new Color(1f, 0.7f, 0.35f), Smoke, Smoke.a, 0f);
        smoke.Play();
        Pose();
    }

    public void Tick(float deltaTime)
    {
        deltaTime = Mathf.Max(0f, deltaTime);
        Shake = Mathf.MoveTowards(Shake, 0f, deltaTime / ShakeTime);
        if (missile != null && time >= 0f)
        {
            time += deltaTime;
            if (time >= FlightTime) Impact();
            else Pose();
        }
        for (int i = leftovers.Count - 1; i >= 0; i--)
        {
            Leftover left = leftovers[i];
            left.Age += deltaTime;
            if (left.Light != null)
            {
                float t = left.Age / FlashTime;
                float strength = t < 0.12f ? t / 0.12f : Mathf.Exp(-(t - 0.12f) * 4f);
                left.Light.intensity = FlashIntensity * strength;
                left.Light.enabled = left.Age < FlashTime * 2f;
                if (left.Light == Flash && !left.Light.enabled) Flash = null;
            }
            if (left.Age < left.Life) continue;
            if (left.Owner != null) DestroyNow(left.Owner);
            leftovers.RemoveAt(i);
        }
    }

    // Where the missile is t (0 to 1) of the way along its arc.
    public Vector3 PointOnArc(float t) => Vector3.Lerp(from, to, t) + Vector3.up * (4f * arc * t * (1f - t));

    private void Pose()
    {
        float t = Mathf.Clamp01(time / FlightTime);
        Vector3 here = PointOnArc(t);
        Vector3 ahead = PointOnArc(Mathf.Min(1f, t + 0.02f)) - PointOnArc(Mathf.Max(0f, t - 0.02f));
        missile.transform.SetPositionAndRotation(here, ahead.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(ahead) : Quaternion.identity);
    }

    private void Impact()
    {
        missile.transform.position = to;
        Landed = true;
        time = -1f;
        Shake = 1f;
        // The trail and the smoke stay a moment to fade; the missile itself is gone.
        if (trail != null)
        {
            trail.emitting = false;
            Leave(trail.gameObject, TrailTime + 0.1f, null);
            missile.GetComponent<MeshRenderer>().enabled = false;
        }
        if (smoke != null)
        {
            smoke.transform.SetParent(root, true);
            ParticleSystem.EmissionModule emission = smoke.emission;
            emission.enabled = false;
            Leave(smoke.gameObject, SmokeLife, null);
        }
        if (trail == null) DestroyNow(missile);
        missile = null;
        trail = null;
        smoke = null;
        Explode(to);
    }

    private void Explode(Vector3 at)
    {
        var blast = new GameObject("Explosion");
        blast.transform.SetParent(root, false);
        blast.transform.position = at + Vector3.up * 1.5f;
        Light light = blast.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Flame;
        light.range = FlashRange;
        light.intensity = 0f;
        light.shadows = LightShadows.None;
        Flash = light;

        ParticleSystem sparks = MakeParticles("Sparks", blast.transform, Flame);
        ParticleSystem.MainModule main = sparks.main;
        main.loop = false;
        main.duration = 0.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 22f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
        main.gravityModifier = 0.6f;
        ParticleSystem.EmissionModule emission = sparks.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Sparks) });
        ParticleSystem.ShapeModule shape = sparks.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 1.5f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        ParticleSystem.SizeOverLifetimeModule size = sparks.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 2.4f)));
        ParticleSystem.ColorOverLifetimeModule colour = sparks.colorOverLifetime;
        colour.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0f), new GradientColorKey(Flame, 0.25f), new GradientColorKey(Smoke, 0.6f), new GradientColorKey(Smoke, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
        colour.color = gradient;
        sparks.Play();
        Leave(blast, ExplosionLife, light);
    }

    private void Leave(GameObject owner, float life, Light light) =>
        leftovers.Add(new Leftover { Owner = owner, Life = life, Light = light });

    // Takes every missile, trail and explosion away at once (a retry).
    public void Clear()
    {
        DropMissile();
        foreach (Leftover left in leftovers) if (left.Owner != null) DestroyNow(left.Owner);
        leftovers.Clear();
        Flash = null;
        Shake = 0f;
        Landed = false;
        time = -1f;
    }

    private void DropMissile()
    {
        if (missile != null) DestroyNow(missile);
        missile = null;
        trail = null;
        smoke = null;
    }

    public void Dispose()
    {
        Clear();
        if (root != null) DestroyNow(root.gameObject);
        foreach (Object o in made) if (o != null) DestroyNow(o);
        made.Clear();
    }

    // ---- The art -----------------------------------------------------------------------------

    private void EnsureArt()
    {
        if (mesh != null) return;
        body = Keep(PlaceholderMaterials.Lit(new Color(0.9f, 0.9f, 0.88f)));
        body.name = "Missile body";
        trim = Keep(PlaceholderMaterials.Lit(new Color(0.22f, 0.24f, 0.28f)));
        trim.name = "Missile trim";
        Shader sprites = Shader.Find("Sprites/Default");
        soft = Keep(SoftDot(32));
        glow = Keep(new Material(sprites) { name = "Missile glow", color = Flame });
        puff = Keep(new Material(sprites) { name = "Missile smoke", mainTexture = soft });
        mesh = Keep(BuildMesh());
    }

    private T Keep<T>(T o) where T : Object
    {
        made.Add(o);
        return o;
    }

    private ParticleSystem MakeParticles(string name, Transform parent, Color tint)
    {
        var holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        ParticleSystem system = holder.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = system.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = tint;
        main.maxParticles = 400;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.4f;
        ParticleSystemRenderer drawn = holder.GetComponent<ParticleSystemRenderer>();
        drawn.sharedMaterial = puff;
        drawn.renderMode = ParticleSystemRenderMode.Billboard;
        drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        drawn.receiveShadows = false;
        return system;
    }

    private static Gradient Fade(Color a, Color b, float alphaA, float alphaB)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
            new[] { new GradientAlphaKey(alphaA, 0f), new GradientAlphaKey(alphaB, 1f) });
        return gradient;
    }

    // A round soft dot for smoke and sparks.
    private static Texture2D SoftDot(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Missile puff", wrapMode = TextureWrapMode.Clamp };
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

    // Along +z, nose forward, centred on its middle: submesh 0 the body, 1 the nose and fins, 2
    // the exhaust's glow.
    private static Mesh BuildMesh()
    {
        const int Sides = 12;
        float back = -Length * 0.5f, noseStart = Length * (0.5f - NoseShare), tip = Length * 0.5f;
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var bodyTris = new List<int>();
        var trimTris = new List<int>();
        var glowTris = new List<int>();

        Vector3 Ring(int i, float z, float radius)
        {
            float angle = i * Mathf.PI * 2f / Sides;
            return new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, z);
        }

        // The body's side.
        int start = positions.Count;
        for (int i = 0; i <= Sides; i++)
        {
            Vector3 a = Ring(i, back, Radius), b = Ring(i, noseStart, Radius);
            Vector3 n = new Vector3(a.x, a.y, 0f).normalized;
            positions.Add(a); normals.Add(n);
            positions.Add(b); normals.Add(n);
        }
        for (int i = 0; i < Sides; i++)
        {
            int a = start + i * 2, b = a + 1, c = a + 2, d = a + 3;
            bodyTris.AddRange(new[] { a, c, b, b, c, d });
        }
        // The nose cone.
        start = positions.Count;
        for (int i = 0; i <= Sides; i++)
        {
            Vector3 a = Ring(i, noseStart, Radius);
            Vector3 n = (new Vector3(a.x, a.y, 0f).normalized + Vector3.forward * (Radius / (tip - noseStart))).normalized;
            positions.Add(a); normals.Add(n);
            positions.Add(new Vector3(0f, 0f, tip)); normals.Add(n);
        }
        for (int i = 0; i < Sides; i++)
        {
            int a = start + i * 2, b = a + 1, c = a + 2;
            trimTris.AddRange(new[] { a, c, b });
        }
        // The tail's cap, glowing (the exhaust).
        start = positions.Count;
        positions.Add(new Vector3(0f, 0f, back - Radius * 0.6f)); normals.Add(Vector3.back);
        for (int i = 0; i <= Sides; i++) { positions.Add(Ring(i, back, Radius * 0.85f)); normals.Add(Vector3.back); }
        for (int i = 0; i < Sides; i++) glowTris.AddRange(new[] { start, start + 2 + i, start + 1 + i });
        // Four fins, both faces.
        float finFront = back + Length * FinShare;
        for (int f = 0; f < 4; f++)
        {
            float angle = (f * 90f + 45f) * Mathf.Deg2Rad;
            var outward = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            Vector3 side = Vector3.Cross(Vector3.forward, outward);
            Vector3 p0 = outward * Radius + Vector3.forward * back;
            Vector3 p1 = outward * Radius + Vector3.forward * finFront;
            Vector3 p2 = outward * (Radius + FinSpan) + Vector3.forward * (back - Length * 0.04f);
            foreach (float facing in new[] { 1f, -1f })
            {
                int i0 = positions.Count;
                positions.Add(p0); positions.Add(p1); positions.Add(p2);
                normals.Add(side * facing); normals.Add(side * facing); normals.Add(side * facing);
                if (facing > 0f) trimTris.AddRange(new[] { i0, i0 + 1, i0 + 2 });
                else trimTris.AddRange(new[] { i0, i0 + 2, i0 + 1 });
            }
        }
        var built = new Mesh { name = "Missile" };
        built.SetVertices(positions);
        built.SetNormals(normals);
        built.subMeshCount = 3;
        built.SetTriangles(bodyTris, 0);
        built.SetTriangles(trimTris, 1);
        built.SetTriangles(glowTris, 2);
        built.RecalculateBounds();
        return built;
    }

    private static void DestroyNow(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Object.Destroy(o);
        else Object.DestroyImmediate(o);
    }
}
