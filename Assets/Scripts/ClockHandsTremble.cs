using UnityEngine;

public sealed class ClockHandsTremble : MonoBehaviour
{
    [SerializeField] private Transform minuteHand;
    [SerializeField] private Transform hourHand;
    [SerializeField, Range(0f, 5f)] private float trembleDegrees = 0.8f;
    [SerializeField] private float trembleSpeed = 8f;

    private Quaternion minuteRest;
    private Quaternion hourRest;

    private void Awake()
    {
        if (minuteHand != null) minuteRest = minuteHand.localRotation;
        if (hourHand != null) hourRest = hourHand.localRotation;
    }

    private void Update()
    {
        float tremble = Mathf.Sin(Time.time * trembleSpeed) * trembleDegrees;
        if (minuteHand != null) minuteHand.localRotation = minuteRest * Quaternion.Euler(0f, 0f, tremble);
        if (hourHand != null) hourHand.localRotation = hourRest * Quaternion.Euler(0f, 0f, -tremble * 0.65f);
    }
}
