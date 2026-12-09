using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Purely cosmetic player atmospheric micro-effects (reads Player transform & CharacterController
// without touching PlayerController, movement physics, or input):
// - Subtle pixel footstep dust puffs on dry ground, shifting to sparkling raindrop splashes when
//   the island is wet during rain;
// - Crisp landing burst when touching down from a jump;
// - Delicate chilly midnight breath vapor drifting gently when pausing in the cold island air.
[DisallowMultipleComponent]
public sealed class PlayerAtmosphereFX : MonoBehaviour
{
    public static PlayerAtmosphereFX Current { get; private set; }

    public ParticleSystem FootstepSystem => footstepSystem;
    public ParticleSystem BreathSystem => breathSystem;

    private static readonly string[] DustBitmap =
    {
        ".++.",
        "+##+",
        "+##+",
        ".++.",
    };

    private const float StepDistance = 1.65f;
    private const float BreathInterval = 4.2f;

    private Transform player;
    private CharacterController controller;
    private ParticleSystem footstepSystem;
    private ParticleSystem breathSystem;
    private Material dustMaterial;
    private Material breathMaterial;
    private Texture2D dustTexture;

    private Vector3 lastPos;
    private bool hasLastPos;
    private bool wasGrounded = true;
    private float distanceMoved;
    private float breathTimer = 2.4f;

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
        if (FindAnyObjectByType<CameraFollow>() != null && FindAnyObjectByType<PlayerAtmosphereFX>() == null)
        {
            new GameObject("Player atmosphere FX", typeof(PlayerAtmosphereFX));
        }
    }

    private void Awake()
    {
        Current = this;
    }

    public void Start()
    {
        if (footstepSystem != null) return;
        player = Interactables.FindPlayer();
        if (player != null) controller = player.GetComponent<CharacterController>();
        BuildParticles();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
        Discard(dustMaterial);
        Discard(breathMaterial);
        Discard(dustTexture);
    }

    private void LateUpdate()
    {
        if (PauseMenu.IsPaused || TitleScreen.IsOpen || LighthouseMouseTrap.IsOpen) return;
        Step(Time.deltaTime);
    }

    public void Step(float dt)
    {
        if (dt <= 0f) return;
        if (player == null)
        {
            player = Interactables.FindPlayer();
            if (player != null) controller = player.GetComponent<CharacterController>();
        }
        if (player == null) return;

        Vector3 pos = player.position;
        if (!hasLastPos)
        {
            lastPos = pos;
            hasLastPos = true;
            return;
        }

        Vector3 delta = pos - lastPos;
        lastPos = pos;
        float horizMove = new Vector2(delta.x, delta.z).magnitude;
        bool grounded = controller == null || !controller.enabled || controller.isGrounded;
        float footY = controller != null
            ? pos.y + (controller.center.y - controller.height * 0.5f) * player.lossyScale.y + 0.08f
            : pos.y - 0.8f;

        // Landing burst after a jump.
        if (grounded && !wasGrounded && horizMove < 4f)
        {
            EmitFootPuff(new Vector3(pos.x, footY, pos.z), 5, 1.35f);
            distanceMoved = 0f;
        }
        wasGrounded = grounded;

        // Ignore teleports; emit crisp footsteps while walking on the ground.
        if (grounded && horizMove > 0.002f && horizMove < 2.5f)
        {
            distanceMoved += horizMove;
            if (distanceMoved >= StepDistance)
            {
                distanceMoved -= StepDistance;
                EmitFootPuff(new Vector3(pos.x, footY, pos.z), 3, 1f);
            }
        }

        // Chilly midnight breath vapor puff gently rising near the player's collar when calm.
        breathTimer -= dt;
        if (breathTimer <= 0f && !Interactables.Busy && horizMove < 0.12f)
        {
            breathTimer = BreathInterval + Random.Range(-0.6f, 1.1f);
            EmitBreath(new Vector3(pos.x, footY + 1.35f, pos.z));
        }
    }

    private void EmitFootPuff(Vector3 footPos, int count, float scale)
    {
        if (footstepSystem == null) return;
        float wetness = IslandWeather.Current != null ? IslandWeather.Current.Wetness : 0f;
        bool wet = wetness > 0.25f;
        Vector3 wind = IslandWind.Current != null ? IslandWind.Current.Direction * (0.25f + IslandWind.Current.Strength * 0.7f) : Vector3.zero;

        for (int i = 0; i < count; i++)
        {
            Vector2 spread = Random.insideUnitCircle * 0.22f;
            Vector3 vel = new Vector3(spread.x * 2.4f, wet ? Random.Range(0.75f, 1.55f) : Random.Range(0.28f, 0.72f), spread.y * 2.4f) + wind;
            Color col = wet
                ? new Color(0.68f, 0.84f, 1f, 0.65f)
                : new Color(0.45f, 0.42f, 0.38f, 0.45f);
            var ep = new ParticleSystem.EmitParams
            {
                position = footPos + new Vector3(spread.x, 0.02f, spread.y),
                velocity = vel * scale,
                startSize = (wet ? Random.Range(0.08f, 0.14f) : Random.Range(0.14f, 0.24f)) * scale,
                startLifetime = wet ? Random.Range(0.25f, 0.42f) : Random.Range(0.35f, 0.65f),
                startColor = col,
            };
            footstepSystem.Emit(ep, 1);
        }
    }

    private void EmitBreath(Vector3 mouthPos)
    {
        if (breathSystem == null) return;
        Vector3 wind = IslandWind.Current != null
            ? IslandWind.Current.Direction * (0.35f + IslandWind.Current.Strength * 1.1f)
            : new Vector3(0.35f, 0f, 0.1f);
        var bp = new ParticleSystem.EmitParams
        {
            position = mouthPos + Random.insideUnitSphere * 0.06f,
            velocity = Vector3.up * 0.32f + wind,
            startSize = Random.Range(0.35f, 0.55f),
            startLifetime = Random.Range(1.1f, 1.7f),
            startColor = new Color(0.72f, 0.82f, 0.96f, 0.22f),
        };
        breathSystem.Emit(bp, 1);
    }

    private void BuildParticles()
    {
        dustTexture = BuildTexture(DustBitmap, "Footstep Pixel Puff");
        Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Simple Lit") ?? Shader.Find("Sprites/Default");
        dustMaterial = new Material(particleShader) { name = "Footstep Puff Mat", hideFlags = HideFlags.DontSave };
        dustMaterial.mainTexture = dustTexture;
        if (dustMaterial.HasProperty("_BaseMap")) dustMaterial.SetTexture("_BaseMap", dustTexture);
        if (dustMaterial.HasProperty("_Surface")) dustMaterial.SetFloat("_Surface", 1f);
        if (dustMaterial.HasProperty("_SrcBlend")) dustMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (dustMaterial.HasProperty("_DstBlend")) dustMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (dustMaterial.HasProperty("_ZWrite")) dustMaterial.SetFloat("_ZWrite", 0f);
        dustMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        dustMaterial.renderQueue = (int)RenderQueue.Transparent + 4;

        footstepSystem = CreateSystem("Footstep Puffs", 96, dustMaterial, 0.35f);
        SetFadeAndGrow(footstepSystem, 0.8f, 1.55f);

        Shader mistShader = Resources.Load<Shader>(IslandWeather.MistShaderPath) ?? Shader.Find("Orca/Ground Mist") ?? Shader.Find("Sprites/Default");
        breathMaterial = new Material(mistShader) { name = "Night Breath Mat", hideFlags = HideFlags.DontSave };
        breathMaterial.SetColor("_Color", new Color(0.68f, 0.80f, 0.96f, 0.25f));
        breathMaterial.SetFloat("_SoftDepth", 0.35f);
        breathMaterial.SetFloat("_NearFade", 0.45f);
        breathMaterial.SetFloat("_LampScatter", 0.9f);

        breathSystem = CreateSystem("Night Breath", 24, breathMaterial, 0f);
        SetFadeAndGrow(breathSystem, 0.55f, 1.9f);
    }

    private ParticleSystem CreateSystem(string objName, int maxParticles, Material mat, float gravity)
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
        main.gravityModifier = gravity;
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

    private static void SetFadeAndGrow(ParticleSystem ps, float startScale, float endScale)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(grad);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, startScale, 1f, endScale));
    }

    private static Texture2D BuildTexture(string[] rows, string texName)
    {
        int w = rows[0].Length;
        int h = rows.Length;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = texName,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave,
        };
        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            char c = rows[y][x];
            pixels[(h - 1 - y) * w + x] = c == '#'
                ? new Color32(255, 255, 255, 255)
                : c == '+' ? new Color32(230, 235, 245, 160) : new Color32(0, 0, 0, 0);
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
