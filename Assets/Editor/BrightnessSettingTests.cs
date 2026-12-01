using NUnit.Framework;
using UnityEngine;

// BrightnessSetting: the slider value maps to post exposure in stops, is clamped to its range
// and survives in PlayerPrefs. The player's own saved brightness is put back after each test.
public class BrightnessSettingTests
{
    private bool hadSaved;
    private float saved;

    [SetUp]
    public void SetUp()
    {
        hadSaved = PlayerPrefs.HasKey(BrightnessSetting.PrefsKey);
        saved = PlayerPrefs.GetFloat(BrightnessSetting.PrefsKey, BrightnessSetting.Default);
    }

    [TearDown]
    public void TearDown()
    {
        if (hadSaved) PlayerPrefs.SetFloat(BrightnessSetting.PrefsKey, saved);
        else PlayerPrefs.DeleteKey(BrightnessSetting.PrefsKey);
        BrightnessSetting.Load();
    }

    [Test]
    public void ExposureIsTheBrightnessInStops()
    {
        Assert.AreEqual(0f, BrightnessSetting.ToExposure(1f), 1e-5f);
        Assert.AreEqual(1f, BrightnessSetting.ToExposure(2f), 1e-5f);
        Assert.AreEqual(-1f, BrightnessSetting.ToExposure(0.5f), 1e-5f);
        Assert.AreEqual(1f, BrightnessSetting.ToExposure(10f), 1e-5f, "Above the range clamps to 2x.");
        Assert.AreEqual(-1f, BrightnessSetting.ToExposure(0f), 1e-5f, "Below the range clamps to 0.5x.");
        Assert.AreEqual(0f, BrightnessSetting.ToExposure(float.NaN), 1e-5f);
    }

    [Test]
    public void SliderStopsRunFromHalfToDoubleThroughOne()
    {
        Assert.AreEqual(BrightnessSetting.Min, BrightnessSetting.StopValue(0), 1e-5f);
        Assert.AreEqual(BrightnessSetting.Max, BrightnessSetting.StopValue(BrightnessSetting.StopCount - 1), 1e-5f);
        int one = BrightnessSetting.NearestStop(1f);
        Assert.AreEqual(1f, BrightnessSetting.StopValue(one), 1e-5f);
        for (int stop = 0; stop < BrightnessSetting.StopCount; stop++)
            Assert.AreEqual(stop, BrightnessSetting.NearestStop(BrightnessSetting.StopValue(stop)));
    }

    [Test]
    public void TheChosenBrightnessIsSavedAndLoadedBack()
    {
        BrightnessSetting.Set(1.5f);
        Assert.AreEqual(1.5f, PlayerPrefs.GetFloat(BrightnessSetting.PrefsKey), 1e-5f);

        PlayerPrefs.SetFloat(BrightnessSetting.PrefsKey, 1.7f);
        BrightnessSetting.Load();
        Assert.AreEqual(1.7f, BrightnessSetting.Value, 1e-5f);

        PlayerPrefs.SetFloat(BrightnessSetting.PrefsKey, 9f);
        BrightnessSetting.Load();
        Assert.AreEqual(BrightnessSetting.Max, BrightnessSetting.Value, 1e-5f, "A bad saved value snaps into range.");

        PlayerPrefs.DeleteKey(BrightnessSetting.PrefsKey);
        BrightnessSetting.Load();
        Assert.AreEqual(BrightnessSetting.Default, BrightnessSetting.Value, 1e-5f);
    }
}
