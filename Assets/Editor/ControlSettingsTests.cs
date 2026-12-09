using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class ControlSettingsTests
{
    private float sensitivity;
    private int frameStop;
    private float brightness;
    private readonly string[] keys = { ControlSettings.SensitivityKey, FrameRateSetting.PrefsKey, FrameRateSetting.VSyncKey, BrightnessSetting.PrefsKey };
    private readonly System.Collections.Generic.Dictionary<string, string> saved = new System.Collections.Generic.Dictionary<string, string>();

    [SetUp]
    public void SetUp()
    {
        sensitivity = ControlSettings.Sensitivity;
        frameStop = FrameRateSetting.Stop;
        brightness = BrightnessSetting.Value;
        saved.Clear();
        foreach (string key in keys)
            if (PlayerPrefs.HasKey(key)) saved[key] = PlayerPrefs.GetInt(key, int.MinValue) != int.MinValue ? "i" + PlayerPrefs.GetInt(key) : "f" + PlayerPrefs.GetFloat(key);
        ControlSettings.SetSensitivity(1f, false);
    }

    [TearDown]
    public void TearDown()
    {
        ControlSettings.SetSensitivity(sensitivity, false);
        FrameRateSetting.SetStop(frameStop);
        BrightnessSetting.Set(brightness);
        foreach (string key in keys)
        {
            if (!saved.TryGetValue(key, out string value)) PlayerPrefs.DeleteKey(key);
            else if (value[0] == 'i') PlayerPrefs.SetInt(key, int.Parse(value.Substring(1)));
            else PlayerPrefs.SetFloat(key, float.Parse(value.Substring(1), System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    // The game plays with the mouse and keys only: every handler gets the mouse there is.
    [Test]
    public void EveryHandlerGetsTheMouse()
    {
        Assert.AreSame(UnityEngine.InputSystem.Mouse.current, ControlSettings.Mouse);
    }

    // Moving the mouse right turns the follow view right, up tilts it up (the camera drops), and the
    // tilt stops at its limits.
    [Test]
    public void MouseMovementTurnsAndTiltsTheFollowCamera()
    {
        var player = new GameObject("Mouse look player") { tag = "Player" };
        var cameraObject = new GameObject("Mouse look camera", typeof(Camera));
        try
        {
            player.transform.position = new Vector3(0f, 5000f, 0f);
            CameraFollow follow = cameraObject.AddComponent<CameraFollow>();
            Invoke(follow, "Awake");
            typeof(CameraFollow).GetField("target", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(follow, player.transform);
            Invoke(follow, "LateUpdate");
            Vector3 forward = cameraObject.transform.forward;
            float height = cameraObject.transform.position.y;
            float angle = follow.Angle;

            follow.Look(new Vector2(100f, 0f));
            Assert.AreEqual(angle + 100f * CameraFollow.MouseSensitivity, follow.Angle, 1e-3f);
            Invoke(follow, "LateUpdate");
            Assert.Greater(Vector3.SignedAngle(forward, cameraObject.transform.forward, Vector3.up), 0f, "Turned right.");

            float pitch = follow.Pitch;
            follow.Look(new Vector2(0f, 50f));
            Assert.Less(follow.Pitch, pitch, "Mouse up looks up...");
            Invoke(follow, "LateUpdate");
            Assert.Less(cameraObject.transform.position.y, height, "...so the camera drops behind the player.");
            follow.Look(new Vector2(0f, -100000f));
            Assert.AreEqual(CameraFollow.MaxPitch, follow.Pitch, 1e-3f, "Never steeply down on the player...");
            Invoke(follow, "LateUpdate");
            Assert.Less(Vector3.Angle(cameraObject.transform.forward, Vector3.ProjectOnPlane(cameraObject.transform.forward, Vector3.up)), 40f,
                "...where the sprites would look flat.");
            follow.Look(new Vector2(0f, 100000f));
            Assert.AreEqual(CameraFollow.MinPitch, follow.Pitch, 1e-3f, "Only somewhat up.");
            Invoke(follow, "LateUpdate");
            Vector3 focus = player.transform.position + Vector3.up;
            Assert.Greater(cameraObject.transform.position.y, focus.y, "Looking up, the camera stays over the player's head...");
            Assert.Greater(cameraObject.transform.forward.y, 0f, "...and the view tilts up.");
            Assert.AreEqual(-CameraFollow.MinPitch, Vector3.SignedAngle(Vector3.ProjectOnPlane(cameraObject.transform.forward, Vector3.up),
                cameraObject.transform.forward, -cameraObject.transform.right), 0.5f, "Up by as much as MinPitch.");

            // Faster with the settings: sensitivity doubles a mouse turn.
            ControlSettings.SetSensitivity(2f, false);
            float from = follow.Angle;
            follow.Look(new Vector2(10f, 0f));
            Assert.AreEqual(from + 20f * CameraFollow.MouseSensitivity, follow.Angle, 1e-3f);
        }
        finally
        {
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(player);
        }
    }

    // The shared settings page: GRAPHICS, SOUND, MOUSE SENSITIVITY and BACK; GRAPHICS and SOUND open
    // pages of their own that BACK (or Esc) leaves; the mouse drags sliders and clicks buttons, the
    // keys work too, and BACK on the main page says so. No controls choice, no turn speed, no help line.
    [Test]
    public void TheSettingsPageChangesEverySettingWithKeysOrTheMouse()
    {
        bool vsync = FrameRateSetting.VSync;
        float music = MusicSetting.Volume, sfx = SfxSetting.Volume, ambience = AmbienceSetting.Volume;
        try
        {
            CollectionAssert.AreEqual(new[] { SettingsPanel.Row.Graphics, SettingsPanel.Row.Sound, SettingsPanel.Row.Sensitivity, SettingsPanel.Row.Back },
                SettingsPanel.RowsOf(SettingsPanel.Page.Main));
            CollectionAssert.AreEqual(new[] { SettingsPanel.Row.MaxFps, SettingsPanel.Row.VSync, SettingsPanel.Row.Brightness, SettingsPanel.Row.Back },
                SettingsPanel.RowsOf(SettingsPanel.Page.Graphics));
            CollectionAssert.AreEqual(new[] { SettingsPanel.Row.Sfx, SettingsPanel.Row.Ambience, SettingsPanel.Row.Music, SettingsPanel.Row.Back },
                SettingsPanel.RowsOf(SettingsPanel.Page.Sound));

            var panel = new SettingsPanel();
            panel.Open();
            Assert.AreEqual(SettingsPanel.Page.Main, panel.CurrentPage);
            Assert.AreEqual(SettingsPanel.Row.Graphics, panel.Focused);
            Assert.IsFalse(panel.HandleKeys(0, 0, true));
            Assert.AreEqual(SettingsPanel.Page.Graphics, panel.CurrentPage, "Enter on GRAPHICS opens it.");
            Assert.AreEqual(SettingsPanel.Row.MaxFps, panel.Focused);
            FrameRateSetting.SetVSync(false);
            FrameRateSetting.SetStop(0);
            panel.HandleKeys(0, 1, false);
            Assert.AreEqual(1, FrameRateSetting.Stop, "D raises MAX FPS a stop.");
            panel.HandleKeys(1, 1, false);
            Assert.AreEqual(SettingsPanel.Row.VSync, panel.Focused);
            Assert.IsTrue(FrameRateSetting.VSync, "D picks ON.");
            Assert.AreEqual(1, QualitySettings.vSyncCount);
            Assert.AreEqual("VSYNC", SettingsPanel.ValueText(SettingsPanel.Row.MaxFps), "The cap waits while vsync is on.");
            panel.HandleKeys(0, 0, true);
            Assert.IsFalse(FrameRateSetting.VSync, "Enter flips it.");
            Assert.AreEqual(0, QualitySettings.vSyncCount);
            Assert.AreEqual(FrameRateSetting.Value, Application.targetFrameRate, "The cap holds again.");
            BrightnessSetting.Set(BrightnessSetting.StopValue(1));
            panel.HandleKeys(1, 1, false);
            Assert.AreEqual(SettingsPanel.Row.Brightness, panel.Focused, "BRIGHTNESS is a graphics setting now.");
            Assert.AreEqual(2, BrightnessSetting.NearestStop(BrightnessSetting.Value));
            Assert.IsFalse(panel.HandleKeys(5, 0, true), "BACK on a page...");
            Assert.AreEqual(SettingsPanel.Page.Main, panel.CurrentPage, "...goes back to the main page...");
            Assert.AreEqual(SettingsPanel.Row.Graphics, panel.Focused, "...on the button that led there.");

            panel.HandleKeys(1, 0, false);
            Assert.AreEqual(SettingsPanel.Row.Sound, panel.Focused);
            panel.HandleKeys(0, 1, false);
            Assert.AreEqual(SettingsPanel.Page.Sound, panel.CurrentPage, "D opens SOUND too.");
            SfxSetting.Set(0.5f, false);
            AmbienceSetting.Set(0.5f, false);
            MusicSetting.Set(0.5f, false);
            panel.HandleKeys(0, 1, false);
            Assert.AreEqual(0.6f, SfxSetting.Volume, 1e-4f, "SFX up a stop.");
            panel.HandleKeys(1, -1, false);
            Assert.AreEqual(0.4f, AmbienceSetting.Volume, 1e-4f, "AMBIENCE down a stop.");
            panel.HandleKeys(1, 1, false);
            Assert.AreEqual(0.6f, MusicSetting.Volume, 1e-4f, "MUSIC up a stop, each on its own.");
            Assert.AreEqual("60%", SettingsPanel.ValueText(SettingsPanel.Row.Music));
            Assert.AreEqual("40%", SettingsPanel.ValueText(SettingsPanel.Row.Ambience));
            Assert.IsTrue(panel.Escape(), "Esc on a page goes back to the main page.");
            Assert.AreEqual(SettingsPanel.Row.Sound, panel.Focused);
            Assert.IsFalse(panel.Escape(), "On the main page Esc is the owner's.");

            panel.HandleKeys(1, 1, false);
            Assert.AreEqual(1.25f, ControlSettings.Sensitivity, 1e-4f, "MOUSE SENSITIVITY up a stop.");
            Assert.IsFalse(panel.HandleKeys(1, 0, false));
            Assert.AreEqual(SettingsPanel.Row.Back, panel.Focused);
            Assert.IsFalse(panel.HandleKeys(5, 0, false), "Past the end stays on BACK.");
            Assert.IsTrue(panel.HandleKeys(0, 0, true), "Enter on BACK goes back.");

            int p = 2;
            Rect sensitivity = SettingsPanel.SliderRect(SettingsPanel.Row.Sensitivity, p);
            panel.HandlePointer(new Vector2(sensitivity.xMin + 1f, sensitivity.center.y), p, true, true, true, false);
            Assert.AreEqual(ControlSettings.SensitivityStops[0], ControlSettings.Sensitivity, 1e-4f, "Clicking the track's start: the lowest stop.");
            panel.HandlePointer(new Vector2(sensitivity.xMax - 1f, sensitivity.center.y), p, true, false, true, false);
            Assert.AreEqual(ControlSettings.SensitivityStops[ControlSettings.SensitivityStops.Length - 1], ControlSettings.Sensitivity, 1e-4f,
                "Dragged to the end: the highest.");
            panel.HandlePointer(new Vector2(sensitivity.xMax - 1f, sensitivity.center.y), p, false, false, false, true);

            Rect graphics = SettingsPanel.LinkRect(SettingsPanel.Row.Graphics, p);
            panel.HandlePointer(graphics.center, p, true, true, true, false);
            Assert.AreEqual(SettingsPanel.Page.Main, panel.CurrentPage, "A page button opens on release...");
            panel.HandlePointer(graphics.center, p, false, false, false, true);
            Assert.AreEqual(SettingsPanel.Page.Graphics, panel.CurrentPage, "...like any button.");
            Rect on = SettingsPanel.PairRect(SettingsPanel.Row.VSync, 1, p);
            panel.HandlePointer(on.center, p, true, true, true, false);
            panel.HandlePointer(on.center, p, false, false, false, true);
            Assert.IsTrue(FrameRateSetting.VSync, "A click on ON turns vsync on.");
            Rect track = SettingsPanel.SliderRect(SettingsPanel.Row.Brightness, p);
            panel.HandlePointer(new Vector2(track.xMax - 1f, track.center.y), p, true, true, true, false);
            panel.HandlePointer(new Vector2(track.xMax - 1f, track.center.y), p, false, false, false, true);
            Assert.AreEqual(BrightnessSetting.Max, BrightnessSetting.Value, 1e-4f, "BRIGHTNESS takes the mouse on its page.");

            Rect back = SettingsPanel.BackRect(p);
            panel.HandlePointer(back.center, p, true, true, true, false);
            Assert.IsFalse(panel.HandlePointer(back.center, p, false, false, false, true), "BACK on a page...");
            Assert.AreEqual(SettingsPanel.Page.Main, panel.CurrentPage, "...goes back to the main page.");
            Assert.IsFalse(panel.HandlePointer(back.center, p, true, true, true, false), "BACK goes on release...");
            Assert.IsTrue(panel.HandlePointer(back.center, p, false, false, false, true), "...when the press began on it.");
        }
        finally
        {
            FrameRateSetting.SetVSync(vsync);
            MusicSetting.Set(music);
            SfxSetting.Set(sfx);
            AmbienceSetting.Set(ambience);
        }
    }

    // Every page's rows fit above BACK, which sits at the same place on each board.
    [Test]
    public void EveryPageFitsAboveBack()
    {
        const int p = 1;
        Rect back = SettingsPanel.BackRect(p);
        foreach (SettingsPanel.Page page in System.Enum.GetValues(typeof(SettingsPanel.Page)))
        {
            var rows = SettingsPanel.RowsOf(page);
            Assert.AreEqual(SettingsPanel.Row.Back, rows[rows.Count - 1], page + " ends on BACK.");
            SettingsPanel.Row last = rows[rows.Count - 2];
            Rect control = last == SettingsPanel.Row.VSync ? SettingsPanel.PairRect(last, 1, p) :
                last == SettingsPanel.Row.Graphics || last == SettingsPanel.Row.Sound ? SettingsPanel.LinkRect(last, p) : SettingsPanel.SliderRect(last, p);
            Assert.LessOrEqual(control.yMax, back.yMin, page + "'s last row clears BACK.");
        }
        Assert.LessOrEqual(back.yMax, SettingsPanel.Origin(p).y + SettingsPanel.Height, "BACK is on the board.");
    }

    [Test]
    public void SensitivityIsSavedAndSnapsToItsStops()
    {
        ControlSettings.SetSensitivity(1.4f);
        Assert.AreEqual(1.5f, ControlSettings.Sensitivity, 1e-4f);
        ControlSettings.SetSensitivity(1f, false);
        ControlSettings.Load();
        Assert.AreEqual(1.5f, ControlSettings.Sensitivity, 1e-4f, "Kept in PlayerPrefs.");
    }

    private static void Invoke(CameraFollow follow, string method) =>
        typeof(CameraFollow).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(follow, null);
}
