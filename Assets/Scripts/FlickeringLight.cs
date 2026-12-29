using UnityEngine;

[RequireComponent(typeof(Light))]
public class FlickeringLight : MonoBehaviour
{
    [SerializeField] private float baseIntensity = 1f;
    [SerializeField] private float flickerAmount = 0.35f;
    [SerializeField] private float flickerSpeed = 8f;

    private Light roomLight;
    private float noiseOffset;

    private void Awake()
    {
        roomLight = GetComponent<Light>();
        noiseOffset = Random.Range(0f, 100f);
    }

    private void Update()
    {
        float noise = Mathf.PerlinNoise(noiseOffset, Time.time * flickerSpeed);
        roomLight.intensity = baseIntensity * Mathf.Lerp(1f - flickerAmount, 1f + flickerAmount, noise);
    }
}
