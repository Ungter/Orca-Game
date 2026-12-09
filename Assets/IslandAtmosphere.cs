using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Elevates Moore Isle's nocturnal lighting & mood without altering any gameplay mechanics:
// - Volumetric golden-amber light cones & misty halos under every LampGlow streetlamp;
// - Gentle organic gaslight flicker on streetlamps and candle breathing on lit windows;
// - Pixel moths fluttering around streetlamp heads near the player (sheltering in heavy rain);
// - Spectral rim accents and spirit motes on key island landmarks (Orca statue, Panther's
//   gravestone, town fountain, harbor dock);
// - Warm flame halo and trailing golden embers when the player holds their lantern;
// - Ethereal cyan spirit sparkles trailing behind Orca's spirit.
[DisallowMultipleComponent]
public sealed class IslandAtmosphere : MonoBehaviour
{
    public const string HaloShaderPath = "Atmosphere/LampHalo";
    public const string ConeShaderPath = "Atmosphere/LampCone";

    public static IslandAtmosphere Current { get; private set; }

    public int DecoratedLampCount => lamps.Count;
    public int LandmarkLightCount => landmarkLights.Count;
    public ParticleSystem MothSystem => mothSystem;
    public ParticleSystem SpiritMotesSystem => spiritMotesSystem;
    public ParticleSystem EmberSystem => emberSystem;

    private sealed class LampEntry
    {
        public LampGlow Glow;
        public Light Light;
        public float BaseIntensity;
        public float Seed;
        public Vector3 HeadPos;
        public GameObject VisualRoot;
    }

    private sealed class WindowEntry
    {
        public Light Light;
        public float BaseIntensity;
        public float Seed;
    }

    private sealed class LandmarkLight
    {
        public Light Light;
        public float BaseIntensity;
        public float Speed;
        public float Amplitude;
        public float Phase;
        public Vector3 Anchor;
        public Color MoteColor;
        public bool EmitMotes;
    }

    // 4x3 2-frame flapping pixel moth.
    private static readonly string[][] MothFrames =
    {
        new[] { "#..#", ".##.", "...." },
        new[] { "....", ".##.", "#..#" },
    };

    // 3x3 pixel diamond mote / ember sparkle.
    private static readonly string[][] SparkleFrames =
    {
        new[] { ".+.", "+#+", ".+." },
        new[] { "...", ".#.", "..." },
    };

    private readonly List<LampEntry> lamps = new List<LampEntry>();
    private readonly List<WindowEntry> windows = new List<WindowEntry>();
    private readonly List<LandmarkLight> landmarkLights = new List<LandmarkLight>();
    private readonly List<GameObject> ownedObjects = new List<GameObject>();

    private Material haloMaterial;
    private Material coneMaterial;
    private Material dockHaloMaterial;
    private Material lanternHaloMaterial;
    private Material mothMaterial;
    private Material sparkleMaterial;
    private Texture2D mothTexture;
    private Texture2D sparkleTexture;
    private Mesh quadMesh;
    private Mesh coneMesh;

    private ParticleSystem mothSystem;
    private ParticleSystem spiritMotesSystem;
    private ParticleSystem emberSystem;

    private GameObject lanternHaloObj;
    private Transform player;
    private OrcaSpirit orca;
    private float nextScan;
    private float mothOwed;
    private float moteOwed;
    private float emberOwed;
    private float orcaTrailOwed;
    private Vector3 lastPlayerPos;
    private bool hasLastPlayerPos;
    private Vector3 lastOrcaPos;
    private bool hasLastOrcaPos;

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
        if (FindAnyObjectByType<CameraFollow>() != null && FindAnyObjectByType<IslandAtmosphere>() == null)
        {
            new GameObject("Island atmosphere", typeof(IslandAtmosphere));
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
        DecorateLamps();
        BuildLandmarkAccents();
        BuildParticles();
        BuildLanternHalo();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;

        // Restore original lamp & window intensities cleanly.
        foreach (LampEntry entry in lamps)
        {
            if (entry.Light != null) entry.Light.intensity = entry.BaseIntensity;
        }
        foreach (WindowEntry win in windows)
        {
            if (win.Light != null) win.Light.intensity = win.BaseIntensity;
        }
        foreach (GameObject go in ownedObjects)
        {
            Discard(go);
        }
        ownedObjects.Clear();

        Discard(haloMaterial);
        Discard(coneMaterial);
        Discard(dockHaloMaterial);
        Discard(lanternHaloMaterial);
        Discard(mothMaterial);
        Discard(sparkleMaterial);
        Discard(mothTexture);
        Discard(sparkleTexture);
        Discard(quadMesh);
        Discard(coneMesh);
    }

    private void Update()
    {
        if (PauseMenu.IsPaused) return;
        Step(Time.deltaTime, Time.time);
    }

    public void Step(float dt, float now)
    {
        if (dt <= 0f) return;
        if (player == null) player = Interactables.FindPlayer();

        if (now >= nextScan)
        {
            nextScan = now + 2f;
            ScanWindows();
            if (orca == null) orca = FindAnyObjectByType<OrcaSpirit>();
        }

        UpdateFlicker(now);
        UpdateLandmarkGlows(now);
        UpdateLanternAndOrca(dt, now);
        EmitMoths(dt);
        EmitLandmarkMotes(dt);
    }

    // Subtle organic sodium/gaslight waver on streetlamps and warm hearth breath on windows.
    private void UpdateFlicker(float now)
    {
        float windBoost = IslandWind.Current != null ? IslandWind.Current.Strength * 0.025f : 0f;
        foreach (LampEntry entry in lamps)
        {
            if (entry.Light == null || !entry.Light.isActiveAndEnabled) continue;
            float n = Mathf.PerlinNoise(now * 2.1f, entry.Seed) * 0.65f
                    + Mathf.PerlinNoise(now * 7.8f, entry.Seed + 19.3f) * 0.35f;
            float amp = 0.045f + windBoost;
            entry.Light.intensity = entry.BaseIntensity * (1f + (n - 0.5f) * 2f * amp);
        }

        foreach (WindowEntry win in windows)
        {
            if (win.Light == null || !win.Light.isActiveAndEnabled) continue;
            float wave = Mathf.PerlinNoise(now * 1.3f, win.Seed) * 0.7f
                       + Mathf.PerlinNoise(now * 4.7f, win.Seed + 7.1f) * 0.3f;
            win.Light.intensity = win.BaseIntensity * (0.92f + wave * 0.16f);
        }
    }

    private void UpdateLandmarkGlows(float now)
    {
        bool suppress = LighthouseMouseTrap.IsOpen;
        foreach (LandmarkLight lm in landmarkLights)
        {
            if (lm.Light == null) continue;
            lm.Light.enabled = !suppress;
            if (suppress) continue;
            float wave = Mathf.Sin(now * lm.Speed + lm.Phase) * 0.65f
                       + Mathf.Sin(now * lm.Speed * 2.3f + lm.Phase * 1.7f) * 0.35f;
            lm.Light.intensity = lm.BaseIntensity * (1f + wave * lm.Amplitude);
        }
    }

    private void UpdateLanternAndOrca(float dt, float now)
    {
        // Player held lantern warm halo + gentle rising golden ember sparks.
        PlayerLantern lantern = PlayerLantern.Current;
        bool holding = lantern != null && lantern.Equipped && lantern.Glow != null && lantern.Glow.enabled && !LighthouseMouseTrap.IsOpen;
        if (lanternHaloObj != null)
        {
            lanternHaloObj.SetActive(holding);
            if (holding)
            {
                lanternHaloObj.transform.position = lantern.Glow.transform.position;
                float pulse = 0.88f + Mathf.PerlinNoise(now * 5.2f, 2.3f) * 0.24f;
                lanternHaloObj.transform.localScale = Vector3.one * (0.95f * pulse);

                if (emberSystem != null && !TitleScreen.IsOpen)
                {
                    float speed = 0f;
                    if (player != null)
                    {
                        if (hasLastPlayerPos) speed = (player.position - lastPlayerPos).magnitude / Mathf.Max(dt, 1e-4f);
                        lastPlayerPos = player.position;
                        hasLastPlayerPos = true;
                    }
                    float rate = 1.6f + Mathf.Clamp(speed, 0f, 8f) * 1.1f;
                    emberOwed += rate * dt;
                    while (emberOwed >= 1f)
                    {
                        emberOwed -= 1f;
                        Vector3 wind = IslandWind.Current != null ? IslandWind.Current.Direction * (0.25f + IslandWind.Current.Strength * 0.9f) : Vector3.zero;
                        var ep = new ParticleSystem.EmitParams
                        {
                            position = lantern.Glow.transform.position + UnityEngine.Random.insideUnitSphere * 0.14f,
                            velocity = Vector3.up * UnityEngine.Random.Range(0.45f, 1.1f) + wind + UnityEngine.Random.insideUnitSphere * 0.15f,
                            startSize = UnityEngine.Random.Range(0.07f, 0.13f),
                            startLifetime = UnityEngine.Random.Range(0.75f, 1.45f),
                            startColor = new Color(1f, UnityEngine.Random.Range(0.62f, 0.85f), 0.28f, 0.95f),
                        };
                        emberSystem.Emit(ep, 1);
                    }
                }
            }
        }

        // Ethereal cyan sparkles drifting softly behind Orca's spirit.
        if (orca != null && orca.isActiveAndEnabled && spiritMotesSystem != null && !LighthouseMouseTrap.IsOpen)
        {
            Vector3 orcaPos = orca.transform.position;
            float orcaSpeed = 0f;
            if (hasLastOrcaPos) orcaSpeed = (orcaPos - lastOrcaPos).magnitude / Mathf.Max(dt, 1e-4f);
            lastOrcaPos = orcaPos;
            hasLastOrcaPos = true;

            float trailRate = 2.2f + Mathf.Clamp(orcaSpeed, 0f, 10f) * 1.4f;
            orcaTrailOwed += trailRate * dt;
            int emit = Mathf.Min((int)orcaTrailOwed, 4);
            orcaTrailOwed -= emit;
            for (int i = 0; i < emit; i++)
            {
                var sp = new ParticleSystem.EmitParams
                {
                    position = orcaPos + new Vector3(
                        UnityEngine.Random.Range(-0.55f, 0.55f),
                        UnityEngine.Random.Range(0.05f, 0.95f),
                        UnityEngine.Random.Range(-0.55f, 0.55f)),
                    velocity = Vector3.up * UnityEngine.Random.Range(0.12f, 0.45f) + UnityEngine.Random.insideUnitSphere * 0.15f,
                    startSize = UnityEngine.Random.Range(0.08f, 0.15f),
                    startLifetime = UnityEngine.Random.Range(0.9f, 1.8f),
                    startColor = new Color(0.55f, 0.88f, 1f, 0.82f),
                };
                spiritMotesSystem.Emit(sp, 1);
            }
        }
    }

    private void EmitMoths(float dt)
    {
        if (mothSystem == null || lamps.Count == 0 || LighthouseMouseTrap.IsOpen) return;
        // Moths tuck away under lantern hoods when rain picks up.
        float rain = IslandWeather.Current != null ? IslandWeather.Current.RainIntensity : 0f;
        float activity = Mathf.Clamp01(1f - rain * 1.8f);
        if (activity <= 0.05f) return;

        Vector3 focus = player != null ? player.position : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);
        mothOwed += 4.5f * activity * dt;
        int emit = Mathf.Min((int)mothOwed, 4);
        mothOwed -= emit;
        if (emit <= 0) return;

        for (int i = 0; i < emit; i++)
        {
            LampEntry picked = PickNearLamp(focus, 46f);
            if (picked == null) break;
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float radius = UnityEngine.Random.Range(0.6f, 2.2f);
            Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, UnityEngine.Random.Range(-0.9f, 0.5f), Mathf.Sin(angle) * radius);
            Vector3 tangent = new Vector3(-Mathf.Sin(angle), UnityEngine.Random.Range(-0.25f, 0.35f), Mathf.Cos(angle));
            var mp = new ParticleSystem.EmitParams
            {
                position = picked.HeadPos + offset,
                velocity = tangent * UnityEngine.Random.Range(0.7f, 1.6f),
                startSize = UnityEngine.Random.Range(0.11f, 0.18f),
                startLifetime = UnityEngine.Random.Range(1.8f, 3.4f),
                startColor = new Color(1f, 0.84f, 0.55f, 0.88f),
            };
            mothSystem.Emit(mp, 1);
        }
    }

    private void EmitLandmarkMotes(float dt)
    {
        if (spiritMotesSystem == null || landmarkLights.Count == 0 || LighthouseMouseTrap.IsOpen) return;
        Vector3 focus = player != null ? player.position : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);
        moteOwed += 4.2f * dt;
        int emit = Mathf.Min((int)moteOwed, 4);
        moteOwed -= emit;
        if (emit <= 0) return;

        for (int i = 0; i < emit; i++)
        {
            LandmarkLight lm = landmarkLights[UnityEngine.Random.Range(0, landmarkLights.Count)];
            if (!lm.EmitMotes) continue;
            if ((lm.Anchor - focus).sqrMagnitude > 70f * 70f) continue;

            var mp = new ParticleSystem.EmitParams
            {
                position = lm.Anchor + new Vector3(
                    UnityEngine.Random.Range(-2.6f, 2.6f),
                    UnityEngine.Random.Range(-0.6f, 2.4f),
                    UnityEngine.Random.Range(-2.6f, 2.6f)),
                velocity = Vector3.up * UnityEngine.Random.Range(0.28f, 0.72f) + UnityEngine.Random.insideUnitSphere * 0.18f,
                startSize = UnityEngine.Random.Range(0.10f, 0.20f),
                startLifetime = UnityEngine.Random.Range(2.4f, 4.4f),
                startColor = lm.MoteColor,
            };
            spiritMotesSystem.Emit(mp, 1);
        }
    }

    private LampEntry PickNearLamp(Vector3 focus, float maxDist)
    {
        float maxSqr = maxDist * maxDist;
        LampEntry chosen = null;
        int seen = 0;
        for (int i = 0; i < lamps.Count; i++)
        {
            if ((lamps[i].HeadPos - focus).sqrMagnitude > maxSqr) continue;
            seen++;
            if (UnityEngine.Random.Range(0, seen) == 0) chosen = lamps[i];
        }
        return chosen;
    }

    private void DecorateLamps()
    {
        foreach (LampGlow glow in FindObjectsByType<LampGlow>())
        {
            if (glow == null || !glow.TryGetComponent(out Light light)) continue;
            Vector3 pos = glow.transform.position;

            // Measure height to ground under each streetlamp so the volumetric cone kisses the pavement.
            float coneHeight = 14f;
            if (Physics.Raycast(pos + Vector3.down * 0.6f, Vector3.down, out RaycastHit hit, 32f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                coneHeight = Mathf.Clamp(hit.distance + 0.8f, 4f, 22f);
            }

            var visualRoot = new GameObject("Lamp Volumetric (" + (glow.transform.parent != null ? glow.transform.parent.name : glow.name) + ")");
            visualRoot.transform.SetParent(transform, false);
            visualRoot.transform.position = pos;
            ownedObjects.Add(visualRoot);

            // Soft camera-facing amber mist halo around the glowing lantern head.
            var haloGo = new GameObject("Halo");
            haloGo.transform.SetParent(visualRoot.transform, false);
            haloGo.transform.localScale = Vector3.one * 7.2f;
            AttachMesh(haloGo, quadMesh, haloMaterial);

            // Gossamer downward volumetric light cone.
            var coneGo = new GameObject("Cone");
            coneGo.transform.SetParent(visualRoot.transform, false);
            coneGo.transform.localPosition = new Vector3(0f, -0.35f, 0f);
            coneGo.transform.localScale = new Vector3(coneHeight * 0.48f, coneHeight, coneHeight * 0.48f);
            AttachMesh(coneGo, coneMesh, coneMaterial);

            lamps.Add(new LampEntry
            {
                Glow = glow,
                Light = light,
                BaseIntensity = light.intensity,
                Seed = (pos.x * 0.17f + pos.z * 0.31f) % 97f + 13.7f,
                HeadPos = pos,
                VisualRoot = visualRoot,
            });
        }
    }

    private void ScanWindows()
    {
        foreach (WindowLamp wl in FindObjectsByType<WindowLamp>())
        {
            if (wl == null || wl.Glow == null) continue;
            bool exists = false;
            for (int i = 0; i < windows.Count; i++)
            {
                if (windows[i].Light == wl.Glow) { exists = true; break; }
            }
            if (exists) continue;
            Vector3 p = wl.Glow.transform.position;
            windows.Add(new WindowEntry
            {
                Light = wl.Glow,
                BaseIntensity = wl.Glow.intensity,
                Seed = (p.x * 0.23f + p.z * 0.41f) % 83f + 5.1f,
            });
        }
    }

    private void BuildLandmarkAccents()
    {
        // 1. Orca / Dolphin Statue: spectral azure rim glow so the centerpiece reads dramatically at night.
        GameObject statue = FindByName("DolphinStatue");
        if (statue != null)
        {
            Vector3 center = BoundsCenter(statue, statue.transform.position);
            Vector3 lightPos = center + new Vector3(-5.2f, 5.0f, -5.0f);
            AddLandmarkLight("Statue Spectral Rim", lightPos, new Color(0.42f, 0.78f, 1f), 20f, 24f, 0.85f, 0.14f,
                center + Vector3.down * 2.5f, new Color(0.48f, 0.86f, 1f, 0.82f), true);
        }

        // 2. Panther's Gravestone: hushed eerie violet-blue spirit glow & floating wisps.
        GameObject grave = FindByName("graveStone1");
        if (grave != null)
        {
            Vector3 center = BoundsCenter(grave, grave.transform.position);
            AddLandmarkLight("Gravestone Spirit Glow", center + new Vector3(0f, 1.6f, -1.2f),
                new Color(0.56f, 0.62f, 1f), 9.5f, 11f, 0.65f, 0.18f,
                center + Vector3.up * 0.4f, new Color(0.68f, 0.72f, 1f, 0.75f), true);
        }

        // 3. Town Square Fountain: shimmering moonlit water caustic bounce across the plaza stones.
        GameObject fountain = FindByName("Fountain Water");
        if (fountain != null)
        {
            Vector3 pos = fountain.transform.position;
            AddLandmarkLight("Fountain Water Shimmer", pos + Vector3.down * 4.5f,
                new Color(0.46f, 0.74f, 0.98f), 14f, 14f, 3.2f, 0.16f,
                pos + Vector3.down * 5.5f, new Color(0.72f, 0.90f, 1f, 0.55f), false);
        }

        // 4. Harbor Dock: warm amber dockside lantern beacon welcoming returning boats.
        GameObject dock = FindByName("IslandDemo:Dock");
        if (dock != null && dock.TryGetComponent(out Renderer dockRend))
        {
            Bounds b = dockRend.bounds;
            Vector3 pierBeacon = new Vector3(b.max.x - 2.5f, b.max.y + 3.4f, b.center.z);
            AddLandmarkLight("Dock Harbor Beacon", pierBeacon, new Color(1f, 0.68f, 0.30f), 18f, 16f, 1.4f, 0.10f,
                pierBeacon, Color.clear, false);
            var haloGo = new GameObject("Dock Beacon Halo");
            haloGo.transform.SetParent(transform, false);
            haloGo.transform.position = pierBeacon;
            haloGo.transform.localScale = Vector3.one * 4.2f;
            AttachMesh(haloGo, quadMesh, dockHaloMaterial);
            ownedObjects.Add(haloGo);
        }
    }

    private void AddLandmarkLight(string objName, Vector3 pos, Color color, float intensity, float range,
        float speed, float amp, Vector3 moteAnchor, Color moteColor, bool emitMotes)
    {
        var go = new GameObject(objName);
        go.transform.SetParent(transform, false);
        go.transform.position = pos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        ownedObjects.Add(go);

        landmarkLights.Add(new LandmarkLight
        {
            Light = l,
            BaseIntensity = intensity,
            Speed = speed,
            Amplitude = amp,
            Phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
            Anchor = moteAnchor,
            MoteColor = moteColor,
            EmitMotes = emitMotes,
        });
    }

    private void BuildLanternHalo()
    {
        lanternHaloObj = new GameObject("Player Lantern Halo");
        lanternHaloObj.transform.SetParent(transform, false);
        AttachMesh(lanternHaloObj, quadMesh, lanternHaloMaterial);
        lanternHaloObj.SetActive(false);
        ownedObjects.Add(lanternHaloObj);
    }

    private void BuildParticles()
    {
        mothTexture = BuildSheetTexture(MothFrames, "Lamp Moths");
        sparkleTexture = BuildSheetTexture(SparkleFrames, "Spirit Sparkles");

        Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");

        mothMaterial = new Material(particleShader) { name = "Lamp Moths Mat", hideFlags = HideFlags.DontSave };
        SetupAdditiveOrTransparentParticle(mothMaterial, mothTexture, false);

        sparkleMaterial = new Material(particleShader) { name = "Atmosphere Sparkle Mat", hideFlags = HideFlags.DontSave };
        SetupAdditiveOrTransparentParticle(sparkleMaterial, sparkleTexture, true);

        // 1. Pixel moths fluttering around streetlamps.
        mothSystem = CreateParticleSystem("Lamp Moths", 140, mothMaterial);
        var mothNoise = mothSystem.noise;
        mothNoise.enabled = true;
        mothNoise.strength = 1.6f;
        mothNoise.frequency = 1.8f;
        mothNoise.scrollSpeed = 1.2f;
        mothNoise.quality = ParticleSystemNoiseQuality.Low;
        var mothSheet = mothSystem.textureSheetAnimation;
        mothSheet.enabled = true;
        mothSheet.numTilesX = 2;
        mothSheet.numTilesY = 1;
        mothSheet.cycleCount = 14;
        mothSheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
        SetFadeCurve(mothSystem, 0.15f, 0.8f);

        // 2. Spectral motes around statue, gravestone, and Orca spirit.
        spiritMotesSystem = CreateParticleSystem("Spirit Motes", 180, sparkleMaterial);
        var moteNoise = spiritMotesSystem.noise;
        moteNoise.enabled = true;
        moteNoise.strength = 0.45f;
        moteNoise.frequency = 0.65f;
        moteNoise.scrollSpeed = 0.35f;
        moteNoise.quality = ParticleSystemNoiseQuality.Low;
        var moteSheet = spiritMotesSystem.textureSheetAnimation;
        moteSheet.enabled = true;
        moteSheet.numTilesX = 2;
        moteSheet.numTilesY = 1;
        moteSheet.cycleCount = 4;
        moteSheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
        SetFadeCurve(spiritMotesSystem, 0.2f, 0.72f);

        // 3. Golden embers rising from the player's held lantern.
        emberSystem = CreateParticleSystem("Lantern Embers", 100, sparkleMaterial);
        var emberNoise = emberSystem.noise;
        emberNoise.enabled = true;
        emberNoise.strength = 0.55f;
        emberNoise.frequency = 1.1f;
        emberNoise.scrollSpeed = 0.6f;
        emberNoise.quality = ParticleSystemNoiseQuality.Low;
        SetFadeCurve(emberSystem, 0.1f, 0.55f);
    }

    private void BuildAssets()
    {
        Shader haloShader = Resources.Load<Shader>(HaloShaderPath) ?? Shader.Find("Orca/Lamp Halo") ?? Shader.Find("Sprites/Default");
        haloMaterial = new Material(haloShader) { name = "Streetlamp Halo", hideFlags = HideFlags.DontSave };
        haloMaterial.SetColor("_Color", new Color(1.0f, 0.64f, 0.24f, 1f));
        haloMaterial.SetFloat("_Intensity", 0.72f);
        haloMaterial.SetFloat("_Falloff", 3.2f);
        haloMaterial.SetFloat("_SoftDepth", 1.1f);
        haloMaterial.SetFloat("_NearFade", 2.0f);
        haloMaterial.SetFloat("_WeatherBoost", 0.9f);

        dockHaloMaterial = new Material(haloShader) { name = "Dock Beacon Halo Mat", hideFlags = HideFlags.DontSave };
        dockHaloMaterial.SetColor("_Color", new Color(1.0f, 0.68f, 0.28f, 1f));
        dockHaloMaterial.SetFloat("_Intensity", 0.55f);
        dockHaloMaterial.SetFloat("_Falloff", 3.1f);
        dockHaloMaterial.SetFloat("_SoftDepth", 1.0f);
        dockHaloMaterial.SetFloat("_NearFade", 1.5f);
        dockHaloMaterial.SetFloat("_WeatherBoost", 0.8f);

        lanternHaloMaterial = new Material(haloShader) { name = "Player Lantern Halo Mat", hideFlags = HideFlags.DontSave };
        lanternHaloMaterial.SetColor("_Color", new Color(1.0f, 0.72f, 0.32f, 1f));
        lanternHaloMaterial.SetFloat("_Intensity", 0.34f);
        lanternHaloMaterial.SetFloat("_Falloff", 3.8f);
        lanternHaloMaterial.SetFloat("_SoftDepth", 0.4f);
        lanternHaloMaterial.SetFloat("_NearFade", 0.8f);
        lanternHaloMaterial.SetFloat("_WeatherBoost", 0.5f);

        Shader coneShader = Resources.Load<Shader>(ConeShaderPath) ?? Shader.Find("Orca/Lamp Cone") ?? Shader.Find("Sprites/Default");
        coneMaterial = new Material(coneShader) { name = "Streetlamp Volumetric Cone", hideFlags = HideFlags.DontSave };
        coneMaterial.SetColor("_Color", new Color(1.0f, 0.64f, 0.25f, 1f));
        coneMaterial.SetFloat("_Intensity", 0.16f);
        coneMaterial.SetFloat("_EdgePower", 2.2f);
        coneMaterial.SetFloat("_VerticalPower", 1.85f);
        coneMaterial.SetFloat("_SoftDepth", 2.0f);
        coneMaterial.SetFloat("_NearFade", 2.8f);
        coneMaterial.SetFloat("_WeatherBoost", 1.45f);

        quadMesh = BuildQuadMesh();
        coneMesh = BuildConeMesh(18, 0.08f, 1.0f);
    }

    private static void SetupAdditiveOrTransparentParticle(Material mat, Texture2D tex, bool additive)
    {
        mat.mainTexture = tex;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (additive) mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent + 8;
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

    private static void AttachMesh(GameObject go, Mesh mesh, Material mat)
    {
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private static Mesh BuildQuadMesh()
    {
        var m = new Mesh { name = "Atmosphere Halo Quad", hideFlags = HideFlags.DontSave };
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

    // Open-ended tapered frustum running from y = 0 (top, radius topR) down to y = -1 (bottom, radius botR).
    private static Mesh BuildConeMesh(int segments, float topR, float botR)
    {
        int vertCount = (segments + 1) * 2;
        var verts = new Vector3[vertCount];
        var normals = new Vector3[vertCount];
        var uvs = new Vector2[vertCount];
        var tris = new int[segments * 6];
        float slopeY = (botR - topR);

        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float angle = u * Mathf.PI * 2f;
            float c = Mathf.Cos(angle);
            float s = Mathf.Sin(angle);
            Vector3 normal = new Vector3(c, slopeY, s).normalized;

            int topIdx = i * 2;
            int botIdx = topIdx + 1;
            verts[topIdx] = new Vector3(c * topR, 0f, s * topR);
            verts[botIdx] = new Vector3(c * botR, -1f, s * botR);
            normals[topIdx] = normal;
            normals[botIdx] = normal;
            uvs[topIdx] = new Vector2(u, 1f);
            uvs[botIdx] = new Vector2(u, 0f);

            if (i < segments)
            {
                int t = i * 6;
                tris[t] = topIdx;
                tris[t + 1] = topIdx + 2;
                tris[t + 2] = botIdx;
                tris[t + 3] = botIdx;
                tris[t + 4] = topIdx + 2;
                tris[t + 5] = botIdx + 2;
            }
        }

        var m = new Mesh { name = "Streetlamp Volumetric Cone", hideFlags = HideFlags.DontSave };
        m.vertices = verts;
        m.normals = normals;
        m.uv = uvs;
        m.triangles = tris;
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
                : c == '+' ? new Color32(220, 232, 255, 165) : new Color32(0, 0, 0, 0);
            pixels[(h - 1 - y) * w * frames.Length + f * w + x] = col;
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static GameObject FindByName(string objName)
    {
        GameObject direct = GameObject.Find(objName);
        if (direct != null) return direct;
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (t.name == objName) return t.gameObject;
        }
        return null;
    }

    private static Vector3 BoundsCenter(GameObject go, Vector3 fallback)
    {
        Renderer r = go.GetComponentInChildren<Renderer>();
        return r != null ? r.bounds.center : fallback;
    }

    private static void Discard(Object asset)
    {
        if (asset == null) return;
        if (Application.isPlaying) Destroy(asset);
        else DestroyImmediate(asset);
    }
}
