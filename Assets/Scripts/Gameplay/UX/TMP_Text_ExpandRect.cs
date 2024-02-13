using TMPro;

using UnityEngine;

[ExecuteAlways]
public class TMP_Text_ExpandRect : MonoBehaviour
{
    public TMP_Text text;
    public float fontSize;
    public RectTransform targetRect;
    public Vector2 initialSize;
    void Update()
    {
        if(text)
        {
            targetRect.sizeDelta = initialSize + (fontSize * text.text.Length * Vector2.right);
        }
    }
}
