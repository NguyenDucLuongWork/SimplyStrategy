using UnityEngine;

/// <summary>Player preferences that are kept between games.</summary>
public static class GameSettings
{
    /// <summary>Frames per second to aim for. 0 means as many as the device can show.</summary>
    public static readonly int[] FrameLimits = { 30, 60, 0 };

    public static bool ShowFps
    {
        get => PlayerPrefs.GetInt("showFps", 1) == 1;
        set { PlayerPrefs.SetInt("showFps", value ? 1 : 0); PlayerPrefs.Save(); }
    }

    /// <summary>Phones start at 60 to stay cool and save battery, computers start without a limit.</summary>
    public static int FrameLimit
    {
        get => PlayerPrefs.GetInt("frameLimit", UnityEngine.Device.Application.isMobilePlatform ? 60 : 0);
        set { PlayerPrefs.SetInt("frameLimit", value); PlayerPrefs.Save(); ApplyFrameLimit(); }
    }

    public static void NextFrameLimit() =>
        FrameLimit = FrameLimits[(System.Array.IndexOf(FrameLimits, FrameLimit) + 1) % FrameLimits.Length];

    public static void ApplyFrameLimit(int unlimited = 600)
    {
        int limit = FrameLimit;
        if (limit <= 0) limit = Application.isMobilePlatform ? Mathf.Max(60, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value)) : unlimited;
        Application.targetFrameRate = limit;
    }
}
