using UnityEngine;

public sealed class StoryPaperInteractable : MonoBehaviour, IPlayerInteractable
{
    private GraveyardStory story;
    private string noteText;
    private bool tokenNote;

    public bool CanInteract => story != null;
    public Vector3 InteractionPoint => transform.position + transform.up * 0.035f;

    public void Configure(GraveyardStory owner, string text, bool isTokenNote)
    {
        story = owner;
        noteText = text;
        tokenNote = isTokenNote;
    }

    private void OnEnable() => PlayerInteraction.Register(this);
    private void OnDisable() => PlayerInteraction.Unregister(this);

    public void Interact()
    {
        if (story != null) story.TogglePaper(noteText, tokenNote);
    }
}
