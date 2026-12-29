using UnityEngine;
using UnityEngine.InputSystem;

public class DoorInteractable : MonoBehaviour
{
    [SerializeField] private float interactionDistance = 3f;
    [SerializeField] private float openAngle = 95f;
    [SerializeField] private float openSpeed = 180f;

    private Quaternion closedRotation;
    private Quaternion openRotation;
    private bool isOpen;

    private void Awake()
    {
        closedRotation = transform.localRotation;
        openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        Camera playerCamera = Camera.main;
        if (mouse == null || playerCamera == null || !mouse.leftButton.wasPressedThisFrame)
            return;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance) && hit.transform.GetComponentInParent<DoorInteractable>() == this)
            isOpen = true;
    }

    private void LateUpdate()
    {
        Quaternion target = isOpen ? openRotation : closedRotation;
        transform.localRotation = Quaternion.RotateTowards(transform.localRotation, target, openSpeed * Time.deltaTime);
    }
}
