using UnityEngine;

public class RedScreenFog : MonoBehaviour
{
    bool oldOn;
    Color oldColor;
    float oldDensity;
    FogMode oldMode;

    void OnEnable()
    {
        oldOn = RenderSettings.fog;
        oldColor = RenderSettings.fogColor;
        oldDensity = RenderSettings.fogDensity;
        oldMode = RenderSettings.fogMode;
        Debug.Log("Red fog ON");
    }

    void LateUpdate()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = new Color(0.35f, 0.02f, 0.02f);
        RenderSettings.fogDensity = 0.08f;
    }

    void OnDisable()
    {
        RenderSettings.fog = oldOn;
        RenderSettings.fogColor = oldColor;
        RenderSettings.fogDensity = oldDensity;
        RenderSettings.fogMode = oldMode;
    }
}