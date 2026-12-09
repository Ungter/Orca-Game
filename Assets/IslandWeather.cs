using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Dynamic nocturnal maritime weather for Moore Isle. Cycles smoothly between clear moonlit skies,
// haunted coastal fog, moody light drizzle, and passing sea squalls with crisp pixel-art rain,
// ground splash ripples, low-lying depth-faded mist banks, surface wetness sheen, and rare
// distant sheet lightning over the sea.
//
// Respects TitleScreen and LighthouseMouseTrap (never fighting their fog or moon overrides),
// couples naturally with IslandWind (rain slants with the wind; squalls trigger gusts), and
// broadcasts global shader parameters (_IslandWetness, _SkyCloudBoost, _SkyMistHalo,
// _LightningFlash, _LightningDir, _SkyMoonDir, _FogWeatherFactor) for the skybox, lit sprites,
// volumetric lamp halos, and ambient audio.
[DisallowMultipleComponent]
public sealed class IslandWeather : MonoBehaviour
{
    public enum WeatherState
    {
        ClearNight,
        CoastalMist,
        LightDrizzle,
        SeaSquall,
    }

    public const string RainShaderPath = "Weather/PixelRain";
    public const string MistShaderPath = "Weather/GroundMist";

    public static IslandWeather Current { get; private set; }

    // Invoked when a distant lightning bolt finishes flashing so IslandAmbience can rumble thunder
    // after a realistic distance delay (seconds).
    public static event Action<float, float> OnThunderCue;

    // 0..1 continuous atmospheric channels.
    public WeatherState TargetState { get; private set; } = WeatherState.CoastalMist;
    public float RainIntensity { get; private set; }
    public float MistIntensity { get; private set; } = 0.45f;
    public float CloudBoost { get; private set; } = 0.25f;
    public float Wetness { get; private set; }
    public float LightningFlash { get; private set; }
    public Vector3 LightningDirection { get; private set; } = new Vector3(0.6f, 0.28f, 0.75f);
    public float FogMultiplier { get; private set; } = 1f;

    public ParticleSystem RainSystem => rainSystem;
    public ParticleSystem SplashSystem => splashSystem;
    public ParticleSystem MistSystem => mistSystem;

    // Global shader property IDs.
    private static readonly int SkyMoonDirId = Shader.PropertyToID("_SkyMoonDir");
    private static readonly int SkyCloudBoostId = Shader.PropertyToID("_SkyCloudBoost");
    private static readonly int SkyMistHaloId = Shader.PropertyToID("_SkyMistHalo");
    private static readonly int IslandWetnessId = Shader.PropertyToID("_IslandWetness");
    private static readonly int LightningFlashId = Shader.PropertyToID("_LightningFlash");
    private static readonly int LightningDirId = Shader.PropertyToID("_LightningDir");
    private static readonly int FogWeatherFactorId = Shader.PropertyToID("_FogWeatherFactor");

    // Crisp horizontal pixel raindrop streak (Unity Stretch billboard aligns the leading tip at U=0
    // and the trailing tail toward U=1, so the bright head falls downward with a soft tail above).
    private static readonly string[] RainBitmap =
    {
        "........",
        "#####++.",
        "........",
    };

    // 3-frame expanding pixel splash crown on the ground.
    private static readonly string[][] SplashFrames =
    {
        new[] { ".......", ".......", "...#...", "..###..", ".......", ".......", "......." },
        new[] { ".......", "..#.#..", ".#...#.", "#..+..#", ".......", ".......", "......." },
        new[] { ".#...#.", ".......", "#.....#", ".......", ".......", ".......", "......." },
    };

    private const float TransitionRate = 1f / 16f;
    private const float WetAccumulateRate = 1f / 18f;
    private const float DryRate = 1f / 45f;
    private const float RainRadius = 26f;
    private const float RainSpawnHeight = 20f;
    private const float RainFallSpeed = 16.5f;
    private const float SplashRadius = 20f;
    private const float MistRadius = 38f;

    // Opening cycle gives the player a taste of coastal mist and gentle drizzle early on,
    // then drifts organically through calm moonlit spells, fog, drizzle, and rare sea squalls.
    private static readonly WeatherState[] CycleOrder =
    {
        WeatherState.CoastalMist,
        WeatherState.LightDrizzle,
        WeatherState.ClearNight,
        WeatherState.CoastalMist,
        WeatherState.SeaSquall,
        WeatherState.LightDrizzle,
        WeatherState.ClearNight,
    };

    private Transform player;
    private ParticleSystem rainSystem;
    private ParticleSystem splashSystem;
    private ParticleSystem mistSystem;
    private Material rainMaterial;
    private Material splashMaterial;
    private Material mistMaterial;
    private Texture2D rainTexture;
    private Texture2D splashTexture;

    private int cycleIndex;
    private float stateTimer = 38f;
    private float rainOwed;
    private float splashOwed;
    private float mistOwed;
    private float nextLightning = 14f;
    private float lightningTime = -10f;
    private float lightningStrength;
    private bool lightningDoublePulse;
    private float nextSquallGust = 6f;

    private bool baseCaptured;
    private float baseFogDensity;
    private Light baseMoon;
    private float baseMoonIntensity;
    private bool atmosphereOwned;
    private float windAngleSeed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Current = null;
        OnThunderCue = null;
        ResetShaderGlobals();
    }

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
        if (FindAnyObjectByType<CameraFollow>() != null && FindAnyObjectByType<IslandWeather>() == null)
        {
            new GameObject("Island weather", typeof(IslandWeather));
        }
    }

    public static void ResetShaderGlobals()
    {
        Shader.SetGlobalFloat(SkyCloudBoostId, 0f);
        Shader.SetGlobalFloat(SkyMistHaloId, 0f);
        Shader.SetGlobalFloat(IslandWetnessId, 0f);
        Shader.SetGlobalFloat(LightningFlashId, 0f);
        Shader.SetGlobalFloat(FogWeatherFactorId, 0f);
    }

    // Target atmosphere parameters for each weather state.
    public static void StateTargets(WeatherState state, out float rain, out float mist, out float cloudBoost, out float fogMult)
    {
        switch (state)
        {
            case WeatherState.ClearNight:
                rain = 0f;
                mist = 0.22f;
                cloudBoost = -0.10f;
                fogMult = 0.94f;
                break;
            case WeatherState.CoastalMist:
                rain = 0f;
                mist = 0.82f;
                cloudBoost = 0.35f;
                fogMult = 1.24f;
                break;
            case WeatherState.LightDrizzle:
                rain = 0.45f;
                mist = 0.60f;
                cloudBoost = 0.65f;
                fogMult = 1.16f;
                break;
            case WeatherState.SeaSquall:
                rain = 1.0f;
                mist = 0.85f;
                cloudBoost = 0.95f;
                fogMult = 1.32f;
                break;
            default:
                rain = 0f;
                mist = 0.3f;
                cloudBoost = 0f;
                fogMult = 1f;
                break;
        }
    }

    // Lightning double-flicker envelope: crisp primary peak followed by an optional weaker restrike.
    public static float EvaluateLightningEnvelope(float elapsed, bool doublePulse)
    {
        if (elapsed < 0f || elapsed > 0.55f) return 0f;
        float first = Mathf.Exp(-elapsed * 16f) * Mathf.Clamp01(elapsed / 0.025f);
        float second = 0f;
        if (doublePulse && elapsed >= 0.14f)
        {
            float e2 = elapsed - 0.14f;
            second = 0.68f * Mathf.Exp(-e2 * 13f) * Mathf.Clamp01(e2 / 0.02f);
        }
        return Mathf.Clamp01(Mathf.Max(first, second));
    }

    private void Awake()
    {
        Current = this;
        windAngleSeed = UnityEngine.Random.Range(0f, 360f);
        TargetState = CycleOrder[0];
        StateTargets(TargetState, out float r, out float m, out float c, out float f);
        RainIntensity = r;
        MistIntensity = m;
        CloudBoost = c;
        FogMultiplier = f;
    }

    public void Start()
    {
        if (rainSystem != null) return;
        player = Interactables.FindPlayer();
        BuildParticles();
        PushGlobals();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
        RestoreSceneAtmosphere();
        ResetShaderGlobals();
        Discard(rainMaterial);
        Discard(splashMaterial);
        Discard(mistMaterial);
        Discard(rainTexture);
        Discard(splashTexture);
    }

    // Forces a weather state immediately or smoothly (useful for tests and verification).
    public void SetState(WeatherState state, bool instant = false)
    {
        TargetState = state;
        stateTimer = state == WeatherState.SeaSquall ? 50f : 75f;
        if (!instant) return;
        StateTargets(state, out float r, out float m, out float c, out float f);
        RainIntensity = r;
        MistIntensity = m;
        CloudBoost = c;
        FogMultiplier = f;
        Wetness = r > 0.05f ? Mathf.Clamp01(0.35f + r * 0.65f) : 0f;
        PushGlobals();
    }

    // Triggers a distant sheet lightning flash across the horizon storm clouds.
    public void TriggerLightning(float strength = 1f)
    {
        float yaw = UnityEngine.Random.Range(0f, 360f) * Mathf.Deg2Rad;
        LightningDirection = new Vector3(Mathf.Cos(yaw), UnityEngine.Random.Range(0.22f, 0.42f), Mathf.Sin(yaw)).normalized;
        lightningTime = 0f;
        lightningStrength = Mathf.Clamp(strength, 0.35f, 1.35f);
        lightningDoublePulse = UnityEngine.Random.value < 0.68f;
        float distanceDelay = UnityEngine.Random.Range(1.4f, 3.6f);
        OnThunderCue?.Invoke(distanceDelay, lightningStrength);
    }

    private void Update()
    {
        if (PauseMenu.IsPaused) return;
        Step(Time.deltaTime);
    }

    public void Step(float dt)
    {
        if (dt <= 0f) return;
        if (player == null) player = Interactables.FindPlayer();

        // Advance organic weather cycle during gameplay (paused while on title screen).
        if (!TitleScreen.IsOpen && !LighthouseMouseTrap.IsOpen)
        {
            stateTimer -= dt;
            if (stateTimer <= 0f)
            {
                cycleIndex = (cycleIndex + 1) % CycleOrder.Length;
                TargetState = CycleOrder[cycleIndex];
                stateTimer = TargetState == WeatherState.SeaSquall
                    ? UnityEngine.Random.Range(42f, 64f)
                    : UnityEngine.Random.Range(62f, 95f);
            }
        }

        StateTargets(TargetState, out float targetRain, out float targetMist, out float targetCloud, out float targetFogMult);
        float step = TransitionRate * dt;
        RainIntensity = Mathf.MoveTowards(RainIntensity, targetRain, step);
        MistIntensity = Mathf.MoveTowards(MistIntensity, targetMist, step);
        CloudBoost = Mathf.MoveTowards(CloudBoost, targetCloud, step);
        FogMultiplier = Mathf.MoveTowards(FogMultiplier, targetFogMult, step * 0.5f);

        if (RainIntensity > 0.05f)
        {
            Wetness = Mathf.MoveTowards(Wetness, Mathf.Clamp01(0.25f + RainIntensity * 0.75f), WetAccumulateRate * RainIntensity * dt);
        }
        else
        {
            Wetness = Mathf.MoveTowards(Wetness, 0f, DryRate * dt);
        }

        // Sea squalls occasionally kick up gusts in IslandWind and flash distant sheet lightning.
        if (RainIntensity > 0.65f && !TitleScreen.IsOpen && !LighthouseMouseTrap.IsOpen)
        {
            nextSquallGust -= dt;
            if (nextSquallGust <= 0f)
            {
                nextSquallGust = UnityEngine.Random.Range(8f, 15f);
                if (IslandWind.Current != null)
                {
                    IslandWind.Current.StartGust(UnityEngine.Random.Range(4f, 7f), UnityEngine.Random.Range(0.75f, 1f));
                }
            }

            nextLightning -= dt;
            if (nextLightning <= 0f)
            {
                nextLightning = UnityEngine.Random.Range(14f, 28f);
                TriggerLightning(UnityEngine.Random.Range(0.65f, 1.05f));
            }
        }

        if (lightningTime >= 0f)
        {
            lightningTime += dt;
            LightningFlash = EvaluateLightningEnvelope(lightningTime, lightningDoublePulse) * lightningStrength;
            if (lightningTime > 0.6f)
            {
                lightningTime = -10f;
                LightningFlash = 0f;
            }
        }
        else
        {
            LightningFlash = 0f;
        }

        ApplySceneAtmosphere();
        PushGlobals();
        EmitWeatherParticles(dt);
    }

    // Modulates scene fog & moonlight subtly during open exploration, yielding completely to
    // TitleScreen and LighthouseMouseTrap whenever either owns the atmosphere.
    private void ApplySceneAtmosphere()
    {
        bool externalOwner = TitleScreen.IsOpen || LighthouseMouseTrap.IsOpen;
        if (externalOwner)
        {
            if (atmosphereOwned)
            {
                RestoreSceneAtmosphere();
            }
            return;
        }

        if (!baseCaptured)
        {
            baseFogDensity = RenderSettings.fogDensity;
            baseMoon = RenderSettings.sun;
            if (baseMoon == null)
            {
                foreach (Light l in FindObjectsByType<Light>())
                {
                    if (l.type == LightType.Directional) { baseMoon = l; break; }
                }
            }
            baseMoonIntensity = baseMoon != null ? baseMoon.intensity : 1f;
            baseCaptured = true;
        }

        atmosphereOwned = true;
        // Subtle breathing wave on top of the weather fog multiplier so the island feels alive.
        float breathe = 1f + Mathf.Sin(Time.time * 0.22f) * 0.045f;
        RenderSettings.fogDensity = baseFogDensity * FogMultiplier * breathe;

        if (baseMoon != null)
        {
            // Cloud cover gently dims moonlight slightly; distant sheet lightning spikes it momentarily.
            float cloudDim = Mathf.Lerp(1.04f, 0.80f, Mathf.Clamp01(CloudBoost));
            float flashBoost = LightningFlash * 1.15f;
            baseMoon.intensity = baseMoonIntensity * cloudDim + flashBoost;
        }
    }

    private void RestoreSceneAtmosphere()
    {
        if (!baseCaptured || !atmosphereOwned) return;
        atmosphereOwned = false;
        RenderSettings.fogDensity = baseFogDensity;
        if (baseMoon != null) baseMoon.intensity = baseMoonIntensity;
    }

    private void PushGlobals()
    {
        Light moon = baseMoon != null ? baseMoon : RenderSettings.sun;
        if (moon != null)
        {
            Vector3 moonDir = -moon.transform.forward;
            Shader.SetGlobalVector(SkyMoonDirId, new Vector4(moonDir.x, moonDir.y, moonDir.z, 0f));
        }
        Shader.SetGlobalFloat(SkyCloudBoostId, CloudBoost);
        Shader.SetGlobalFloat(SkyMistHaloId, Mathf.Clamp01(MistIntensity * 0.85f + RainIntensity * 0.4f));
        Shader.SetGlobalFloat(IslandWetnessId, Wetness);
        Shader.SetGlobalFloat(LightningFlashId, LightningFlash);
        Shader.SetGlobalVector(LightningDirId, new Vector4(LightningDirection.x, LightningDirection.y, LightningDirection.z, 0f));
        Shader.SetGlobalFloat(FogWeatherFactorId, Mathf.Clamp01(MistIntensity * 0.7f + RainIntensity * 0.55f));
    }

    private void EmitWeatherParticles(float dt)
    {
        if (rainSystem == null) return;
        Vector3 anchor = FocusPoint();
        Vector3 windDir = IslandWind.Current != null
            ? IslandWind.Current.Direction
            : Quaternion.Euler(0f, windAngleSeed, 0f) * Vector3.forward;
        float windStrength = IslandWind.Current != null ? IslandWind.Current.Strength : 0.2f;

        // Reduce visual rain clutter on the title orbit or final eagle-eye hex puzzle.
        float viewScale = TitleScreen.IsOpen ? 0.2f : LighthouseMouseTrap.IsOpen ? 0.25f : 1f;
        float effectiveRain = RainIntensity * viewScale;

        // 1. Crisp pixel rain streaks tilted by the island wind.
        if (effectiveRain > 0.02f)
        {
            Vector3 dropVelocity = windDir * (1.2f + windStrength * 5.8f) + Vector3.down * RainFallSpeed;
            float rate = Mathf.Lerp(55f, 340f, effectiveRain);
            rainOwed += rate * dt;
            int emitCount = Mathf.Min((int)rainOwed, 48);
            rainOwed -= emitCount;

            for (int i = 0; i < emitCount; i++)
            {
                Vector2 disc = UnityEngine.Random.insideUnitCircle * RainRadius;
                // Bias spawn upwind slightly so angled rain fills the player's field of view evenly.
                Vector3 spawn = anchor
                    + new Vector3(disc.x, RainSpawnHeight + UnityEngine.Random.Range(-2f, 4f), disc.y)
                    - windDir * (windStrength * 3.5f);
                var p = new ParticleSystem.EmitParams
                {
                    position = spawn,
                    velocity = dropVelocity * UnityEngine.Random.Range(0.92f, 1.12f),
                    startSize = UnityEngine.Random.Range(0.065f, 0.11f),
                    startLifetime = UnityEngine.Random.Range(1.1f, 1.55f),
                    startColor = new Color(0.75f, 0.86f, 1f, UnityEngine.Random.Range(0.32f, 0.68f) * Mathf.Clamp01(effectiveRain * 1.4f)),
                };
                rainSystem.Emit(p, 1);
            }

            // 2. Pixel ground splash ripples around the player (budgeted raycasts onto surfaces).
            if (splashSystem != null && !TitleScreen.IsOpen && !LighthouseMouseTrap.IsOpen)
            {
                float splashRate = Mathf.Lerp(14f, 82f, effectiveRain);
                splashOwed += splashRate * dt;
                int splashes = Mathf.Min((int)splashOwed, 12);
                splashOwed -= splashes;
                for (int i = 0; i < splashes; i++)
                {
                    Vector2 disc = UnityEngine.Random.insideUnitCircle * SplashRadius;
                    Vector3 probe = new Vector3(anchor.x + disc.x, anchor.y + 14f, anchor.z + disc.y);
                    if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 34f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.normal.y < 0.45f) continue;
                        var sp = new ParticleSystem.EmitParams
                        {
                            position = hit.point + Vector3.up * 0.06f,
                            velocity = Vector3.zero,
                            startSize = UnityEngine.Random.Range(0.26f, 0.42f),
                            startLifetime = UnityEngine.Random.Range(0.22f, 0.36f),
                            startColor = new Color(0.72f, 0.85f, 1f, UnityEngine.Random.Range(0.32f, 0.58f) * Mathf.Clamp01(effectiveRain * 1.3f)),
                        };
                        splashSystem.Emit(sp, 1);
                    }
                }
            }
        }

        // 3. Low-lying rolling coastal mist ribbons drifting knee-high with the breeze.
        float effectiveMist = MistIntensity * (TitleScreen.IsOpen ? 0.35f : LighthouseMouseTrap.IsOpen ? 0.15f : 1f);
        if (mistSystem != null && effectiveMist > 0.05f)
        {
            float mistRate = Mathf.Lerp(0.8f, 4.2f, effectiveMist);
            mistOwed += mistRate * dt;
            int puffs = Mathf.Min((int)mistOwed, 4);
            mistOwed -= puffs;
            Vector3 drift = windDir * (0.45f + windStrength * 1.6f);

            for (int i = 0; i < puffs; i++)
            {
                Vector2 ring = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(8f, MistRadius);
                Vector3 probe = new Vector3(anchor.x + ring.x, anchor.y + 18f, anchor.z + ring.y);
                float groundY = anchor.y;
                if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 42f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    groundY = hit.point.y;
                }
                var mp = new ParticleSystem.EmitParams
                {
                    position = new Vector3(probe.x, groundY + UnityEngine.Random.Range(0.8f, 2.4f), probe.z),
                    velocity = drift + Vector3.up * UnityEngine.Random.Range(-0.04f, 0.07f),
                    startSize = UnityEngine.Random.Range(9f, 17f),
                    startLifetime = UnityEngine.Random.Range(9f, 15f),
                    rotation = UnityEngine.Random.Range(0f, 360f),
                    startColor = new Color(0.22f, 0.32f, 0.50f, UnityEngine.Random.Range(0.11f, 0.24f) * effectiveMist),
                };
                mistSystem.Emit(mp, 1);
            }
        }
    }

    private Vector3 FocusPoint()
    {
        if (player != null && !TitleScreen.IsOpen) return player.position;
        Camera cam = Camera.main;
        return cam != null ? cam.transform.position : Vector3.zero;
    }

    private void BuildParticles()
    {
        rainTexture = BuildSingleTexture(RainBitmap, "Pixel Rain Streak");
        splashTexture = BuildSheetTexture(SplashFrames, "Pixel Rain Splash");

        Shader rainShader = Resources.Load<Shader>(RainShaderPath) ?? Shader.Find("Orca/Pixel Rain") ?? Shader.Find("Sprites/Default");
        rainMaterial = new Material(rainShader) { name = "Pixel Rain Material", hideFlags = HideFlags.DontSave };
        rainMaterial.mainTexture = rainTexture;
        rainMaterial.SetColor("_Color", new Color(0.68f, 0.82f, 1f, 0.72f));
        rainMaterial.SetFloat("_LightBoost", 1.9f);

        splashMaterial = new Material(rainShader) { name = "Pixel Splash Material", hideFlags = HideFlags.DontSave };
        splashMaterial.mainTexture = splashTexture;
        splashMaterial.SetColor("_Color", new Color(0.76f, 0.88f, 1f, 0.65f));
        splashMaterial.SetFloat("_LightBoost", 1.7f);

        Shader mistShader = Resources.Load<Shader>(MistShaderPath) ?? Shader.Find("Orca/Ground Mist") ?? Shader.Find("Sprites/Default");
        mistMaterial = new Material(mistShader) { name = "Ground Mist Material", hideFlags = HideFlags.DontSave };
        mistMaterial.SetColor("_Color", new Color(0.20f, 0.29f, 0.46f, 0.32f));
        mistMaterial.SetFloat("_SoftDepth", 2.6f);
        mistMaterial.SetFloat("_NearFade", 3.5f);
        mistMaterial.SetFloat("_LampScatter", 1.05f);

        // 1. Stretched pixel rain system.
        rainSystem = CreateBaseSystem("Pixel Rain", 900, rainMaterial);
        var rainRenderer = rainSystem.GetComponent<ParticleSystemRenderer>();
        rainRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        rainRenderer.velocityScale = 0.085f;
        rainRenderer.lengthScale = 5.5f;

        // 2. Ground splash crown system.
        splashSystem = CreateBaseSystem("Rain Splashes", 220, splashMaterial);
        var splashSheet = splashSystem.textureSheetAnimation;
        splashSheet.enabled = true;
        splashSheet.numTilesX = SplashFrames.Length;
        splashSheet.numTilesY = 1;
        splashSheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
        var splashFade = splashSystem.colorOverLifetime;
        splashFade.enabled = true;
        var splashGrad = new Gradient();
        splashGrad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.85f, 0.55f), new GradientAlphaKey(0f, 1f) });
        splashFade.color = new ParticleSystem.MinMaxGradient(splashGrad);

        // 3. Drifting low ground mist system.
        mistSystem = CreateBaseSystem("Coastal Ground Mist", 110, mistMaterial);
        var mistCol = mistSystem.colorOverLifetime;
        mistCol.enabled = true;
        var mistGrad = new Gradient();
        mistGrad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        mistCol.color = new ParticleSystem.MinMaxGradient(mistGrad);
        var mistSize = mistSystem.sizeOverLifetime;
        mistSize.enabled = true;
        mistSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.35f));
        var mistRot = mistSystem.rotationOverLifetime;
        mistRot.enabled = true;
        mistRot.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
    }

    private ParticleSystem CreateBaseSystem(string objName, int maxParticles, Material mat)
    {
        var holder = new GameObject(objName);
        holder.transform.SetParent(transform, false);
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

    private static Texture2D BuildSingleTexture(string[] rows, string texName)
    {
        return BuildSheetTexture(new[] { rows }, texName);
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
                : c == '+' ? new Color32(195, 215, 240, 170) : new Color32(0, 0, 0, 0);
            pixels[(h - 1 - y) * w * frames.Length + f * w + x] = col;
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static void Discard(UnityEngine.Object asset)
    {
        if (asset == null) return;
        if (Application.isPlaying) Destroy(asset);
        else DestroyImmediate(asset);
    }
}
