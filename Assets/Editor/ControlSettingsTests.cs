using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class ControlSettingsTests
{
    private ControlMode before;
    private float sensitivity, turnSpeed;
    private int frameStop;
    private float brightness;
    private readonly string[] keys = { ControlSettings.PrefsKey, ControlSettings.SensitivityKey, ControlSettings.TurnSpeedKey, FrameRateSetting.PrefsKey, BrightnessSetting.PrefsKey };
    private readonly System.Collections.Generic.Dictionary<string, string> saved = new System.Collections.Generic.Dictionary<string, string>();

    [SetUp]
    public void SetUp()
    {
        before = ControlSettings.Mode;
        sensitivity = ControlSettings.Sensitivity;
        turnSpeed = ControlSettings.TurnSpeed;
        frameStop = FrameRateSetting.Stop;
        brightness = BrightnessSetting.Value;
        saved.Clear();
        foreach (string key in keys)
            if (PlayerPrefs.HasKey(key)) saved[key] = PlayerPrefs.GetInt(key, int.MinValue) != int.MinValue ? "i" + PlayerPrefs.GetInt(key) : "f" + PlayerPrefs.GetFloat(key);
        ControlSettings.SetSensitivity(1f, false);
        ControlSettings.SetTurnSpeed(1f, false);
    }

    [TearDown]
    public void TearDown()
    {
        ControlSettings.Set(before, false);
        ControlSettings.SetSensitivity(sensitivity, false);
        ControlSettings.SetTurnSpeed(turnSpeed, false);
        FrameRateSetting.SetStop(frameStop);
        BrightnessSetting.Set(brightness);
        foreach (string key in keys)
        {
            if (!saved.TryGetValue(key, out string value)) PlayerPrefs.DeleteKey(key);
            else if (value[0] == 'i') PlayerPrefs.SetInt(key, int.Parse(value.Substring(1)));
            else PlayerPrefs.SetFloat(key, float.Parse(value.Substring(1), System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    [Test]
    public void TheChoiceIsSavedAndKeyboardOnlyHidesTheMouseFromEveryone()
    {
        ControlSettings.Set(ControlMode.KeyboardOnly);
        Assert.IsFalse(ControlSettings.UsesMouse);
        Assert.IsNull(ControlSettings.Mouse, "Mouse handlers get no mouse.");
        Assert.IsFalse(ControlSettings.WantsLook(), "No mouse look.");
        Assert.IsFalse(ControlSettings.IsLooking);
        Assert.AreEqual(ControlSettings.KeyboardLabel, ControlSettings.Label(ControlSettings.Mode));
        ControlSettings.Set(ControlMode.MouseAndKeyboard, false);
        ControlSettings.Load();
        Assert.AreEqual(ControlMode.KeyboardOnly, ControlSettings.Mode, "Kept in PlayerPrefs.");
        ControlSettings.Toggle();
        Assert.IsTrue(ControlSettings.UsesMouse);
        ControlSettings.Load();
        Assert.AreEqual(ControlMode.MouseAndKeyboard, ControlSettings.Mode);
        Assert.AreEqual(ControlSettings.MouseLabel, ControlSettings.Label(ControlSettings.Mode));
    }

    [Test]
    public void UnknownSavedValuesFallBackToMouseAndKeys()
    {
        PlayerPrefs.SetInt(ControlSettings.PrefsKey, 42);
        ControlSettings.Load();
        Assert.AreEqual(ControlMode.MouseAndKeyboard, ControlSettings.Mode);
        PlayerPrefs.DeleteKey(ControlSettings.PrefsKey);
        ControlSettings.Load();
        Assert.AreEqual(ControlSettings.Default, ControlSettings.Mode);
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

    // The shared settings page: keys pick a row and change it, CONTROLS is a pair of buttons (not a
    // slider), the mouse drags sliders and clicks buttons, and BACK says so.
    [Test]
    public void TheSettingsPageChangesEverySettingWithKeysOrTheMouse()
    {
        ControlSettings.Set(ControlMode.MouseAndKeyboard, false);
        var panel = new SettingsPanel();
        panel.Open();
        Assert.AreEqual((int)SettingsPanel.Row.MaxFps, panel.Focus);
        FrameRateSetting.SetStop(0);
        panel.HandleKeys(0, 1, false);
        Assert.AreEqual(1, FrameRateSetting.Stop, "D raises MAX FPS a stop.");

        panel.HandleKeys(1, 0, false);
        panel.HandleKeys(1, 0, false);
        Assert.AreEqual((int)SettingsPanel.Row.Controls, panel.Focus);
        panel.HandleKeys(0, -1, false);
        Assert.AreEqual(ControlMode.KeyboardOnly, ControlSettings.Mode, "A picks KEYBOARD.");
        panel.HandleKeys(0, 0, true);
        Assert.AreEqual(ControlMode.MouseAndKeyboard, ControlSettings.Mode, "Enter flips it.");
        Assert.AreEqual(2, SettingsPanel.StopCount(SettingsPanel.Row.Controls), "Two buttons.");

        panel.HandleKeys(1, 0, false);
        panel.HandleKeys(0, 1, false);
        Assert.AreEqual(1.25f, ControlSettings.Sensitivity, 1e-4f, "MOUSE SENSITIVITY up a stop.");
        panel.HandleKeys(1, 0, false);
        panel.HandleKeys(0, -1, false);
        Assert.AreEqual(0.75f, ControlSettings.TurnSpeed, 1e-4f, "TURN SPEED down a stop.");
        float music = MusicSetting.Volume;
        try
        {
            MusicSetting.Set(0.5f, false);
            panel.HandleKeys(1, 0, false);
            Assert.AreEqual((int)SettingsPanel.Row.Music, panel.Focus);
            panel.HandleKeys(0, 1, false);
            Assert.AreEqual(0.6f, MusicSetting.Volume, 1e-4f, "MUSIC up a stop.");
            Assert.AreEqual("60%", SettingsPanel.ValueText(SettingsPanel.Row.Music));
        }
        finally
        {
            MusicSetting.Set(music);
        }
        Assert.IsFalse(panel.HandleKeys(1, 0, false));
        Assert.IsFalse(panel.HandleKeys(5, 0, false), "Past the end stays on BACK.");
        Assert.IsTrue(panel.HandleKeys(0, 0, true), "Enter on BACK goes back.");

        int p = 2;
        Rect keyboardButton = SettingsPanel.ToggleRect(0, p);
        panel.HandlePointer(keyboardButton.center, p, true, true, true, false);
        panel.HandlePointer(keyboardButton.center, p, false, false, false, true);
        Assert.AreEqual(ControlMode.KeyboardOnly, ControlSettings.Mode, "A click on KEYBOARD picks it.");
        Rect mouseButton = SettingsPanel.ToggleRect(1, p);
        panel.HandlePointer(mouseButton.center, p, true, true, true, false);
        panel.HandlePointer(mouseButton.center, p, false, false, false, true);
        Assert.AreEqual(ControlMode.MouseAndKeyboard, ControlSettings.Mode);

        Rect track = SettingsPanel.SliderRect(SettingsPanel.Row.Brightness, p);
        panel.HandlePointer(new Vector2(track.xMin + 1f, track.center.y), p, true, true, true, false);
        Assert.AreEqual(BrightnessSetting.Min, BrightnessSetting.Value, 1e-4f, "Clicking the track's start: the lowest stop.");
        panel.HandlePointer(new Vector2(track.xMax - 1f, track.center.y), p, true, false, true, false);
        Assert.AreEqual(BrightnessSetting.Max, BrightnessSetting.Value, 1e-4f, "Dragged to the end: the highest.");
        panel.HandlePointer(new Vector2(track.xMax - 1f, track.center.y), p, false, false, false, true);

        Rect back = SettingsPanel.BackRect(p);
        Assert.IsFalse(panel.HandlePointer(back.center, p, true, true, true, false), "BACK goes on release...");
        Assert.IsTrue(panel.HandlePointer(back.center, p, false, false, false, true), "...when the press began on it.");
    }

    [Test]
    public void SpeedsAreSavedAndSnapToTheirStops()
    {
        ControlSettings.SetSensitivity(1.4f);
        Assert.AreEqual(1.5f, ControlSettings.Sensitivity, 1e-4f);
        ControlSettings.SetTurnSpeed(9f);
        Assert.AreEqual(2f, ControlSettings.TurnSpeed, 1e-4f);
        ControlSettings.SetSensitivity(1f, false);
        ControlSettings.SetTurnSpeed(1f, false);
        ControlSettings.Load();
        Assert.AreEqual(1.5f, ControlSettings.Sensitivity, 1e-4f, "Kept in PlayerPrefs.");
        Assert.AreEqual(2f, ControlSettings.TurnSpeed, 1e-4f);
    }

    private static void Invoke(CameraFollow follow, string method) =>
        typeof(CameraFollow).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(follow, null);
}
