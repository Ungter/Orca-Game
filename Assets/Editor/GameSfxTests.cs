using System;
using NUnit.Framework;
using UnityEngine;

// The sound effects (GameSfx, Resources/Sfx) and the recorded wind under IslandAmbience.
public class GameSfxTests
{
    [Test]
    public void EveryCueHasAGainAndEachOfItsTakesLoads()
    {
        int cues = Enum.GetValues(typeof(GameSfx.Cue)).Length;
        Assert.AreEqual(cues, GameSfx.Clips.Length, "Takes for every cue.");
        Assert.AreEqual(cues, GameSfx.Gains.Length, "A gain for every cue.");
        foreach (string[] takes in GameSfx.Clips)
        {
            Assert.Greater(takes.Length, 0);
            foreach (string take in takes) Assert.IsNotNull(GameSfx.Load(take), "Resources/Sfx/" + take);
        }
        foreach (float gain in GameSfx.Gains) Assert.That(gain, Is.InRange(0.05f, 1f));
        foreach (string take in IslandAmbience.WindClips) Assert.IsNotNull(GameSfx.Load(take), "Resources/Sfx/" + take);
    }

    // The boat's three wave takes are one recording, faded in, looping and faded out, so they hand
    // over in step only when they are the same length.
    [Test]
    public void TheBoatsWaveTakesRunInStep()
    {
        AudioClip intro = GameSfx.Load(GameSfx.Clips[(int)GameSfx.Cue.WavesIn][0]);
        AudioClip loop = GameSfx.Load(GameSfx.Clips[(int)GameSfx.Cue.Waves][0]);
        AudioClip outro = GameSfx.Load(GameSfx.Clips[(int)GameSfx.Cue.WavesOut][0]);
        // To within a couple of samples (the exports differ by one).
        Assert.LessOrEqual(Mathf.Abs(loop.samples - intro.samples), 2);
        Assert.LessOrEqual(Mathf.Abs(loop.samples - outro.samples), 2);
        Assert.Greater(loop.length, IslandAmbience.WindOverlap);
        foreach (string take in IslandAmbience.WindClips)
            Assert.Greater(GameSfx.Load(take).length, IslandAmbience.WindOverlap * 2f, take + " outlasts the overlap at both ends.");
    }

    [Test]
    public void FootstepsAreGrassOnTheGroundAndTheHillsAndCobblesElsewhere()
    {
        Assert.IsTrue(GameSfx.IsGrassMaterial("GroundMat"));
        Assert.IsTrue(GameSfx.IsGrassMaterial("GroundMat (Instance)"));
        Assert.IsTrue(GameSfx.IsGrassMaterial("Lighthouse-aiStandardSurface3"));
        Assert.IsTrue(GameSfx.IsGrassMaterial("Meadow Grass"));
        Assert.IsFalse(GameSfx.IsGrassMaterial("Sidewalk Cobblestone"));
        Assert.IsFalse(GameSfx.IsGrassMaterial("DockMat"));
        Assert.IsFalse(GameSfx.IsGrassMaterial("SceneryMat"));
        Assert.IsFalse(GameSfx.IsGrassMaterial(null));
    }

    [Test]
    public void NothingSoundsOutsidePlayMode()
    {
        GameSfx.Play(GameSfx.Cue.Dig);
        GameSfx.Hold(GameSfx.Cue.DiceRolling);
        GameSfx.Talk(Speaker.Orca);
        GameSfx.Sail();
        GameSfx.Footstep(Vector3.up * 100f, 200f);
        Assert.IsNull(GameSfx.Instance);
        Assert.IsNull(UnityEngine.Object.FindAnyObjectByType<GameSfx>());
    }
}
