using UnityEngine;

// The game's music, everywhere but the final game (which has its own, MouseTrapMusic): one looping
// track at a time from Resources/GameMusic (streamed, imported by Editor/MusicImport), picked by
// what the player is doing, most important first (Choose):
//  - the end credits: Credits, until they fade to black;
//  - the final game (MouseTrapMusic plays), the credits' fade to black and the way home after them
//    (TitleScreen.OnTheWayHome): nothing;
//  - the title screen, and the opening's boat ride: MainMenu;
//  - the magician's hat trick (in his window or out in front of his house): HatGame;
//  - the game of 21 at Antelope's table: TwentyOne;
//  - the potion hunt, while it is being played: PotionHunt;
//  - anything else: Overworld.
// A change fades the old track out (FadeOut) on one AudioSource while the new one fades in (FadeIn)
// on the other, from its start; the overworld picks up where it left off. The title music rises with
// the title's fade from black (TitleScreen.FadeInTime, when that is longer: home after the credits),
// and a level steps at most MaxStep a frame, so the long first frame after a scene load can't skip a
// fade. Each track has its own
// gain (Gains) so they play about as loud as each other, all scaled by the player's MUSIC volume
// (MusicSetting). It plays on while the game is paused (the volume following the setting as it
// changes), lives for the whole game
// (across the scene reloads of HOME and the end) and installs itself when play starts.
[DefaultExecutionOrder(500)]
public sealed class GameMusic : MonoBehaviour
{
    public enum Track { None, Menu, Overworld, Potion, Hats, TwentyOne, Credits }

    public const string Folder = "GameMusic/";
    // Each track's clip (Resources/GameMusic) and gain, by Track.
    public static readonly string[] Clips = { null, "MainMenu", "Overworld", "PotionHunt", "HatGame", "TwentyOne", "Credits" };
    // Levelled by the clips' loudness (RMS): the busier tracks down to about the overworld's -20 dB,
    // the quiet title music at full.
    public static readonly float[] Gains = { 0f, 1f, 0.68f, 0.59f, 0.59f, 0.71f, 0.52f };
    public const float FadeOut = 1.2f;
    public const float FadeIn = 1.5f;
    public const float MaxStep = 1f / 30f;

    public static GameMusic Instance { get; private set; }

    // The track playing (or fading in), and what each of the two sources plays and how loud.
    public Track Current { get; private set; } = Track.None;
    // Silence the sources (tests); everything else runs as usual.
    public bool Muted { get; set; }

    private readonly AudioSource[] sources = new AudioSource[2];
    private readonly Track[] playing = new Track[2];
    private readonly float[] levels = new float[2];
    private readonly AudioClip[] clips = new AudioClip[Clips.Length];
    private int active;
    private float overworldTime;

    public Track PlayingOn(int source) => playing[source];
    public float LevelOf(int source) => levels[source];
    public AudioSource Source(int index) => sources[index];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null || FindAnyObjectByType<GameMusic>() != null) return;
        DontDestroyOnLoad(new GameObject("Game music", typeof(GameMusic)));
    }

    private void Awake()
    {
        if (Instance == null) Instance = this;
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.dopplerLevel = 0f;
            source.bypassReverbZones = true;
            source.volume = 0f;
            sources[i] = source;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // The track for what the player is doing, most important first (silent: the final game, which has
    // its own music, or the credits fading to black and the way home after them).
    public static Track Choose(bool credits, bool silent, bool title, bool hats, bool twentyOne, bool potion)
    {
        if (credits) return Track.Credits;
        if (silent) return Track.None;
        if (title) return Track.Menu;
        if (hats) return Track.Hats;
        if (twentyOne) return Track.TwentyOne;
        if (potion) return Track.Potion;
        return Track.Overworld;
    }

    public static Track Wanted() => Choose(EndCredits.IsShowing && !EndCredits.IsFadingOut,
        LighthouseMouseTrap.IsOpen || EndCredits.IsShowing || TitleScreen.OnTheWayHome, TitleScreen.IsOpen,
        MagicianEncounter.TrickUnderway, TwentyOneGame.IsOpen, ClueMinigame.HuntPlaying);

    private void Update() => Tick(Mathf.Min(Time.unscaledDeltaTime, MaxStep), Wanted(),
        TitleScreen.IsOpen ? Mathf.Max(FadeIn, TitleScreen.FadeInTime) : FadeIn);

    // A frame: on a change of track the old one starts fading out and the new one in (over fadeIn) on
    // the other source, or back on the one still fading out of it; levels move; volumes follow.
    public void Tick(float deltaTime, Track want, float fadeIn = FadeIn)
    {
        if (want != Current) Switch(want);
        deltaTime = Mathf.Max(0f, deltaTime);
        fadeIn = Mathf.Max(0.01f, fadeIn);
        for (int i = 0; i < sources.Length; i++)
        {
            bool on = i == active && playing[i] == Current && Current != Track.None;
            levels[i] = Mathf.MoveTowards(levels[i], on ? 1f : 0f, deltaTime / (on ? fadeIn : FadeOut));
            AudioSource source = sources[i];
            if (source == null) continue;
            if (!on && levels[i] <= 0f && playing[i] != Track.None)
            {
                if (playing[i] == Track.Overworld && source.clip != null) overworldTime = source.time;
                source.Stop();
                playing[i] = Track.None;
            }
            source.mute = Muted;
            source.volume = levels[i] * Gains[(int)playing[i]] * MusicSetting.Volume;
        }
    }

    private void Switch(Track want)
    {
        Current = want;
        // The overworld goes on from where it was when it comes back.
        if (playing[active] == Track.Overworld && sources[active] != null && sources[active].clip != null) overworldTime = sources[active].time;
        if (want == Track.None) return;
        // Still fading out on the other source: bring it back up from where it is.
        int other = 1 - active;
        if (playing[other] == want)
        {
            active = other;
            return;
        }
        if (playing[active] == want) return;
        // Otherwise the quieter source takes it (the louder one fades out).
        active = levels[other] <= levels[active] ? other : active;
        if (playing[active] != Track.None && playing[active] != want) levels[active] = 0f;
        AudioClip clip = Clip(want);
        AudioSource source = sources[active];
        playing[active] = want;
        if (source == null || clip == null) return;
        source.Stop();
        source.clip = clip;
        source.time = want == Track.Overworld && overworldTime < clip.length ? overworldTime : 0f;
        source.Play();
    }

    // A track's clip, loaded the first time it is wanted (and warned about once when missing).
    public AudioClip Clip(Track track)
    {
        int index = (int)track;
        if (index <= 0 || index >= Clips.Length) return null;
        if (clips[index] == null)
        {
            clips[index] = Resources.Load<AudioClip>(Folder + Clips[index]);
            if (clips[index] == null) Debug.LogWarning("[GameMusic] Missing Resources/" + Folder + Clips[index] + ".");
        }
        return clips[index];
    }
}
