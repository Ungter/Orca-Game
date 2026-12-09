using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Nocturnal maritime soundscape for Moore Isle, procedural but for the wind:
// - Soft stereo ocean surf that swells gently near the shoreline, dock, and ferry crossings;
// - The island breeze: the two recorded wind takes (Resources/Sfx, GameSfx.Load) one after the
//   other, each coming in WindOverlap seconds before the last one ends so its rise covers the
//   last one's fall, louder and a little higher in IslandWind's gusts;
// - Velvet night rain patter that crossfades smoothly with IslandWeather.RainIntensity;
// - Distant low rolling thunder triggered after a realistic speed-of-sound delay following
//   IslandWeather sheet lightning flashes.
//
// Tastefully mixed well underneath GameMusic, scales with the AMBIENCE volume (AmbienceSetting), plays
// on (and follows the volume) while the game is paused, and ducks softly during the opening phone call and credits
// (silent as they fade to black and on the way home, rising with the title's fade from black).
[DisallowMultipleComponent]
[DefaultExecutionOrder(510)]
public sealed class IslandAmbience : MonoBehaviour
{
    public const int SampleRate = 22050;
    private const float MasterGain = 0.24f;
    // The breeze's takes (Resources/Sfx), how long before one ends the next comes in, and their gain.
    public static readonly string[] WindClips = { "AsherBraydenMooreIsleWind1", "AsherBraydenMooreIsleWind2" };
    public const float WindOverlap = 1.8f;
    private const float WindGain = 0.85f;

    public static IslandAmbience Instance { get; private set; }

    public bool Muted { get; set; }
    public float SurfLevel { get; private set; }
    public float WindLevel { get; private set; }
    public float RainLevel { get; private set; }
    public int PendingThunderCount => pendingThunder.Count;

    private struct ThunderCue
    {
        public float Delay;
        public float Strength;
    }

    private readonly List<ThunderCue> pendingThunder = new List<ThunderCue>();

    private AudioSource surfSource;
    private AudioSource windA, windB;
    private AudioSource rainSource;
    private AudioSource thunderSource;

    private AudioClip surfClip;
    private AudioClip rainClip;
    private AudioClip thunderClip;

    private Transform player;
    private float coastFactor = 0.5f;
    private float nextCoastCheck;
    // Which wind source has the newest take, and whether they are paused while silent.
    private bool windOnB;
    private bool windPaused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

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
        if (FindAnyObjectByType<CameraFollow>() != null && FindAnyObjectByType<IslandAmbience>() == null)
        {
            new GameObject("Island ambience", typeof(IslandAmbience));
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void Start()
    {
        if (surfSource != null) return;
        player = Interactables.FindPlayer();
        BuildClips();
        BuildSources();
        IslandWeather.OnThunderCue -= QueueThunder;
        IslandWeather.OnThunderCue += QueueThunder;
    }

    private void OnDestroy()
    {
        IslandWeather.OnThunderCue -= QueueThunder;
        if (Instance == this) Instance = null;
        Discard(surfClip);
        Discard(rainClip);
        Discard(thunderClip);
    }

    public void QueueThunder(float delaySeconds, float strength)
    {
        pendingThunder.Add(new ThunderCue
        {
            Delay = Mathf.Max(0.2f, delaySeconds),
            Strength = Mathf.Clamp(strength, 0.25f, 1.25f),
        });
    }

    // Paused, the game's time stands still (dt 0): the levels and the thunder's delays hold, but the
    // loops play on and every volume follows the AMBIENCE setting.
    private void Update() => Step(Time.deltaTime);

    public void Step(float dt)
    {
        if (surfSource == null) return;
        dt = Mathf.Max(0f, dt);
        if (player == null) player = Interactables.FindPlayer();

        if (Time.unscaledTime >= nextCoastCheck)
        {
            nextCoastCheck = Time.unscaledTime + 0.75f;
            coastFactor = EstimateCoastProximity();
        }

        // Duck quietly during credits (silent as they fade to black), phone call, or the final hex
        // board game; silent on the way home after the credits, rising with the title's fade from black.
        float sceneDuck = 1f;
        if (EndCredits.IsShowing) sceneDuck = 0.08f * (1f - EndCredits.Darkness);
        else if (TitleScreen.ActiveCall != null) sceneDuck = 0.18f;
        else if (LighthouseMouseTrap.IsOpen) sceneDuck = 0.35f;
        else if (TitleScreen.IsOpen) sceneDuck = 0.65f;
        sceneDuck *= 1f - TitleScreen.Darkness;

        float windStrength = IslandWind.Current != null ? IslandWind.Current.Strength : 0.14f;
        float rainIntensity = IslandWeather.Current != null ? IslandWeather.Current.RainIntensity : 0f;

        float targetSurf = Mathf.Lerp(0.18f, 0.72f, coastFactor) * (1f + windStrength * 0.22f);
        float targetWind = Mathf.Lerp(0.14f, 0.78f, Mathf.Clamp01(windStrength));
        float targetRain = Mathf.Clamp01(rainIntensity) * 0.85f;

        float ease = 1f - Mathf.Exp(-dt * 2.2f);
        SurfLevel = Mathf.Lerp(SurfLevel, targetSurf, ease);
        WindLevel = Mathf.Lerp(WindLevel, targetWind, ease);
        RainLevel = Mathf.Lerp(RainLevel, targetRain, ease);

        float master = Muted ? 0f : MasterGain * AmbienceSetting.Volume * sceneDuck;

        ApplyLoop(surfSource, SurfLevel * master, 0.96f + coastFactor * 0.06f);
        StepWind(WindLevel * master * WindGain, 0.92f + windStrength * 0.2f);
        ApplyLoop(rainSource, RainLevel * master, 0.95f + rainIntensity * 0.12f);
        // A rumble already under way follows the volume too.
        if (thunderSource != null)
        {
            thunderSource.mute = Muted;
            thunderSource.volume = Mathf.Clamp01(master * 1.9f);
        }

        // Process delayed distant thunder cues.
        for (int i = pendingThunder.Count - 1; i >= 0; i--)
        {
            ThunderCue cue = pendingThunder[i];
            cue.Delay -= dt;
            if (cue.Delay <= 0f)
            {
                pendingThunder.RemoveAt(i);
                if (!Muted && thunderSource != null && thunderClip != null && master > 0.001f)
                {
                    thunderSource.pitch = UnityEngine.Random.Range(0.82f, 1.08f);
                    thunderSource.PlayOneShot(thunderClip, Mathf.Clamp01(cue.Strength));
                }
            }
            else
            {
                pendingThunder[i] = cue;
            }
        }
    }

    private void ApplyLoop(AudioSource src, float volume, float pitch)
    {
        if (src == null) return;
        src.mute = Muted;
        src.volume = Mathf.Clamp01(volume);
        src.pitch = pitch;
        if (volume > 0.002f && !src.isPlaying && Application.isPlaying)
        {
            src.Play();
        }
        else if (volume <= 0.001f && src.isPlaying)
        {
            src.Pause();
        }
    }

    // The wind's takes, one after the other: the next starts on the other source once the newest is
    // into its last WindOverlap seconds (or has ended). Silent, both pause where they are.
    private void StepWind(float volume, float pitch)
    {
        if (windA == null || windB == null) return;
        SetWind(windA, volume, pitch);
        SetWind(windB, volume, pitch);
        bool silent = volume <= 0.001f;
        if (silent != windPaused)
        {
            windPaused = silent;
            if (silent) { windA.Pause(); windB.Pause(); }
            else { windA.UnPause(); windB.UnPause(); }
        }
        if (windPaused || !Application.isPlaying) return;
        AudioSource newest = windOnB ? windB : windA;
        AudioSource next = windOnB ? windA : windB;
        if (next.clip == null) return;
        if (newest.clip != null && newest.isPlaying && newest.time < newest.clip.length - WindOverlap) return;
        next.time = 0f;
        next.Play();
        windOnB = !windOnB;
    }

    private void SetWind(AudioSource src, float volume, float pitch)
    {
        src.mute = Muted;
        src.volume = Mathf.Clamp01(volume);
        src.pitch = pitch;
    }

    // Estimates how close the viewer/player is to open water (0 = inland/sheltered, 1 = dock/sea).
    private float EstimateCoastProximity()
    {
        if (LighthouseFerry.Crossing != null || TitleScreen.IsOpen) return 0.92f;
        Vector3 pos = player != null ? player.position : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);
        // Island center sits roughly near (12, y, 25); lower elevation and outer radius mean closer to coast.
        float distFromCenter = new Vector2(pos.x - 12f, pos.z - 25f).magnitude;
        float radial = Mathf.InverseLerp(32f, 125f, distFromCenter);
        float lowGround = 1f - Mathf.InverseLerp(0f, 11f, pos.y);
        return Mathf.Clamp01(Mathf.Max(radial, lowGround * 0.85f));
    }

    private void BuildSources()
    {
        surfSource = CreateSource("Surf", surfClip, true);
        // Either take stands in for the other when it is missing.
        AudioClip windClipA = GameSfx.Load(WindClips[0]);
        AudioClip windClipB = GameSfx.Load(WindClips[1]);
        windA = CreateSource("Wind", windClipA != null ? windClipA : windClipB, false);
        windB = CreateSource("Wind", windClipB != null ? windClipB : windClipA, false);
        rainSource = CreateSource("Rain", rainClip, true);
        thunderSource = CreateSource("Thunder", null, false);
    }

    private AudioSource CreateSource(string label, AudioClip clip, bool loop)
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = loop;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.dopplerLevel = 0f;
        src.bypassReverbZones = true;
        src.priority = 160;
        src.volume = 0f;
        return src;
    }

    private void BuildClips()
    {
        surfClip = MakeClip("AmbientSurf", SynthesizeSurf(SampleRate * 8, SampleRate), SampleRate);
        rainClip = MakeClip("AmbientRain", SynthesizeRain(SampleRate * 5, SampleRate), SampleRate);
        thunderClip = MakeClip("DistantThunder", SynthesizeThunder((int)(SampleRate * 4.5f), SampleRate), SampleRate);
    }

    private static AudioClip MakeClip(string clipName, float[] stereoSamples, int rate)
    {
        var clip = AudioClip.Create(clipName, stereoSamples.Length / 2, 2, rate, false);
        clip.SetData(stereoSamples, 0);
        return clip;
    }

    // ---- Procedural Stereo DSP Synthesizers (public static for EditMode unit testing) ----

    // Gentle rolling nocturnal ocean surf with dual stereo wave swell modulation and smooth loop wrap.
    public static float[] SynthesizeSurf(int frames, int rate)
    {
        var rng = new System.Random(104729);
        var raw = new float[frames * 2];
        float lpL = 0f, lpR = 0f;
        float brownL = 0f, brownR = 0f;

        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)frames;
            // Exact integer cycles over the loop length for click-free seamless looping.
            float swellL = 0.55f + 0.45f * Mathf.Sin(t * Mathf.PI * 2f) * (0.7f + 0.3f * Mathf.Sin(t * Mathf.PI * 4f + 0.6f));
            float swellR = 0.55f + 0.45f * Mathf.Sin(t * Mathf.PI * 2f + 0.45f) * (0.7f + 0.3f * Mathf.Sin(t * Mathf.PI * 4f + 1.1f));

            float wL = (float)(rng.NextDouble() * 2.0 - 1.0);
            float wR = (float)(rng.NextDouble() * 2.0 - 1.0);
            brownL = (brownL + wL * 0.045f) * 0.985f;
            brownR = (brownR + wR * 0.045f) * 0.985f;

            // Dynamic low-pass cutoff rises subtly as each wave crest washes in.
            float cutL = Mathf.Lerp(0.025f, 0.14f, swellL);
            float cutR = Mathf.Lerp(0.025f, 0.14f, swellR);
            lpL += (wL * 0.45f + brownL * 2.2f - lpL) * cutL;
            lpR += (wR * 0.45f + brownR * 2.2f - lpR) * cutR;

            raw[i * 2] = Mathf.Clamp(lpL * (0.45f + 0.55f * swellL) * 0.85f, -0.95f, 0.95f);
            raw[i * 2 + 1] = Mathf.Clamp(lpR * (0.45f + 0.55f * swellR) * 0.85f, -0.95f, 0.95f);
        }
        CrossfadeLoop(raw, Mathf.Min(frames / 8, rate / 2));
        return raw;
    }

    // Silky nocturnal drizzle / rain patter with soft filtered droplet texture.
    public static float[] SynthesizeRain(int frames, int rate)
    {
        var rng = new System.Random(350377);
        var raw = new float[frames * 2];
        float lpL = 0f, hpL = 0f;
        float lpR = 0f, hpR = 0f;
        float dropL = 0f, dropR = 0f;

        for (int i = 0; i < frames; i++)
        {
            float wL = (float)(rng.NextDouble() * 2.0 - 1.0);
            float wR = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Occasional tiny soft droplet patters on leaves & gravel.
            if (rng.NextDouble() < 0.0045) dropL += (float)(rng.NextDouble() * 0.7 + 0.25) * (rng.Next(2) == 0 ? 1f : -1f);
            if (rng.NextDouble() < 0.0045) dropR += (float)(rng.NextDouble() * 0.7 + 0.25) * (rng.Next(2) == 0 ? 1f : -1f);
            dropL *= 0.88f;
            dropR *= 0.88f;

            lpL += (wL * 0.35f + dropL * 0.5f - lpL) * 0.32f;
            hpL += (lpL - hpL) * 0.045f;
            lpR += (wR * 0.35f + dropR * 0.5f - lpR) * 0.32f;
            hpR += (lpR - hpR) * 0.045f;

            raw[i * 2] = Mathf.Clamp((lpL - hpL) * 1.15f, -0.95f, 0.95f);
            raw[i * 2 + 1] = Mathf.Clamp((lpR - hpR) * 1.15f, -0.95f, 0.95f);
        }
        CrossfadeLoop(raw, Mathf.Min(frames / 8, rate / 2));
        return raw;
    }

    // Deep, non-startling distant maritime thunder rumble across the archipelago.
    public static float[] SynthesizeThunder(int frames, int rate)
    {
        var rng = new System.Random(479909);
        var raw = new float[frames * 2];
        float lp1L = 0f, lp2L = 0f;
        float lp1R = 0f, lp2R = 0f;

        for (int i = 0; i < frames; i++)
        {
            float sec = i / (float)rate;
            float norm = i / (float)Mathf.Max(frames - 1, 1);

            // Gradual attack, double rolling sub-peaks, long smooth tail to 0.
            float attack = Mathf.Clamp01(sec / 0.28f);
            float decay = Mathf.Exp(-sec * 0.85f);
            float roll = 0.65f + 0.35f * Mathf.Sin(sec * 3.4f) * Mathf.Cos(sec * 1.7f + 0.8f);
            float tailOut = 1f - Mathf.SmoothStep(0.82f, 1f, norm);
            float env = attack * decay * roll * tailOut;

            float wL = (float)(rng.NextDouble() * 2.0 - 1.0);
            float wR = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Very low cutoff (~90 Hz -> 45 Hz as it echoes away) for warm sub-bass thunder.
            float cut = Mathf.Lerp(0.048f, 0.016f, norm);
            lp1L += (wL - lp1L) * cut;
            lp2L += (lp1L - lp2L) * cut;
            lp1R += (wR - lp1R) * cut;
            lp2R += (lp1R - lp2R) * cut;

            raw[i * 2] = Mathf.Clamp(lp2L * env * 6.5f, -0.95f, 0.95f);
            raw[i * 2 + 1] = Mathf.Clamp(lp2R * env * 6.5f, -0.95f, 0.95f);
        }
        return raw;
    }

    // Equal-power crossfade of the loop's tail into its head so seamless looping never clicks.
    private static void CrossfadeLoop(float[] stereo, int fadeFrames)
    {
        int totalFrames = stereo.Length / 2;
        fadeFrames = Mathf.Clamp(fadeFrames, 1, totalFrames / 4);
        int tailStart = totalFrames - fadeFrames;
        for (int i = 0; i < fadeFrames; i++)
        {
            float t = i / (float)fadeFrames;
            float a = Mathf.Sin(t * Mathf.PI * 0.5f);
            float b = Mathf.Cos(t * Mathf.PI * 0.5f);
            int headIdx = i * 2;
            int tailIdx = (tailStart + i) * 2;
            stereo[headIdx] = stereo[headIdx] * a + stereo[tailIdx] * b;
            stereo[headIdx + 1] = stereo[headIdx + 1] * a + stereo[tailIdx + 1] * b;
        }
    }

    private static void Discard(UnityEngine.Object asset)
    {
        if (asset == null) return;
        if (Application.isPlaying) Destroy(asset);
        else DestroyImmediate(asset);
    }
}
