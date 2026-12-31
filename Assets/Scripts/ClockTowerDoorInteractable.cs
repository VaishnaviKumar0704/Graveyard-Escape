using UnityEngine;
public sealed class ClockTowerDoorInteractable : MonoBehaviour, IPlayerInteractable
{
    [SerializeField] private float openAngle = 100f;
    [SerializeField] private float openSpeed = 120f;
    [SerializeField] private Collider doorCollider;

    private Quaternion closedRotation;
    private Quaternion openRotation;
    private bool isOpen;

    public bool IsOpen => isOpen;
    public bool CanInteract => !isOpen;
    public Vector3 InteractionPoint => transform.TransformPoint(new Vector3(0.72f, 1.4f, 0f));

    private void OnEnable() => PlayerInteraction.Register(this);
    private void OnDisable() => PlayerInteraction.Unregister(this);

    private void Awake()
    {
        closedRotation = transform.localRotation;
        openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
        if (doorCollider == null) doorCollider = GetComponentInChildren<Collider>();
    }

    public void Interact()
    {
        if (isOpen) return;
        isOpen = true;
        if (doorCollider != null) doorCollider.enabled = false;
    }

    private void LateUpdate()
    {
        transform.localRotation = Quaternion.RotateTowards(transform.localRotation,
            isOpen ? openRotation : closedRotation, openSpeed * Time.deltaTime);
    }
}
