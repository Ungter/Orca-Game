using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Part = MouseTrapScore.Part;

public class MouseTrapMusicTests
{
    // Stand-in clips as long as the real ones, at 1 kHz, played out at 1 kHz: a sample is a
    // millisecond. A 10 Hz tone fits both loops a whole number of times, so a loop is seamless in
    // the clip and must stay so through its crossfade.
    private const int Rate = 1000;

    private static MouseTrapScore.Track Tone(double seconds)
    {
        int frames = (int)Math.Round(seconds * Rate);
        var samples = new short[frames * 2];
        for (int i = 0; i < frames; i++)
            samples[2 * i] = samples[2 * i + 1] = (short)(Math.Sin(2.0 * Math.PI * 10.0 * i / Rate) * 16000.0);
        return new MouseTrapScore.Track(samples, 2, Rate);
    }

    private static MouseTrapScore NewScore() => new MouseTrapScore(Tone(3697920 / 48000.0), Tone(4195637 / 48000.0));

    // Plays seconds of music, 16 samples a block; returns the left channel.
    private static List<float> Play(MouseTrapScore score, double seconds)
    {
        var heard = new List<float>();
        int frames = (int)Math.Round(seconds * Rate);
        for (int done = 0; done < frames;)
        {
            int n = Math.Min(16, frames - done);
            var block = new float[n * 2];
            score.Render(block, 2, Rate);
            for (int i = 0; i < n; i++) heard.Add(block[2 * i]);
            done += n;
        }
        return heard;
    }

    // Plays a sample at a time until the part is playing; how many samples that took.
    private static int PlayUntil(MouseTrapScore score, Part part, double limit)
    {
        var block = new float[2];
        for (int n = 1; n <= limit * Rate; n++)
        {
            score.Render(block, 2, Rate);
            if (score.CurrentPart == part) return n;
        }
        Assert.Fail(part + " never came.");
        return -1;
    }

    // Stage one's music, then pt2 played on until it is at seconds into its loop.
    private static MouseTrapScore AtSea(double seconds)
    {
        MouseTrapScore score = NewScore();
        score.Start();
        score.ToSea(0.0);
        var block = new float[2];
        for (int n = 0; n < 200000; n++)
        {
            score.Render(block, 2, Rate);
            if (score.CurrentPart == Part.SeaLoop && score.Position >= seconds - 5e-4) return score;
        }
        Assert.Fail("pt2 never got to " + seconds);
        return null;
    }

    private static float Loudest(List<float> heard)
    {
        float loudest = 0f;
        foreach (float sample in heard) loudest = Mathf.Max(loudest, Mathf.Abs(sample));
        return loudest;
    }

    private static float BiggestStep(List<float> heard)
    {
        float step = 0f;
        for (int i = 1; i < heard.Count; i++) step = Mathf.Max(step, Mathf.Abs(heard[i] - heard[i - 1]));
        return step;
    }

    [Test]
    public void StageOnePlaysItsBuildUpOnceThenLoopsItsSecondPartOnTheBeat()
    {
        MouseTrapScore score = NewScore();
        Assert.AreEqual(Part.Silent, score.CurrentPart);
        score.Start();
        Play(score, 29.0);
        Assert.AreEqual(Part.IslandIntro, score.CurrentPart);
        Assert.AreEqual(29.0, score.Position, 1e-3);
        Play(score, 48.0);
        Assert.AreEqual(Part.IslandLoop, score.CurrentPart);
        Assert.AreEqual(77.0, score.Position, 1e-3);
        Play(score, 0.1);
        Assert.AreEqual(29.1, score.Position, 1e-3, "From pt1's end back 48 s, 32 bars, so the beat runs on.");
        Play(score, 48.0);
        Assert.AreEqual(Part.IslandLoop, score.CurrentPart);
        Assert.AreEqual(29.1, score.Position, 1e-3, "And again.");
    }

    [Test]
    public void TheMusicFadesInFromSilenceAsTheGameBegins()
    {
        MouseTrapScore score = NewScore();
        score.Start();
        List<float> start = Play(score, 0.3);
        Assert.Less(Loudest(start), 0.02f, "Barely there at first.");
        Play(score, 1.2);
        float halfway = Loudest(Play(score, 0.3));
        Assert.That(halfway, Is.InRange(0.15f, 0.4f), "Coming up.");
        Play(score, MouseTrapScore.IntroFade - 1.8);
        Assert.Greater(Loudest(Play(score, 0.3)), 0.47f, "Full after IntroFade.");
        Assert.Less(BiggestStep(start), 0.035f);
    }

    [Test]
    public void TheLoopCrossfadesWithoutAClickOrADip()
    {
        MouseTrapScore score = NewScore();
        score.Start();
        Play(score, 76.9);
        List<float> heard = Play(score, 0.3);
        Assert.Less(BiggestStep(heard), 0.035f, "No step bigger than the tone's own.");
        Assert.Greater(Loudest(heard), 0.47f, "Full strength through the loop.");
    }

    [Test]
    public void TheClickThatEndsStageOneBringsPt2InOnTheNextBeatJustEarlyEnoughForItsDrop()
    {
        MouseTrapScore score = NewScore();
        score.Start();
        Play(score, 40.0);
        score.ToSea(3.7);
        Assert.IsTrue(score.DropAhead(out double estimate, out _, out _), "Coming as soon as it is asked for.");
        Assert.AreEqual(3.7, estimate, 1e-9);
        Play(score, 0.001);
        // pt1 at 40 s is 0.136 s past a beat, so the first beat a crossfade (0.25 s) off is 0.614 s
        // away; then 8 beats of pt2 fit 3.7 s best, so it comes in at 8.514 s (crossfading from 8.264).
        Assert.IsTrue(score.DropAhead(out double toDrop, out _, out _));
        Assert.AreEqual(3.614 - 0.001, toDrop, 1e-6);
        Assert.AreEqual(0.364, PlayUntil(score, Part.SeaBuild, 1.0) / (double)Rate, 1.5e-3, "Crossfading in before the beat.");
        Assert.AreEqual(8.264, score.Position, 2e-3);
        Assert.AreEqual(3.249, PlayUntil(score, Part.SeaLoop, 5.0) / (double)Rate, 2e-3, "Then its drop.");
        Assert.IsTrue(score.DropAhead(out toDrop, out _, out _));
        Assert.LessOrEqual(toDrop, 0.0, "Played.");
    }

    [Test]
    public void TheTurnToPt2CrossfadesWithoutAClick()
    {
        MouseTrapScore score = NewScore();
        score.Start();
        Play(score, 40.0);
        score.ToSea(3.7);
        List<float> heard = Play(score, 1.0);
        Assert.Less(BiggestStep(heard), 0.05f);
    }

    [Test]
    public void Pt2LoopsItsMiddlePartFromTheDropToTheFinalChord()
    {
        MouseTrapScore score = AtSea(83.4);
        Play(score, 0.2);
        Assert.AreEqual(Part.SeaLoop, score.CurrentPart);
        Assert.AreEqual(83.6 - 72.0, score.Position, 1e-3, "Back 72 s, 48 bars: to the drop and on.");
    }

    [Test]
    public void ShutInOnTheSeaPt2GoesIntoTheFinalChordByWayOfItsLastBarThenFallsSilent()
    {
        MouseTrapScore score = AtSea(50.0);
        score.ToEnding(0.9);
        // pt2 at 50 s is 0.986 s into a bar: on the next bar line, 0.514 s off, it is in its last bar
        // (having crossfaded into it over the 0.25 s before), and the chord follows a bar later.
        List<float> heard = Play(score, 0.3);
        Assert.AreEqual(MouseTrapScore.SeaLastBar - MouseTrapScore.EndingFade + 0.036, score.Position, 2e-3);
        Assert.Less(BiggestStep(heard), 0.05f, "Crossfaded, not cut.");
        Assert.AreEqual(1.714, PlayUntil(score, Part.SeaEnding, 3.0) / (double)Rate, 1.5e-3);
        Assert.AreEqual(MouseTrapScore.SeaEnding, score.Position, 2e-3);
        Assert.IsFalse(score.DropAhead(out _, out _, out _));
        PlayUntil(score, Part.Finished, 5.0);
        foreach (float sample in Play(score, 0.5)) Assert.AreEqual(0f, sample, "Played out.");
    }

    [Test]
    public void ShutInNearTheLoopsEndPt2RunsStraightOnIntoItsEnding()
    {
        MouseTrapScore score = AtSea(81.0);
        score.ToEnding(0.5);
        Play(score, 2.4);
        Assert.AreEqual(Part.SeaLoop, score.CurrentPart);
        Assert.AreEqual(83.4, score.Position, 1e-3, "No jump: by itself it gets to the chord no later.");
        Play(score, 0.2);
        Assert.AreEqual(Part.SeaEnding, score.CurrentPart);
        Assert.AreEqual(83.6, score.Position, 1e-3);

        score = AtSea(82.5);
        score.ToEnding(0.9);
        Play(score, 1.1);
        Assert.AreEqual(Part.SeaEnding, score.CurrentPart, "Already in its last bar: on into the chord.");
        Assert.AreEqual(83.6, score.Position, 1e-3);
    }

    [Test]
    public void PausedTheMusicIsSilentAndKeepsItsPlace()
    {
        MouseTrapScore score = NewScore();
        score.Start();
        Play(score, 10.0);
        score.Paused = true;
        score.ToSea(3.7);
        foreach (float sample in Play(score, 1.0)) Assert.AreEqual(0f, sample);
        Assert.AreEqual(10.0, score.Position, 1e-3);
        Assert.AreEqual(Part.IslandIntro, score.CurrentPart, "What was asked waits too.");
        score.Paused = false;
        Play(score, 0.001);
        Assert.AreEqual(10.001, score.Position, 1e-3, "On from where it was.");
        PlayUntil(score, Part.SeaBuild, 1.0);
    }

    [Test]
    public void TheMusicIsImportedAsItsCueSheetExpects()
    {
        foreach ((string path, int frames) in new[] { (MouseTrapMusic.IslandClipPath, 3697920), (MouseTrapMusic.SeaClipPath, 4195637) })
        {
            var clip = Resources.Load<AudioClip>(path);
            Assert.IsNotNull(clip, path + " is in Resources.");
            Assert.AreEqual(48000, clip.frequency, path);
            Assert.AreEqual(2, clip.channels, path);
            Assert.AreEqual(frames, clip.samples, path + ": every sample kept, so the cue sheet's times hold.");
            var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, importer.defaultSampleSettings.loadType, "Only then can its samples be read.");
            Assert.IsFalse(importer.defaultSampleSettings.preloadAudioData, "Loaded when the game begins, not with the scene.");
            Assert.IsTrue(importer.loadInBackground);
        }
        double beats(double seconds) => seconds / MouseTrapScore.Beat;
        Assert.AreEqual(128.0, beats(3697920 / 48000.0 - MouseTrapScore.IslandLoopStart), 1e-6, "pt1's loop is 32 whole bars.");
        Assert.AreEqual(192.0, beats(MouseTrapScore.SeaEnding - MouseTrapScore.SeaDrop), 1e-6, "pt2's is 48.");
        Assert.AreEqual(30.0, beats(MouseTrapScore.SeaDrop - MouseTrapScore.SeaFirstBeat), 1e-6, "The drop is on a beat.");
        Assert.AreEqual(222.0, beats(MouseTrapScore.SeaEnding - MouseTrapScore.SeaFirstBeat), 1e-6, "So is the final chord.");
        Assert.AreEqual(47.0, (MouseTrapScore.SeaLastBar - MouseTrapScore.SeaDrop) / MouseTrapScore.Bar, 1e-6, "Its last bar starts on a bar line.");
        Assert.Less(MouseTrapScore.SeaEnding, 4195637 / 48000.0);
    }
}
