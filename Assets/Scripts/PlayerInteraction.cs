using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PlayerInteraction : MonoBehaviour
{
    private const float Range = 3f;
    private const float AimAngle = 15f;
    private Camera playerCamera;
    private IPlayerInteractable currentTarget;
    private GUIStyle promptStyle;

    private void Awake()
    {
        playerCamera = Camera.main;
    }

    private void LateUpdate()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        currentTarget = FindTarget();

        Keyboard keyboard = Keyboard.current;
        if (currentTarget != null && keyboard != null && keyboard.eKey.wasPressedThisFrame)
        {
            IPlayerInteractable selected = currentTarget;
            if (selected.CanInteract) selected.Interact();
            currentTarget = FindTarget();
        }
    }

    private IPlayerInteractable FindTarget()
    {
        if (playerCamera == null) return null;
        MonoBehaviour[] behaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
        IPlayerInteractable best = null;
        float bestScore = float.MaxValue;
        Vector3 origin = playerCamera.transform.position;
        Vector3 forward = playerCamera.transform.forward;

        for (int i = 0; i < behaviours.Length; i++)
        {
            IPlayerInteractable candidate = behaviours[i] as IPlayerInteractable;
            if (candidate == null || !candidate.CanInteract) continue;
            Vector3 offset = candidate.InteractionPoint - origin;
            float distance = offset.magnitude;
            if (distance > Range || distance < 0.001f) continue;
            float angle = Vector3.Angle(forward, offset / distance);
            if (angle > AimAngle) continue;
            float score = angle + distance * 0.025f;
            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }
        return best;
    }

    private void OnGUI()
    {
        if (currentTarget == null) return;
        float centerX = Screen.width * 0.5f;
        float centerY = Screen.height * 0.5f;
        GUI.Box(new Rect(centerX - 1f, centerY - 6f, 2f, 12f), GUIContent.none);
        GUI.Box(new Rect(centerX - 6f, centerY - 1f, 12f, 2f), GUIContent.none);

        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
        }
        const float width = 260f;
        const float height = 38f;
        float y = Screen.height - 82f;
        GUI.Box(new Rect(centerX - width * 0.5f, y, width, height), GUIContent.none);
        GUI.Label(new Rect(centerX - width * 0.5f, y, width, height), "Press E to interact", promptStyle);
    }
}
