using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PlayerInteraction : MonoBehaviour
{
    private const float Range = 3f;
    private const float AimAngle = 15f;
    private static readonly List<IPlayerInteractable> interactables = new List<IPlayerInteractable>();
    private Camera playerCamera;
    private IPlayerInteractable currentTarget;
    private GUIStyle promptStyle;

    private void Awake()
    {
        playerCamera = Camera.main;
        RebuildRegistry();
    }

    public static void Register(IPlayerInteractable interactable)
    {
        if (interactable != null && !interactables.Contains(interactable))
            interactables.Add(interactable);
    }

    public static void Unregister(IPlayerInteractable interactable)
    {
        interactables.Remove(interactable);
    }

    public static void RebuildRegistry()
    {
        interactables.Clear();
        MonoBehaviour[] behaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
        for (int i = 0; i < behaviours.Length; i++)
            if (behaviours[i] is IPlayerInteractable interactable)
                Register(interactable);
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
        IPlayerInteractable best = null;
        float bestScore = float.MaxValue;
        Vector3 origin = playerCamera.transform.position;
        Vector3 forward = playerCamera.transform.forward;

        for (int i = interactables.Count - 1; i >= 0; i--)
        {
            IPlayerInteractable candidate = interactables[i];
            MonoBehaviour behaviour = candidate as MonoBehaviour;
            if (behaviour == null || !behaviour.isActiveAndEnabled)
            {
                interactables.RemoveAt(i);
                continue;
            }
            if (!candidate.CanInteract) continue;
            bool proximityTarget = candidate is EscapeCarStoryInteractable;
            bool boundsTarget = proximityTarget || candidate is ExitGateStoryInteractable;
            Vector3 targetPoint = candidate is EscapeCarStoryInteractable carTarget
                ? carTarget.ClosestInteractionPoint(origin)
                : candidate is ExitGateStoryInteractable gateTarget
                    ? gateTarget.ClosestInteractionPoint(origin)
                    : candidate.InteractionPoint;
            Vector3 offset = targetPoint - origin;
            float distance = offset.magnitude;
            if (distance > Range || (!boundsTarget && distance < 0.001f)) continue;
            float angle = distance < 0.001f ? 0f : Vector3.Angle(forward, offset / distance);
            if (!proximityTarget && angle > AimAngle) continue;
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
            promptStyle = new GUIStyle(GUI.skin.label);
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.fontSize = 18;
            promptStyle.fontStyle = FontStyle.Bold;
            promptStyle.normal.textColor = Color.white;
        }
        const float width = 260f;
        const float height = 38f;
        float y = Screen.height - 82f;
        GUI.Box(new Rect(centerX - width * 0.5f, y, width, height), GUIContent.none);
        GUI.Label(new Rect(centerX - width * 0.5f, y, width, height), "Press E to interact", promptStyle);
    }
}
