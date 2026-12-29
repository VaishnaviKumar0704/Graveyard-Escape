using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildGraveyardEditor
{
    private const string RootName = "Generated Graveyard";
    private const float HalfSize = 15f;
    private const float GroundY = 0.005f;

    [MenuItem("Tools/Build Graveyard")]
    private static void BuildGraveyard()
    {
        GameObject room = GameObject.Find("Generated Room");
        if (room == null)
        {
            EditorUtility.DisplayDialog("Build Graveyard", "Build the room first with Tools > Build Room.", "OK");
            return;
        }

        GameObject existing = GameObject.Find(RootName);
        if (existing != null) Undo.DestroyObjectImmediate(existing);
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Graveyard");
        root.transform.position = room.transform.position;
        Transform yard = root.transform;

        Material earth = Mat("Graveyard Earth", new Color(0.20f, 0.16f, 0.12f));
        Material grass = Mat("Night Grass", new Color(0.14f, 0.19f, 0.12f));
        Material stone = Mat("Aged Grave Stone", new Color(0.34f, 0.34f, 0.31f));
        Material stoneAlt = Mat("Pale Weathered Stone", new Color(0.43f, 0.41f, 0.36f));
        Material stoneDark = Mat("Dark Grave Stone", new Color(0.25f, 0.27f, 0.25f));
        Material iron = Mat("Rusty Gate Iron", new Color(0.25f, 0.12f, 0.075f), 0.45f);
        Material bark = Mat("Dead Tree Bark", new Color(0.18f, 0.14f, 0.11f));
        Material pathMat = Mat("Packed Dirt Path", new Color(0.29f, 0.23f, 0.16f));

        // Ground surfaces sit below the room's raised wooden floor.
        Make(yard, "Graveyard Dirt Ground", PrimitiveType.Plane, new Vector3(0, 0, 0), new Vector3(3, 1, 3), earth, true);
        Make(yard, "Sparse Grass Ground", PrimitiveType.Plane, new Vector3(0, GroundY + 0.006f, 0), new Vector3(2.92f, 1, 2.92f), grass, false);
        Make(yard, "Clear Dirt Path", PrimitiveType.Cube, new Vector3(0, GroundY + 0.025f, -9.6f), new Vector3(3.2f, 0.04f, 10.6f), pathMat, false);

        BuildFence(yard, iron);
        BuildGate(yard, iron);

        Vector3[] gravePositions =
        {
            new Vector3(-5.3f,0,-6.0f),new Vector3(-8.4f,0,-6.5f),new Vector3(-11.2f,0,-5.6f),new Vector3(-5.6f,0,-10.0f),new Vector3(-9f,0,-10.8f),
            new Vector3(-12f,0,-10.4f),new Vector3(-5.2f,0,0f),new Vector3(-8.3f,0,1.2f),new Vector3(-11.3f,0,2.2f),new Vector3(-6f,0,6.1f),
            new Vector3(5.3f,0,-6.0f),new Vector3(8.4f,0,-6.5f),new Vector3(11.2f,0,-5.6f),new Vector3(5.6f,0,-10.0f),new Vector3(9f,0,-10.8f),
            new Vector3(12f,0,-10.4f),new Vector3(5.2f,0,0f),new Vector3(8.3f,0,1.2f),new Vector3(11.3f,0,2.2f),new Vector3(6f,0,6.1f)
        };
        for (int i = 0; i < gravePositions.Length; i++)
            BuildHeadstone(yard, i, gravePositions[i], i % 3, new[] { stone, stoneAlt, stoneDark }[i % 3], iron);

        BuildTree(yard, "Dead Tree West", new Vector3(-12.2f, 0, 7.5f), bark);
        BuildTree(yard, "Dead Tree East", new Vector3(12.1f, 0, 8.0f), bark);
        BuildTree(yard, "Dead Tree North", new Vector3(2.2f, 0, 12.1f), bark);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.11f, 0.13f, 0.19f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.055f, 0.07f, 0.105f);
        RenderSettings.fogDensity = 0.012f;
        RenderSettings.skybox = null;
        Camera[] cameras = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
        foreach (Camera camera in cameras) { camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(0.025f, 0.035f, 0.065f); }
        GameObject moon = new GameObject("Graveyard Moonlight");
        Undo.RegisterCreatedObjectUndo(moon, "Add Moonlight");
        moon.transform.SetParent(yard, false);
        moon.transform.rotation = Quaternion.Euler(38f, -28f, 0f);
        Light light = moon.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(0.58f, 0.67f, 0.88f);
        light.intensity = 0.32f;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.35f;

        EditorSceneManager.MarkSceneDirty(room.scene);
        Selection.activeGameObject = root;
        Debug.Log("Graveyard built. Use Tools > Build Graveyard to rebuild it.");
    }

    private static void BuildFence(Transform parent, Material iron)
    {
        // Continuous colliders keep the player inside; the front center is occupied by closed gate leaves.
        FenceRun(parent, "West Fence", new Vector3(-HalfSize, 0, 0), new Vector3(0.24f, 2.2f, 30), iron);
        FenceRun(parent, "East Fence", new Vector3(HalfSize, 0, 0), new Vector3(0.24f, 2.2f, 30), iron);
        FenceRun(parent, "North Fence", new Vector3(0, 0, HalfSize), new Vector3(30, 2.2f, 0.24f), iron);
        FenceRun(parent, "South Fence Left", new Vector3(-8.5f, 0, -HalfSize), new Vector3(13, 2.2f, 0.24f), iron);
        FenceRun(parent, "South Fence Right", new Vector3(8.5f, 0, -HalfSize), new Vector3(13, 2.2f, 0.24f), iron);
    }

    private static void FenceRun(Transform parent, string name, Vector3 center, Vector3 size, Material mat)
    {
        Make(parent, name + " Lower Rail", PrimitiveType.Cube, center + Vector3.up * 0.45f, new Vector3(size.x, 0.14f, size.z), mat, true);
        Make(parent, name + " Upper Rail", PrimitiveType.Cube, center + Vector3.up * 1.95f, new Vector3(size.x, 0.14f, size.z), mat, true);
        bool alongZ = size.z > size.x;
        int count = 31;
        for (int i = 0; i < count; i++)
        {
            float offset = -14.5f + i * (29f / (count - 1));
            Vector3 p = center + (alongZ ? Vector3.forward : Vector3.right) * offset + Vector3.up * 1.1f;
            Make(parent, name + " Picket", PrimitiveType.Cube, p, alongZ ? new Vector3(0.09f, 2.2f, 0.09f) : new Vector3(0.09f, 2.2f, 0.09f), mat, true);
        }
    }

    private static void BuildGate(Transform parent, Material iron)
    {
        for (int side = 0; side < 2; side++)
        {
            float x = side == 0 ? -2f : 2f;
            Make(parent, "Closed Gate Leaf " + (side == 0 ? "Left" : "Right"), PrimitiveType.Cube,
                new Vector3(x, 1.05f, -HalfSize), new Vector3(3.95f, 2.1f, 0.16f), iron, true);
            for (int i = 0; i < 9; i++)
                Make(parent, "Gate Bar", PrimitiveType.Cube, new Vector3(x - 1.8f + i * 0.45f, 1.05f, -HalfSize - 0.11f), new Vector3(0.08f, 2.05f, 0.08f), iron, false);
        }
        Make(parent, "Gate Center Latch", PrimitiveType.Cube, new Vector3(0, 1.12f, -15.14f), new Vector3(0.18f, 0.5f, 0.12f), iron, false);
        for (int i = 0; i < 3; i++)
            Make(parent, "Empty Gate Symbol Slot " + (i + 1).ToString("00"), PrimitiveType.Cube,
                new Vector3(-1.15f + i * 1.15f, 1.45f, -15.105f), new Vector3(0.42f, 0.58f, 0.035f), Mat("Gate Slot Recess", new Color(0.09f, 0.075f, 0.065f)), false);
    }

    private static void BuildHeadstone(Transform parent, int index, Vector3 pos, int shape, Material stone, Material crossMat)
    {
        string id = (index + 1).ToString("00");
        float h = 0.9f + (index % 4) * 0.08f;
        if (shape == 0)
            Make(parent, "Headstone " + id + " Rectangular", PrimitiveType.Cube, pos + Vector3.up * (h * 0.5f), new Vector3(0.74f, h, 0.22f), stone, true);
        else if (shape == 1)
        {
            Make(parent, "Headstone " + id + " Arched", PrimitiveType.Cube, pos + Vector3.up * (h * 0.42f), new Vector3(0.72f, h * 0.84f, 0.22f), stone, true);
            Make(parent, "Headstone " + id + " Arch Cap", PrimitiveType.Sphere, pos + Vector3.up * (h * 0.83f), new Vector3(0.72f, 0.38f, 0.22f), stone, false);
        }
        else
            Make(parent, "Headstone " + id + " Tapered", PrimitiveType.Cylinder, pos + Vector3.up * (h * 0.5f), new Vector3(0.55f, h * 0.5f, 0.22f), stone, true);

        GameObject cross = new GameObject(index < 5 ? "Grave Cross Upside Down " + id : "Grave Cross " + id);
        Undo.RegisterCreatedObjectUndo(cross, "Create Grave Cross");
        cross.transform.SetParent(parent, false);
        cross.transform.localPosition = pos + Vector3.up * (h + 0.35f);
        if (index < 5) cross.transform.rotation = Quaternion.Euler(0f, 0f, 180f);
        Make(cross.transform, "Cross Upright", PrimitiveType.Cube, new Vector3(0, 0.28f, 0), new Vector3(0.12f, 0.65f, 0.12f), crossMat, false);
        Make(cross.transform, "Cross Arms", PrimitiveType.Cube, new Vector3(0, 0.34f, 0), new Vector3(0.42f, 0.12f, 0.12f), crossMat, false);
    }

    private static void BuildTree(Transform parent, string name, Vector3 p, Material bark)
    {
        Make(parent, name + " Trunk", PrimitiveType.Cylinder, p + Vector3.up * 2.1f, new Vector3(0.3f, 2.1f, 0.3f), bark, true);
        Make(parent, name + " Branch A", PrimitiveType.Cylinder, p + new Vector3(-0.55f, 3.1f, 0), new Vector3(0.13f, 1.15f, 0.13f), bark, false).transform.rotation = Quaternion.Euler(0, 0, 52);
        Make(parent, name + " Branch B", PrimitiveType.Cylinder, p + new Vector3(0.48f, 2.8f, 0.1f), new Vector3(0.12f, 1f, 0.12f), bark, false).transform.rotation = Quaternion.Euler(0, 0, -48);
        Make(parent, name + " Branch C", PrimitiveType.Cylinder, p + new Vector3(0, 3.8f, 0.25f), new Vector3(0.1f, 0.85f, 0.1f), bark, false).transform.rotation = Quaternion.Euler(30, 0, 12);
    }

    private static GameObject Make(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material mat, bool collider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
        }
        return go;
    }

    private static Material Mat(string name, Color color, float metallic = 0f)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material mat = new Material(shader) { name = name, color = color };
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        return mat;
    }
}
