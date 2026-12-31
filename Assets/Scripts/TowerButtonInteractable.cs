using UnityEngine;
using UnityEngine.Events;

public sealed class TowerButtonInteractable : MonoBehaviour, IPlayerInteractable
{
    [SerializeField] private ClockTowerDoorInteractable door;
    [SerializeField] private UnityEvent onPressed = new UnityEvent();

    private bool pressed;

    public UnityEvent OnPressed => onPressed;
    public bool CanInteract => !pressed && door != null && door.IsOpen;
    public Vector3 InteractionPoint => transform.position;

    private void OnEnable() => PlayerInteraction.Register(this);
    private void OnDisable() => PlayerInteraction.Unregister(this);

    public void Interact()
    {
        if (!CanInteract) return;

        pressed = true;
        transform.localScale = new Vector3(0.42f, 0.42f, 0.10f);
        onPressed.Invoke();
        Debug.Log("Tower button pressed");
    }
}
