using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildClockTowerEditor
{
    private const string RootName = "Generated Clock Tower";
    private static readonly Vector3 TowerPosition = new Vector3(42f, 0.005f, -39f);

    [MenuItem("Tools/Build Clock Tower")]
    private static void BuildClockTower()
    {
        GameObject graveyard = FindInLoadedScenes("Generated Graveyard");
        if (graveyard == null)
        {
            EditorUtility.DisplayDialog("Build Clock Tower", "Build the graveyard first so the tower can use its current position.", "OK");
            return;
        }

        Vector3 p = TowerPosition;
        Transform oldBase = FindChild(graveyard.transform, "Clock Tower Base");
        if (oldBase != null) p = oldBase.localPosition - Vector3.up * 0.6f;
        HideOldTower(graveyard.transform);
        GameObject rootObject = FindInLoadedScenes(RootName);
        if (rootObject == null)
        {
            rootObject = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(rootObject, "Build Clock Tower");
            rootObject.transform.position = graveyard.transform.position;
        }
        else
        {
            GeneratedClockTowerPart[] oldParts = rootObject.GetComponentsInChildren<GeneratedClockTowerPart>(true);
            for (int i = oldParts.Length - 1; i >= 0; i--)
                if (oldParts[i] != null) Undo.DestroyObjectImmediate(oldParts[i].gameObject);
        }

        Transform root = rootObject.transform;
        Material stone = MakeMaterial("Tower Weathered Stone", new Color(0.31f, 0.32f, 0.31f), 0.12f);
        Material trim = MakeMaterial("Tower Worn Edges", new Color(0.39f, 0.38f, 0.34f), 0.12f);
        Material dark = MakeMaterial("Tower Recesses", new Color(0.12f, 0.13f, 0.13f), 0.02f);
        Material clock = MakeMaterial("Tower Clock Face", new Color(0.66f, 0.63f, 0.53f), 0f);
        Material metal = MakeMaterial("Tower Clock Iron", new Color(0.10f, 0.11f, 0.12f), 0.65f);
        Material red = MakeMaterial("Tower Button Red", new Color(0.85f, 0.035f, 0.02f), 0.08f);

        const float foundationGap = 1.6f;
        float foundationWingWidth = (5.5f - foundationGap) * 0.5f;
        float foundationWingCenter = (5.5f + foundationGap) * 0.25f;
        Part(root, "Tower Foundation Left Wing", PrimitiveType.Cube, p + new Vector3(-foundationWingCenter, 0.45f, 0f), new Vector3(foundationWingWidth, 0.9f, 5.5f), stone, true);
        Part(root, "Tower Foundation Right Wing", PrimitiveType.Cube, p + new Vector3(foundationWingCenter, 0.45f, 0f), new Vector3(foundationWingWidth, 0.9f, 5.5f), stone, true);
        Part(root, "Tower Foundation Back", PrimitiveType.Cube, p + new Vector3(0f, 0.45f, -0.65f), new Vector3(foundationGap, 0.9f, 4.2f), stone, true);
        Part(root, "Tower Interior Floor", PrimitiveType.Cube, p + new Vector3(0f, 0.96f, 0.475f), new Vector3(3.65f, 0.12f, 4.6f), dark, true);
        BuildEntranceRamp(root, p, stone);
        Part(root, "Tower Back Wall", PrimitiveType.Cube, p + new Vector3(0, 5.35f, -2.12f), new Vector3(4.5f, 9.0f, 0.45f), stone, true);
        Part(root, "Tower Left Wall", PrimitiveType.Cube, p + new Vector3(-2.12f, 5.35f, 0), new Vector3(0.45f, 9.0f, 3.8f), stone, true);
        Part(root, "Tower Right Wall", PrimitiveType.Cube, p + new Vector3(2.12f, 5.35f, 0), new Vector3(0.45f, 9.0f, 3.8f), stone, true);
        Part(root, "Tower Front Upper Wall", PrimitiveType.Cube, p + new Vector3(0, 6.55f, 2.12f), new Vector3(4.5f, 6.6f, 0.45f), stone, true);
        Part(root, "Tower Door Left Pier", PrimitiveType.Cube, p + new Vector3(-1.42f, 5.35f, 2.12f), new Vector3(1.45f, 9.0f, 0.45f), stone, true);
        Part(root, "Tower Door Right Pier", PrimitiveType.Cube, p + new Vector3(1.42f, 5.35f, 2.12f), new Vector3(1.45f, 9.0f, 0.45f), stone, true);
        Part(root, "Tower Door Lintel", PrimitiveType.Cube, p + new Vector3(0, 3.05f, 2.12f), new Vector3(1.4f, 0.4f, 0.45f), trim, true);
        Part(root, "Tower Crown", PrimitiveType.Cube, p + new Vector3(0, 9.95f, 0), new Vector3(5.05f, 0.9f, 5.05f), trim, true);
        Part(root, "Tower Roof", PrimitiveType.Cylinder, p + new Vector3(0, 10.8f, 0), new Vector3(5.3f, 0.65f, 5.3f), dark, false);

        for (int corner = 0; corner < 4; corner++)
        {
            float x = (corner % 2 == 0 ? -1f : 1f) * 2.08f;
            float z = (corner < 2 ? -1f : 1f) * 2.08f;
            Part(root, "Tower Corner Buttress", PrimitiveType.Cube, p + new Vector3(x, 5.2f, z), new Vector3(0.42f, 9.3f, 0.42f), trim, true);
            for (int band = 0; band < 4; band++)
                Part(root, "Tower Buttress Band", PrimitiveType.Cube, p + new Vector3(x, 1.6f + band * 2.2f, z), new Vector3(0.56f, 0.18f, 0.56f), stone, false);
        }
        for (int band = 0; band < 3; band++)
        {
            float courseY = 2.2f + band * 2.4f;
            if (band == 0)
            {
                const float courseWidth = 4.55f;
                const float doorwayGap = 1.6f;
                float sectionWidth = (courseWidth - doorwayGap) * 0.5f;
                float sectionCenter = (courseWidth + doorwayGap) * 0.25f;
                Part(root, "Tower Stone Course", PrimitiveType.Cube, p + new Vector3(-sectionCenter, courseY, 2.39f), new Vector3(sectionWidth, 0.11f, 0.12f), trim, false);
                Part(root, "Tower Stone Course", PrimitiveType.Cube, p + new Vector3(sectionCenter, courseY, 2.39f), new Vector3(sectionWidth, 0.11f, 0.12f), trim, false);
            }
            else
            {
                Part(root, "Tower Stone Course", PrimitiveType.Cube, p + new Vector3(0, courseY, 2.39f), new Vector3(4.55f, 0.11f, 0.12f), trim, false);
            }
        }

        BuildClockFace(root, p, clock, metal, trim);
        BuildDoor(root, p, stone);
        BuildButton(root, p, red);
        EditorSceneManager.MarkSceneDirty(rootObject.scene);
        Selection.activeGameObject = rootObject;
        Debug.Log("Clock tower built at the existing tower location.");
    }

    private static void BuildClockFace(Transform root, Vector3 p, Material face, Material metal, Material trim)
    {
        Vector3 center = p + new Vector3(0, 7.35f, 2.39f);
        Part(root, "Clock Outer Ring", PrimitiveType.Cylinder, center, new Vector3(2.8f, 0.16f, 2.8f), metal, false, Quaternion.Euler(90f, 0f, 0f));
        Part(root, "Clock Dial", PrimitiveType.Cylinder, center + Vector3.forward * 0.10f, new Vector3(2.48f, 0.08f, 2.48f), face, false, Quaternion.Euler(90f, 0f, 0f));
        Transform marks = Group(root, "Clock Markers");
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.PI / 6f;
            Vector3 marker = center + new Vector3(Mathf.Sin(angle) * 1.03f, Mathf.Cos(angle) * 1.03f, 0.17f);
            Part(marks, "Clock Hour Marker", PrimitiveType.Cube, marker, new Vector3(i % 3 == 0 ? 0.13f : 0.08f, i % 3 == 0 ? 0.24f : 0.16f, 0.035f), metal, false,
                Quaternion.Euler(0f, 0f, -i * 30f));
        }
        Transform minute = HandPivot(root, "Clock Minute Hand", center + Vector3.forward * 0.19f, 12f, 1.03f, 0.075f, metal);
        Transform hour = HandPivot(root, "Clock Hour Hand", center + Vector3.forward * 0.205f, 0.5f, 0.72f, 0.12f, metal);
        Part(root, "Clock Hand Pin", PrimitiveType.Cylinder, center + Vector3.forward * 0.24f, new Vector3(0.15f, 0.06f, 0.15f), trim, false, Quaternion.Euler(90f, 0f, 0f));
        GameObject tremble = Group(root, "Clock Hand Tremble Controller").gameObject;
        ClockHandsTremble animation = tremble.AddComponent<ClockHandsTremble>();
        SerializedObject serialized = new SerializedObject(animation);
        serialized.FindProperty("minuteHand").objectReferenceValue = minute;
        serialized.FindProperty("hourHand").objectReferenceValue = hour;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        tremble.AddComponent<GeneratedClockTowerPart>();
    }

    private static Transform HandPivot(Transform root, string name, Vector3 position, float angle, float length, float width, Material material)
    {
        Transform pivot = Group(root, name);
        pivot.localPosition = position;
        pivot.localRotation = Quaternion.Euler(0f, 0f, angle);
        Part(pivot, name + " Blade", PrimitiveType.Cube, new Vector3(0f, length * 0.5f, 0f), new Vector3(width, length, 0.045f), material, false);
        return pivot;
    }

    private static void BuildDoor(Transform root, Vector3 p, Material material)
    {
        GameObject hinge = new GameObject("Tower Door Hinge");
        Undo.RegisterCreatedObjectUndo(hinge, "Create Tower Door Hinge");
        hinge.transform.SetParent(root, false);
        hinge.transform.localPosition = p + new Vector3(-0.72f, 0f, 2.3f);
        hinge.AddComponent<GeneratedClockTowerPart>();
        ClockTowerDoorInteractable interactable = hinge.AddComponent<ClockTowerDoorInteractable>();
        GameObject door = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(door, "Create Tower Door");
        door.name = "Tower Swinging Door";
        door.transform.SetParent(hinge.transform, false);
        door.transform.localPosition = new Vector3(0.72f, 1.4f, 0f);
        door.transform.localScale = new Vector3(1.42f, 2.8f, 0.18f);
        door.GetComponent<Renderer>().sharedMaterial = material;
        door.AddComponent<GeneratedClockTowerPart>();
        SerializedObject serialized = new SerializedObject(interactable);
        serialized.FindProperty("doorCollider").objectReferenceValue = door.GetComponent<Collider>();
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildButton(Transform root, Vector3 p, Material material)
    {
        GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(button, "Create Tower Button");
        button.name = "Tower Red Button";
        button.transform.SetParent(root, false);
        button.transform.localPosition = p + new Vector3(0f, 1.35f, -1.80f);
        button.transform.localScale = new Vector3(0.42f, 0.42f, 0.16f);
        button.GetComponent<Renderer>().sharedMaterial = material;
        TowerButtonInteractable press = button.AddComponent<TowerButtonInteractable>();
        ClockTowerDoorInteractable door = root.Find("Tower Door Hinge").GetComponent<ClockTowerDoorInteractable>();
        SerializedObject serialized = new SerializedObject(press);
        serialized.FindProperty("door").objectReferenceValue = door;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        button.AddComponent<GeneratedClockTowerPart>();
    }

    private static void BuildEntranceRamp(Transform root, Vector3 p, Material material)
    {
        const float rampLength = 2.5f;
        const float rampRise = 1.02f;
        const float rampThickness = 0.18f;
        const float rampWidth = 1.9f;
        const float nearEdge = 2.75f;
        float angle = Mathf.Asin(rampRise / rampLength) * Mathf.Rad2Deg;
        float horizontalLength = rampLength * Mathf.Cos(angle * Mathf.Deg2Rad);
        float centerY = rampRise * 0.5f - rampThickness * 0.5f * Mathf.Cos(angle * Mathf.Deg2Rad);
        float centerZ = nearEdge + horizontalLength * 0.5f;
        Part(root, "Tower Entrance Ramp", PrimitiveType.Cube,
            p + new Vector3(0f, centerY, centerZ), new Vector3(rampWidth, rampThickness, rampLength),
            material, true, Quaternion.Euler(angle, 0f, 0f));
    }

    private static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 scale, Material material, bool collider, Quaternion? rotation = null)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Undo.RegisterCreatedObjectUndo(part, "Create " + name);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = scale;
        if (rotation.HasValue) part.transform.localRotation = rotation.Value;
        part.GetComponent<Renderer>().sharedMaterial = material;
        if (!collider)
        {
            Collider existing = part.GetComponent<Collider>();
            if (existing != null) Object.DestroyImmediate(existing);
        }
        part.AddComponent<GeneratedClockTowerPart>();
        return part;
    }

    private static Transform Group(Transform parent, string name)
    {
        GameObject group = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(group, "Create " + name);
        group.transform.SetParent(parent, false);
        group.AddComponent<GeneratedClockTowerPart>();
        return group.transform;
    }

    private static Material MakeMaterial(string name, Color color, float metallic)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader) { name = name, color = color };
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.25f);
        return material;
    }

    private static void HideOldTower(Transform graveyard)
    {
        string[] legacyNames = { "Clock Tower Base", "Clock Tower", "Clock Tower Roof", "Clock Face", "Clock Hand Vertical", "Clock Hand Horizontal", "Clock Tower Closed Door" };
        for (int i = 0; i < legacyNames.Length; i++)
        {
            Transform old = FindChild(graveyard, legacyNames[i]);
            if (old == null || !old.gameObject.activeSelf) continue;
            Undo.RecordObject(old.gameObject, "Hide Old Clock Tower");
            old.gameObject.SetActive(false);
        }
    }

    private static Transform FindChild(Transform root, string name)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == name) return child;
            Transform found = FindChild(child, name);
            if (found != null) return found;
        }
        return null;
    }

    private static GameObject FindInLoadedScenes(string name)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int j = 0; j < roots.Length; j++)
            {
                Transform match = FindChildOrSelf(roots[j].transform, name);
                if (match != null) return match.gameObject;
            }
        }
        return null;
    }

    private static Transform FindChildOrSelf(Transform root, string name)
    {
        if (root.name == name) return root;
        return FindChild(root, name);
    }
}
