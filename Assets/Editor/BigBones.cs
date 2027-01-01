using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BigBones
{
    [MenuItem("Tools/Make Bones 5x Bigger")]
    static void Grow()
    {
        var root = GameObject.Find("Scattered Bones");
        if (root == null) { Debug.LogWarning("Scattered Bones not found"); return; }

        foreach (Transform bone in root.transform)
        {
            Undo.RecordObject(bone, "Grow bones");
            bone.localScale *= 5f;
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("Grew " + root.transform.childCount + " objects");
    }
}