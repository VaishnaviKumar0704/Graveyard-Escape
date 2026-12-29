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

    private enum TextureKind { Wall, Wood, Metal, Fabric, Plaster, WallBloodOne, WallBloodTwo, WallBloodThree }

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
        Texture2D plasterTexture = GetTextureAsset("WeatheredPlaster", TextureKind.Plaster);
        Texture2D bloodTextureOne = GetTextureAsset("WallBloodOne", TextureKind.WallBloodOne);
        Texture2D bloodTextureTwo = GetTextureAsset("WallBloodTwo", TextureKind.WallBloodTwo);
        Texture2D bloodTextureThree = GetTextureAsset("WallBloodThree", TextureKind.WallBloodThree);
        Material yellow = GetMaterial("Wall Yellow", new Color(0.88f, 0.77f, 0.45f), 0f, wallTexture);
        Material[] floorPlanks =
        {
            GetMaterial("Door Tone Floor A", new Color(0.68f, 0.43f, 0.23f), 0f, woodTexture),
            GetMaterial("Door Tone Floor B", new Color(0.62f, 0.37f, 0.19f), 0f, woodTexture),
            GetMaterial("Door Tone Floor C", new Color(0.72f, 0.46f, 0.25f), 0f, woodTexture),
            GetMaterial("Door Tone Floor D", new Color(0.65f, 0.40f, 0.21f), 0f, woodTexture)
        };
        Material wood = GetMaterial("Old Wood", new Color(0.68f, 0.43f, 0.23f), 0f, woodTexture);
        Material woodTrim = GetMaterial("Wood Trim", new Color(0.34f, 0.18f, 0.09f), 0f, woodTexture);
        Material fabric = GetMaterial("Worn Fabric", new Color(0.55f, 0.50f, 0.39f), 0f, fabricTexture);
        Material metal = GetMaterial("Old Metal", new Color(0.52f, 0.53f, 0.49f), 0.55f, metalTexture);
        Material bars = GetMaterial("Window Bars", new Color(0.24f, 0.25f, 0.24f), 0.65f, metalTexture);
        Material ceilingMat = GetMaterial("Ceiling", new Color(0.43f, 0.39f, 0.30f));
        Material darkScreen = GetMaterial("TV Screen Off", new Color(0.018f, 0.02f, 0.022f));
        Material paper = GetMaterial("Old Paper", new Color(0.70f, 0.65f, 0.50f), 0f, fabricTexture);
        Material plaster = GetMaterial("Exposed Grey Plaster", Color.white, 0f, plasterTexture);
        Material web = GetMaterial("Spider Web", new Color(0.72f, 0.69f, 0.60f));
        Material[] bloodWallMaterials =
        {
            GetMaterial("Wall With Blood One", Color.white, 0f, bloodTextureOne),
            GetMaterial("Wall With Blood Two", Color.white, 0f, bloodTextureTwo),
            GetMaterial("Wall With Blood Three", Color.white, 0f, bloodTextureThree)
        };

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
        BuildFloor(room.transform, floorPlanks);
        BuildWalls(room.transform, yellow, woodTrim, bars, bloodWallMaterials);
        BuildWallDetails(room.transform, plaster, web);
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

    private static void BuildFloor(Transform parent, Material[] materials)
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
        floor.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        floor.transform.localRotation = Quaternion.identity;
        floor.transform.localScale = new Vector3(1.2f, 1f, 1f);
        floor.GetComponent<Renderer>().sharedMaterial = materials[0];
        floor.GetComponent<Renderer>().enabled = false;

        // Short narrow boards are staggered row by row like a domestic wood floor.
        const float plankWidth = 0.12f;
        const float widthGap = 0.007f;
        const float lengthGap = 0.018f;
        const int rowCount = 94;
        float totalWidth = rowCount * plankWidth + (rowCount - 1) * widthGap;
        System.Random random = new System.Random(8612);
        for (int row = 0; row < rowCount; row++)
        {
            float x = -totalWidth * 0.5f + plankWidth * 0.5f + row * (plankWidth + widthGap);
            float z = -HalfDepth;
            if ((row % 2) == 1)
            {
                float starter = RandomPlankLength(random);
                AddFloorPlank(parent, materials, row, 0, x, z, starter, random);
                z += starter + lengthGap;
            }
            int section = 1;
            while (z < HalfDepth)
            {
                float length = Mathf.Min(RandomPlankLength(random), HalfDepth - z);
                AddFloorPlank(parent, materials, row, section++, x, z, length, random);
                z += length + lengthGap;
            }
        }
    }

    private static float RandomPlankLength(System.Random random)
    {
        return Mathf.Lerp(0.60f, 0.90f, (float)random.NextDouble());
    }

    private static void AddFloorPlank(Transform parent, Material[] materials, int row, int section, float x,
        float startZ, float length, System.Random random)
    {
        float shade = (float)random.NextDouble();
        int materialIndex = Mathf.Clamp(Mathf.FloorToInt(shade * materials.Length), 0, materials.Length - 1);
        GameObject plank = MakeCube(parent, "Worn Floor Plank", new Vector3(x, 0.035f, startZ + length * 0.5f),
            new Vector3(0.12f, 0.055f, length), materials[materialIndex]);
        Collider plankCollider = plank.GetComponent<Collider>();
        if (plankCollider != null) UnityEngine.Object.DestroyImmediate(plankCollider);
    }

    private static void BuildWalls(Transform parent, Material wall, Material trim, Material bars, Material[] bloodWallMaterials)
    {
        // Left and right walls, each with an open window.
        BuildWall(parent, "Left Wall", true, -HalfWidth, HalfDepth,
            new List<Opening> { new Opening(-1.5f, 1.5f, 1.35f, 3.25f) }, wall, trim,
            new Material[] { bloodWallMaterials[0], bloodWallMaterials[1] });
        BuildWall(parent, "Right Wall", true, HalfWidth, HalfDepth,
            new List<Opening> { new Opening(-1.5f, 1.5f, 1.35f, 3.25f) }, wall, trim);

        // Back has a window. The front has both a window and the door opening.
        BuildWall(parent, "Back Wall", false, HalfDepth, HalfWidth,
            new List<Opening> { new Opening(2.3f, 4.1f, 1.35f, 3.25f) }, wall, trim,
            new Material[] { bloodWallMaterials[2], null });
        BuildWall(parent, "Front Wall", false, -HalfDepth, HalfWidth,
            new List<Opening> { new Opening(-0.8f, 0.8f, 0f, 2.65f), new Opening(2.7f, 4.5f, 1.35f, 3.25f) }, wall, trim);

        AddWindowBars(parent, true, -HalfWidth, -1.5f, 1.5f, bars);
        AddWindowBars(parent, true, HalfWidth, -1.5f, 1.5f, bars);
        AddWindowBars(parent, false, HalfDepth, 2.3f, 4.1f, bars);
        AddWindowBars(parent, false, -HalfDepth, 2.7f, 4.5f, bars);

    }

    private static void BuildWallDetails(Transform parent, Material plaster, Material web)
    {
        // Only these two wall corners have exposed plaster.
        AddJaggedWallPatch(parent, "Peeling Paint Back Left", false, HalfDepth - WallThickness * 0.5f,
            -5.25f, 2.35f, 1.15f, 1.45f, plaster, 12, 0.72f);
        AddJaggedWallPatch(parent, "Peeling Paint Front Right", false, -HalfDepth + WallThickness * 0.5f,
            5.25f, 2.35f, 1.1f, 1.4f, plaster, 12, 1.31f);

        // Fine web across the front-left corner just below the ceiling.
        AddWebPlane(parent, web, true, -HalfWidth + 0.12f, -3.75f, 3.55f);
        AddWebPlane(parent, web, false, -HalfDepth + 0.12f, -5.0f, 3.55f);
    }

    private static void AddJaggedWallPatch(Transform parent, string name, bool alongZ, float wallPosition,
        float centerAlong, float centerY, float halfWidth, float halfHeight, Material material, int points, float seed)
    {
        GameObject patch = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(patch, "Create " + name);
        patch.transform.SetParent(parent, false);
        var vertices = new Vector3[points + 1];
        var uv = new Vector2[points + 1];
        vertices[0] = alongZ ? new Vector3(wallPosition, centerY, centerAlong) : new Vector3(centerAlong, centerY, wallPosition);
        uv[0] = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < points; i++)
        {
            float angle = (Mathf.PI * 2f * i) / points;
            float radius = 0.72f + 0.24f * Mathf.PerlinNoise(seed, i * 0.71f);
            float horizontal = Mathf.Cos(angle) * halfWidth * radius;
            float vertical = Mathf.Sin(angle) * halfHeight * radius;
            vertices[i + 1] = alongZ
                ? new Vector3(wallPosition, centerY + vertical, centerAlong + horizontal)
                : new Vector3(centerAlong + horizontal, centerY + vertical, wallPosition);
            uv[i + 1] = new Vector2(0.5f + Mathf.Cos(angle) * 0.5f, 0.5f + Mathf.Sin(angle) * 0.5f);
        }
        var triangles = new int[points * 3];
        for (int i = 0; i < points; i++)
        {
            triangles[i * 3] = 0;
            bool reverse = alongZ ? wallPosition < 0f : wallPosition > 0f;
            triangles[i * 3 + 1] = reverse ? (i + 1) % points + 1 : i + 1;
            triangles[i * 3 + 2] = reverse ? i + 1 : (i + 1) % points + 1;
        }
        var mesh = new Mesh { name = name + " Mesh", vertices = vertices, uv = uv, triangles = triangles };
        mesh.RecalculateNormals();
        patch.AddComponent<MeshFilter>().sharedMesh = mesh;
        patch.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static void AddWebPlane(Transform parent, Material material, bool alongZ, float wallPosition, float centerAlong, float y)
    {
        Vector3 anchor = alongZ ? new Vector3(wallPosition, y, centerAlong) : new Vector3(centerAlong, y, wallPosition);
        float span = 1.35f;
        float drop = 0.85f;
        Vector3[] ends = new Vector3[4];
        for (int i = 0; i < 4; i++)
        {
            float t = i / 3f;
            ends[i] = alongZ
                ? new Vector3(wallPosition, y - t * drop, centerAlong + Mathf.Lerp(-span, span, t))
                : new Vector3(centerAlong + Mathf.Lerp(-span, span, t), y - t * drop, wallPosition);
            AddThinLine(parent, "Spider Web Radial", anchor, ends[i], 0.012f, material);
        }
        for (int ring = 1; ring <= 3; ring++)
        {
            float t = ring / 4f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 a = Vector3.Lerp(anchor, ends[i], t);
                Vector3 b = Vector3.Lerp(anchor, ends[i + 1], t);
                AddThinLine(parent, "Spider Web Strand", a, b, 0.009f, material);
            }
        }
    }

    private static void AddThinLine(Transform parent, string name, Vector3 start, Vector3 end, float thickness, Material material)
    {
        Vector3 delta = end - start;
        GameObject line = MakeCube(parent, name, (start + end) * 0.5f, new Vector3(thickness, delta.magnitude, thickness), material);
        line.transform.rotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
    }

    private static void BuildWall(Transform parent, string name, bool alongZ, float fixedPosition, float halfLength,
        List<Opening> openings, Material wall, Material trim, Material[] bloodSegments = null)
    {
        openings.Sort((a, b) => a.start.CompareTo(b.start));
        float cursor = -halfLength;
        int segmentIndex = 0;
        for (int i = 0; i < openings.Count; i++)
        {
            Opening opening = openings[i];
            Material segmentMaterial = bloodSegments != null && segmentIndex < bloodSegments.Length && bloodSegments[segmentIndex] != null
                ? bloodSegments[segmentIndex] : wall;
            AddWallBlock(parent, name, alongZ, fixedPosition, cursor, opening.start, 0f, WallHeight, segmentMaterial);
            segmentIndex++;
            AddWallBlock(parent, name + " Sill", alongZ, fixedPosition, opening.start, opening.end, 0f, opening.bottom, wall);
            AddWallBlock(parent, name + " Header", alongZ, fixedPosition, opening.start, opening.end, opening.top, WallHeight, wall);
            cursor = opening.end;
        }
        Material finalMaterial = bloodSegments != null && segmentIndex < bloodSegments.Length && bloodSegments[segmentIndex] != null
            ? bloodSegments[segmentIndex] : wall;
        AddWallBlock(parent, name, alongZ, fixedPosition, cursor, halfLength, 0f, WallHeight, finalMaterial);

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
        Vector3 bedCenter = new Vector3(-4.45f, 0f, 3.25f);
        Vector3 bedDirection = bedCenter - stand;
        // The model's screen surface is on its local -X side, so aim that normal at the bed.
        float screenYaw = Mathf.Atan2(bedDirection.z, -bedDirection.x) * Mathf.Rad2Deg;
        tvAssembly.transform.localRotation = Quaternion.Euler(0f, screenYaw, 0f);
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
                bool wallTextureKind = kind == TextureKind.Wall || kind == TextureKind.Plaster ||
                    kind == TextureKind.WallBloodOne || kind == TextureKind.WallBloodTwo || kind == TextureKind.WallBloodThree;
                if (wallTextureKind)
                {
                    if (kind == TextureKind.Plaster)
                    {
                        float cloud = Mathf.PerlinNoise(x * 0.025f, y * 0.025f);
                        float fineCloud = Mathf.PerlinNoise(x * 0.085f + 7.1f, y * 0.085f - 2.8f);
                        float water = Mathf.PerlinNoise(x * 0.018f + 13.4f, y * 0.06f + 5.2f);
                        float value = 0.37f + cloud * 0.18f + fineCloud * 0.075f + grain * 0.45f;
                        c = new Color(value * 0.83f, value * 0.96f, value * 1.10f);
                        if (water > 0.63f && y < 190f)
                            c = Color.Lerp(c, new Color(0.26f, 0.31f, 0.35f), (water - 0.63f) * 0.40f);
                        for (int pit = 0; pit < 22; pit++)
                        {
                            float px = (pit * 83 + 17) % size;
                            float py = (pit * 47 + 29) % size;
                            float radius = 1.2f + (pit % 3) * 0.7f;
                            float dx = Mathf.Abs(x - px);
                            float dy = Mathf.Abs(y - py);
                            if (dx * dx + dy * dy < radius * radius)
                                c = Color.Lerp(c, (pit % 2 == 0) ? new Color(0.20f, 0.25f, 0.29f) : new Color(0.66f, 0.70f, 0.71f), 0.48f);
                        }
                    }
                    else
                    {
                        float broad = Mathf.PerlinNoise(x * 0.018f, y * 0.018f);
                        c = new Color(0.74f + grain + broad * 0.08f, 0.65f + grain + broad * 0.07f, 0.42f + grain * 0.65f);
                        float grime = Mathf.Max(Mathf.Exp(-y / 37f), Mathf.Exp(-(255f - y) / 40f));
                        c = Color.Lerp(c, new Color(0.43f, 0.39f, 0.30f), grime * 0.22f);
                        float mottling = Mathf.PerlinNoise(x * 0.025f, y * 0.025f);
                        c *= 1f - Mathf.Clamp01((mottling - 0.60f) * 0.20f);
                        for (int i = 0; i < 4; i++)
                        {
                            float cx = 42f + i * 57f;
                            float cy = 38f + i * 43f;
                            float crack = Mathf.Abs(x - cx - Mathf.Sin((y + i * 13) * 0.07f) * 1.5f);
                            if (y > cy && y < cy + 25f && crack < 0.55f)
                                c = Color.Lerp(c, new Color(0.30f, 0.28f, 0.24f), 0.62f);
                        }

                        if (kind == TextureKind.WallBloodOne || kind == TextureKind.WallBloodTwo || kind == TextureKind.WallBloodThree)
                        {
                            int variant = (int)kind - (int)TextureKind.WallBloodOne;
                            float centerX = variant == 0 ? 82f : (variant == 1 ? 177f : 126f);
                            float centerY = variant == 0 ? 191f : (variant == 1 ? 163f : 211f);
                            float dx = x - centerX;
                            float dy = y - centerY;
                            float edge = (Mathf.PerlinNoise((x + variant * 31) * 0.075f, (y - variant * 19) * 0.075f) - 0.5f) * 18f;
                            if (Mathf.Sqrt(dx * dx + dy * dy) < 22f + edge)
                                c = Color.Lerp(c, new Color(0.29f, 0.018f, 0.021f), 0.93f);
                            for (int drip = 0; drip < 4; drip++)
                            {
                                float dripX = centerX - 16f + drip * 11f + Mathf.Sin(y * 0.08f + drip) * 1.6f;
                                float length = 78f - (drip % 2) * 13f;
                                float width = Mathf.Lerp(3.2f, 1.0f, (centerY - y) / length);
                                if (y < centerY && y > centerY - length && Mathf.Abs(x - dripX) < width)
                                    c = Color.Lerp(c, new Color(0.27f, 0.015f, 0.018f), 0.94f);
                            }
                        }
                    }
                }
                else if (kind == TextureKind.Wood)
                {
                    float grainLine = Mathf.PerlinNoise(x * 0.045f, y * 0.008f);
                    float shade = Mathf.PerlinNoise(x * 0.018f, y * 0.025f);
                    c = new Color(0.25f + grainLine * 0.28f + shade * 0.09f + grain,
                        0.13f + grainLine * 0.16f + shade * 0.06f + grain,
                        0.065f + grainLine * 0.09f + shade * 0.04f + grain * 0.5f);
                    float scratchLine = Mathf.Abs(Mathf.Sin(y * 0.31f + Mathf.PerlinNoise(x * 0.03f, y * 0.01f) * 3f));
                    if (scratchLine < 0.025f && Mathf.PerlinNoise(x * 0.07f, y * 0.015f) > 0.55f)
                        c = Color.Lerp(c, new Color(0.52f, 0.38f, 0.24f), 0.38f);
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
