using UnityEngine;

// The player's music volume (0 to 1 in tenths, default 0.8), chosen on the settings page's MUSIC
// slider and kept in PlayerPrefs. The game's music (GameMusic) and the final game's (MouseTrapMusic)
// play at it; changes apply at once.
public static class MusicSetting
{
    public const float Default = 0.8f;
    public const int StopCount = 11;
    public const string PrefsKey = "Settings.MusicVolume";

    private static float value = Default;
    private static bool loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        value = Default;
        loaded = false;
    }

    public static float Volume
    {
        get
        {
            Load();
            return value;
        }
    }

    // The slider's stop (0 silent to StopCount - 1 full), and setting it.
    public static int Stop => Mathf.RoundToInt(Volume * (StopCount - 1));
    public static void SetStop(int stop, bool save = true) => Set(Mathf.Clamp(stop, 0, StopCount - 1) / (float)(StopCount - 1), save);

    public static void Set(float volume, bool save = true)
    {
        value = Clamp(volume);
        loaded = true;
        if (!save) return;
        PlayerPrefs.SetFloat(PrefsKey, value);
        PlayerPrefs.Save();
    }

    public static float Clamp(float volume) => float.IsNaN(volume) || float.IsInfinity(volume) ? Default : Mathf.Clamp01(volume);

    private static void Load()
    {
        if (loaded) return;
        loaded = true;
        value = Clamp(PlayerPrefs.GetFloat(PrefsKey, Default));
    }
}
