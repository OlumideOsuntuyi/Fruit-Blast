using UnityEngine;

public static class HSVUtilities
{
    // Convert Color to HSV
    public static void RGBToHSV(Color color, out float h, out float s, out float v)
    {
        Color.RGBToHSV(color, out h, out s, out v);
    }

    // Convert HSV to Color
    public static Color HSVToRGB(float h, float s, float v, float a = 1f)
    {
        Color color = Color.HSVToRGB(h, s, v);
        color.a = a;
        return color;
    }

    // Set saturation while retaining hue
    public static Color SetSaturation(Color color, float saturation)
    {
        Color.RGBToHSV(color, out float h, out float s, out float v);
        return Color.HSVToRGB(h, Mathf.Clamp01(saturation), v).WithAlpha(color.a);
    }

    // Set value while retaining hue
    public static Color SetValue(Color color, float value)
    {
        Color.RGBToHSV(color, out float h, out float s, out float v);
        return Color.HSVToRGB(h, s, Mathf.Clamp01(value)).WithAlpha(color.a);
    }

    // Set alpha while retaining hue
    public static Color SetAlpha(Color color, float alpha)
    {
        color.a = Mathf.Clamp01(alpha);
        return color;
    }

    // Set saturation and value while retaining hue
    public static Color SetSaturationAndValue(Color color, float saturation, float value)
    {
        Color.RGBToHSV(color, out float h, out float s, out float v);
        return Color.HSVToRGB(h, Mathf.Clamp01(saturation), Mathf.Clamp01(value)).WithAlpha(color.a);
    }

    // Inverse the color (white to black, etc.)
    public static Color InverseColor(Color color)
    {
        return new Color(1f - color.r, 1f - color.g, 1f - color.b, color.a);
    }

    // Extension method for setting alpha
    private static Color WithAlpha(this Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }
}