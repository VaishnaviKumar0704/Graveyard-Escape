using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    private const float JumpHeight = 1.2f;
    private const float CrossInteractionDistance = 2.5f;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float gravity = -20f;

    [Header("Look")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private float mouseSensitivity = 0.1f;
    [SerializeField] private float lookLimit = 85f;

    private CharacterController characterController;
    private float verticalSpeed;
    private float cameraPitch;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard == null)
            return;

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // Click to capture the cursor again after pressing Escape.
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            Look(mouse.delta.ReadValue());

        Vector2 input = Vector2.zero;
        if (keyboard.wKey.isPressed) input.y += 1f;
        if (keyboard.sKey.isPressed) input.y -= 1f;
        if (keyboard.dKey.isPressed) input.x += 1f;
        if (keyboard.aKey.isPressed) input.x -= 1f;
        input = Vector2.ClampMagnitude(input, 1f);

        if (characterController.isGrounded)
        {
            if (keyboard.spaceKey.wasPressedThisFrame)
                verticalSpeed = Mathf.Sqrt(-2f * gravity * JumpHeight);
            else if (verticalSpeed < 0f)
                verticalSpeed = -2f;
        }
        verticalSpeed += gravity * Time.deltaTime;

        Vector3 movement = transform.right * input.x + transform.forward * input.y;
        movement = movement * walkSpeed + Vector3.up * verticalSpeed;
        characterController.Move(movement * Time.deltaTime);

        TryFixGraveCross(keyboard, mouse);
    }

    private void TryFixGraveCross(Keyboard keyboard, Mouse mouse)
    {
        bool pressed = keyboard.eKey.wasPressedThisFrame || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        if (!pressed) return;

        Transform view = cameraTransform;
        if (view == null && Camera.main != null) view = Camera.main.transform;
        if (view == null) return;

        Ray ray = new Ray(view.position, view.forward);
        if (!Physics.Raycast(ray, out RaycastHit hit, CrossInteractionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            return;

        GraveCrossInteractable cross = hit.collider.GetComponentInParent<GraveCrossInteractable>();
        if (cross != null) cross.FixUpright();
    }

    private void Look(Vector2 mouseDelta)
    {
        transform.Rotate(Vector3.up * (mouseDelta.x * mouseSensitivity));
        cameraPitch = Mathf.Clamp(cameraPitch - mouseDelta.y * mouseSensitivity, -lookLimit, lookLimit);
        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
    }
}
