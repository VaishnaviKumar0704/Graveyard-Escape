using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SetupPlayerEditor
{
    private const string FloorName = "Setup Floor";
    private const string PlayerName = "Player";
    private const string CameraName = "Main Camera";

    [MenuItem("Tools/Setup Player")]
    private static void SetupPlayer()
    {
        GameObject floor = FindInLoadedScenes(FloorName);
        if (floor == null)
        {
            floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = FloorName;
            floor.transform.position = Vector3.zero;
            Undo.RegisterCreatedObjectUndo(floor, "Create Setup Floor");
        }

        GameObject player = FindInLoadedScenes(PlayerName);
        if (player == null)
        {
            player = new GameObject(PlayerName);
            player.transform.position = new Vector3(0f, 0f, 0f);
            Undo.RegisterCreatedObjectUndo(player, "Create Player");
        }

        CharacterController characterController = player.GetComponent<CharacterController>();
        if (characterController == null)
        {
            characterController = Undo.AddComponent<CharacterController>(player);
            characterController.height = 2f;
            characterController.radius = 0.35f;
            characterController.center = new Vector3(0f, 1f, 0f);
        }

        FirstPersonController controller = player.GetComponent<FirstPersonController>();
        if (controller == null)
            controller = Undo.AddComponent<FirstPersonController>(player);

        GameObject cameraObject = FindInLoadedScenes(CameraName);
        if (cameraObject == null)
        {
            cameraObject = new GameObject(CameraName, typeof(Camera), typeof(AudioListener));
            Undo.RegisterCreatedObjectUndo(cameraObject, "Create Main Camera");
        }

        if (cameraObject.GetComponent<Camera>() == null)
            Undo.AddComponent<Camera>(cameraObject);
        if (cameraObject.GetComponent<AudioListener>() == null)
            Undo.AddComponent<AudioListener>(cameraObject);

        cameraObject.tag = "MainCamera";
        Undo.SetTransformParent(cameraObject.transform, player.transform, "Parent Camera To Player");
        cameraObject.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        cameraObject.transform.localRotation = Quaternion.identity;
        SerializedObject serializedController = new SerializedObject(controller);
        serializedController.FindProperty("cameraTransform").objectReferenceValue = cameraObject.transform;
        serializedController.ApplyModifiedProperties();

        Selection.activeGameObject = player;
        EditorSceneManager.MarkSceneDirty(player.scene);
        Debug.Log("Player setup is ready. Press Play, use WASD and the mouse, and press Escape to free the cursor.");
    }

    private static GameObject FindInLoadedScenes(string objectName)
    {
        int sceneCount = UnityEngine.SceneManagement.SceneManager.sceneCount;
        for (int sceneIndex = 0; sceneIndex < sceneCount; sceneIndex++)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(sceneIndex);
            if (!scene.isLoaded)
                continue;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                GameObject found = FindInChildren(root.transform, objectName);
                if (found != null)
                    return found;
            }
        }

        return null;
    }

    private static GameObject FindInChildren(Transform current, string objectName)
    {
        if (current.name == objectName)
            return current.gameObject;

        for (int i = 0; i < current.childCount; i++)
        {
            GameObject found = FindInChildren(current.GetChild(i), objectName);
            if (found != null)
                return found;
        }

        return null;
    }
}
