using UnityEngine;

public sealed class ExitGateStoryInteractable : MonoBehaviour, IPlayerInteractable
{
    private GraveyardStory story;
    private Bounds gateBounds;

    public bool CanInteract => story != null && story.CanInteractWithExitGate;
    public Vector3 InteractionPoint => gateBounds.center;

    public void Configure(GraveyardStory owner, Bounds bounds)
    {
        story = owner;
        gateBounds = bounds;
    }

    public Vector3 ClosestInteractionPoint(Vector3 point) => gateBounds.ClosestPoint(point);

    private void OnEnable() => PlayerInteraction.Register(this);
    private void OnDisable() => PlayerInteraction.Unregister(this);

    public void Interact()
    {
        if (story != null) story.InteractWithExitGate();
    }
}
