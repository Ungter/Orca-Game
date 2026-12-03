using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Stopwatch = System.Diagnostics.Stopwatch;

// What the final game asks of its music (MouseTrapMusic plays it; tests give it a stand-in).
public interface IMouseTrapMusic
{
    // Stage one's music, pt1, fading in from silence.
    void Play();
    // Stage one is over (the click that shuts him in, or lets him get away): pt2 on the next beat,
    // entered far enough in that its drop comes about dropIn seconds from now. Asking again does
    // nothing.
    void ToSea(float dropIn);
    // He is shut in on the sea: pt2's last bar on the next bar line, so its final chord comes no
    // sooner than lead seconds off. Asking again does nothing.
    void ToEnding(float lead);
    // Seconds until pt2's drop is heard (negative once it has been), or NaN when the music can't
    // say: no drop coming, nothing playing, or the audio gone quiet.
    float SecondsToDrop { get; }
    void Dispose();
}

// The final game's music: the two clips in Resources/Music (160 BPM, a beat every 0.375 s, laid out
// below in each clip's own seconds), played by hand, sample by sample (Render), so that its loops,
// cuts and fades land exactly where they should:
//  - Stage one: pt1 fades in (IntroFade) over its build-up, then loops its second part,
//    [IslandLoopStart, the clip's end), for ever. That is 32 bars, so the beat and the eight-bar
//    phrases run straight on through the jump; the riser at the end leads back into the build-up's
//    pickup and its hit at 0:30.1.
//  - ToSea (the click that ends stage one): on the next beat pt2 comes in a whole number of beats
//    before its drop (SeaDrop), as many as fit the time asked for, crossfading from pt1 over
//    TurnFade, so the drop meets the view pulling out over the sea.
//  - Stage two: pt2 plays on and loops its middle part, [SeaDrop, SeaEnding): drop to final chord,
//    48 bars.
//  - ToEnding (the click that shuts him in on the sea): on the next bar line pt2 crossfades
//    (EndingFade) into the bar its final chord follows in the clip (SeaLastBar), so the chord comes
//    the way it was written; or it runs straight on when the loop gets there no later. pt2 then
//    plays out to silence.
// Fades follow a curve: straight for a loop (two copies of the same music sum to one), equal power
// between different music (the loudness holds), eased out of silence. Render runs on the audio
// thread; the requests, and what the main thread reads back, pass under a lock once a block.
public sealed class MouseTrapScore
{
    public enum Part { Silent, IslandIntro, IslandLoop, SeaBuild, SeaLoop, SeaEnding, Finished }

    public const double Bpm = 160.0;
    public const double Beat = 60.0 / Bpm;
    public const double Bar = 4.0 * Beat;
    // pt1: its first beat, which is also a bar line (then a beat every Beat), and where its loop
    // starts.
    public const double IslandFirstBeat = 0.114;
    public const double IslandLoopStart = 29.04;
    // pt2: its first beat, the drop (a bar line, where its loop starts), the final chord (where the
    // loop ends and the ending starts) and the bar that leads into it.
    public const double SeaFirstBeat = 0.264;
    public const double SeaDrop = 11.514;
    public const double SeaEnding = 83.514;
    public const double SeaLastBar = SeaEnding - Bar;
    // Fades, in seconds: pt1 out of silence; a loop; pt1 into pt2; the loop into the last bar; and a
    // clip started from its very first sample (a short fade-in under a tail of the old part).
    public const double IntroFade = 3.0;
    public const double LoopFade = 0.02;
    public const double TurnFade = 0.25;
    public const double EndingFade = 0.25;
    public const double CutFade = 0.004;
    public const double CutTail = 0.08;
    // Nothing is cut sooner than this after it is asked for.
    private const double MinLead = 0.005;

    private enum Curve { Linear, Power, Ease }

    // A clip's samples, 16-bit, interleaved.
    public sealed class Track
    {
        public readonly short[] Samples;
        public readonly int Channels;
        public readonly int Rate;
        public readonly int Frames;

        public Track(short[] samples, int channels, int rate)
        {
            Samples = samples ?? Array.Empty<short>();
            Channels = Mathf.Max(1, channels);
            Rate = Mathf.Max(1, rate);
            Frames = Samples.Length / Channels;
        }

        public double Length => (double)Frames / Rate;

        // A copy of a clip whose audio data has loaded (decompressed on load, or GetData can't read
        // it), read a chunk at a time; null when it can't be read.
        public static Track From(AudioClip clip)
        {
            if (clip == null || clip.loadState != AudioDataLoadState.Loaded || clip.channels < 1 || clip.samples < 1 || clip.frequency < 1)
                return null;
            int channels = clip.channels, frames = clip.samples;
            var samples = new short[(long)frames * channels];
            int chunkFrames = Mathf.Min(frames, 1 << 16);
            var chunk = new float[chunkFrames * channels];
            for (int at = 0; at < frames; at += chunkFrames)
            {
                int count = Mathf.Min(chunkFrames, frames - at);
                float[] buffer = count == chunkFrames ? chunk : new float[count * channels];
                if (!clip.GetData(buffer, at)) return null;
                long offset = (long)at * channels;
                for (int i = 0; i < buffer.Length; i++)
                {
                    float v = buffer[i] * 32767f;
                    samples[offset + i] = (short)(v > 32767f ? 32767f : v < -32768f ? -32768f : v);
                }
            }
            return new Track(samples, channels, clip.frequency);
        }
    }

    private struct Voice
    {
        public bool On;
        public bool Sea;
        public Track Track;
        // Where it is and how far it moves each output sample, in its track's frames.
        public double Position;
        public double Step;
        // How far along its fade it is (0 silent, 1 full), how that changes each output sample until
        // it reaches Target, and the curve that turns it into gain.
        public float Level, Delta, Target;
        public Curve Curve;
        public bool Loops;
        public double LoopStart, LoopEnd;
    }

    private struct Jump
    {
        // The output sample it starts on (its beat lands a pre-roll later), where in which clip it
        // starts (seconds), its fades (output samples) and their curve, and whether it loops.
        public long At;
        public bool Sea;
        public double From;
        public int FadeIn, FadeOut;
        public Curve Curve;
        public bool Loops;
    }

    private readonly Track island, sea;
    private readonly Voice[] voices = new Voice[3];
    private readonly object gate = new object();
    private int main = -1;
    private long frame;
    private int rate;
    private bool started;
    private bool hasJump;
    private Jump jump;
    private long dropFrame = -1;
    // Asked for on the main thread, taken by the next Render.
    private bool askStart, askSea, askEnding;
    private double askDropIn, askLead;
    // What the last Render left, for the main thread.
    private long shownFrame, shownDrop = -1, shownTicks;
    private int shownRate;
    private Part shownPart;
    private double shownPosition = -1.0, shownBlock;

    // Set from the main thread: while it holds, Render is silent and the music keeps its place.
    public volatile bool Paused;

    public MouseTrapScore(Track island, Track sea)
    {
        this.island = island ?? throw new ArgumentNullException(nameof(island));
        this.sea = sea ?? throw new ArgumentNullException(nameof(sea));
    }

    // ---- Main thread ------------------------------------------------------------------------

    public void Start() { lock (gate) askStart = true; }

    public void ToSea(double dropIn)
    {
        lock (gate)
        {
            askSea = true;
            askDropIn = Math.Max(0.0, dropIn);
        }
    }

    public void ToEnding(double lead)
    {
        lock (gate)
        {
            askEnding = true;
            askLead = Math.Max(0.0, lead);
        }
    }

    // As the last Render left them: the part playing, where it is in its clip (seconds, -1 with
    // nothing playing), the output samples played so far, and when it ended (Stopwatch ticks, 0
    // before the first).
    public Part CurrentPart { get { lock (gate) return shownPart; } }
    public double Position { get { lock (gate) return shownPosition; } }
    public long Rendered { get { lock (gate) return shownFrame; } }
    public long LastRender { get { lock (gate) return shownTicks; } }

    // Whether pt2's drop is coming: from ToSea until the ending is asked for. seconds is how much
    // music is still to be played before it as of the last Render (negative once played; before the
    // request is taken, the time asked for), block that Render's length.
    public bool DropAhead(out double seconds, out double block, out long ticks)
    {
        lock (gate)
        {
            block = shownBlock;
            ticks = shownTicks;
            seconds = 0.0;
            if (askSea)
            {
                seconds = askDropIn;
                return true;
            }
            if (shownDrop < 0 || shownRate <= 0) return false;
            seconds = (double)(shownDrop - shownFrame) / shownRate;
            return true;
        }
    }

    // ---- Audio thread -----------------------------------------------------------------------

    // Writes the next block of music over data (channels interleaved, outputRate a second).
    public void Render(float[] data, int channels, int outputRate)
    {
        Array.Clear(data, 0, data.Length);
        if (channels < 1 || outputRate < 1) return;
        rate = outputRate;
        int frames = data.Length / channels;
        if (Paused)
        {
            Publish(frames);
            return;
        }
        bool start, toSea, toEnding;
        double dropIn, lead;
        lock (gate)
        {
            start = askStart;
            toSea = askSea;
            toEnding = askEnding;
            dropIn = askDropIn;
            lead = askLead;
            askStart = askSea = askEnding = false;
        }
        if (start) Begin();
        if (toSea) ScheduleSea(dropIn);
        if (toEnding) ScheduleEnding(lead);
        for (int f = 0; f < frames; f++)
        {
            if (hasJump && frame >= jump.At) Launch();
            for (int i = 0; i < voices.Length; i++)
                if (voices[i].On && voices[i].Loops && voices[i].LoopEnd - voices[i].Position <= LoopFade * voices[i].Track.Rate) LoopBack(i);
            MixFrame(data, f * channels, channels);
            frame++;
        }
        Publish(frames);
    }

    private void MixFrame(float[] data, int at, int channels)
    {
        const float Scale = 1f / 32768f;
        float left = 0f, right = 0f;
        for (int i = 0; i < voices.Length; i++)
        {
            ref Voice v = ref voices[i];
            if (!v.On) continue;
            Track t = v.Track;
            int i0 = (int)v.Position;
            if (i0 >= t.Frames)
            {
                v.On = false;
                continue;
            }
            float w = (float)(v.Position - i0);
            int i1 = i0 + 1 < t.Frames ? i0 + 1 : i0;
            int c = t.Channels;
            float gain = Gain(v.Curve, v.Level) * Scale;
            float l = (t.Samples[i0 * c] * (1f - w) + t.Samples[i1 * c] * w) * gain;
            left += l;
            right += c > 1 ? (t.Samples[i0 * c + 1] * (1f - w) + t.Samples[i1 * c + 1] * w) * gain : l;
            v.Position += v.Step;
            if (v.Delta != 0f)
            {
                v.Level += v.Delta;
                if ((v.Delta > 0f && v.Level >= v.Target) || (v.Delta < 0f && v.Level <= v.Target))
                {
                    v.Level = v.Target;
                    v.Delta = 0f;
                }
            }
            if (v.Target <= 0f && v.Level <= 0f) v.On = false;
        }
        if (channels == 1) data[at] = (left + right) * 0.5f;
        else
        {
            data[at] = left;
            data[at + 1] = right;
        }
    }

    // Stage one's music from the top, fading in, whatever was playing.
    private void Begin()
    {
        for (int i = 0; i < voices.Length; i++) voices[i].On = false;
        main = -1;
        hasJump = false;
        dropFrame = -1;
        Spawn(false, 0.0, Samples(IntroFade), Curve.Ease, true);
    }

    // On the next beat, pt2 from as many beats before its drop as fit dropIn (pt2's beats then fall on
    // pt1's), so the drop lands on a beat as near dropIn from now as there is.
    private void ScheduleSea(double dropIn)
    {
        if (HasMain && voices[main].Sea) return;
        double soonest = TurnFade + MinLead;
        double wait = HasMain ? Wait(Beat, soonest) : soonest;
        int most = (int)Math.Floor((SeaDrop - SeaFirstBeat) / Beat + 1e-6);
        int beats = Math.Max(1, Math.Min(most, (int)Math.Round((dropIn - wait) / Beat)));
        long at = frame + (long)Math.Round(wait * rate);
        SetJump(at, true, SeaDrop - beats * Beat, true, TurnFade, Curve.Power);
        dropFrame = at + (long)Math.Round(beats * Beat * rate);
    }

    // The final chord by way of the bar before it in the clip: on the next bar line (late enough
    // that the chord is at least lead off) pt2 crossfades into SeaLastBar, unless its loop reaches the
    // chord no later by itself, in which case it just stops looping.
    private void ScheduleEnding(double lead)
    {
        dropFrame = -1;
        if (hasJump && jump.Sea && !jump.Loops) return;
        if (HasMain && voices[main].Sea && (!voices[main].Loops || voices[main].Position >= SeaLastBar * voices[main].Track.Rate - 1.0))
        {
            voices[main].Loops = false;
            hasJump = false;
            return;
        }
        double soonest = Math.Max(EndingFade + MinLead, lead - Bar);
        if (!HasMain)
        {
            SetJump(frame + (long)Math.Round(soonest * rate), true, SeaLastBar, false, EndingFade, Curve.Power);
            return;
        }
        double wait = Wait(Bar, soonest);
        ref Voice v = ref voices[main];
        if (v.Sea && v.Loops && (v.LoopEnd - v.Position) / v.Track.Rate <= wait + Bar + 1e-3)
        {
            v.Loops = false;
            hasJump = false;
            return;
        }
        SetJump(frame + (long)Math.Round(wait * rate), true, SeaLastBar, false, EndingFade, Curve.Power);
    }

    // A jump whose clip position from lands on output sample at: the new part starts up to fade early
    // (pre-roll, where the clip has it) and both parts crossfade along curve into that moment; from a
    // clip's first sample it fades in over CutFade instead, under a CutTail of the old part.
    private void SetJump(long at, bool toSea, double from, bool loops, double fade, Curve curve)
    {
        int pre = (int)Math.Round(Math.Min(fade, from) * rate);
        pre = (int)Math.Min(pre, Math.Max(0L, at - frame));
        jump = new Jump
        {
            At = at - pre,
            Sea = toSea,
            From = from - (double)pre / rate,
            FadeIn = Math.Max(pre, Samples(CutFade)),
            FadeOut = pre > 0 ? pre : Samples(CutTail),
            Curve = curve,
            Loops = loops,
        };
        hasJump = true;
    }

    private void Launch()
    {
        hasJump = false;
        for (int i = 0; i < voices.Length; i++)
        {
            if (!voices[i].On) continue;
            voices[i].Loops = false;
            Fade(ref voices[i], 0f, jump.FadeOut, jump.Curve);
        }
        Track t = jump.Sea ? sea : island;
        Spawn(jump.Sea, jump.From * t.Rate, jump.FadeIn, jump.Curve, jump.Loops);
    }

    // At the end of its loop a voice hands over to a copy of itself one loop earlier, the two
    // crossfading straight over what is left of LoopFade (the old one silent at the loop's end).
    private void LoopBack(int i)
    {
        Voice old = voices[i];
        int left = Math.Max(1, (int)Math.Round((old.LoopEnd - old.Position) / old.Step));
        voices[i].Loops = false;
        Fade(ref voices[i], 0f, left, Curve.Linear);
        Spawn(old.Sea, old.Position - (old.LoopEnd - old.LoopStart), left, Curve.Linear, true);
    }

    private void Spawn(bool toSea, double position, int fadeIn, Curve curve, bool loops)
    {
        int slot = -1;
        for (int i = 0; i < voices.Length && slot < 0; i++)
            if (!voices[i].On) slot = i;
        if (slot < 0)
        {
            slot = 0;
            for (int i = 1; i < voices.Length; i++)
                if (Gain(voices[i].Curve, voices[i].Level) < Gain(voices[slot].Curve, voices[slot].Level)) slot = i;
        }
        Track t = toSea ? sea : island;
        voices[slot] = new Voice
        {
            On = true,
            Sea = toSea,
            Track = t,
            Position = Math.Max(0.0, position),
            Step = (double)t.Rate / rate,
            Level = 0f,
            Delta = 1f / Mathf.Max(1, fadeIn),
            Target = 1f,
            Curve = curve,
            Loops = loops,
            LoopStart = (toSea ? SeaDrop : IslandLoopStart) * t.Rate,
            LoopEnd = toSea ? SeaEnding * t.Rate : t.Frames,
        };
        main = slot;
        started = true;
    }

    // Turns a voice towards target (0 or 1) over frames output samples along curve, starting from the
    // gain it has now (so a fade cut short by another doesn't jump).
    private static void Fade(ref Voice v, float target, int frames, Curve curve)
    {
        float gain = Gain(v.Curve, v.Level);
        v.Curve = curve;
        v.Level = LevelFor(curve, gain);
        v.Target = target;
        v.Delta = (target - v.Level) / Mathf.Max(1, frames);
    }

    private static float Gain(Curve curve, float level)
    {
        switch (curve)
        {
            case Curve.Power: return Mathf.Sin(level * (Mathf.PI * 0.5f));
            case Curve.Ease: return level * level * (3f - 2f * level);
            default: return level;
        }
    }

    private static float LevelFor(Curve curve, float gain)
    {
        gain = Mathf.Clamp01(gain);
        switch (curve)
        {
            case Curve.Power: return Mathf.Asin(gain) / (Mathf.PI * 0.5f);
            case Curve.Ease: return 0.5f - Mathf.Sin(Mathf.Asin(1f - 2f * gain) / 3f);
            default: return gain;
        }
    }

    // The part every new part fades in over and is timed by.
    private bool HasMain => main >= 0 && voices[main].On && voices[main].Target > 0f;

    // Seconds until the playing part is on one of its beats (unit Beat) or bar lines (unit Bar), at
    // least soonest off.
    private double Wait(double unit, double soonest)
    {
        Voice v = voices[main];
        double origin = v.Sea ? SeaDrop : IslandFirstBeat;
        double wait = Mod(origin - v.Position / v.Track.Rate, unit);
        while (wait < soonest) wait += unit;
        return wait;
    }

    private Part PartNow()
    {
        if (!HasMain) return started ? Part.Finished : Part.Silent;
        Voice v = voices[main];
        double p = v.Position / v.Track.Rate;
        if (!v.Sea) return p < IslandLoopStart ? Part.IslandIntro : Part.IslandLoop;
        return p < SeaDrop ? Part.SeaBuild : p < SeaEnding ? Part.SeaLoop : Part.SeaEnding;
    }

    private void Publish(int frames)
    {
        Part part = PartNow();
        double position = HasMain ? voices[main].Position / voices[main].Track.Rate : -1.0;
        long ticks = Stopwatch.GetTimestamp();
        lock (gate)
        {
            shownFrame = frame;
            shownDrop = dropFrame;
            shownRate = rate;
            shownPart = part;
            shownPosition = position;
            shownBlock = (double)frames / rate;
            shownTicks = ticks;
        }
    }

    private int Samples(double seconds) => Math.Max(1, (int)Math.Round(seconds * rate));

    private static double Mod(double x, double m)
    {
        double r = x % m;
        return r < 0.0 ? r + m : r;
    }
}

// Plays the final game's music (MouseTrapScore) through an AudioSource of its own, flat (2D), in
// the game's scene. The clips (Resources/Music, imported by Editor/MusicImport) load in the
// background when the game begins and are copied out as soon as they have, then Unity's own copy is
// let go. The source plays a silent carrier clip only so that OnAudioFilterRead runs; the score
// writes over it. It pauses with the pause menu (AudioListener.pause) and goes with the scene.
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class MouseTrapMusic : MonoBehaviour, IMouseTrapMusic
{
    public const string IslandClipPath = "Music/pt1MouseGame";
    public const string SeaClipPath = "Music/pt2MouseGame";
    // With no block played (and no pause) for this long the audio has gone quiet (no device, say),
    // and nothing waits on it.
    private const double SilentAfter = 0.5;

    private volatile MouseTrapScore score;
    private AudioClip islandClip, seaClip, carrier;
    private AudioSource source;
    private int rate;
    private double latency;
    private bool failed;
    private long lastPaused;
    private bool wantPlay, wantSea, wantEnding;
    // The player's MUSIC volume, handed to the audio thread.
    private volatile float volume = 1f;
    private float dropIn, endingLead;

    // Null until the clips have been read.
    public MouseTrapScore Score => score;

    public static MouseTrapMusic Create(Scene scene)
    {
        var holder = new GameObject("Mouse trap music");
        if (scene.IsValid() && scene.isLoaded) SceneManager.MoveGameObjectToScene(holder, scene);
        return holder.AddComponent<MouseTrapMusic>();
    }

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.priority = 0;
        source.volume = 1f;
        source.dopplerLevel = 0f;
        source.bypassEffects = true;
        source.bypassListenerEffects = true;
        source.bypassReverbZones = true;
        rate = AudioSettings.outputSampleRate;
        // What is played now was rendered this long ago.
        AudioSettings.GetDSPBufferSize(out int length, out int buffers);
        latency = rate > 0 ? (double)length * Mathf.Max(1, buffers) / rate : 0.0;
        islandClip = Resources.Load<AudioClip>(IslandClipPath);
        seaClip = Resources.Load<AudioClip>(SeaClipPath);
        failed = rate <= 0 || islandClip == null || seaClip == null || !islandClip.LoadAudioData() || !seaClip.LoadAudioData();
        if (failed) Debug.LogWarning("The final game's music is missing: Resources/" + IslandClipPath + " and Resources/" + SeaClipPath + ".");
    }

    private void Update()
    {
        volume = MusicSetting.Volume;
        if (score == null && !failed) Prepare();
        MouseTrapScore s = score;
        bool paused = AudioListener.pause;
        if (paused) lastPaused = Stopwatch.GetTimestamp();
        if (s != null) s.Paused = paused;
    }

    // Once both clips have loaded: copies them out, lets Unity's copies go and starts the source.
    private void Prepare()
    {
        AudioDataLoadState a = islandClip.loadState, b = seaClip.loadState;
        if (a == AudioDataLoadState.Failed || b == AudioDataLoadState.Failed)
        {
            failed = true;
            Debug.LogWarning("The final game's music failed to load.");
            return;
        }
        // (Unloaded again, as after a script reload in play mode: load once more.)
        if (a == AudioDataLoadState.Unloaded) islandClip.LoadAudioData();
        if (b == AudioDataLoadState.Unloaded) seaClip.LoadAudioData();
        if (a != AudioDataLoadState.Loaded || b != AudioDataLoadState.Loaded) return;
        MouseTrapScore.Track island = MouseTrapScore.Track.From(islandClip), sea = MouseTrapScore.Track.From(seaClip);
        islandClip.UnloadAudioData();
        seaClip.UnloadAudioData();
        if (island == null || sea == null)
        {
            failed = true;
            Debug.LogWarning("The final game's music can't be read: its clips must decompress on load.");
            return;
        }
        var s = new MouseTrapScore(island, sea);
        if (wantPlay) s.Start();
        if (wantSea) s.ToSea(dropIn);
        if (wantEnding) s.ToEnding(endingLead);
        score = s;
        carrier = AudioClip.Create("Mouse trap music carrier", rate, 2, rate, false);
        source.clip = carrier;
        source.loop = true;
        source.Play();
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        MouseTrapScore s = score;
        if (s == null)
        {
            Array.Clear(data, 0, data.Length);
            return;
        }
        s.Render(data, channels, rate);
        // The player's MUSIC volume (read on the main thread).
        float gain = volume;
        if (gain >= 0.9999f) return;
        for (int i = 0; i < data.Length; i++) data[i] *= gain;
    }

    public void Play()
    {
        wantPlay = true;
        score?.Start();
    }

    public void ToSea(float dropIn)
    {
        if (wantSea) return;
        wantSea = true;
        this.dropIn = dropIn;
        score?.ToSea(dropIn);
    }

    public void ToEnding(float lead)
    {
        if (wantEnding) return;
        wantEnding = true;
        endingLead = lead;
        score?.ToEnding(lead);
    }

    public float SecondsToDrop
    {
        get
        {
            MouseTrapScore s = score;
            if (s == null || !s.DropAhead(out double seconds, out double block, out long ticks)) return float.NaN;
            long now = Stopwatch.GetTimestamp();
            // Gone quiet: it can't say.
            if (!s.Paused && (now - Math.Max(ticks, lastPaused)) / (double)Stopwatch.Frequency > SilentAfter) return float.NaN;
            // The last block went out a little while ago (never counting more than a block).
            double since = ticks != 0 ? Math.Min(Math.Max(0.0, (now - ticks) / (double)Stopwatch.Frequency), block) : 0.0;
            return (float)(seconds + latency - since);
        }
    }

    public void Dispose()
    {
        if (this == null) return;
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }

    private void OnDestroy()
    {
        score = null;
        if (source != null) source.Stop();
        if (carrier == null) return;
        if (Application.isPlaying) Destroy(carrier);
        else DestroyImmediate(carrier);
    }
}
