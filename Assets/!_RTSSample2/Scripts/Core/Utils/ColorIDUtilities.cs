using UnityEngine;

public struct ColorIDUtilities
{
    private const int BASE = 256;

    public static Color IntToColor(int value)
    {
        // Use 256 for the math (packing), but 255f for the Color (rendering)
        int r = value / 256;
        int g = value % 256;

        return new Color(r / 255f, g / 255f, 0f, 1f);
    }

    public static int ColorToInt(Color color)
    {
        int r = Mathf.RoundToInt(color.r * 255f);
        int g = Mathf.RoundToInt(color.g * 255f);
        return (r * 256) + g;
    }

    public static int Color32ToInt(Color32 color)
    {

        return color.r * BASE + color.g;
    }

    public static Color32 IntToColor32(int id)
    {
        int r = id / BASE;
        int g = id % BASE;
        return new Color32((byte)r, (byte)g, 0, 255);
    }

    /// <summary>Muted, evenly spread hues, so neighbouring countries stay easy to tell apart.</summary>
    public static Color NationColor(int index)
    {
        float hue = (index * 0.61803399f) % 1f;
        float s = 0.34f + 0.20f * ((index * 7 % 5) / 4f);
        float v = 0.42f + 0.24f * ((index * 3 % 4) / 3f);
        return Color.HSVToRGB(hue, s, v);
    }

    public static Color StableRandomIndexToColor(int index, float brightness = 0.2f)
    {
        uint hash = (uint)index * 3554435761u;
        float r = ((hash >> 16) & 0xFF) / 255f;
        float g = ((hash >> 8) & 0xFF) / 255f;
        float b = (hash & 0xFF) / 255f;
        return new Color(r * brightness, g * brightness, b * brightness, 1f);
    }
}