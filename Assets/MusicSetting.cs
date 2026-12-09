using UnityEngine;

// A saved volume, 0 to 1 in tenths, kept in PlayerPrefs under its own key; changes apply at once.
// The SOUND page of the settings has one slider for each: MUSIC (MusicSetting), SFX (SfxSetting)
// and AMBIENCE (AmbienceSetting).
public sealed class VolumeSetting
{
    public const int StopCount = 11;

    public readonly string PrefsKey;
    public readonly float Default;
    private float value;
    private bool loaded;

    public VolumeSetting(string prefsKey, float defaultVolume)
    {
        PrefsKey = prefsKey;
        Default = defaultVolume;
        value = defaultVolume;
    }

    public float Volume
    {
        get
        {
            Load();
            return value;
        }
    }

    // The slider's stop (0 silent to StopCount - 1 full), and setting it.
    public int Stop => Mathf.RoundToInt(Volume * (StopCount - 1));
    public void SetStop(int stop, bool save = true) => Set(Mathf.Clamp(stop, 0, StopCount - 1) / (float)(StopCount - 1), save);

    public void Set(float volume, bool save = true)
    {
        value = Clamp(volume);
        loaded = true;
        if (!save) return;
        PlayerPrefs.SetFloat(PrefsKey, value);
        PlayerPrefs.Save();
    }

    public float Clamp(float volume) => float.IsNaN(volume) || float.IsInfinity(volume) ? Default : Mathf.Clamp01(volume);

    // Back to unread (a new play session reads PlayerPrefs again).
    public void Reset()
    {
        value = Default;
        loaded = false;
    }

    private void Load()
    {
        if (loaded) return;
        loaded = true;
        value = Clamp(PlayerPrefs.GetFloat(PrefsKey, Default));
    }
}

// The player's music volume (default 0.8): the game's music (GameMusic) and the final game's
// (MouseTrapMusic) play at it.
public static class MusicSetting
{
    public const float Default = 0.8f;
    public const int StopCount = VolumeSetting.StopCount;
    public const string PrefsKey = "Settings.MusicVolume";
    public static readonly VolumeSetting Setting = new VolumeSetting(PrefsKey, Default);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Setting.Reset();

    public static float Volume => Setting.Volume;
    public static int Stop => Setting.Stop;
    public static void SetStop(int stop, bool save = true) => Setting.SetStop(stop, save);
    public static void Set(float volume, bool save = true) => Setting.Set(volume, save);
    public static float Clamp(float volume) => Setting.Clamp(volume);
}

// The player's sound-effects volume (default 0.8): everything GameSfx plays.
public static class SfxSetting
{
    public const float Default = 0.8f;
    public const string PrefsKey = "Settings.SfxVolume";
    public static readonly VolumeSetting Setting = new VolumeSetting(PrefsKey, Default);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Setting.Reset();

    public static float Volume => Setting.Volume;
    public static void Set(float volume, bool save = true) => Setting.Set(volume, save);
}

// The player's ambience volume (default 0.8): the island's surf, wind, rain and thunder
// (IslandAmbience).
public static class AmbienceSetting
{
    public const float Default = 0.8f;
    public const string PrefsKey = "Settings.AmbienceVolume";
    public static readonly VolumeSetting Setting = new VolumeSetting(PrefsKey, Default);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Setting.Reset();

    public static float Volume => Setting.Volume;
    public static void Set(float volume, bool save = true) => Setting.Set(volume, save);
}
