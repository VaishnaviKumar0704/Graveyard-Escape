using UnityEngine;
public class DoorInteractable : MonoBehaviour, IPlayerInteractable
{
    [SerializeField] private float openAngle = 95f;
    [SerializeField] private float openSpeed = 180f;

    private Quaternion closedRotation;
    private Quaternion openRotation;
    private Collider[] doorColliders;
    private bool isOpen;

    public bool CanInteract => true;
    public Vector3 InteractionPoint => transform.TransformPoint(new Vector3(0.78f, 1.3f, 0f));

    private void OnEnable() => PlayerInteraction.Register(this);
    private void OnDisable() => PlayerInteraction.Unregister(this);

    private void Awake()
    {
        closedRotation = transform.localRotation;
        openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
        doorColliders = GetComponentsInChildren<Collider>(true);
    }

    public void Interact()
    {
        isOpen = !isOpen;
        if (isOpen) SetDoorColliders(false);
    }

    public void CloseDoor()
    {
        isOpen = false;
    }

    private void LateUpdate()
    {
        Quaternion target = isOpen ? openRotation : closedRotation;
        transform.localRotation = Quaternion.RotateTowards(transform.localRotation, target, openSpeed * Time.deltaTime);
        if (!isOpen && Quaternion.Angle(transform.localRotation, closedRotation) < 0.5f)
            SetDoorColliders(true);
    }

    private void SetDoorColliders(bool enabled)
    {
        if (doorColliders == null) return;
        for (int i = 0; i < doorColliders.Length; i++)
            if (doorColliders[i] != null) doorColliders[i].enabled = enabled;
    }
}
