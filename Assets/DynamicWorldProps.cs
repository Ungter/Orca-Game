using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Brings Moore Isle alive with purely atmospheric dynamic world objects (zero colliders or
// gameplay changes):
// - Chimney smoke plumes curling out of house chimneys and bending with IslandWind;
// - Luminous HDR pixel fireflies drifting through meadows and woods (sheltering in heavy rain);
// - Stylized maritime channel buoys moored off the harbor that heave, pitch, and roll live on
//   OceanWaves with rhythmic blinking red/amber navigation beacons;
// - Night seabirds / ravens circling in banked glides high over the island and lighthouse;
// - Subtle wind micro-sway on tree canopy foliage groups;
// - Delicate coastal sea-spray mist near the dock & shore, plus subtle moonlight glints on active
//   world pickup sprites.
[DisallowMultipleComponent]
public sealed class DynamicWorldProps : MonoBehaviour
{
    public static DynamicWorldProps Current { get; private set; }

    public int ChimneyCount => chimneys.Count;
    public int BuoyCount => buoys.Count;
    public int BirdCount => birds.Count;
    public int SwayingCanopyCount => canopies.Count;
    public ParticleSystem SmokeSystem => smokeSystem;
    public ParticleSystem FireflySystem => fireflySystem;
    public ParticleSystem GlintSystem => glintSystem;

    private sealed class BuoyEntry
    {
        public Transform Root;
        public Vector3 Anchor;
        public Transform HaloTransform;
        public Material BeaconMat;
        public Color BaseBeaconColor;
        public float Period;
        public float Phase;
        public float BaseHaloScale;
    }

    private sealed class BirdEntry
    {
        public Transform Root;
        public Transform LeftWing;
        public Transform RightWing;
        public Vector3 OrbitCenter;
        public float RadiusX;
        public float RadiusZ;
        public float Altitude;
        public float AngularSpeed;
        public float Angle;
        public float FlapPhase;
        public float GlideCycleOffset;
    }

    private sealed class CanopyEntry
    {
        public Transform Target;
        public Quaternion RestRotation;
        public float Phase;
        public float Freq;
    }

    // 3x3 glowing pixel star for fireflies and pickup glints.
    private static readonly string[][] FireflyFrames =
    {
        new[] { ".+.", "+#+", ".+." },
        new[] { "...", ".#.", "..." },
    };

    private readonly List<Vector3> chimneys = new List<Vector3>();
    private readonly List<BuoyEntry> buoys = new List<BuoyEntry>();
    private readonly List<BirdEntry> birds = new List<BirdEntry>();
    private readonly List<CanopyEntry> canopies = new List<CanopyEntry>();
    private readonly List<PickupItem> pickups = new List<PickupItem>();
    private readonly List<GameObject> ownedObjects = new List<GameObject>();

    private ParticleSystem smokeSystem;
    private ParticleSystem fireflySystem;
    private ParticleSystem glintSystem;

    private Material smokeMaterial;
    private Material fireflyMaterial;
    private Material buoyHullMaterial;
    private Material buoyMastMaterial;
    private Material birdMaterial;
    private Material buoyHaloRedMat;
    private Material buoyHaloAmberMat;
    private Texture2D fireflyTexture;
    private Mesh buoyHullMesh;
    private Mesh buoyMastMesh;
    private Mesh buoyDomeMesh;
    private Mesh quadMesh;
    private Mesh birdBodyMesh;
    private Mesh birdWingMesh;

    private Transform player;
    private float smokeOwed;
    private float fireflyOwed;
    private float glintOwed;
    private float nextPickupScan;
    private float simTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Current = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) Bootstrap();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<CameraFollow>() != null && FindAnyObjectByType<DynamicWorldProps>() == null)
        {
            new GameObject("Dynamic world props", typeof(DynamicWorldProps));
        }
    }

    private void Awake()
    {
        Current = this;
    }

    public void Start()
    {
        if (quadMesh != null) return;
        player = Interactables.FindPlayer();
        BuildAssets();
        DiscoverChimneys();
        DiscoverCanopies();
        BuildBuoys();
        BuildBirds();
        BuildParticles();
        ScanPickups();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;

        // Restore canopy rest rotations cleanly.
        foreach (CanopyEntry c in canopies)
        {
            if (c.Target != null) c.Target.localRotation = c.RestRotation;
        }
        foreach (BuoyEntry b in buoys)
        {
            Discard(b.BeaconMat);
        }
        foreach (GameObject go in ownedObjects)
        {
            Discard(go);
        }
        ownedObjects.Clear();

        Discard(smokeMaterial);
        Discard(fireflyMaterial);
        Discard(buoyHullMaterial);
        Discard(buoyMastMaterial);
        Discard(birdMaterial);
        Discard(buoyHaloRedMat);
        Discard(buoyHaloAmberMat);
        Discard(fireflyTexture);
        Discard(buoyHullMesh);
        Discard(buoyMastMesh);
        Discard(buoyDomeMesh);
        Discard(quadMesh);
        Discard(birdBodyMesh);
        Discard(birdWingMesh);
    }

    private void Update()
    {
        if (PauseMenu.IsPaused) return;
        Step(Time.deltaTime);
    }

    public void Step(float dt)
    {
        if (dt <= 0f) return;
        simTime += dt;
        if (player == null) player = Interactables.FindPlayer();
        if (simTime >= nextPickupScan)
        {
            nextPickupScan = simTime + 3f;
            ScanPickups();
        }

        UpdateBuoys();
        UpdateBirds(dt);
        UpdateCanopies();
        EmitChimneySmoke(dt);
        EmitFireflies(dt);
        EmitPickupGlints(dt);
    }

    // Evaluates maritime beacon blink intensity (0..1): crisp double-blink nautical light pattern.
    public static float BeaconPulse(float time, float period, float phase)
    {
        float u = Mathf.Repeat((time + phase) / Mathf.Max(period, 0.5f), 1f);
        float blinkA = Mathf.Exp(-Mathf.Pow((u - 0.14f) / 0.045f, 2f));
        float blinkB = Mathf.Exp(-Mathf.Pow((u - 0.30f) / 0.045f, 2f)) * 0.85f;
        return Mathf.Clamp01(0.15f + Mathf.Max(blinkA, blinkB) * 0.95f);
    }

    // Samples OceanWaves around a moored buoy to compute realistic heave, pitch, and roll.
    public static void EvaluateWavePose(Vector3 anchor, OceanWaves waves, float time, out Vector3 position, out Quaternion rotation)
    {
        if (waves == null || !waves.isActiveAndEnabled)
        {
            float bob = Mathf.Sin(time * 1.4f + anchor.x * 0.2f) * 0.14f;
            float tiltX = Mathf.Sin(time * 1.1f + anchor.z * 0.15f) * 4f;
            float tiltZ = Mathf.Cos(time * 0.95f + anchor.x * 0.15f) * 4f;
            position = new Vector3(anchor.x, anchor.y + bob, anchor.z);
            rotation = Quaternion.Euler(tiltX, 0f, tiltZ);
            return;
        }

        Vector2 centre = waves.Centre();
        if (float.IsNaN(centre.x)) centre = new Vector2(anchor.x, anchor.z);
        const float Span = 1.4f;
        float hC = waves.HeightAt(anchor.x, anchor.z, centre, time);
        float hX = waves.HeightAt(anchor.x + Span, anchor.z, centre, time);
        float hZ = waves.HeightAt(anchor.x, anchor.z + Span, centre, time);

        float slopeX = (hX - hC) / Span;
        float slopeZ = (hZ - hC) / Span;
        float roll = Mathf.Clamp(-Mathf.Atan(slopeX) * Mathf.Rad2Deg * 0.85f, -22f, 22f);
        float pitch = Mathf.Clamp(Mathf.Atan(slopeZ) * Mathf.Rad2Deg * 0.85f, -22f, 22f);

        position = new Vector3(anchor.x, waves.Level + hC + 0.12f, anchor.z);
        rotation = Quaternion.Euler(pitch, anchor.x * 3.7f, roll);
    }

    private void UpdateBuoys()
    {
        OceanWaves waves = OceanWaves.Active;
        float waveTime = OceanWaves.WaveTime;
        foreach (BuoyEntry buoy in buoys)
        {
            if (buoy.Root == null) continue;
            EvaluateWavePose(buoy.Anchor, waves, waveTime, out Vector3 pos, out Quaternion rot);
            buoy.Root.SetPositionAndRotation(pos, rot);

            float pulse = BeaconPulse(simTime, buoy.Period, buoy.Phase);
            if (buoy.BeaconMat != null)
            {
                Color hdr = buoy.BaseBeaconColor * Mathf.Lerp(0.45f, 4.5f, pulse);
                buoy.BeaconMat.SetColor("_EmissionColor", hdr);
            }
            if (buoy.HaloTransform != null)
            {
                float s = buoy.BaseHaloScale * Mathf.Lerp(0.45f, 1.35f, pulse);
                buoy.HaloTransform.localScale = new Vector3(s, s, s);
            }
        }
    }

    private void UpdateBirds(float dt)
    {
        foreach (BirdEntry bird in birds)
        {
            if (bird.Root == null) continue;
            bird.Angle += bird.AngularSpeed * dt;
            float a = bird.Angle;
            float nextA = a + bird.AngularSpeed * 0.15f;

            Vector3 pos = BirdPosition(bird, a);
            Vector3 ahead = BirdPosition(bird, nextA);
            Vector3 velocity = ahead - pos;
            if (velocity.sqrMagnitude > 1e-6f)
            {
                Quaternion heading = Quaternion.LookRotation(velocity.normalized, Vector3.up);
                // Bank naturally inward toward the center of the thermal circle.
                float bank = bird.AngularSpeed > 0f ? -18f : 18f;
                bird.Root.SetPositionAndRotation(pos, heading * Quaternion.Euler(0f, 0f, bank));
            }

            // Alternate between crisp wingbeats and lazy soaring glides.
            float cycle = Mathf.Repeat(simTime * 0.14f + bird.GlideCycleOffset, 1f);
            float flapWeight = cycle < 0.42f ? Mathf.Sin(cycle / 0.42f * Mathf.PI) : 0f;
            bird.FlapPhase += dt * (7.5f + flapWeight * 2.5f);
            float wingAngle = Mathf.Lerp(8f, Mathf.Sin(bird.FlapPhase) * 34f, flapWeight);
            if (bird.LeftWing != null) bird.LeftWing.localRotation = Quaternion.Euler(0f, 0f, wingAngle);
            if (bird.RightWing != null) bird.RightWing.localRotation = Quaternion.Euler(0f, 0f, -wingAngle);
        }
    }

    private static Vector3 BirdPosition(BirdEntry b, float a)
    {
        float x = b.OrbitCenter.x + Mathf.Cos(a) * b.RadiusX;
        float z = b.OrbitCenter.z + Mathf.Sin(a) * b.RadiusZ;
        float y = b.Altitude + Mathf.Sin(a * 2f + b.GlideCycleOffset * 6f) * 3.2f;
        return new Vector3(x, y, z);
    }

    private void UpdateCanopies()
    {
        if (canopies.Count == 0) return;
        float strength = IslandWind.Current != null ? IslandWind.Current.Strength : 0.15f;
        Vector3 windDir = IslandWind.Current != null ? IslandWind.Current.Direction : Vector3.right;
        float maxTilt = 0.65f + strength * 1.45f;

        foreach (CanopyEntry c in canopies)
        {
            if (c.Target == null) continue;
            float sway = Mathf.Sin(simTime * c.Freq + c.Phase) * 0.65f
                       + Mathf.Sin(simTime * c.Freq * 2.1f + c.Phase * 1.7f) * 0.35f;
            float angle = (strength * 0.7f + sway * 0.6f) * maxTilt;
            // Subtle tilt about the cross axis of wind direction; never affects colliders meaningfully.
            Vector3 axis = new Vector3(-windDir.z, 0f, windDir.x);
            c.Target.localRotation = c.RestRotation * Quaternion.AngleAxis(angle, axis);
        }
    }

    private void EmitChimneySmoke(float dt)
    {
        if (smokeSystem == null || chimneys.Count == 0 || LighthouseMouseTrap.IsOpen) return;
        Vector3 wind = IslandWind.Current != null
            ? IslandWind.Current.Direction * (0.9f + IslandWind.Current.Strength * 3.2f)
            : new Vector3(1.1f, 0f, 0.4f);

        smokeOwed += chimneys.Count * 1.15f * dt;
        int emit = Mathf.Min((int)smokeOwed, 6);
        smokeOwed -= emit;

        for (int i = 0; i < emit; i++)
        {
            Vector3 top = chimneys[UnityEngine.Random.Range(0, chimneys.Count)];
            var p = new ParticleSystem.EmitParams
            {
                position = top + new Vector3(UnityEngine.Random.Range(-0.25f, 0.25f), 0.2f, UnityEngine.Random.Range(-0.25f, 0.25f)),
                velocity = Vector3.up * UnityEngine.Random.Range(1.4f, 2.3f) + wind * UnityEngine.Random.Range(0.7f, 1.15f),
                startSize = UnityEngine.Random.Range(1.2f, 2.1f),
                startLifetime = UnityEngine.Random.Range(5.5f, 8.8f),
                rotation = UnityEngine.Random.Range(0f, 360f),
                startColor = new Color(0.32f, 0.36f, 0.48f, UnityEngine.Random.Range(0.18f, 0.30f)),
            };
            smokeSystem.Emit(p, 1);
        }
    }

    private void EmitFireflies(float dt)
    {
        if (fireflySystem == null || LighthouseMouseTrap.IsOpen) return;
        float rain = IslandWeather.Current != null ? IslandWeather.Current.RainIntensity : 0f;
        float activity = Mathf.Clamp01(1f - rain * 1.9f);
        if (activity <= 0.05f) return;

        Vector3 focus = player != null && !TitleScreen.IsOpen
            ? player.position
            : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);
        fireflyOwed += 9.5f * activity * dt;
        int emit = Mathf.Min((int)fireflyOwed, 6);
        fireflyOwed -= emit;

        for (int i = 0; i < emit; i++)
        {
            Vector2 disc = UnityEngine.Random.insideUnitCircle * 34f;
            Vector3 probe = new Vector3(focus.x + disc.x, focus.y + 18f, focus.z + disc.y);
            if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                continue;
            // Stay over dry island ground, not the sea.
            if (hit.point.y < 0.2f || hit.normal.y < 0.5f) continue;

            // Warm golden-lime fireflies with a rare soft teal meadow wisp.
            bool rareTeal = UnityEngine.Random.value < 0.2f;
            Color col = rareTeal
                ? new Color(0.65f, 1.45f, 1.6f, 0.96f)
                : new Color(1.45f, 1.6f, 0.48f, 0.98f);

            var fp = new ParticleSystem.EmitParams
            {
                position = hit.point + Vector3.up * UnityEngine.Random.Range(0.45f, 2.9f),
                velocity = new Vector3(UnityEngine.Random.Range(-0.25f, 0.25f), UnityEngine.Random.Range(0.06f, 0.28f), UnityEngine.Random.Range(-0.25f, 0.25f)),
                startSize = UnityEngine.Random.Range(0.16f, 0.28f),
                startLifetime = UnityEngine.Random.Range(3.4f, 6.4f),
                startColor = col,
            };
            fireflySystem.Emit(fp, 1);
        }
    }

    private void EmitPickupGlints(float dt)
    {
        if (glintSystem == null || pickups.Count == 0 || LighthouseMouseTrap.IsOpen) return;
        glintOwed += pickups.Count * 1.4f * dt;
        int emit = Mathf.Min((int)glintOwed, 3);
        glintOwed -= emit;

        for (int i = 0; i < emit; i++)
        {
            PickupItem item = pickups[UnityEngine.Random.Range(0, pickups.Count)];
            if (item == null || !item.gameObject.activeInHierarchy) continue;
            Renderer r = item.GetComponentInChildren<Renderer>();
            Vector3 center = r != null ? r.bounds.center : item.transform.position;
            var gp = new ParticleSystem.EmitParams
            {
                position = center + new Vector3(
                    UnityEngine.Random.Range(-0.45f, 0.45f),
                    UnityEngine.Random.Range(-0.2f, 0.55f),
                    UnityEngine.Random.Range(-0.45f, 0.45f)),
                velocity = Vector3.up * UnityEngine.Random.Range(0.25f, 0.55f),
                startSize = UnityEngine.Random.Range(0.09f, 0.16f),
                startLifetime = UnityEngine.Random.Range(0.75f, 1.4f),
                startColor = new Color(1.1f, 1.0f, 0.72f, 0.9f),
            };
            glintSystem.Emit(gp, 1);
        }
    }

    private void DiscoverChimneys()
    {
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t.name != "Chimney Cap") continue;
            Renderer r = t.GetComponent<Renderer>();
            Vector3 top = r != null
                ? new Vector3(r.bounds.center.x, r.bounds.max.y + 0.15f, r.bounds.center.z)
                : t.position + Vector3.up * 0.4f;
            bool duplicate = false;
            for (int i = 0; i < chimneys.Count; i++)
            {
                if ((chimneys[i] - top).sqrMagnitude < 4.0f) { duplicate = true; break; }
            }
            if (!duplicate) chimneys.Add(top);
        }
    }

    private void DiscoverCanopies()
    {
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t.name != "Canopy 1" && t.name != "Canopy 2") continue;
            Vector3 p = t.position;
            canopies.Add(new CanopyEntry
            {
                Target = t,
                RestRotation = t.localRotation,
                Phase = (p.x * 0.37f + p.z * 0.53f) % (Mathf.PI * 2f),
                Freq = 1.05f + Mathf.Abs((p.x * 0.11f + p.z * 0.17f) % 0.65f),
            });
        }
    }

    private void ScanPickups()
    {
        pickups.Clear();
        foreach (PickupItem item in FindObjectsByType<PickupItem>())
        {
            if (item != null && item.gameObject.activeInHierarchy) pickups.Add(item);
        }
    }

    private void BuildBuoys()
    {
        float seaLevel = OceanWaves.Active != null ? OceanWaves.Active.Level : -1.83f;
        // Placed to frame the maritime channel between Moore Isle's dock and the Lighthouse Island,
        // well clear of the ferry's crossing route and rocky coastline.
        var spots = new (Vector3 pos, bool red, float period, float phase)[]
        {
            (new Vector3(132f, seaLevel, -42f), true, 3.6f, 0.0f),
            (new Vector3(156f, seaLevel, 18f), false, 4.1f, 1.4f),
            (new Vector3(122f, seaLevel, 78f), true, 3.8f, 2.3f),
            (new Vector3(114f, seaLevel, -118f), false, 4.4f, 0.8f),
        };

        for (int i = 0; i < spots.Length; i++)
        {
            var s = spots[i];
            var root = new GameObject("Channel Buoy " + (i + 1));
            root.transform.SetParent(transform, false);
            root.transform.position = s.pos;
            ownedObjects.Add(root);

            var hull = new GameObject("Hull");
            hull.transform.SetParent(root.transform, false);
            AttachMesh(hull, buoyHullMesh, buoyHullMaterial, true);

            var mast = new GameObject("Mast");
            mast.transform.SetParent(root.transform, false);
            mast.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            AttachMesh(mast, buoyMastMesh, buoyMastMaterial, false);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Color beaconColor = s.red ? new Color(1.0f, 0.24f, 0.14f) : new Color(1.0f, 0.72f, 0.22f);
            var beaconMat = new Material(lit) { name = "Buoy Beacon " + i, hideFlags = HideFlags.DontSave };
            beaconMat.color = beaconColor;
            beaconMat.EnableKeyword("_EMISSION");
            beaconMat.SetColor("_EmissionColor", beaconColor * 2.5f);

            var dome = new GameObject("Beacon Dome");
            dome.transform.SetParent(root.transform, false);
            dome.transform.localPosition = new Vector3(0f, 2.75f, 0f);
            AttachMesh(dome, buoyDomeMesh, beaconMat, false);

            var halo = new GameObject("Beacon Halo");
            halo.transform.SetParent(root.transform, false);
            halo.transform.localPosition = new Vector3(0f, 2.85f, 0f);
            halo.transform.localScale = Vector3.one * 3.8f;
            AttachMesh(halo, quadMesh, s.red ? buoyHaloRedMat : buoyHaloAmberMat, false);

            buoys.Add(new BuoyEntry
            {
                Root = root.transform,
                Anchor = s.pos,
                HaloTransform = halo.transform,
                BeaconMat = beaconMat,
                BaseBeaconColor = beaconColor,
                Period = s.period,
                Phase = s.phase,
                BaseHaloScale = 3.8f,
            });
        }
    }

    private void BuildBirds()
    {
        var specs = new (Vector3 center, float rx, float rz, float alt, float spd, float angle)[]
        {
            (new Vector3(20f, 0f, 25f), 58f, 44f, 44f, 0.16f, 0.2f),
            (new Vector3(26f, 0f, 32f), 52f, 48f, 47f, 0.15f, 0.9f),
            (new Vector3(-12f, 0f, 70f), 46f, 36f, 52f, -0.14f, 2.1f),
            (new Vector3(65f, 0f, -45f), 48f, 42f, 39f, 0.18f, 3.8f),
            (new Vector3(212f, 0f, 92f), 36f, 32f, 66f, 0.22f, 0.5f),
            (new Vector3(218f, 0f, 95f), 44f, 38f, 72f, -0.19f, 3.2f),
            (new Vector3(115f, 0f, 45f), 68f, 52f, 55f, 0.13f, 4.7f),
        };

        for (int i = 0; i < specs.Length; i++)
        {
            var sp = specs[i];
            var root = new GameObject("Night Bird " + (i + 1));
            root.transform.SetParent(transform, false);
            ownedObjects.Add(root);

            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            AttachMesh(body, birdBodyMesh, birdMaterial, false);

            var lw = new GameObject("Left Wing");
            lw.transform.SetParent(root.transform, false);
            lw.transform.localScale = new Vector3(-1f, 1f, 1f);
            AttachMesh(lw, birdWingMesh, birdMaterial, false);

            var rw = new GameObject("Right Wing");
            rw.transform.SetParent(root.transform, false);
            AttachMesh(rw, birdWingMesh, birdMaterial, false);

            birds.Add(new BirdEntry
            {
                Root = root.transform,
                LeftWing = lw.transform,
                RightWing = rw.transform,
                OrbitCenter = sp.center,
                RadiusX = sp.rx,
                RadiusZ = sp.rz,
                Altitude = sp.alt,
                AngularSpeed = sp.spd,
                Angle = sp.angle,
                FlapPhase = i * 1.9f,
                GlideCycleOffset = i * 0.17f,
            });
        }
    }

    private void BuildParticles()
    {
        fireflyTexture = BuildSheetTexture(FireflyFrames, "Firefly Sparkle");

        // 1. Soft depth-faded chimney smoke reusing our Orca/Ground Mist shader.
        Shader mistShader = Resources.Load<Shader>(IslandWeather.MistShaderPath) ?? Shader.Find("Orca/Ground Mist") ?? Shader.Find("Sprites/Default");
        smokeMaterial = new Material(mistShader) { name = "Chimney Smoke Mat", hideFlags = HideFlags.DontSave };
        smokeMaterial.SetColor("_Color", new Color(0.38f, 0.44f, 0.58f, 0.44f));
        smokeMaterial.SetFloat("_SoftDepth", 1.2f);
        smokeMaterial.SetFloat("_NearFade", 2.0f);
        smokeMaterial.SetFloat("_LampScatter", 0.85f);

        smokeSystem = CreateParticleSystem("Chimney Smoke", 200, smokeMaterial);
        var smokeSize = smokeSystem.sizeOverLifetime;
        smokeSize.enabled = true;
        smokeSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.45f, 1f, 2.8f));
        var smokeNoise = smokeSystem.noise;
        smokeNoise.enabled = true;
        smokeNoise.strength = 0.65f;
        smokeNoise.frequency = 0.25f;
        smokeNoise.scrollSpeed = 0.2f;
        smokeNoise.quality = ParticleSystemNoiseQuality.Low;
        SetFadeCurve(smokeSystem, 0.15f, 0.55f);

        // 2. Luminous wandering pixel fireflies & pickup glints.
        Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        fireflyMaterial = new Material(particleShader) { name = "Firefly Mat", hideFlags = HideFlags.DontSave };
        fireflyMaterial.mainTexture = fireflyTexture;
        if (fireflyMaterial.HasProperty("_BaseMap")) fireflyMaterial.SetTexture("_BaseMap", fireflyTexture);
        if (fireflyMaterial.HasProperty("_Surface")) fireflyMaterial.SetFloat("_Surface", 1f);
        if (fireflyMaterial.HasProperty("_Blend")) fireflyMaterial.SetFloat("_Blend", 2f);
        if (fireflyMaterial.HasProperty("_SrcBlend")) fireflyMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (fireflyMaterial.HasProperty("_DstBlend")) fireflyMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
        if (fireflyMaterial.HasProperty("_ZWrite")) fireflyMaterial.SetFloat("_ZWrite", 0f);
        if (fireflyMaterial.HasProperty("_BaseColor")) fireflyMaterial.SetColor("_BaseColor", Color.white);
        fireflyMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        fireflyMaterial.renderQueue = (int)RenderQueue.Transparent + 12;

        fireflySystem = CreateParticleSystem("Island Fireflies", 220, fireflyMaterial);
        var ffNoise = fireflySystem.noise;
        ffNoise.enabled = true;
        ffNoise.strength = 0.85f;
        ffNoise.frequency = 0.55f;
        ffNoise.scrollSpeed = 0.35f;
        ffNoise.quality = ParticleSystemNoiseQuality.Low;
        var ffSheet = fireflySystem.textureSheetAnimation;
        ffSheet.enabled = true;
        ffSheet.numTilesX = 2;
        ffSheet.numTilesY = 1;
        ffSheet.cycleCount = 5;
        ffSheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
        SetFadeCurve(fireflySystem, 0.2f, 0.72f);

        glintSystem = CreateParticleSystem("Pickup Glints", 64, fireflyMaterial);
        var glSheet = glintSystem.textureSheetAnimation;
        glSheet.enabled = true;
        glSheet.numTilesX = 2;
        glSheet.numTilesY = 1;
        glSheet.cycleCount = 3;
        glSheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
        SetFadeCurve(glintSystem, 0.15f, 0.65f);
    }

    private void BuildAssets()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        buoyHullMaterial = new Material(lit) { name = "Buoy Hull Mat", hideFlags = HideFlags.DontSave };
        buoyHullMaterial.color = new Color(0.24f, 0.11f, 0.10f);
        if (buoyHullMaterial.HasProperty("_Smoothness")) buoyHullMaterial.SetFloat("_Smoothness", 0.25f);

        buoyMastMaterial = new Material(lit) { name = "Buoy Mast Mat", hideFlags = HideFlags.DontSave };
        buoyMastMaterial.color = new Color(0.14f, 0.16f, 0.19f);
        if (buoyMastMaterial.HasProperty("_Smoothness")) buoyMastMaterial.SetFloat("_Smoothness", 0.15f);

        birdMaterial = new Material(lit) { name = "Night Bird Mat", hideFlags = HideFlags.DontSave };
        birdMaterial.color = new Color(0.06f, 0.08f, 0.13f);
        if (birdMaterial.HasProperty("_Smoothness")) birdMaterial.SetFloat("_Smoothness", 0.05f);

        Shader haloShader = Resources.Load<Shader>(IslandAtmosphere.HaloShaderPath) ?? Shader.Find("Orca/Lamp Halo") ?? Shader.Find("Sprites/Default");
        buoyHaloRedMat = new Material(haloShader) { name = "Buoy Halo Red", hideFlags = HideFlags.DontSave };
        buoyHaloRedMat.SetColor("_Color", new Color(1.0f, 0.24f, 0.14f, 1f));
        buoyHaloRedMat.SetFloat("_Intensity", 0.85f);
        buoyHaloRedMat.SetFloat("_Falloff", 3.2f);
        buoyHaloRedMat.SetFloat("_SoftDepth", 0.8f);
        buoyHaloRedMat.SetFloat("_NearFade", 1.5f);
        buoyHaloRedMat.SetFloat("_WeatherBoost", 0.9f);

        buoyHaloAmberMat = new Material(haloShader) { name = "Buoy Halo Amber", hideFlags = HideFlags.DontSave };
        buoyHaloAmberMat.SetColor("_Color", new Color(1.0f, 0.72f, 0.24f, 1f));
        buoyHaloAmberMat.SetFloat("_Intensity", 0.85f);
        buoyHaloAmberMat.SetFloat("_Falloff", 3.2f);
        buoyHaloAmberMat.SetFloat("_SoftDepth", 0.8f);
        buoyHaloAmberMat.SetFloat("_NearFade", 1.5f);
        buoyHaloAmberMat.SetFloat("_WeatherBoost", 0.9f);

        quadMesh = BuildQuadMesh();
        buoyHullMesh = BuildFrustumMesh("Buoy Hull", 8, 1.15f, 0.65f, -0.55f, 1.35f);
        buoyMastMesh = BuildFrustumMesh("Buoy Mast", 6, 0.16f, 0.10f, 0f, 1.35f);
        buoyDomeMesh = BuildFrustumMesh("Buoy Dome", 8, 0.28f, 0.18f, -0.15f, 0.35f);
        birdBodyMesh = BuildBirdBodyMesh();
        birdWingMesh = BuildBirdWingMesh();
    }

    private ParticleSystem CreateParticleSystem(string objName, int maxParticles, Material mat)
    {
        var holder = new GameObject(objName);
        holder.transform.SetParent(transform, false);
        ownedObjects.Add(holder);
        var ps = holder.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles;
        main.startSpeed = 0f;
        main.gravityModifier = 0f;
        var em = ps.emission;
        em.enabled = false;
        var sh = ps.shape;
        sh.enabled = false;
        var rend = holder.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;
        ps.Play();
        return ps;
    }

    private static void SetFadeCurve(ParticleSystem ps, float fadeIn, float fadeOutStart)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, fadeIn),
                new GradientAlphaKey(1f, fadeOutStart),
                new GradientAlphaKey(0f, 1f),
            });
        col.color = new ParticleSystem.MinMaxGradient(grad);
    }

    private static void AttachMesh(GameObject go, Mesh mesh, Material mat, bool castShadows)
    {
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        r.receiveShadows = castShadows;
    }

    private static Mesh BuildQuadMesh()
    {
        var m = new Mesh { name = "Buoy Halo Quad", hideFlags = HideFlags.DontSave };
        m.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f),
        };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
        return m;
    }

    private static Mesh BuildFrustumMesh(string meshName, int sides, float botR, float topR, float yMin, float yMax)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * Mathf.PI * 2f / sides;
            float a1 = ((i + 1) % sides) * Mathf.PI * 2f / sides;
            Vector3 b0 = new Vector3(Mathf.Cos(a0) * botR, yMin, Mathf.Sin(a0) * botR);
            Vector3 b1 = new Vector3(Mathf.Cos(a1) * botR, yMin, Mathf.Sin(a1) * botR);
            Vector3 t0 = new Vector3(Mathf.Cos(a0) * topR, yMax, Mathf.Sin(a0) * topR);
            Vector3 t1 = new Vector3(Mathf.Cos(a1) * topR, yMax, Mathf.Sin(a1) * topR);
            int idx = verts.Count;
            verts.Add(b0); verts.Add(b1); verts.Add(t1); verts.Add(t0);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
            tris.Add(idx); tris.Add(idx + 3); tris.Add(idx + 2);
            // Top cap triangle.
            int capIdx = verts.Count;
            verts.Add(new Vector3(0f, yMax, 0f)); verts.Add(t0); verts.Add(t1);
            tris.Add(capIdx); tris.Add(capIdx + 2); tris.Add(capIdx + 1);
        }
        var m = new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildBirdBodyMesh()
    {
        var m = new Mesh { name = "Night Bird Body", hideFlags = HideFlags.DontSave };
        m.vertices = new[]
        {
            new Vector3(0f, 0f, 0.75f),    // beak
            new Vector3(-0.18f, 0.08f, 0f),
            new Vector3(0.18f, 0.08f, 0f),
            new Vector3(0f, -0.10f, 0f),
            new Vector3(0f, 0.05f, -0.85f), // tail
        };
        m.triangles = new[]
        {
            0, 2, 1, 0, 1, 3, 0, 3, 2,
            4, 1, 2, 4, 3, 1, 4, 2, 3,
        };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildBirdWingMesh()
    {
        // Double-sided stylized gull wing extending along +X.
        var m = new Mesh { name = "Night Bird Wing", hideFlags = HideFlags.DontSave };
        m.vertices = new[]
        {
            new Vector3(0f, 0f, 0.25f),
            new Vector3(0f, 0f, -0.22f),
            new Vector3(0.85f, 0.06f, 0.14f),
            new Vector3(0.75f, 0.04f, -0.18f),
            new Vector3(1.65f, -0.04f, -0.12f),
        };
        m.triangles = new[]
        {
            0, 2, 1, 1, 2, 3, 2, 4, 3,
            0, 1, 2, 1, 3, 2, 2, 3, 4,
        };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Texture2D BuildSheetTexture(string[][] frames, string texName)
    {
        int w = frames[0][0].Length;
        int h = frames[0].Length;
        var tex = new Texture2D(w * frames.Length, h, TextureFormat.RGBA32, false)
        {
            name = texName,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave,
        };
        var pixels = new Color32[w * frames.Length * h];
        for (int f = 0; f < frames.Length; f++)
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            char c = frames[f][y][x];
            Color32 col = c == '#'
                ? new Color32(255, 255, 255, 255)
                : c == '+' ? new Color32(230, 240, 200, 175) : new Color32(0, 0, 0, 0);
            pixels[(h - 1 - y) * w * frames.Length + f * w + x] = col;
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static void Discard(Object asset)
    {
        if (asset == null) return;
        if (Application.isPlaying) Destroy(asset);
        else DestroyImmediate(asset);
    }
}
