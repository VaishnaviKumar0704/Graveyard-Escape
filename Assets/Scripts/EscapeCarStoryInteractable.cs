using UnityEngine;

public sealed class EscapeCarStoryInteractable : MonoBehaviour, IPlayerInteractable
{
    private GraveyardStory story;
    private Bounds interactionBounds;
    private bool hasInteractionBounds;

    public bool CanInteract => story != null && story.CanInteractWithEscapeCar;
    public Vector3 InteractionPoint => hasInteractionBounds ? interactionBounds.center : transform.position;

    public void Configure(GraveyardStory owner, Bounds worldBounds)
    {
        story = owner;
        interactionBounds = worldBounds;
        hasInteractionBounds = true;
    }

    public Vector3 ClosestInteractionPoint(Vector3 worldPoint) =>
        hasInteractionBounds ? interactionBounds.ClosestPoint(worldPoint) : transform.position;

    private void OnEnable() => PlayerInteraction.Register(this);
    private void OnDisable() => PlayerInteraction.Unregister(this);

    public void Interact()
    {
        if (story != null) story.InteractWithEscapeCar();
    }
}
