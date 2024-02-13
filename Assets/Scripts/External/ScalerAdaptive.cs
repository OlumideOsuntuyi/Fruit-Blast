using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class ScalerAdaptive : MonoBehaviour
{
    public Vector2 reference;
    private void OnEnable()
    {
        Vector2 screenSize = new Vector2(Screen.width, Screen.height);

        // Calculate the scale factor based on the reference size and current screen size
        float scaleFactorX = screenSize.x / reference.x;
        float scaleFactorY = screenSize.y / reference.y;

        float sca = Mathf.Max(scaleFactorX, scaleFactorY);
        transform.localScale = new Vector3(sca, sca, 1f);
    }
}
