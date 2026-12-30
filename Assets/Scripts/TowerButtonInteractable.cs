using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public sealed class TowerButtonInteractable : MonoBehaviour
{
    [SerializeField] private ClockTowerDoorInteractable door;
    [SerializeField] private float interactionDistance = 3f;
    [SerializeField] private UnityEvent onPressed = new UnityEvent();

    private bool pressed;

    public UnityEvent OnPressed => onPressed;

    private void Update()
    {
        if (pressed || door == null || !door.IsOpen || !InteractionPressed() || Camera.main == null) return;
        Ray ray = new Ray(Camera.main.transform.position, Camera.main.transform.forward);
        if (!Physics.Raycast(ray, out RaycastHit hit, interactionDistance) || hit.collider.transform != transform) return;

        pressed = true;
        transform.localScale = new Vector3(0.42f, 0.42f, 0.10f);
        onPressed.Invoke();
        Debug.Log("Tower button pressed");
    }

    private static bool InteractionPressed()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        return (keyboard != null && keyboard.eKey.wasPressedThisFrame) ||
               (mouse != null && mouse.leftButton.wasPressedThisFrame);
    }
}
