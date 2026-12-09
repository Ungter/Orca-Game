using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class ImmersionPolishTests
{
    private readonly List<Object> created = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = created.Count - 1; i >= 0; i--)
        {
            if (created[i] != null) Object.DestroyImmediate(created[i]);
        }
        created.Clear();
        IslandWeather.ResetShaderGlobals();
    }

    private T Keep<T>(T obj) where T : Object
    {
        created.Add(obj);
        return obj;
    }

    [Test]
    public void AllNewImmersionShadersCompileWithoutErrors()
    {
        string[] paths =
        {
            "Assets/Resources/SpriteLighting/LitSprite.shader",
            "Assets/Resources/Weather/PixelRain.shader",
            "Assets/Resources/Weather/GroundMist.shader",
            "Assets/Resources/Atmosphere/LampHalo.shader",
            "Assets/Resources/Atmosphere/LampCone.shader",
            "Assets/Materials/NightSkySkybox.shader",
            "Assets/Materials/OceanWater.shader",
        };
        foreach (string path in paths)
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            Assert.IsNotNull(shader, "Missing shader at " + path);
            Assert.IsTrue(shader.isSupported, "Shader must be supported: " + path);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), "Shader must compile cleanly: " + path);
        }
    }

    [Test]
    public void SpriteLightingBootstrapUpgradesCharactersAndPickupsWithoutBreakingCanvasUI()
    {
        var charObj = Keep(new GameObject("TestNPC"));
        var charSr = charObj.AddComponent<SpriteRenderer>();
        charSr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        Keep(charSr.sharedMaterial);

        var pickObj = Keep(new GameObject("TestPickup"));
        var pickSr = pickObj.AddComponent<SpriteRenderer>();
        pickSr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        Keep(pickSr.sharedMaterial);
        pickObj.AddComponent<PickupItem>();

        var host = Keep(new GameObject("SpriteLightingTestHost"));
        var bootstrap = host.AddComponent<SpriteLightingBootstrap>();
        int upgraded = bootstrap.ApplyToScene();

        Assert.GreaterOrEqual(upgraded, 2);
        Assert.AreEqual(SpriteLightingBootstrap.ShaderName, charSr.sharedMaterial.shader.name);
        Assert.AreEqual(SpriteLightingBootstrap.ShaderName, pickSr.sharedMaterial.shader.name);
        Assert.AreNotEqual(charSr.sharedMaterial, pickSr.sharedMaterial, "Pickups get their own subtly gleaming material.");
    }

    [Test]
    public void WeatherStateTargetsWetnessAndLightningEnvelopeBehaveCleanly()
    {
        IslandWeather.StateTargets(IslandWeather.WeatherState.ClearNight, out float clearRain, out float clearMist, out _, out _);
        IslandWeather.StateTargets(IslandWeather.WeatherState.CoastalMist, out float mistRain, out float coastalMist, out _, out _);
        IslandWeather.StateTargets(IslandWeather.WeatherState.SeaSquall, out float squallRain, out _, out float squallCloud, out float squallFog);

        Assert.AreEqual(0f, clearRain);
        Assert.AreEqual(0f, mistRain);
        Assert.Greater(coastalMist, clearMist);
        Assert.AreEqual(1f, squallRain, 1e-4f);
        Assert.Greater(squallCloud, 0.5f);
        Assert.Greater(squallFog, 1.1f);

        Assert.AreEqual(0f, IslandWeather.EvaluateLightningEnvelope(-0.1f, true));
        Assert.Greater(IslandWeather.EvaluateLightningEnvelope(0.03f, true), 0.5f);
        Assert.Greater(IslandWeather.EvaluateLightningEnvelope(0.16f, true), 0.35f, "Double-pulse restrike flashes again.");
        Assert.AreEqual(0f, IslandWeather.EvaluateLightningEnvelope(0.7f, true));
    }

    [Test]
    public void WeatherAccumulatesWetnessInRainDriesAfterwardsAndCuesThunder()
    {
        var player = Keep(new GameObject("Player") { tag = "Player" });
        var host = Keep(new GameObject("WeatherTestHost"));
        var weather = host.AddComponent<IslandWeather>();
        weather.Start();

        float thunderDelay = -1f;
        void OnThunder(float d, float s) => thunderDelay = d;
        IslandWeather.OnThunderCue += OnThunder;
        try
        {
            weather.SetState(IslandWeather.WeatherState.ClearNight, true);
            Assert.AreEqual(0f, weather.Wetness, 1e-4f);

            weather.SetState(IslandWeather.WeatherState.SeaSquall, false);
            for (int i = 0; i < 40; i++) weather.Step(0.5f);
            Assert.Greater(weather.RainIntensity, 0.8f);
            Assert.Greater(weather.Wetness, 0.4f);
            Assert.Greater(Shader.GetGlobalFloat("_IslandWetness"), 0.4f);

            weather.TriggerLightning(0.9f);
            weather.Step(0.03f);
            Assert.Greater(weather.LightningFlash, 0.3f);
            Assert.Greater(thunderDelay, 0.5f);

            weather.SetState(IslandWeather.WeatherState.ClearNight, true);
            float wetBefore = weather.Wetness;
            weather.Step(5f);
            Assert.LessOrEqual(weather.Wetness, wetBefore);
        }
        finally
        {
            IslandWeather.OnThunderCue -= OnThunder;
        }
    }

    [Test]
    public void DynamicWorldPropsBeaconPulseAndBuoyWavePoseStayBounded()
    {
        bool sawLow = false, sawHigh = false;
        for (float t = 0f; t < 4f; t += 0.05f)
        {
            float p = DynamicWorldProps.BeaconPulse(t, 4f, 0f);
            Assert.That(p, Is.InRange(0f, 1f));
            sawLow |= p < 0.25f;
            sawHigh |= p > 0.85f;
        }
        Assert.IsTrue(sawLow && sawHigh, "Maritime buoy beacons must visibly pulse between dim and bright.");

        var waveHost = Keep(new GameObject("WaveTest"));
        var waves = waveHost.AddComponent<OceanWaves>();
        waves.Refresh();
        var anchor = new Vector3(132f, waves.Level, -42f);
        DynamicWorldProps.EvaluateWavePose(anchor, waves, 7.5f, out Vector3 pos, out Quaternion rot);
        Assert.AreEqual(anchor.x, pos.x, 1e-4f);
        Assert.AreEqual(anchor.z, pos.z, 1e-4f);
        Assert.Less(Mathf.Abs(pos.y - waves.Level), waves.Amplitude + 0.5f);
        Assert.Less(Vector3.Angle(Vector3.up, rot * Vector3.up), 30f, "Buoy tilts naturally with waves without capsizing.");
    }

    [Test]
    public void ProceduralAmbienceBuffersAreFiniteNormalizedAndNonSilent()
    {
        float[][] buffers =
        {
            IslandAmbience.SynthesizeSurf(4410, 22050),
            IslandAmbience.SynthesizeWind(4410, 22050),
            IslandAmbience.SynthesizeRain(4410, 22050),
            IslandAmbience.SynthesizeThunder(4410, 22050),
        };
        foreach (float[] buf in buffers)
        {
            Assert.AreEqual(4410 * 2, buf.Length);
            float peak = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                Assert.IsFalse(float.IsNaN(buf[i]) || float.IsInfinity(buf[i]), "Audio sample must be finite.");
                Assert.LessOrEqual(Mathf.Abs(buf[i]), 1f, "Audio sample must not clip.");
                peak = Mathf.Max(peak, Mathf.Abs(buf[i]));
            }
            Assert.Greater(peak, 0.01f, "Synthesized ambience must contain audible signal.");
        }
    }
}
