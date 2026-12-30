using UnityEngine;

public class GraveCrossInteractable : MonoBehaviour
{
    private const int TotalCrosses = 5;
    private const float TurnSpeedDegreesPerSecond = 180f;

    private static int fixedCount;
    private bool fixedByPlayer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPuzzleCount()
    {
        fixedCount = 0;
    }

    public void FixUpright()
    {
        if (fixedByPlayer) return;
        fixedByPlayer = true;
        fixedCount = Mathf.Min(fixedCount + 1, TotalCrosses);
        Debug.Log("Grave crosses fixed: " + fixedCount + "/" + TotalCrosses + ".");
        if (fixedCount == TotalCrosses)
            Debug.Log("All five grave crosses are upright.");
    }

    private void Update()
    {
        if (!fixedByPlayer) return;
        transform.localRotation = Quaternion.RotateTowards(
            transform.localRotation, Quaternion.identity, TurnSpeedDegreesPerSecond * Time.deltaTime);
    }
}
