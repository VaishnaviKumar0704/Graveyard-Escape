using UnityEngine;
using UnityEngine.InputSystem;

public sealed class ClockTowerDoorInteractable : MonoBehaviour
{
    [SerializeField] private float interactionDistance = 3.5f;
    [SerializeField] private float openAngle = 100f;
    [SerializeField] private float openSpeed = 120f;
    [SerializeField] private Collider doorCollider;

    private Quaternion closedRotation;
    private Quaternion openRotation;
    private bool isOpen;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        closedRotation = transform.localRotation;
        openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
        if (doorCollider == null) doorCollider = GetComponentInChildren<Collider>();
    }

    private void Update()
    {
        if (isOpen || !InteractionPressed() || Camera.main == null) return;
        Ray ray = new Ray(Camera.main.transform.position, Camera.main.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance) && hit.collider.transform.IsChildOf(transform))
            isOpen = true;
    }

    private void LateUpdate()
    {
        transform.localRotation = Quaternion.RotateTowards(transform.localRotation,
            isOpen ? openRotation : closedRotation, openSpeed * Time.deltaTime);
    }

    private static bool InteractionPressed()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        return (keyboard != null && keyboard.eKey.wasPressedThisFrame) ||
               (mouse != null && mouse.leftButton.wasPressedThisFrame);
    }
}
