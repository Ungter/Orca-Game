using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// The player's brightness setting (0.5x-2x, default 1x), chosen on the pause menu's BRIGHTNESS
// slider and kept in PlayerPrefs. Applied on every scene load through a global URP Volume of its
// own, created when missing at a priority above the scene's Global Volume, whose ColorAdjustments
// overrides only post exposure: the scene's own exposure plus log2(value) stops. Screen cameras
// get post-processing switched on so the volume shows; with no URP post-processing at all a
// full-screen IMGUI wash (white to brighten, black to darken) under the HUD stands in for it.
// Installs itself when the game starts; changes apply at once, so the slider previews live.
public class BrightnessSetting : MonoBehaviour
{
    public const float Min = 0.5f;
    public const float Max = 2f;
    public const float Default = 1f;
    // The pause menu slider moves in steps this big, Min to Max.
    public const float Step = 0.1f;
    public const string PrefsKey = "Settings.Brightness";
    // Above any volume a scene places by hand, so its exposure is the one that counts.
    public const float VolumePriority = 1000f;
    private const string VolumeName = "Brightness Volume";
    // Seconds between checks for new cameras that need post-processing.
    private const float CameraCheckInterval = 1f;
    // Strongest IMGUI wash at either end of the range when post-processing is unavailable.
    private const float MaxOverlayAlpha = 0.45f;

    public static float Value { get; private set; } = Default;
    // False when the brightness has to be faked with the IMGUI overlay.
    public static bool UsesPostProcessing { get; private set; } = true;

    private static BrightnessSetting instance;
    private static Volume volume;
    private static VolumeProfile profile;
    private static ColorAdjustments adjustments;
    private static bool loaded;
    private float nextCameraCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Value = Default;
        UsesPostProcessing = true;
        instance = null;
        volume = null;
        profile = null;
        adjustments = null;
        loaded = false;
    }

    // Unsubscribing first keeps play mode without domain reload to one handler.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance == null && FindAnyObjectByType<BrightnessSetting>() == null)
            DontDestroyOnLoad(new GameObject("Brightness", typeof(BrightnessSetting)));
        Apply();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Apply();
    }

    // Stops up or down the post exposure moves for a brightness: 2x is +1, 0.5x is -1.
    public static float ToExposure(float value)
    {
        return Mathf.Log(Clamp(value), 2f);
    }

    public static float Clamp(float value)
    {
        return float.IsNaN(value) || float.IsInfinity(value) ? Default : Mathf.Clamp(value, Min, Max);
    }

    public static int StopCount => Mathf.RoundToInt((Max - Min) / Step) + 1;

    public static float StopValue(int stop)
    {
        return Clamp(Min + Mathf.Clamp(stop, 0, StopCount - 1) * Step);
    }

    public static int NearestStop(float value)
    {
        return Mathf.Clamp(Mathf.RoundToInt((Clamp(value) - Min) / Step), 0, StopCount - 1);
    }

    // Reads the saved brightness; anything out of range snaps into it.
    public static void Load()
    {
        Value = Clamp(PlayerPrefs.GetFloat(PrefsKey, Default));
        loaded = true;
    }

    // Saves and applies a brightness at once (the pause menu calls this while dragging).
    public static void Set(float value)
    {
        Value = Clamp(value);
        loaded = true;
        PlayerPrefs.SetFloat(PrefsKey, Value);
        Apply();
    }

    // Puts the current brightness on screen, building the volume when the scene has none of ours.
    public static void Apply()
    {
        if (!loaded) Load();
        if (!Application.isPlaying) return;

        UsesPostProcessing = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset;
        if (!UsesPostProcessing) return;
        EnsureVolume();
        adjustments.postExposure.Override(SceneExposure() + ToExposure(Value));
        UsesPostProcessing = EnableCameraPostProcessing();
    }

    private static void EnsureVolume()
    {
        if (volume == null)
        {
            var holder = new GameObject(VolumeName);
            DontDestroyOnLoad(holder);
            volume = holder.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = VolumePriority;
            volume.weight = 1f;
        }
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = VolumeName;
            profile.hideFlags = HideFlags.DontSave;
            adjustments = null;
        }
        if (adjustments == null && !profile.TryGet(out adjustments))
            // Only post exposure is overridden; the scene's colour grading still comes through.
            adjustments = profile.Add<ColorAdjustments>(false);
        volume.sharedProfile = profile;
    }

    // The post exposure the scene's own highest-priority global volume sets, so ours adds to it.
    private static float SceneExposure()
    {
        float exposure = 0f;
        float best = float.NegativeInfinity;
        foreach (Volume other in FindObjectsByType<Volume>(FindObjectsInactive.Exclude))
        {
            if (other == volume || !other.isGlobal || !other.isActiveAndEnabled || other.priority < best) continue;
            VolumeProfile otherProfile = other.sharedProfile;
            if (otherProfile == null || !otherProfile.TryGet(out ColorAdjustments colour) ||
                !colour.active || !colour.postExposure.overrideState) continue;
            best = other.priority;
            exposure = colour.postExposure.value;
        }
        return exposure;
    }

    // Turns post-processing on for every camera drawing to the screen; true when at least one does.
    private static bool EnableCameraPostProcessing()
    {
        bool any = false;
        foreach (Camera cam in Camera.allCameras)
        {
            if (cam.cameraType != CameraType.Game || cam.targetTexture != null) continue;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data == null || data.renderType != CameraRenderType.Base) continue;
            if (!data.renderPostProcessing) data.renderPostProcessing = true;
            any = true;
        }
        return any || Camera.allCamerasCount == 0;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // Cameras made later (cutscenes, minigames) get post-processing too.
    private void LateUpdate()
    {
        if (Time.unscaledTime < nextCameraCheck) return;
        nextCameraCheck = Time.unscaledTime + CameraCheckInterval;
        if (volume == null || profile == null) Apply();
        else if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
            UsesPostProcessing = EnableCameraPostProcessing();
    }

    // Fallback only: a wash under every other IMGUI layer (higher depth draws first).
    private void OnGUI()
    {
        GUI.depth = 1000;
        if (UsesPostProcessing || Event.current.type != EventType.Repaint) return;
        float exposure = ToExposure(Value);
        if (Mathf.Approximately(exposure, 0f)) return;
        Color previous = GUI.color;
        float alpha = Mathf.Abs(exposure) * MaxOverlayAlpha;
        GUI.color = exposure > 0f ? new Color(1f, 1f, 1f, alpha) : new Color(0f, 0f, 0f, alpha);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
