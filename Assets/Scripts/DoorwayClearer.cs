using UnityEngine;

public class DoorwayClearer : MonoBehaviour
{
    void Start()
    {
        var hits = Physics.OverlapBox(transform.position,
            transform.lossyScale / 2f, transform.rotation);

        foreach (var c in hits)
        {
            if (c.gameObject == gameObject || c is CharacterController) continue;
            if (c.bounds.max.y < 0.15f) continue;          // keep the ground
            if (c.name.ToLower().Contains("button")) continue;

            c.enabled = false;
            Debug.Log("Cleared: " + c.name);
        }

        GetComponent<Renderer>().enabled = false;
        GetComponent<Collider>().enabled = false;
    }
}