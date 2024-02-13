using System;
using System.Collections.Generic;

public static class Extensions
{
    public static bool IsNullOrEmpty(this string value)
    {
        return value is null or "";
    }
    public static bool IsDateTime(this string value)
    {
        return Worldtime.IsDateTimeFormat(value);
    }
    public static DateTime ToDateTime(this string value)
    {
        return Worldtime.StringToDateTime(value);
    }
    public static string ConvertDatetimeToString(this DateTime value)
    {
        return Worldtime.DateTimeToString(value);
    }

    public static T Randomise<T>(this List<T> value)
    {
        if(value.Count == 0)
        {
            return default;
        }
        return value[UnityEngine.Random.Range(0, value.Count)];
    }
    public static void Resize(this UnityEngine.UI.Image image, float size)
    {
        image.SetNativeSize();
        image.rectTransform.sizeDelta = image.rectTransform.sizeDelta.normalized * size;
    }

}