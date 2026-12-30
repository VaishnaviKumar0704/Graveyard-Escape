using UnityEngine;

public interface IPlayerInteractable
{
    bool CanInteract { get; }
    Vector3 InteractionPoint { get; }
    void Interact();
}
