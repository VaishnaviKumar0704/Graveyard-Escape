using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildRoomEditor
{
    private const string RootName = "Generated Room";
    private const string MaterialsPath = "Assets/GeneratedRoom/Materials";
    private const string TexturesPath = "Assets/GeneratedRoom/Textures";
    private const float HalfWidth = 6f;
    private const float HalfDepth = 5f;
    private const float WallHeight = 4f;
    private const float WallThickness = 0.25f;

    private enum TextureKind { Wall, Wood, Metal, Fabric }

    private struct Opening
    {
        public float start;
        public float end;
        public float bottom;
        public float top;

        public Opening(float start, float end, float bottom, float top)
        {
            this.start = start;
            this.end = end;
            this.bottom = bottom;
            this.top = top;
        }
    }

    [MenuItem("Tools/Build Room")]
    private static void BuildRoom()
    {
        GameObject player = FindInLoadedScenes("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("Build Room", "Create a Player first with Tools > Setup Player.", "OK");
            return;
        }

        EnsureFolder("Assets/GeneratedRoom");
        EnsureFolder(MaterialsPath);
        EnsureFolder(TexturesPath);
        Texture2D wallTexture = GetTextureAsset("DirtyWall", TextureKind.Wall);
        Texture2D woodTexture = GetTextureAsset("WornWood", TextureKind.Wood);
        Texture2D metalTexture = GetTextureAsset("OldMetal", TextureKind.Metal);
        Texture2D fabricTexture = GetTextureAsset("WornFabric", TextureKind.Fabric);
        Material yellow = GetMaterial("Wall Yellow", new Color(0.88f, 0.77f, 0.45f), 0f, wallTexture);
        Material darkFloor = GetMaterial("Dark Floor", new Color(0.32f, 0.24f, 0.16f), 0f, woodTexture);
        Material wood = GetMaterial("Old Wood", new Color(0.68f, 0.43f, 0.23f), 0f, woodTexture);
        Material woodTrim = GetMaterial("Wood Trim", new Color(0.34f, 0.18f, 0.09f), 0f, woodTexture);
        Material fabric = GetMaterial("Worn Fabric", new Color(0.55f, 0.50f, 0.39f), 0f, fabricTexture);
        Material metal = GetMaterial("Old Metal", new Color(0.52f, 0.53f, 0.49f), 0.55f, metalTexture);
        Material bars = GetMaterial("Window Bars", new Color(0.24f, 0.25f, 0.24f), 0.65f, metalTexture);
        Material ceilingMat = GetMaterial("Ceiling", new Color(0.43f, 0.39f, 0.30f));
        Material darkScreen = GetMaterial("TV Screen Off", new Color(0.018f, 0.02f, 0.022f));
        Material paper = GetMaterial("Old Paper", new Color(0.70f, 0.65f, 0.50f), 0f, fabricTexture);

        GameObject room = FindInLoadedScenes(RootName);
        Vector3 roomOrigin = room == null ? player.transform.position : room.transform.position;
        if (room == null)
        {
            room = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(room, "Create Room");
        }
        else
        {
            for (int i = room.transform.childCount - 1; i >= 0; i--)
                Undo.DestroyObjectImmediate(room.transform.GetChild(i).gameObject);
        }

        room.transform.position = new Vector3(roomOrigin.x, 0f, roomOrigin.z);
        room.transform.rotation = Quaternion.identity;
        BuildFloor(room.transform, darkFloor);
        BuildWalls(room.transform, yellow, woodTrim, bars);
        BuildCeiling(room.transform, ceilingMat, woodTrim);
        BuildDoor(room.transform, wood, woodTrim);
        BuildBed(room.transform, wood, woodTrim, fabric, metal);
        BuildTelevision(room.transform, wood, woodTrim, metal, darkScreen);
        BuildDesk(room.transform, wood, woodTrim, fabric, metal, paper);
        BuildLights(room.transform);

        // Start beside the bed and face diagonally toward the television.
        player.transform.position = room.transform.position + new Vector3(-1.8f, 0f, 1.2f);
        player.transform.rotation = Quaternion.Euler(0f, 45f, 0f);

        Selection.activeGameObject = player;
        EditorSceneManager.MarkSceneDirty(room.scene);
        if (player.scene != room.scene)
            EditorSceneManager.MarkSceneDirty(player.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Room built around Player. Use Tools > Build Room again to rebuild it.");
    }

    private static void BuildFloor(Transform parent, Material material)
    {
        GameObject floor = FindInLoadedScenes("Setup Floor");
        if (floor == null)
        {
            floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Undo.RegisterCreatedObjectUndo(floor, "Create Room Floor");
        }

        Undo.SetTransformParent(floor.transform, parent, "Move Floor Into Room");
        floor.name = "Room Floor";
        Undo.RecordObject(floor.transform, "Position Room Floor");
        floor.transform.localPosition = new Vector3(0f, 0.005f, 0f);
        floor.transform.localRotation = Quaternion.identity;
        floor.transform.localScale = new Vector3(1.2f, 1f, 1f);
        floor.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static void BuildWalls(Transform parent, Material wall, Material trim, Material bars)
    {
        // Left and right walls, each with an open window.
        BuildWall(parent, "Left Wall", true, -HalfWidth, HalfDepth,
            new List<Opening> { new Opening(-1.5f, 1.5f, 1.35f, 3.25f) }, wall, trim);
        BuildWall(parent, "Right Wall", true, HalfWidth, HalfDepth,
            new List<Opening> { new Opening(-1.5f, 1.5f, 1.35f, 3.25f) }, wall, trim);

        // Back has a window. The front has both a window and the door opening.
        BuildWall(parent, "Back Wall", false, HalfDepth, HalfWidth,
            new List<Opening> { new Opening(2.3f, 4.1f, 1.35f, 3.25f) }, wall, trim);
        BuildWall(parent, "Front Wall", false, -HalfDepth, HalfWidth,
            new List<Opening> { new Opening(-0.8f, 0.8f, 0f, 2.65f), new Opening(2.7f, 4.5f, 1.35f, 3.25f) }, wall, trim);

        AddWindowBars(parent, true, -HalfWidth, -1.5f, 1.5f, bars);
        AddWindowBars(parent, true, HalfWidth, -1.5f, 1.5f, bars);
        AddWindowBars(parent, false, HalfDepth, 2.3f, 4.1f, bars);
        AddWindowBars(parent, false, -HalfDepth, 2.7f, 4.5f, bars);

    }

    private static void BuildWall(Transform parent, string name, bool alongZ, float fixedPosition, float halfLength,
        List<Opening> openings, Material wall, Material trim)
    {
        openings.Sort((a, b) => a.start.CompareTo(b.start));
        float cursor = -halfLength;
        for (int i = 0; i < openings.Count; i++)
        {
            Opening opening = openings[i];
            AddWallBlock(parent, name, alongZ, fixedPosition, cursor, opening.start, 0f, WallHeight, wall);
            AddWallBlock(parent, name + " Sill", alongZ, fixedPosition, opening.start, opening.end, 0f, opening.bottom, wall);
            AddWallBlock(parent, name + " Header", alongZ, fixedPosition, opening.start, opening.end, opening.top, WallHeight, wall);
            cursor = opening.end;
        }
        AddWallBlock(parent, name, alongZ, fixedPosition, cursor, halfLength, 0f, WallHeight, wall);

        // Dark red trim runs along the lower and upper inside edges.
        AddTrim(parent, name + " Lower Trim", alongZ, fixedPosition, -halfLength, halfLength, 0.18f, 0.16f, trim);
        AddTrim(parent, name + " Upper Trim", alongZ, fixedPosition, -halfLength, halfLength, WallHeight - 0.12f, 0.18f, trim);
    }

    private static void AddWallBlock(Transform parent, string name, bool alongZ, float fixedPosition,
        float start, float end, float bottom, float top, Material material)
    {
        if (end <= start || top <= bottom)
            return;
        Vector3 center = alongZ
            ? new Vector3(fixedPosition, (bottom + top) * 0.5f, (start + end) * 0.5f)
            : new Vector3((start + end) * 0.5f, (bottom + top) * 0.5f, fixedPosition);
        Vector3 size = alongZ
            ? new Vector3(WallThickness, top - bottom, end - start)
            : new Vector3(end - start, top - bottom, WallThickness);
        MakeCube(parent, name, center, size, material);
    }

    private static void AddTrim(Transform parent, string name, bool alongZ, float fixedPosition,
        float start, float end, float centerY, float height, Material material)
    {
        Vector3 center = alongZ
            ? new Vector3(fixedPosition, centerY, (start + end) * 0.5f)
            : new Vector3((start + end) * 0.5f, centerY, fixedPosition);
        Vector3 size = alongZ
            ? new Vector3(WallThickness + 0.025f, height, end - start)
            : new Vector3(end - start, height, WallThickness + 0.025f);
        MakeCube(parent, name, center, size, material);
    }

    private static void AddWindowBars(Transform parent, bool alongZ, float fixedPosition, float start, float end, Material material)
    {
        float surface = fixedPosition + (fixedPosition > 0f ? -WallThickness * 0.6f : WallThickness * 0.6f);
        for (float t = 0.25f; t < 1f; t += 0.25f)
        {
            float p = Mathf.Lerp(start, end, t);
            Vector3 center = alongZ ? new Vector3(surface, 2.3f, p) : new Vector3(p, 2.3f, surface);
            Vector3 size = alongZ ? new Vector3(0.08f, 1.9f, 0.08f) : new Vector3(0.08f, 1.9f, 0.08f);
            MakeCube(parent, "Window Bar", center, size, material);
        }
        Vector3 crossCenter = alongZ
            ? new Vector3(surface, 2.3f, (start + end) * 0.5f)
            : new Vector3((start + end) * 0.5f, 2.3f, surface);
        Vector3 crossSize = alongZ ? new Vector3(0.09f, 0.08f, end - start) : new Vector3(end - start, 0.08f, 0.09f);
        MakeCube(parent, "Window Crossbar", crossCenter, crossSize, material);
    }

    private static void BuildCeiling(Transform parent, Material ceiling, Material trim)
    {
        MakeCube(parent, "Ceiling", new Vector3(0f, WallHeight + 0.15f, 0f), new Vector3(HalfWidth * 2f, 0.3f, HalfDepth * 2f), ceiling);
        MakeCube(parent, "Ceiling Trim Front", new Vector3(0f, WallHeight - 0.1f, -HalfDepth + 0.1f), new Vector3(HalfWidth * 2f, 0.2f, 0.2f), trim);
        MakeCube(parent, "Ceiling Trim Back", new Vector3(0f, WallHeight - 0.1f, HalfDepth - 0.1f), new Vector3(HalfWidth * 2f, 0.2f, 0.2f), trim);
    }

    private static void BuildDoor(Transform parent, Material wood, Material trim)
    {
        GameObject pivot = new GameObject("Wooden Door Hinge");
        Undo.RegisterCreatedObjectUndo(pivot, "Create Door Hinge");
        pivot.transform.SetParent(parent, false);
        pivot.transform.localPosition = new Vector3(-0.78f, 0f, -HalfDepth + 0.04f);
        DoorInteractable door = Undo.AddComponent<DoorInteractable>(pivot);

        GameObject leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(leaf, "Create Wooden Door");
        leaf.name = "Wooden Door";
        leaf.transform.SetParent(pivot.transform, false);
        leaf.transform.localPosition = new Vector3(0.78f, 1.3f, 0f);
        leaf.transform.localScale = new Vector3(1.56f, 2.6f, 0.16f);
        leaf.GetComponent<Renderer>().sharedMaterial = wood;

        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(panel, "Add Door Panel");
        panel.name = "Door Wood Panel";
        panel.transform.SetParent(pivot.transform, false);
        panel.transform.localPosition = new Vector3(0.78f, 1.32f, -0.09f);
        panel.transform.localScale = new Vector3(1.28f, 2.25f, 0.035f);
        panel.GetComponent<Renderer>().sharedMaterial = trim;
        Collider panelCollider = panel.GetComponent<Collider>();
        if (panelCollider != null) UnityEngine.Object.DestroyImmediate(panelCollider);

        MakeCube(pivot.transform, "Door Inner Trim", new Vector3(0.78f, 1.3f, -0.12f), new Vector3(1.45f, 0.08f, 0.04f), trim);
        MakeCube(parent, "Door Frame Left", new Vector3(-0.9f, 1.35f, -HalfDepth + 0.13f), new Vector3(0.2f, 2.7f, 0.24f), trim);
        MakeCube(parent, "Door Frame Right", new Vector3(0.9f, 1.35f, -HalfDepth + 0.13f), new Vector3(0.2f, 2.7f, 0.24f), trim);
        MakeCube(parent, "Door Frame Top", new Vector3(0f, 2.72f, -HalfDepth + 0.13f), new Vector3(2f, 0.22f, 0.24f), trim);
        MakeSphere(pivot.transform, "Door Knob", new Vector3(1.38f, 1.25f, -0.13f), new Vector3(0.1f, 0.1f, 0.1f), trim);
    }

    private static void BuildBed(Transform parent, Material wood, Material trim, Material fabric, Material metal)
    {
        Vector3 center = new Vector3(-4.45f, 0f, 3.25f);
        MakeCube(parent, "Bed Frame", center + new Vector3(0f, 0.28f, 0f), new Vector3(2.25f, 0.32f, 3.1f), wood);
        MakeCube(parent, "Bed Mattress", center + new Vector3(0f, 0.52f, 0f), new Vector3(2.12f, 0.22f, 2.96f), fabric);
        MakeCube(parent, "Worn Blanket", center + new Vector3(0f, 0.66f, -0.48f), new Vector3(2.14f, 0.08f, 1.78f), fabric);
        MakeCube(parent, "Bed Headboard", center + new Vector3(0f, 0.86f, 1.58f), new Vector3(2.3f, 1.12f, 0.16f), trim);
        MakeCube(parent, "Bed Pillow", center + new Vector3(0f, 0.68f, 1.18f), new Vector3(1.2f, 0.2f, 0.55f), fabric);
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                MakeCube(parent, "Bed Leg", center + new Vector3(x * 0.98f, 0.13f, z * 1.34f), new Vector3(0.18f, 0.28f, 0.18f), wood);
                MakeCube(parent, "Bed Foot Cap", center + new Vector3(x * 0.98f, 0.07f, z * 1.34f), new Vector3(0.19f, 0.06f, 0.19f), metal);
            }
        }
    }

    private static void BuildTelevision(Transform parent, Material wood, Material trim, Material metal, Material screen)
    {
        Vector3 stand = new Vector3(4.45f, 0f, -3.55f);
        GameObject tvAssembly = new GameObject("Angled TV and Stand");
        Undo.RegisterCreatedObjectUndo(tvAssembly, "Create Angled TV and Stand");
        tvAssembly.transform.SetParent(parent, false);
        tvAssembly.transform.localPosition = stand;
        tvAssembly.transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
        MakeCube(tvAssembly.transform, "TV Stand Cabinet", new Vector3(0f, 0.48f, 0f), new Vector3(1.45f, 0.85f, 0.72f), wood);
        MakeCube(tvAssembly.transform, "TV Stand Top", new Vector3(0f, 0.94f, 0f), new Vector3(1.58f, 0.12f, 0.8f), trim);
        MakeCube(tvAssembly.transform, "TV Stand Door", new Vector3(0f, 0.48f, -0.37f), new Vector3(1.18f, 0.52f, 0.04f), trim);
        MakeSphere(tvAssembly.transform, "TV Cabinet Knob", new Vector3(0f, 0.48f, -0.41f), new Vector3(0.07f, 0.07f, 0.04f), metal);

        // Thin screen faces diagonally toward the bed; it has no emission and stays off.
        MakeCube(tvAssembly.transform, "Old Television", new Vector3(-0.87f, 1.62f, 0f), new Vector3(0.18f, 1.18f, 1.58f), trim);
        MakeCube(tvAssembly.transform, "TV Screen", new Vector3(-0.975f, 1.62f, 0f), new Vector3(0.025f, 0.93f, 1.32f), screen);
        MakeCube(tvAssembly.transform, "TV Base", new Vector3(-0.87f, 1.05f, 0f), new Vector3(0.42f, 0.12f, 0.56f), metal);
    }

    private static void BuildDesk(Transform parent, Material wood, Material trim, Material fabric, Material metal, Material paper)
    {
        Vector3 desk = new Vector3(-4.45f, 0f, -3.55f);
        MakeCube(parent, "Worn Desk Top", desk + new Vector3(0f, 0.92f, 0f), new Vector3(2.25f, 0.14f, 1.12f), wood);
        MakeCube(parent, "Desk Apron", desk + new Vector3(0f, 0.78f, 0f), new Vector3(1.92f, 0.2f, 0.9f), trim);
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
                MakeCube(parent, "Desk Leg", desk + new Vector3(x * 0.98f, 0.4f, z * 0.43f), new Vector3(0.13f, 0.8f, 0.13f), wood);
        }

        // Old key: a flat bow, narrow shaft and two teeth.
        Vector3 key = desk + new Vector3(-0.62f, 1.02f, -0.1f);
        MakeCube(parent, "Old Key Bow", key, new Vector3(0.2f, 0.035f, 0.2f), metal);
        MakeCube(parent, "Old Key Shaft", key + new Vector3(0.24f, 0f, 0f), new Vector3(0.34f, 0.035f, 0.055f), metal);
        MakeCube(parent, "Old Key Tooth A", key + new Vector3(0.35f, 0f, 0.055f), new Vector3(0.06f, 0.035f, 0.1f), metal);
        MakeCube(parent, "Old Key Tooth B", key + new Vector3(0.47f, 0f, 0.055f), new Vector3(0.06f, 0.035f, 0.1f), metal);

        GameObject flashlight = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Undo.RegisterCreatedObjectUndo(flashlight, "Create Flashlight");
        flashlight.name = "Old Flashlight";
        flashlight.transform.SetParent(parent, false);
        flashlight.transform.localPosition = desk + new Vector3(0.18f, 1.04f, -0.2f);
        flashlight.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        flashlight.transform.localScale = new Vector3(0.095f, 0.19f, 0.095f);
        flashlight.GetComponent<Renderer>().sharedMaterial = metal;

        MakeCylinder(parent, "Candle", desk + new Vector3(0.78f, 1.16f, 0.25f), new Vector3(0.1f, 0.17f, 0.1f), fabric);
        MakeCube(parent, "Candle Wick", desk + new Vector3(0.78f, 1.35f, 0.25f), new Vector3(0.025f, 0.07f, 0.025f), trim);
        MakeCube(parent, "Paper One", desk + new Vector3(-0.12f, 1.005f, 0.28f), new Vector3(0.52f, 0.018f, 0.38f), paper);
        GameObject paperTwo = MakeCube(parent, "Paper Two", desk + new Vector3(0.02f, 1.03f, 0.23f), new Vector3(0.48f, 0.018f, 0.34f), paper);
        paperTwo.transform.localRotation = Quaternion.Euler(0f, 0f, 3f);
        MakeCube(parent, "Paper Fold", desk + new Vector3(-0.13f, 1.05f, 0.38f), new Vector3(0.15f, 0.012f, 0.035f), trim);
    }

    private static GameObject MakeCylinder(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Undo.RegisterCreatedObjectUndo(cylinder, "Create " + name);
        cylinder.name = name;
        cylinder.transform.SetParent(parent, false);
        cylinder.transform.localPosition = localPosition;
        cylinder.transform.localScale = localScale;
        cylinder.GetComponent<Renderer>().sharedMaterial = material;
        return cylinder;
    }

    private static void BuildLights(Transform parent)
    {
        CreateRoomLight(parent, "Flickering Amber Light", new Vector3(0f, 3.55f, 0f), 1.2f, 7f, true);
    }

    private static void CreateRoomLight(Transform parent, string name, Vector3 position, float intensity, float range, bool castShadows)
    {
        GameObject lightObject = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(lightObject, "Create Flickering Room Light");
        lightObject.transform.SetParent(parent, false);
        lightObject.transform.localPosition = position;
        Light roomLight = lightObject.AddComponent<Light>();
        roomLight.type = LightType.Point;
        roomLight.color = name.Contains("Red") ? new Color(1f, 0.22f, 0.08f) : new Color(1f, 0.62f, 0.22f);
        roomLight.intensity = intensity;
        roomLight.range = range;
        roomLight.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
        FlickeringLight flicker = lightObject.AddComponent<FlickeringLight>();
        SerializedObject serializedFlicker = new SerializedObject(flicker);
        serializedFlicker.FindProperty("baseIntensity").floatValue = intensity;
        serializedFlicker.FindProperty("flickerAmount").floatValue = 0.35f;
        serializedFlicker.ApplyModifiedProperties();
    }

    private static GameObject MakeCube(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(cube, "Create " + name);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPosition;
        cube.transform.localRotation = Quaternion.identity;
        cube.transform.localScale = localScale;
        cube.GetComponent<Renderer>().sharedMaterial = material;
        return cube;
    }

    private static GameObject MakeSphere(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Undo.RegisterCreatedObjectUndo(sphere, "Create " + name);
        sphere.name = name;
        sphere.transform.SetParent(parent, false);
        sphere.transform.localPosition = localPosition;
        sphere.transform.localScale = localScale;
        sphere.GetComponent<Renderer>().sharedMaterial = material;
        Collider collider = sphere.GetComponent<Collider>();
        if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
        return sphere;
    }

    private static Material GetMaterial(string name, Color color, float metallic = 0f, Texture2D texture = null)
    {
        string path = MaterialsPath + "/" + name.Replace(" ", "") + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null)
            {
                Debug.LogError("Could not find a supported material shader for the room.");
                return null;
            }
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.name = name;
        material.color = color;
        if (texture != null && material.HasProperty("_BaseMap"))
            material.SetTexture("_BaseMap", texture);
        else if (texture != null && material.HasProperty("_MainTex"))
            material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_Metallic"))
            material.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D GetTextureAsset(string name, TextureKind kind)
    {
        const int size = 256;
        string path = TexturesPath + "/" + name + ".png";
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Color[] pixels = new Color[size * size];
        System.Random random = new System.Random(1739 + (int)kind * 701);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float grain = (float)random.NextDouble() * 0.10f - 0.05f;
                Color c;
                if (kind == TextureKind.Wall)
                {
                    float broad = Mathf.PerlinNoise(x * 0.018f, y * 0.018f);
                    c = new Color(0.74f + grain + broad * 0.08f, 0.65f + grain + broad * 0.07f, 0.42f + grain * 0.65f);

                    // Three broad, ragged areas of missing paint reveal grey plaster.
                    float plaster = 0f;
                    int[] patchX = { 46, 143, 211 };
                    int[] patchY = { 73, 181, 105 };
                    for (int i = 0; i < patchX.Length; i++)
                    {
                        float dx = x - patchX[i];
                        float dy = y - patchY[i];
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        float edgeNoise = (Mathf.PerlinNoise((x + i * 53) * 0.055f, (y - i * 31) * 0.055f) - 0.5f) * 18f;
                        float radius = i == 1 ? 48f : 37f;
                        plaster = Mathf.Max(plaster, Mathf.Clamp01((radius + edgeNoise - distance) / 5f + 0.5f));
                    }
                    c = Color.Lerp(c, new Color(0.39f, 0.40f, 0.39f), plaster);

                    // Soft dirt gathers along the floor and ceiling edges.
                    float edgeGrime = Mathf.Max(Mathf.Exp(-y / 25f), Mathf.Exp(-(255f - y) / 24f));
                    c = Color.Lerp(c, new Color(0.25f, 0.23f, 0.19f), edgeGrime * 0.30f);
                    float mottling = Mathf.PerlinNoise(x * 0.07f, y * 0.07f);
                    c *= 1f - Mathf.Clamp01((mottling - 0.55f) * 0.38f);

                    // A few fine cracks, kept sparse and short.
                    for (int i = 0; i < 3; i++)
                    {
                        float cx = 58f + i * 79f;
                        float cy = 35f + i * 61f;
                        float crack = Mathf.Abs(x - cx - Mathf.Sin((y + i * 19) * 0.08f) * 2.2f);
                        if (y > cy && y < cy + 34f && crack < 0.65f)
                            c = Color.Lerp(c, new Color(0.28f, 0.27f, 0.25f), 0.68f);
                    }

                    // Two large irregular blood splashes with a few tapered drips.
                    Vector2[] bloodCenters = { new Vector2(86f, 151f), new Vector2(194f, 61f) };
                    for (int i = 0; i < bloodCenters.Length; i++)
                    {
                        float dx = x - bloodCenters[i].x;
                        float dy = y - bloodCenters[i].y;
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        float jagged = (Mathf.PerlinNoise((x + i * 37) * 0.09f, (y - i * 23) * 0.09f) - 0.5f) * 20f;
                        if (distance < 25f + jagged)
                            c = Color.Lerp(c, new Color(0.29f, 0.025f, 0.025f), 0.92f);
                        for (int drip = 0; drip < 3; drip++)
                        {
                            float dripX = bloodCenters[i].x - 13f + drip * 13f;
                            float length = 23f + drip * 8f;
                            float wobble = Mathf.Sin(y * 0.12f + drip) * 1.4f;
                            if (y < bloodCenters[i].y && y > bloodCenters[i].y - length && Mathf.Abs(x - dripX - wobble) < 1.5f - (bloodCenters[i].y - y) / (length * 2f))
                                c = Color.Lerp(c, new Color(0.27f, 0.018f, 0.02f), 0.92f);
                        }
                    }
                }
                else if (kind == TextureKind.Wood)
                {
                    float grainLine = Mathf.PerlinNoise(x * 0.035f, y * 0.006f);
                    c = new Color(0.30f + grainLine * 0.32f + grain, 0.17f + grainLine * 0.18f + grain, 0.09f + grainLine * 0.09f + grain * 0.5f);
                }
                else if (kind == TextureKind.Metal)
                {
                    float scratch = Mathf.PerlinNoise(x * 0.11f, y * 0.012f);
                    c = new Color(0.27f + scratch * 0.20f + grain, 0.28f + scratch * 0.20f + grain, 0.25f + scratch * 0.18f + grain);
                }
                else
                {
                    float weave = ((x % 4 == 0 || y % 4 == 0) ? -0.035f : 0f);
                    c = new Color(0.42f + grain + weave, 0.38f + grain + weave, 0.29f + grain * 0.8f + weave);
                }
                pixels[y * size + x] = c;
            }
        }

        Texture2D generated = new Texture2D(size, size, TextureFormat.RGB24, true);
        generated.name = name;
        generated.SetPixels(pixels);
        generated.Apply(true, false);
        byte[] png = generated.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(generated);
        System.IO.File.WriteAllBytes(path, png);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture != null)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }
        }
        return texture;
    }

    private static float BlobField(float x, float y, int count, float radius)
    {
        float field = 0f;
        for (int i = 0; i < count; i++)
        {
            float cx = (i * 73 + 29) % 256;
            float cy = (i * 109 + 47) % 256;
            float dx = Mathf.Min(Mathf.Abs(x - cx), 256f - Mathf.Abs(x - cx));
            float dy = Mathf.Min(Mathf.Abs(y - cy), 256f - Mathf.Abs(y - cy));
            float wobble = Mathf.PerlinNoise((x + i * 17) * 0.035f, (y - i * 23) * 0.035f) * 0.035f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            field = Mathf.Max(field, Mathf.Clamp01((radius + wobble - d / 256f) * 8f + 0.5f));
        }
        return field;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        string parent = path.Substring(0, path.LastIndexOf('/'));
        string folder = path.Substring(path.LastIndexOf('/') + 1);
        if (!AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folder);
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
