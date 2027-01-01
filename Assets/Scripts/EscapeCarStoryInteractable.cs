using UnityEngine;

public sealed class EscapeCarStoryInteractable : MonoBehaviour, IPlayerInteractable
{
    private GraveyardStory story;
    private Vector3 interactionPoint;

    public bool CanInteract => story != null && story.CanInteractWithEscapeCar;
    public Vector3 InteractionPoint => interactionPoint;

    public void Configure(GraveyardStory owner, Vector3 worldPoint)
    {
        story = owner;
        interactionPoint = worldPoint;
    }

    private void OnEnable() => PlayerInteraction.Register(this);
    private void OnDisable() => PlayerInteraction.Unregister(this);

    public void Interact()
    {
        if (story != null) story.InteractWithEscapeCar();
    }
}
