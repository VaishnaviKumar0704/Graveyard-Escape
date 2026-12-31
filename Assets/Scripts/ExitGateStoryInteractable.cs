using UnityEngine;

public sealed class ExitGateStoryInteractable : MonoBehaviour, IPlayerInteractable
{
    private GraveyardStory story;

    public bool CanInteract => story != null && story.CanInteractWithExitGate;
    public Vector3 InteractionPoint => transform.position;

    public void Configure(GraveyardStory owner)
    {
        story = owner;
    }

    private void OnEnable() => PlayerInteraction.Register(this);
    private void OnDisable() => PlayerInteraction.Unregister(this);

    public void Interact()
    {
        if (story != null) story.InteractWithExitGate();
    }
}
