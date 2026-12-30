using UnityEngine;
using UnityEngine.InputSystem;

public class SwingDoor : MonoBehaviour
{
    Quaternion closed, opened;
    Vector3 doorCentre;
    bool isOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Attach()
    {
        var hinge = GameObject.Find("Wooden Door Hinge");
        if (hinge == null) { Debug.LogWarning("Door hinge not found"); return; }

        var old = hinge.GetComponent("DoorInteractable");
        if (old != null) Destroy(old);
        hinge.AddComponent<SwingDoor>();
    }

    void Start()
    {
        closed = transform.localRotation;
        opened = closed * Quaternion.Euler(0f, 95f, 0f);
        doorCentre = transform.TransformPoint(new Vector3(0.78f, 1.3f, 0f));
    }

    void Update()
    {
        bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        bool key = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;

        if ((click || key) && Camera.main != null)
        {
            Vector3 toDoor = doorCentre - Camera.main.transform.position;
            toDoor.y = 0f;
            Vector3 look = Camera.main.transform.forward;
            look.y = 0f;

            if (toDoor.magnitude < 3f && Vector3.Angle(look, toDoor) < 50f)
            {
                isOpen = !isOpen;
                foreach (var part in GetComponentsInChildren<Collider>())
                    part.enabled = !isOpen;
            }
        }

        transform.localRotation = Quaternion.RotateTowards(
            transform.localRotation, isOpen ? opened : closed, 110f * Time.deltaTime);
    }
}

