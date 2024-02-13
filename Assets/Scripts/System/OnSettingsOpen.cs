using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class OnSettingsOpen : MonoBehaviour
{
    private void OnEnable()
    {
        Settings.Instance.Open();
    }
    private void OnDisable()
    {
        Settings.Instance.Close();
    }
}
