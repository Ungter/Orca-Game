using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class GameMusicTests
{
    private GameObject holder;
    private GameMusic music;
    private float volume;

    [SetUp]
    public void SetUp()
    {
        volume = MusicSetting.Volume;
        MusicSetting.Set(1f, false);
        holder = new GameObject("Game music test");
        music = holder.AddComponent<GameMusic>();
        typeof(GameMusic).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(music, null);
        music.Muted = true;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(holder);
        MusicSetting.Set(volume, false);
    }

    // Most important first: the credits, then silence for the final game (it has its own music), the
    // title screen, the hat trick, the game of 21, the potion hunt, and otherwise the overworld.
    [Test]
    public void TheTrackFollowsWhatThePlayerIsDoing()
    {
        Assert.AreEqual(GameMusic.Track.Overworld, GameMusic.Choose(false, false, false, false, false, false));
        Assert.AreEqual(GameMusic.Track.Potion, GameMusic.Choose(false, false, false, false, false, true));
        Assert.AreEqual(GameMusic.Track.TwentyOne, GameMusic.Choose(false, false, false, false, true, true));
        Assert.AreEqual(GameMusic.Track.Hats, GameMusic.Choose(false, false, false, true, true, true));
        Assert.AreEqual(GameMusic.Track.Menu, GameMusic.Choose(false, false, true, true, true, true));
        Assert.AreEqual(GameMusic.Track.None, GameMusic.Choose(false, true, true, true, true, true), "The final game plays its own.");
        Assert.AreEqual(GameMusic.Track.Credits, GameMusic.Choose(true, true, true, true, true, true));
    }

    // Every track is in Resources/GameMusic, stereo, about a minute or less of loop, and streams from
    // disk as Vorbis.
    [Test]
    public void EveryTrackIsThereAndStreams()
    {
        for (int i = 1; i < GameMusic.Clips.Length; i++)
        {
            AudioClip clip = Resources.Load<AudioClip>(GameMusic.Folder + GameMusic.Clips[i]);
            Assert.IsNotNull(clip, GameMusic.Clips[i]);
            Assert.AreEqual(2, clip.channels);
            Assert.That(clip.length, Is.InRange(20f, 90f), GameMusic.Clips[i]);
            var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
            Assert.AreEqual(AudioClipLoadType.Streaming, importer.defaultSampleSettings.loadType, GameMusic.Clips[i]);
            Assert.AreEqual(AudioCompressionFormat.Vorbis, importer.defaultSampleSettings.compressionFormat);
            Assert.That(GameMusic.Gains[i], Is.InRange(0.3f, 1f));
        }
        Assert.AreEqual(System.Enum.GetValues(typeof(GameMusic.Track)).Length, GameMusic.Clips.Length);
        Assert.AreEqual(GameMusic.Clips.Length, GameMusic.Gains.Length);
    }

    // A change fades the old track out on one source while the new one fades in on the other; the
    // player's MUSIC volume scales it all.
    [Test]
    public void ANewTrackFadesInWhileTheOldFadesOut()
    {
        music.Tick(0.1f, GameMusic.Track.Overworld);
        Assert.AreEqual(GameMusic.Track.Overworld, music.Current);
        int first = music.PlayingOn(0) == GameMusic.Track.Overworld ? 0 : 1;
        Assert.AreEqual(GameMusic.Track.Overworld, music.PlayingOn(first));
        Assert.AreEqual(music.Clip(GameMusic.Track.Overworld), music.Source(first).clip);
        Assert.Less(music.LevelOf(first), 0.2f, "Fading in.");
        music.Tick(GameMusic.FadeIn, GameMusic.Track.Overworld);
        Assert.AreEqual(1f, music.LevelOf(first), 1e-4f);
        Assert.AreEqual(GameMusic.Gains[(int)GameMusic.Track.Overworld], music.Source(first).volume, 1e-4f);
        MusicSetting.Set(0.5f, false);
        music.Tick(0.01f, GameMusic.Track.Overworld);
        Assert.AreEqual(GameMusic.Gains[(int)GameMusic.Track.Overworld] * 0.5f, music.Source(first).volume, 1e-4f, "At the MUSIC volume.");

        music.Tick(0.1f, GameMusic.Track.Potion);
        int second = 1 - first;
        Assert.AreEqual(GameMusic.Track.Potion, music.PlayingOn(second), "On the other source.");
        Assert.AreEqual(music.Clip(GameMusic.Track.Potion), music.Source(second).clip);
        Assert.Less(music.LevelOf(first), 1f, "The overworld fades out...");
        Assert.Greater(music.LevelOf(second), 0f, "...as the hunt's music fades in.");
        music.Tick(Mathf.Max(GameMusic.FadeIn, GameMusic.FadeOut), GameMusic.Track.Potion);
        Assert.AreEqual(GameMusic.Track.None, music.PlayingOn(first), "Faded out, it stops.");
        Assert.AreEqual(1f, music.LevelOf(second), 1e-4f);

        // Back before the old one has faded: it comes back up where it is, not from its start.
        music.Tick(0.1f, GameMusic.Track.Hats);
        music.Tick(0.1f, GameMusic.Track.Potion);
        Assert.AreEqual(GameMusic.Track.Potion, music.PlayingOn(second));
        Assert.Greater(music.LevelOf(second), 0.8f, "Back up from where it was.");

        // Silence for the final game.
        music.Tick(0.1f, GameMusic.Track.None);
        music.Tick(GameMusic.FadeOut, GameMusic.Track.None);
        Assert.AreEqual(GameMusic.Track.None, music.PlayingOn(0));
        Assert.AreEqual(GameMusic.Track.None, music.PlayingOn(1));
    }

    // The credits' music goes with their fade to black, and nothing plays on the way home after them
    // until the title starts coming in from black.
    [Test]
    public void TheCreditsMusicFadesWithThePictureAndNothingPlaysOnTheWayHome()
    {
        EndCredits credits = EndCredits.Show(() => { });
        try
        {
            Assert.AreEqual(GameMusic.Track.Credits, GameMusic.Wanted());
            EndCredits.Skip();
            credits.Tick(0.1f);
            Assert.AreEqual(GameMusic.Track.None, GameMusic.Wanted(), "Fading to black, the credits' music fades out.");
        }
        finally
        {
            EndCredits.Cancel();
        }

        TitleScreen.ComeHome();
        try
        {
            Assert.IsTrue(TitleScreen.OnTheWayHome);
            Assert.AreEqual(1f, TitleScreen.Darkness, "Black on the way home.");
            Assert.AreEqual(GameMusic.Track.None, GameMusic.Wanted(), "Silent until the title comes in.");
        }
        finally
        {
            typeof(TitleScreen).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        }
        Assert.IsFalse(TitleScreen.OnTheWayHome);
        Assert.AreEqual(0f, TitleScreen.Darkness);
    }

    // The title music can rise slower, with the title's fade from black (home after the credits).
    [Test]
    public void TheTitleMusicCanRiseWithASlowerFade()
    {
        music.Tick(0.5f, GameMusic.Track.Menu, TitleScreen.HomecomingFade);
        int menu = music.PlayingOn(0) == GameMusic.Track.Menu ? 0 : 1;
        Assert.AreEqual(0.5f / TitleScreen.HomecomingFade, music.LevelOf(menu), 1e-3f);
        music.Tick(TitleScreen.HomecomingFade, GameMusic.Track.Menu, TitleScreen.HomecomingFade);
        Assert.AreEqual(1f, music.LevelOf(menu), 1e-4f);
    }

    [Test]
    public void TheMusicVolumeIsSavedInTenths()
    {
        MusicSetting.SetStop(3, false);
        Assert.AreEqual(0.3f, MusicSetting.Volume, 1e-4f);
        Assert.AreEqual(3, MusicSetting.Stop);
        MusicSetting.Set(7f, false);
        Assert.AreEqual(1f, MusicSetting.Volume, "Clamped.");
        MusicSetting.Set(float.NaN, false);
        Assert.AreEqual(MusicSetting.Default, MusicSetting.Volume);
    }
}
