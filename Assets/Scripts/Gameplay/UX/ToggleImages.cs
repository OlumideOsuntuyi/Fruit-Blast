using UnityEngine;
using UnityEngine.UI;

[ExecuteInEditMode, RequireComponent(typeof(Toggle))]
public class ToggleImages : MonoBehaviour
{
    Toggle tg;
    public Image graphic;
    public Sprite on, off;
    public int size = 40;
    private void Awake()
    {
        tg = GetComponent<Toggle>();
    }
    void Update()
    {
        if(graphic && on != null && off != null && graphic.sprite != (tg.isOn ? on : off))
        {
            graphic.sprite = tg.isOn ? on : off;
            graphic.SetNativeSize();
            graphic.rectTransform.sizeDelta = graphic.rectTransform.sizeDelta.normalized * size;
        }
    }
}
