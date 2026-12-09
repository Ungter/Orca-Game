using System;
using System.Collections.Generic;
using UnityEngine;

// The game's sound effects, from Resources/Sfx (the WAVs as delivered, decompressed on load), played
// flat (2D) at the player's SFX volume (SfxSetting), which applies at once. Sounds play on while the
// game is paused. Nothing sounds outside play mode, so EditMode tests stay silent.
// It installs itself the first time something asks for a sound and lives for the whole game.
//  - Play: a one-shot of one of the cue's takes at random (never the same take twice running), with
//    a touch of pitch jitter where asked: footsteps (Footstep: grass on the island's ground and the
//    lighthouse's hills, cobbles on anything else), the dig, the potion hunt (its light walls
//    switching on and every border crossed, a potion picked up, the alchemist's house lit up on the
//    map), the die picked up and thrown, the hat trick's shuffles, and the final game's powers
//    (hand-crafted, Tools/Sfx/craft_boss_sfx.py): the lightning charging up (its take lasts the
//    charge, LighthouseMouseTrap.ChargeTime) and striking, the panther's crumbling rocks, the
//    iguana's potion thrown (its take lasts the flight, StrikeDelay) and breaking, the orca's wind.
//  - Hold: a loop that sounds for as long as its owner asks for it every frame and fades out a frame
//    after it stops (the dialogue voices while a line types out, Talk; the die rolling in 21), so
//    no owner has to stop it on every way out.
//  - Sail: the boat's waves while it is under way (the opening's crossing, the lighthouse ferry): the
//    fade-in take, handed over to the loop as it ends, and when the boat stops the fade-out take
//    from wherever the loop had got to (the three takes are one recording, so they run in step).
[DefaultExecutionOrder(505)]
public sealed class GameSfx : MonoBehaviour
{
    public enum Cue
    {
        CobbleStep, GrassStep, Dig, HuntWalls, PotionPickup, HouseFound, DicePickup, DiceThrow,
        DiceRolling, OpponentDiceRolling, HatShuffle, Voice1, Voice2, WavesIn, Waves, WavesOut,
        LightningCharge, LightningStrike, RockCrumble, PotionThrow, PotionBreak, OrcaWind,
    }

    public const string Folder = "Sfx/";
    // Each cue's takes (Resources/Sfx) and gain, by Cue. The clips import normalized, so the gains
    // level them under the music.
    public static readonly string[][] Clips =
    {
        new[] { "AsherBraydenMooreIsleCobbleStep1", "AsherBraydenMooreIsleCobbleStep2", "AsherBraydenMooreIsleCobbleStep3", "AsherBraydenMooreIsleCobbleStep4" },
        new[] { "AsherBraydenMooreIsleGrassStep1", "AsherBraydenMooreIsleGrassStep2", "AsherBraydenMooreIsleGrassStep3", "AsherBraydenMooreIsleGrassStep4" },
        new[] { "AsherBraydenMooreIsleDig" },
        new[] { "LeethWyattOrcaLightswitch" },
        new[] { "LeethWyattOrcaPickuppotion" },
        new[] { "LeethWyattOrcaSelectbuilding" },
        new[] { "TamassiaNAthanOrcaDicePickup" },
        new[] { "TamassiaNAthanOrcaDiceThrow1", "TamassiaNAthanOrcaDiceThrow 2", "TamassiaNAthanOrcaDiceThrow 3" },
        new[] { "TamassiaNAthanOrcaRollingDice" },
        new[] { "TamassiaNAthanOrcaRollingDice2" },
        new[] { "TamassiaNAthanOrcaHatShuffle1", "TamassiaNAthanOrcaHatShuffle2", "TamassiaNAthanOrcaHatShuffle3" },
        new[] { "AsherBraydenMooreIsleDialog1" },
        new[] { "AsherBraydenMooreIsleDialog2" },
        new[] { "AsherBraydenMooreIsleBoatWavesFadeIn" },
        new[] { "AsherBraydenMooreIsleBoatWavesRepeatable" },
        new[] { "AsherBraydenMooreIsleBoatWavesFadeOut" },
        new[] { "MouseTrapLightningCharge" },
        new[] { "MouseTrapLightningStrike" },
        new[] { "MouseTrapRockCrumble1", "MouseTrapRockCrumble2", "MouseTrapRockCrumble3" },
        new[] { "MouseTrapPotionThrow" },
        new[] { "MouseTrapPotionBreak" },
        new[] { "MouseTrapOrcaWind1", "MouseTrapOrcaWind2" },
    };
    public static readonly float[] Gains =
        { 0.2f, 0.3f, 0.6f, 0.55f, 0.45f, 0.7f, 0.6f, 0.4f, 0.5f, 0.6f, 0.3f, 0.35f, 0.35f, 0.35f, 0.35f, 0.35f,
          0.25f, 0.28f, 0.2f, 0.28f, 0.28f, 0.22f };

    // Each speaker's voice (by Speaker): which take, at what pitch. Narration (None) is silent.
    private static readonly Cue[] VoiceTakes =
        { Cue.Voice1, Cue.Voice1, Cue.Voice2, Cue.Voice1, Cue.Voice2, Cue.Voice1, Cue.Voice2, Cue.Voice1, Cue.Voice1 };
    private static readonly float[] VoicePitches = { 1f, 1f, 1.12f, 0.86f, 1.05f, 0.93f, 0.9f, 1.08f, 0.86f };

    // What footsteps sound as grass on (the island's ground, the lighthouse's hills); anything else
    // underfoot (paths, sidewalks, the plaza, the docks, rocks) sounds as cobbles.
    public static readonly string[] GrassMaterials = { "GroundMat", "Lighthouse-aiStandardSurface3" };

    private const int PoolSize = 12;
    // Held loops fade in and out over this; the boat's intro hands over to the loop over its last
    // WavesHandOver seconds, and a stopped boat that can't use the fade-out take fades over WavesFade.
    private const float HeldFade = 0.08f;
    private const float WavesHandOver = 0.3f;
    private const float WavesFade = 1.2f;
    private const float WavesSwitch = 0.15f;

    public static GameSfx Instance { get; private set; }
    // Silence every source (tests); everything else runs as usual.
    public bool Muted { get; set; }

    private sealed class Channel
    {
        public AudioSource Source;
        public Cue Cue;
        public float Level, Target, FadeSeconds, Gain, Started;
        // Kept by a held loop or the boat: never handed out for a one-shot.
        public bool Owned;
        // Its level is set by its owner (the boat's hand-over), not faded here.
        public bool Manual;
        public int HeldFrame;
    }

    private static readonly Dictionary<string, AudioClip> loaded = new Dictionary<string, AudioClip>();
    private static readonly Dictionary<Collider, bool> grassUnder = new Dictionary<Collider, bool>();

    [NonSerialized] private List<Channel> channels;
    [NonSerialized] private readonly Dictionary<Cue, Channel> held = new Dictionary<Cue, Channel>();
    [NonSerialized] private readonly Dictionary<Cue, int> lastTake = new Dictionary<Cue, int>();
    [NonSerialized] private Channel wavesIn, wavesLoop;
    private bool sailing;
    private int sailFrame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        loaded.Clear();
        grassUnder.Clear();
    }

    private static GameSfx Ensure()
    {
        if (!Application.isPlaying) return null;
        if (Instance == null) Instance = FindAnyObjectByType<GameSfx>();
        if (Instance == null)
        {
            var holder = new GameObject("Game sfx");
            DontDestroyOnLoad(holder);
            Instance = holder.AddComponent<GameSfx>();
        }
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---- Asking for sounds ---------------------------------------------------------------------

    // A one-shot of one of cue's takes: volume scales its gain, jitter varies its pitch by up to that
    // much either way, and alone cuts short any of the same cue still sounding.
    public static void Play(Cue cue, float volume = 1f, float jitter = 0f, bool alone = false)
    {
        GameSfx sfx = Ensure();
        if (sfx != null) sfx.Shot(cue, volume, jitter, alone);
    }

    // Keeps cue's loop sounding this frame, at pitch; it fades out once a frame goes by without this.
    public static void Hold(Cue cue, float pitch = 1f)
    {
        GameSfx sfx = Ensure();
        if (sfx != null) sfx.Keep(cue, pitch);
    }

    // Speaker's voice, held while their line types out.
    public static void Talk(Speaker speaker)
    {
        int s = (int)speaker;
        if (speaker == Speaker.None || s < 0 || s >= VoiceTakes.Length) return;
        Hold(VoiceTakes[s], VoicePitches[s]);
    }

    // The boat is under way this frame: its waves come in, loop, and go out a frame after this stops.
    public static void Sail()
    {
        GameSfx sfx = Ensure();
        if (sfx != null) sfx.KeepSailing();
    }

    // A foot put down, from a point above the feet: grass or cobbles, by whatever lies within reach
    // below; nothing in the air or the sea.
    public static void Footstep(Vector3 from, float reach)
    {
        if (!Application.isPlaying) return;
        if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
        if (hit.collider.name == OpeningVoyage.OceanName) return;
        Play(IsGrass(hit.collider) ? Cue.GrassStep : Cue.CobbleStep, 1f, 0.07f);
    }

    public static bool IsGrass(Collider ground)
    {
        if (ground == null) return false;
        if (grassUnder.TryGetValue(ground, out bool grass)) return grass;
        Renderer renderer = ground.GetComponent<Renderer>();
        grass = renderer != null && renderer.sharedMaterial != null && IsGrassMaterial(renderer.sharedMaterial.name);
        if (grassUnder.Count > 512) grassUnder.Clear();
        grassUnder[ground] = grass;
        return grass;
    }

    public static bool IsGrassMaterial(string material)
    {
        if (string.IsNullOrEmpty(material)) return false;
        foreach (string grass in GrassMaterials)
            if (material == grass || material.StartsWith(grass + " ", StringComparison.Ordinal)) return true;
        return material.IndexOf("grass", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // A clip from Resources/Sfx by name, loaded once (and warned about once when missing).
    public static AudioClip Load(string clipName)
    {
        if (loaded.TryGetValue(clipName, out AudioClip clip)) return clip;
        clip = Resources.Load<AudioClip>(Folder + clipName);
        if (clip == null) Debug.LogWarning("[GameSfx] Missing Resources/" + Folder + clipName + ".");
        loaded[clipName] = clip;
        return clip;
    }

    // ---- Playing them -------------------------------------------------------------------------

    private void Shot(Cue cue, float volume, float jitter, bool alone)
    {
        AudioClip clip = Take(cue);
        if (clip == null) return;
        if (alone)
            foreach (Channel other in Channels)
                if (!other.Owned && other.Cue == cue && other.Source.isPlaying) Fade(other, 0.06f);
        Channel channel = Free();
        Begin(channel, cue, clip, false);
        channel.Gain *= Mathf.Max(0f, volume);
        channel.Level = channel.Target = 1f;
        channel.Source.pitch = 1f + (jitter > 0f ? UnityEngine.Random.Range(-jitter, jitter) : 0f);
        Apply(channel);
        channel.Source.Play();
    }

    private void Keep(Cue cue, float pitch)
    {
        if (!held.TryGetValue(cue, out Channel channel) || channel.Source == null)
        {
            AudioClip clip = Take(cue);
            if (clip == null) return;
            channel = Free();
            Begin(channel, cue, clip, true);
            channel.Owned = true;
            channel.FadeSeconds = HeldFade;
            // From somewhere along the take, so it never sounds the same twice.
            channel.Source.timeSamples = UnityEngine.Random.Range(0, Mathf.Max(1, clip.samples - 1));
            Apply(channel);
            channel.Source.Play();
            held[cue] = channel;
        }
        channel.Target = 1f;
        channel.FadeSeconds = HeldFade;
        channel.HeldFrame = Time.frameCount;
        channel.Source.pitch = pitch;
    }

    private void KeepSailing()
    {
        sailFrame = Time.frameCount;
        if (sailing) return;
        AudioClip loop = Take(Cue.Waves);
        if (loop == null) return;
        sailing = true;
        AudioClip intro = Take(Cue.WavesIn);
        wavesLoop = Own(Cue.Waves, loop, true);
        if (intro != null)
        {
            wavesLoop.Manual = true;
            wavesIn = Own(Cue.WavesIn, intro, false);
            wavesIn.Manual = true;
            wavesIn.Level = 1f;
        }
        else
        {
            wavesLoop.Target = 1f;
            wavesLoop.FadeSeconds = WavesFade;
        }
        // Started together, so the intro and the loop run in step for the hand-over.
        wavesLoop.Source.Play();
        if (wavesIn != null) wavesIn.Source.Play();
    }

    // Held loops and the boat let go a frame after their owners stop asking (a paused game stops
    // asking too), levels fade, and every volume follows the SFX setting, paused or not.
    private void Update()
    {
        if (channels == null) return;
        int frame = Time.frameCount;
        foreach (Channel loop in held.Values)
            if (frame - loop.HeldFrame > 1) Fade(loop, HeldFade);
        if (sailing && frame - sailFrame > 1) StopSailing();
        StepWaves();
        float dt = Time.unscaledDeltaTime;
        foreach (Channel channel in channels)
        {
            if (channel.Source == null) continue;
            if (!channel.Manual)
            {
                channel.Level = channel.FadeSeconds <= 0f ? channel.Target :
                    Mathf.MoveTowards(channel.Level, channel.Target, dt / channel.FadeSeconds);
                if (channel.Level <= 0f && channel.Target <= 0f && channel.Source.isPlaying) channel.Source.Stop();
                if (channel.Owned && !channel.Source.isPlaying) Release(channel);
            }
            Apply(channel);
        }
    }

    // The intro's last moments hand over to the loop, running in step underneath it.
    private void StepWaves()
    {
        if (!sailing || wavesIn == null || wavesLoop == null) return;
        AudioSource intro = wavesIn.Source;
        if (!intro.isPlaying)
        {
            wavesIn.Manual = false;
            wavesIn.Level = wavesIn.Target = 0f;
            Release(wavesIn);
            wavesIn = null;
            wavesLoop.Level = 1f;
            return;
        }
        float remaining = (intro.clip.samples - intro.timeSamples) / (float)intro.clip.frequency;
        float blend = Mathf.Clamp01(remaining / WavesHandOver);
        wavesIn.Level = blend;
        wavesLoop.Level = 1f - blend;
    }

    private void StopSailing()
    {
        sailing = false;
        if (wavesIn != null)
        {
            // Still coming in: it all fades away.
            Fade(wavesIn, WavesFade);
            if (wavesLoop != null) Fade(wavesLoop, WavesFade);
        }
        else if (wavesLoop != null)
        {
            // The fade-out take, picked up where the loop is; too near the loop's end for its fade
            // to come in time, the loop fades instead.
            AudioSource loop = wavesLoop.Source;
            AudioClip outro = Take(Cue.WavesOut);
            float remaining = loop.clip != null ? (loop.clip.samples - loop.timeSamples) / (float)loop.clip.frequency : 0f;
            if (outro != null && remaining >= WavesFade && loop.timeSamples < outro.samples)
            {
                Channel tail = Own(Cue.WavesOut, outro, false);
                tail.Source.timeSamples = loop.timeSamples;
                tail.Target = 1f;
                tail.FadeSeconds = WavesSwitch;
                tail.Source.Play();
                Fade(wavesLoop, WavesSwitch);
            }
            else Fade(wavesLoop, WavesFade);
        }
        wavesIn = wavesLoop = null;
    }

    // ---- Channels -----------------------------------------------------------------------------

    private List<Channel> Channels
    {
        get
        {
            if (channels == null || channels.Count == 0)
            {
                channels = new List<Channel>();
                foreach (AudioSource source in GetComponents<AudioSource>()) channels.Add(new Channel { Source = source });
                while (channels.Count < PoolSize) channels.Add(AddChannel());
            }
            return channels;
        }
    }

    private Channel AddChannel()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        source.bypassReverbZones = true;
        source.priority = 96;
        source.volume = 0f;
        return new Channel { Source = source };
    }

    // A channel for a new sound: an idle one, else the oldest one-shot, else a new one.
    private Channel Free()
    {
        Channel oldest = null;
        foreach (Channel channel in Channels)
        {
            if (channel.Owned || channel.Source == null) continue;
            if (!channel.Source.isPlaying) return channel;
            if (oldest == null || channel.Started < oldest.Started) oldest = channel;
        }
        if (oldest != null)
        {
            oldest.Source.Stop();
            return oldest;
        }
        Channel added = AddChannel();
        channels.Add(added);
        return added;
    }

    private Channel Own(Cue cue, AudioClip clip, bool loop)
    {
        Channel channel = Free();
        Begin(channel, cue, clip, loop);
        channel.Owned = true;
        Apply(channel);
        return channel;
    }

    private static void Begin(Channel channel, Cue cue, AudioClip clip, bool loop)
    {
        channel.Cue = cue;
        channel.Gain = Gains[(int)cue];
        channel.Level = channel.Target = 0f;
        channel.FadeSeconds = 0f;
        channel.Manual = false;
        channel.Started = Time.unscaledTime;
        AudioSource source = channel.Source;
        source.clip = clip;
        source.loop = loop;
        source.pitch = 1f;
        source.timeSamples = 0;
    }

    private static void Fade(Channel channel, float seconds)
    {
        channel.Manual = false;
        channel.Target = 0f;
        channel.FadeSeconds = seconds;
    }

    private void Release(Channel channel)
    {
        channel.Owned = false;
        channel.Manual = false;
        channel.Source.loop = false;
        if (held.TryGetValue(channel.Cue, out Channel kept) && kept == channel) held.Remove(channel.Cue);
    }

    private void Apply(Channel channel)
    {
        channel.Source.mute = Muted;
        channel.Source.volume = Mathf.Clamp01(channel.Level * channel.Gain * SfxSetting.Volume);
    }

    // One of cue's takes at random, never the one it played last when it has others.
    private AudioClip Take(Cue cue)
    {
        string[] takes = Clips[(int)cue];
        int pick = 0;
        if (takes.Length > 1)
        {
            bool had = lastTake.TryGetValue(cue, out int last);
            pick = UnityEngine.Random.Range(0, takes.Length - (had ? 1 : 0));
            if (had && pick >= last) pick++;
            lastTake[cue] = pick;
        }
        return Load(takes[pick]);
    }
}
