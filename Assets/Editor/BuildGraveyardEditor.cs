using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildGraveyardEditor
{
    private const string RootName = "Generated Graveyard";
    private const string PathTexturePath = "Assets/GeneratedGraveyard/Textures/OldCobblestone.png";
    private const string PathMaterialPath = "Assets/GeneratedGraveyard/Materials/OldCobblestone.mat";
    private const float GroundY = 0.005f;
    private const float PathWidth = 4f;
    private static Bounds roomExclusion;
    private static Vector3 roomOrigin;

    private struct MapPoint
    {
        public float u, v;
        public MapPoint(float u, float v) { this.u = u; this.v = v; }
    }

    private struct PathRectangle
    {
        public float minU, maxU, minV, maxV;
        public PathRectangle(float minU, float maxU, float minV, float maxV)
        { this.minU = minU; this.maxU = maxU; this.minV = minV; this.maxV = maxV; }
    }

    private struct BorderSegment
    {
        public bool horizontal;
        public float fixedCoordinate, start, end;
        public BorderSegment(bool horizontal, float fixedCoordinate, float start, float end)
        { this.horizontal = horizontal; this.fixedCoordinate = fixedCoordinate; this.start = start; this.end = end; }
    }

    private static readonly MapPoint[][] Paths =
    {
        new[] { new MapPoint(0,0), new MapPoint(0,7.4f), new MapPoint(-44.8f,7.4f) },
        new[] { new MapPoint(-44.8f,-6), new MapPoint(-44.8f,27.4f) },
        new[] { new MapPoint(-28.7f,7.4f), new MapPoint(-28.7f,43.4f) },
        new[] { new MapPoint(-48,25.8f), new MapPoint(-1,25.8f) },
        new[] { new MapPoint(-3.9f,25.8f), new MapPoint(-3.9f,37), new MapPoint(-28.7f,37) }
    };

    [MenuItem("Tools/Build Graveyard")]
    private static void BuildGraveyard()
    {
        GameObject room = GameObject.Find("Generated Room");
        if (room == null)
        {
            EditorUtility.DisplayDialog("Build Graveyard", "Build the room first with Tools > Build Room.", "OK");
            return;
        }

        roomOrigin = room.transform.position;
        roomExclusion = GetRoomExclusion(room);

        GameObject previous = FindLoadedObject(RootName);
        if (previous != null)
        {
            GameObject decorations = FindLoadedObject("My Decorations");
            if (decorations != null && decorations.transform.IsChildOf(previous.transform))
            {
                Undo.SetTransformParent(decorations.transform, null, "Preserve My Decorations");
                EditorSceneManager.MarkSceneDirty(decorations.scene);
            }
            PreserveUserFenceObjects(previous.transform);
            Undo.DestroyObjectImmediate(previous);
        }
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Graveyard");
        root.transform.position = roomOrigin;
        Transform yard = root.transform;

        Material earth = Mat("Cold Graveyard Dirt", new Color(0.20f, 0.21f, 0.20f));
        Material grass = Mat("Dead Blue Grey Grass", new Color(0.22f, 0.25f, 0.22f));
        Material path = GetCobblestoneMaterial();
        Material iron = Mat("Cold Rusted Iron", new Color(0.22f, 0.19f, 0.17f), 0.35f);
        Material towerMat = Mat("Clock Tower Stone", new Color(0.31f, 0.33f, 0.34f));
        Material clock = Mat("Clock Face", new Color(0.62f, 0.62f, 0.56f));
        Material dark = Mat("Deep Recess", new Color(0.07f, 0.085f, 0.09f));

        BuildGround(yard, earth, grass);
        BuildPaths(yard, path);
        BuildOuterBoundaryColliders(yard);
        BuildTower(yard, towerMat, clock, dark);
        List<BoxCollider> exitGateColliders = BuildExitGate(yard, iron);
        BuildCombinedPathBorders(yard, iron, exitGateColliders);
        MakeEmpty(yard, "FireSpot", new MapPoint(-3.9f, 15.5f));
        MakeEmpty(yard, "TokenSpot", new MapPoint(-44.8f, -6f));
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.13f, 0.15f, 0.19f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.12f, 0.15f, 0.20f);
        RenderSettings.fogStartDistance = 13f;
        RenderSettings.fogEndDistance = 28f;
        RenderSettings.skybox = null;
        foreach (Camera camera in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.035f, 0.045f, 0.065f);
        }
        GameObject moon = new GameObject("Graveyard Moonlight");
        Undo.RegisterCreatedObjectUndo(moon, "Add Moonlight");
        moon.transform.SetParent(yard, false);
        moon.transform.rotation = Quaternion.Euler(38f, -28f, 0f);
        Light light = moon.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(0.62f, 0.70f, 0.88f);
        light.intensity = 0.24f;
        light.shadows = LightShadows.Hard;
        light.shadowStrength = 0.28f;

        EditorSceneManager.MarkSceneDirty(room.scene);
        EnsureDoorIsDynamic(room);
        Selection.activeGameObject = root;
        Debug.Log("Graveyard built from the door-relative map. Run Tools > Build Graveyard to replace it.");
    }

    // Map v runs outward through the door (-Z in the room); positive u is the player's right (-X).
    private static Vector3 ToWorld(MapPoint p) { return new Vector3(-p.u, GroundY, -5f - p.v); }

    private static Bounds GetRoomExclusion(GameObject room)
    {
        Bounds bounds = new Bounds(room.transform.position, Vector3.zero);
        bool found = false;
        Renderer[] renderers = room.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (!found) { bounds = renderers[i].bounds; found = true; }
            else bounds.Encapsulate(renderers[i].bounds);
        }
        Collider[] colliders = room.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (!found) { bounds = colliders[i].bounds; found = true; }
            else bounds.Encapsulate(colliders[i].bounds);
        }
        if (!found) bounds = new Bounds(room.transform.position, new Vector3(12f, 8f, 10f));
        bounds.Expand(new Vector3(4f, 0f, 4f));
        bounds.min = new Vector3(bounds.min.x, -1000f, bounds.min.z);
        bounds.max = new Vector3(bounds.max.x, 1000f, bounds.max.z);
        return bounds;
    }

    private static void EnsureDoorIsDynamic(GameObject room)
    {
        Transform hinge = room.transform.Find("Wooden Door Hinge");
        if (hinge == null) return;
        Transform[] parts = hinge.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < parts.Length; i++)
        {
            parts[i].gameObject.isStatic = false;
            GameObjectUtility.SetStaticEditorFlags(parts[i].gameObject, (StaticEditorFlags)0);
        }
    }

    private static void BuildGround(Transform parent, Material dirt, Material grass)
    {
        const float cell = 2f;
        int patch = 0;
        for (float v = -11f; v < 43.4f; v += cell)
        {
            List<Vector3> dirtVertices = new List<Vector3>();
            List<int> dirtTriangles = new List<int>();
            List<Vector3> grassVertices = new List<Vector3>();
            List<int> grassTriangles = new List<int>();
            for (float u = -52f; u < 8f; u += cell)
            {
                float w = Mathf.Min(cell, 8f - u), depth = Mathf.Min(cell, 43.4f - v);
                MapPoint center = new MapPoint(u + w * 0.5f, v + depth * 0.5f);
                Vector3 p = ToWorld(center);
                Bounds tile = new Bounds(roomOrigin + p, new Vector3(w, 0.1f, depth));
                if (tile.Intersects(roomExclusion))
                {
                    FlushGroundPatch(parent, dirt, grass, dirtVertices, dirtTriangles, grassVertices, grassTriangles, patch++);
                    dirtVertices.Clear(); dirtTriangles.Clear(); grassVertices.Clear(); grassTriangles.Clear();
                    continue;
                }
                AddGroundQuad(dirtVertices, dirtTriangles, p, w, depth, -0.06f);
                AddGroundQuad(grassVertices, grassTriangles, p, w, depth, GroundY);
            }
            FlushGroundPatch(parent, dirt, grass, dirtVertices, dirtTriangles, grassVertices, grassTriangles, patch++);
        }
    }

    private static void FlushGroundPatch(Transform parent, Material dirt, Material grass,
        List<Vector3> dirtVertices, List<int> dirtTriangles, List<Vector3> grassVertices,
        List<int> grassTriangles, int patch)
    {
        if (dirtVertices.Count == 0) return;
        MakeGroundMesh(parent, "Dirt Ground Patch " + patch, dirt, dirtVertices, dirtTriangles, true);
        MakeGroundMesh(parent, "Dead Grass Ground Patch " + patch, grass, grassVertices, grassTriangles, false);
    }

    private static void AddGroundQuad(List<Vector3> vertices, List<int> triangles, Vector3 center, float width, float depth, float yOffset)
    {
        int first = vertices.Count;
        float x = center.x;
        float z = center.z;
        float hx = width * 0.5f, hz = depth * 0.5f;
        vertices.Add(new Vector3(x - hx, yOffset, z - hz));
        vertices.Add(new Vector3(x + hx, yOffset, z - hz));
        vertices.Add(new Vector3(x + hx, yOffset, z + hz));
        vertices.Add(new Vector3(x - hx, yOffset, z + hz));
        triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 1);
        triangles.Add(first); triangles.Add(first + 3); triangles.Add(first + 2);
    }

    private static void MakeGroundMesh(Transform parent, string name, Material mat, List<Vector3> vertices, List<int> triangles, bool collider)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(parent, false);
        Mesh mesh = new Mesh { name = name + " Mesh" };
        mesh.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.isStatic = true;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    private static void BuildPaths(Transform parent, Material path)
    {
        for (int route = 0; route < Paths.Length; route++)
        {
            MapPoint[] points = Paths[route];
            for (int i = 0; i < points.Length - 1; i++)
            {
                MapPoint a = points[i], b = points[i + 1];
                Vector3 wa = ToWorld(a), wb = ToWorld(b);
                Vector3 delta = wb - wa;
                bool horizontal = Mathf.Abs(a.v - b.v) < 0.001f;
                Vector3 along = delta.normalized;
                for (float start = 0f; start < delta.magnitude; start += 1.8f)
                {
                    float end = Mathf.Min(start + 1.8f, delta.magnitude);
                    Vector3 pathStart = wa + along * start;
                    Vector3 pathEnd = wa + along * end;
                    float half = PathWidth * 0.5f;
                    Vector3 side = horizontal ? Vector3.forward * half : Vector3.right * half;
                    CreatePathSurface(parent, "Path " + route + " Segment " + i,
                        pathStart - side, pathEnd - side, pathEnd + side, pathStart + side, path);
                }
            }
        }
    }

    private static void CreatePathSurface(Transform parent, string name, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Material material)
    {
        // World metre UVs keep the stone size consistent and make neighbouring segments meet cleanly.
        float y = GroundY + 0.018f;
        Vector3[] vertices = { parent.InverseTransformPoint(new Vector3(a.x, y, a.z)), parent.InverseTransformPoint(new Vector3(b.x, y, b.z)), parent.InverseTransformPoint(new Vector3(c.x, y, c.z)), parent.InverseTransformPoint(new Vector3(d.x, y, d.z)) };
        Mesh mesh = new Mesh { name = name + " Mesh" };
        mesh.vertices = vertices;
        mesh.uv = new[] { new Vector2(a.x / 1.2f, a.z / 1.2f), new Vector2(b.x / 1.2f, b.z / 1.2f), new Vector2(c.x / 1.2f, c.z / 1.2f), new Vector2(d.x / 1.2f, d.z / 1.2f) };
        bool reverse = Vector3.Cross(vertices[1] - vertices[0], vertices[2] - vertices[0]).y < 0f;
        mesh.triangles = reverse ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals();
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        go.isStatic = true;
        // Path surfaces intentionally have no collider; exclude any part hidden by the room.
        if (go.GetComponent<Renderer>().bounds.Intersects(roomExclusion)) Object.DestroyImmediate(go);
    }

    private static Material GetCobblestoneMaterial()
    {
        EnsureAssetFolder("Assets/GeneratedGraveyard");
        EnsureAssetFolder("Assets/GeneratedGraveyard/Textures");
        EnsureAssetFolder("Assets/GeneratedGraveyard/Materials");
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PathTexturePath);
        if (texture == null)
        {
            const int size = 512;
            const int cells = 4;
            Color[] pixels = new Color[size * size];
            Vector2[,] centers = new Vector2[cells, cells];
            System.Random random = new System.Random(43021);
            for (int y = 0; y < cells; y++)
                for (int x = 0; x < cells; x++)
                    centers[x, y] = new Vector2((x + 0.5f + (float)(random.NextDouble() - 0.5) * 0.42f) / cells,
                        (y + 0.5f + (float)(random.NextDouble() - 0.5) * 0.42f) / cells);
            Color[] stoneColors = { new Color(0.35f,0.34f,0.31f), new Color(0.39f,0.37f,0.33f), new Color(0.31f,0.32f,0.31f), new Color(0.42f,0.39f,0.34f), new Color(0.36f,0.36f,0.34f) };
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    float u = (float)px / size, v = (float)py / size;
                    float nearest = 10f, second = 10f; int owner = 0;
                    for (int cy = -1; cy <= cells; cy++) for (int cx = -1; cx <= cells; cx++)
                    {
                        int ix = (cx + cells) % cells, iy = (cy + cells) % cells;
                        Vector2 p = centers[ix, iy] + new Vector2(cx / (float)cells, cy / (float)cells);
                        float dx = (u - p.x) * 1.2f, dz = (v - p.y) * 1.2f;
                        float dist = dx * dx + dz * dz;
                        if (dist < nearest) { second = nearest; nearest = dist; owner = (iy * cells + ix); }
                        else if (dist < second) second = dist;
                    }
                    float edge = Mathf.Sqrt(second) - Mathf.Sqrt(nearest);
                    float grain = (PeriodicNoise(u, v, 48, 3) - 0.5f) * 0.055f;
                    float wear = PeriodicNoise(u, v, 13, 11);
                    Color stone = stoneColors[owner % stoneColors.Length] * (0.94f + wear * 0.12f + grain);
                    // Narrow dark soil joints, with sparse muted moss tucked into a few edges.
                    float gap = 1f - Mathf.SmoothStep(0.018f, 0.045f, edge);
                    Color dirt = new Color(0.105f, 0.095f, 0.078f);
                    float mossNoise = PeriodicNoise(u, v, 21, 17);
                    float moss = gap * Mathf.SmoothStep(0.60f, 0.82f, mossNoise) * 0.42f;
                    pixels[py * size + px] = Color.Lerp(Color.Lerp(stone, dirt, gap), new Color(0.19f,0.22f,0.13f), moss);
                }
            Texture2D generated = new Texture2D(size, size, TextureFormat.RGB24, true);
            generated.SetPixels(pixels); generated.Apply(true, false);
            System.IO.File.WriteAllBytes(PathTexturePath, generated.EncodeToPNG());
            Object.DestroyImmediate(generated);
            AssetDatabase.ImportAsset(PathTexturePath, ImportAssetOptions.ForceUpdate);
            texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PathTexturePath);
            TextureImporter importer = AssetImporter.GetAtPath(PathTexturePath) as TextureImporter;
            if (importer != null) { importer.wrapMode = TextureWrapMode.Repeat; importer.mipmapEnabled = true; importer.filterMode = FilterMode.Trilinear; importer.anisoLevel = 8; importer.textureCompression = TextureImporterCompression.CompressedHQ; importer.SaveAndReimport(); }
        }
        Material material = AssetDatabase.LoadAssetAtPath<Material>(PathMaterialPath);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, PathMaterialPath);
        }
        material.name = "Old Cobblestone Path";
        material.color = Color.white;
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        else if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.18f);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }

    private static float PeriodicNoise(float u, float v, int frequency, int seed)
    {
        int x = Mathf.FloorToInt(u * frequency), y = Mathf.FloorToInt(v * frequency);
        float tx = Mathf.SmoothStep(0f, 1f, u * frequency - x), ty = Mathf.SmoothStep(0f, 1f, v * frequency - y);
        float a = NoiseCorner(x, y, frequency, seed), b = NoiseCorner(x + 1, y, frequency, seed);
        float c = NoiseCorner(x, y + 1, frequency, seed), d = NoiseCorner(x + 1, y + 1, frequency, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
    }

    private static float NoiseCorner(int x, int y, int frequency, int seed)
    {
        unchecked
        {
            x = (x % frequency + frequency) % frequency;
            y = (y % frequency + frequency) % frequency;
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h & 0x00ffffff) / 16777215f;
        }
    }

    private static void EnsureAssetFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = path.Substring(0, path.LastIndexOf('/'));
        string leaf = path.Substring(path.LastIndexOf('/') + 1);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureAssetFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    private static void BuildCombinedPathBorders(Transform parent, Material material, List<BoxCollider> endpointColliders)
    {
        List<PathRectangle> rectangles = new List<PathRectangle>();
        List<float> uCuts = new List<float>();
        List<float> vCuts = new List<float>();
        for (int route = 0; route < Paths.Length; route++)
            for (int i = 0; i < Paths[route].Length - 1; i++)
            {
                MapPoint a = Paths[route][i], b = Paths[route][i + 1];
                bool horizontal = Mathf.Abs(a.v - b.v) < 0.001f;
                float minU = Mathf.Min(a.u, b.u) - (horizontal ? 0f : PathWidth * 0.5f);
                float maxU = Mathf.Max(a.u, b.u) + (horizontal ? 0f : PathWidth * 0.5f);
                float minV = Mathf.Min(a.v, b.v) - (horizontal ? PathWidth * 0.5f : 0f);
                float maxV = Mathf.Max(a.v, b.v) + (horizontal ? PathWidth * 0.5f : 0f);
                rectangles.Add(new PathRectangle(minU, maxU, minV, maxV));
                uCuts.Add(minU); uCuts.Add(maxU); vCuts.Add(minV); vCuts.Add(maxV);
            }

        SortAndUnique(uCuts);
        SortAndUnique(vCuts);
        bool[,] occupied = new bool[uCuts.Count - 1, vCuts.Count - 1];
        for (int u = 0; u < uCuts.Count - 1; u++)
            for (int v = 0; v < vCuts.Count - 1; v++)
            {
                float midU = (uCuts[u] + uCuts[u + 1]) * 0.5f;
                float midV = (vCuts[v] + vCuts[v + 1]) * 0.5f;
                for (int rect = 0; rect < rectangles.Count; rect++)
                {
                    PathRectangle area = rectangles[rect];
                    if (midU > area.minU && midU < area.maxU && midV > area.minV && midV < area.maxV)
                    { occupied[u, v] = true; break; }
                }
            }

        List<BorderSegment> outline = new List<BorderSegment>();
        for (int u = 0; u < uCuts.Count - 1; u++)
            for (int v = 0; v < vCuts.Count - 1; v++)
            {
                if (!occupied[u, v]) continue;
                if (u == 0 || !occupied[u - 1, v]) outline.Add(new BorderSegment(false, uCuts[u], vCuts[v], vCuts[v + 1]));
                if (u == uCuts.Count - 2 || !occupied[u + 1, v]) outline.Add(new BorderSegment(false, uCuts[u + 1], vCuts[v], vCuts[v + 1]));
                if (v == 0 || !occupied[u, v - 1]) outline.Add(new BorderSegment(true, vCuts[v], uCuts[u], uCuts[u + 1]));
                if (v == vCuts.Count - 2 || !occupied[u, v + 1]) outline.Add(new BorderSegment(true, vCuts[v + 1], uCuts[u], uCuts[u + 1]));
            }
        outline = MergeBorderSegments(outline);
        outline = LeaveDoorwayOpen(outline);
        outline = LeaveExitGateSpanToGate(outline);

        List<BoxCollider> colliders = new List<BoxCollider>(endpointColliders);
        for (int i = 0; i < outline.Count; i++)
        {
            BoxCollider border = CreatePathBorder(parent, outline[i], material);
            if (border != null) colliders.Add(border);
        }
        Physics.SyncTransforms();
        ValidatePathBorder(outline, colliders);
    }

    private static void SortAndUnique(List<float> values)
    {
        values.Sort();
        for (int i = values.Count - 1; i > 0; i--)
        {
            if (Mathf.Abs(values[i] - values[i - 1]) < 0.001f) values.RemoveAt(i);
        }
    }

    private static List<BorderSegment> MergeBorderSegments(List<BorderSegment> segments)
    {
        segments.Sort((a, b) =>
        {
            int orientation = a.horizontal.CompareTo(b.horizontal);
            if (orientation != 0) return orientation;
            int fixedPosition = a.fixedCoordinate.CompareTo(b.fixedCoordinate);
            return fixedPosition != 0 ? fixedPosition : a.start.CompareTo(b.start);
        });
        List<BorderSegment> merged = new List<BorderSegment>();
        for (int i = 0; i < segments.Count; i++)
        {
            BorderSegment current = segments[i];
            if (merged.Count > 0)
            {
                BorderSegment last = merged[merged.Count - 1];
                if (last.horizontal == current.horizontal && Mathf.Abs(last.fixedCoordinate - current.fixedCoordinate) < 0.001f && current.start <= last.end + 0.001f)
                {
                    last.end = Mathf.Max(last.end, current.end);
                    merged[merged.Count - 1] = last;
                    continue;
                }
            }
            merged.Add(current);
        }
        return merged;
    }

    private static List<BorderSegment> LeaveDoorwayOpen(List<BorderSegment> outline)
    {
        const float doorwayHalfWidth = 0.8f;
        List<BorderSegment> result = new List<BorderSegment>();
        for (int i = 0; i < outline.Count; i++)
        {
            BorderSegment edge = outline[i];
            if (!edge.horizontal || Mathf.Abs(edge.fixedCoordinate) > 0.001f || edge.end <= -doorwayHalfWidth || edge.start >= doorwayHalfWidth)
            { result.Add(edge); continue; }
            if (edge.start < -doorwayHalfWidth)
                result.Add(new BorderSegment(true, edge.fixedCoordinate, edge.start, -doorwayHalfWidth));
            if (edge.end > doorwayHalfWidth)
                result.Add(new BorderSegment(true, edge.fixedCoordinate, doorwayHalfWidth, edge.end));
        }
        return result;
    }

    private static List<BorderSegment> LeaveExitGateSpanToGate(List<BorderSegment> outline)
    {
        const float gateV = 43.4f;
        const float gateMinU = -30.7f;
        const float gateMaxU = -26.7f;
        List<BorderSegment> result = new List<BorderSegment>();
        for (int i = 0; i < outline.Count; i++)
        {
            BorderSegment edge = outline[i];
            if (edge.horizontal && Mathf.Abs(edge.fixedCoordinate - gateV) < 0.001f &&
                edge.start <= gateMinU + 0.001f && edge.end >= gateMaxU - 0.001f)
            {
                if (edge.start < gateMinU) result.Add(new BorderSegment(true, edge.fixedCoordinate, edge.start, gateMinU));
                if (edge.end > gateMaxU) result.Add(new BorderSegment(true, edge.fixedCoordinate, gateMaxU, edge.end));
            }
            else result.Add(edge);
        }
        return result;
    }

    private static BoxCollider CreatePathBorder(Transform parent, BorderSegment segment, Material material)
    {
        float length = segment.end - segment.start;
        if (length <= 0.001f) return null;
        MapPoint midpoint = segment.horizontal
            ? new MapPoint((segment.start + segment.end) * 0.5f, segment.fixedCoordinate)
            : new MapPoint(segment.fixedCoordinate, (segment.start + segment.end) * 0.5f);
        Vector3 position = ToWorld(midpoint) + Vector3.up * 0.42f;
        Vector3 size = segment.horizontal ? new Vector3(length, 0.84f, 0.15f) : new Vector3(0.15f, 0.84f, length);
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Create Combined Path Border");
        go.name = "Combined Path Border";
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = material;
        go.isStatic = true;
        return go.GetComponent<BoxCollider>();
    }

    private static void ValidatePathBorder(List<BorderSegment> outline, List<BoxCollider> colliders)
    {
        const float sampleSpacing = 0.25f;
        int gaps = 0;
        for (int i = 0; i < outline.Count; i++)
        {
            BorderSegment edge = outline[i];
            int samples = Mathf.Max(1, Mathf.CeilToInt((edge.end - edge.start) / sampleSpacing));
            for (int sample = 0; sample <= samples; sample++)
            {
                float distance = Mathf.Lerp(edge.start, edge.end, sample / (float)samples);
                if (edge.horizontal && Mathf.Abs(edge.fixedCoordinate) < 0.001f && distance >= -0.8f && distance <= 0.8f)
                    continue;
                MapPoint point = edge.horizontal
                    ? new MapPoint(distance, edge.fixedCoordinate)
                    : new MapPoint(edge.fixedCoordinate, distance);
                Vector3 worldPoint = roomOrigin + ToWorld(point) + Vector3.up * 0.42f;
                bool covered = false;
                for (int collider = 0; collider < colliders.Count; collider++)
                {
                    if (colliders[collider] == null) continue;
                    Bounds borderBounds = colliders[collider].bounds;
                    borderBounds.Expand(0.02f);
                    if (!borderBounds.Contains(worldPoint)) continue;
                    covered = true;
                    break;
                }
                if (covered) continue;
                Debug.LogError("Path border gap at (u=" + point.u.ToString("F2") + ", v=" + point.v.ToString("F2") + ").");
                gaps++;
            }
        }
        if (gaps == 0) Debug.Log("Path border check passed: no gaps outside the room doorway.");
    }

    private static void BuildOuterBoundaryColliders(Transform parent)
    {
        // Preserve the old perimeter and four metre exit opening as invisible safety walls.
        AddBoundaryCollider(parent, "West", new MapPoint(-52, 16.2f), 54.4f, false);
        AddBoundaryCollider(parent, "East", new MapPoint(8, 16.2f), 54.4f, false);
        AddBoundaryCollider(parent, "South", new MapPoint(-22, -11), 60f, true);
        AddBoundaryCollider(parent, "North West", new MapPoint(-41.35f, 43.4f), 21.3f, true);
        AddBoundaryCollider(parent, "North East", new MapPoint(-9.35f, 43.4f), 34.7f, true);
    }

    private static void AddBoundaryCollider(Transform parent, string name, MapPoint center, float length, bool alongU)
    {
        GameObject boundary = new GameObject("Invisible Outer Boundary " + name);
        Undo.RegisterCreatedObjectUndo(boundary, "Create Invisible Outer Boundary");
        boundary.transform.SetParent(parent, false);
        boundary.transform.localPosition = ToWorld(center) + Vector3.up * 1.5f;
        boundary.isStatic = true;
        BoxCollider collider = boundary.AddComponent<BoxCollider>();
        collider.size = alongU ? new Vector3(length, 3f, 0.25f) : new Vector3(0.25f, 3f, length);
    }

    private static List<BoxCollider> BuildExitGate(Transform parent, Material iron)
    {
        List<BoxCollider> gateColliders = new List<BoxCollider>();
        Vector3 center = ToWorld(new MapPoint(-28.7f, 43.4f));
        for (int side = 0; side < 2; side++)
        {
            float x = (side == 0 ? -1f : 1f) * 1f;
            GameObject leaf = Make(parent, "Exit Gate Closed Leaf " + (side == 0 ? "Left" : "Right"), PrimitiveType.Cube,
                center + new Vector3(x, 1.35f, 0), new Vector3(2f, 2.7f, 0.18f), iron, true);
            if (leaf != null) gateColliders.Add(leaf.GetComponent<BoxCollider>());
            for (int i = 0; i < 5; i++)
                Make(parent, "Exit Gate Bar", PrimitiveType.Cube, center + new Vector3(x - 0.8f + i * 0.4f, 1.35f, -0.11f), new Vector3(0.07f, 2.6f, 0.08f), iron, false);
        }
        Make(parent, "Exit Gate Latch", PrimitiveType.Cube, center + new Vector3(0, 1.4f, -0.15f), new Vector3(0.15f, 0.45f, 0.12f), iron, false);
        return gateColliders;
    }

    private static void BuildTower(Transform parent, Material stone, Material clock, Material dark)
    {
        Vector3 p = ToWorld(new MapPoint(-42f, 34f));
        Make(parent, "Clock Tower Base", PrimitiveType.Cube, p + Vector3.up * 0.6f, new Vector3(5.2f, 1.2f, 5.2f), stone, true);
        Make(parent, "Clock Tower", PrimitiveType.Cube, p + Vector3.up * 5f, new Vector3(4.2f, 8.8f, 4.2f), stone, true);
        Make(parent, "Clock Tower Roof", PrimitiveType.Cylinder, p + Vector3.up * 9.8f, new Vector3(4.9f, 1.2f, 4.9f), dark, false);
        SetRotation(Make(parent, "Clock Face", PrimitiveType.Cylinder, p + new Vector3(0, 6.6f, 2.12f), new Vector3(1.65f, 0.14f, 1.65f), clock, false), Quaternion.Euler(90, 0, 0));
        Make(parent, "Clock Hand Vertical", PrimitiveType.Cube, p + new Vector3(0, 6.65f, 2.28f), new Vector3(0.07f, 1.12f, 0.07f), dark, false);
        Make(parent, "Clock Hand Horizontal", PrimitiveType.Cube, p + new Vector3(0.28f, 6.65f, 2.28f), new Vector3(0.62f, 0.07f, 0.07f), dark, false);
        Make(parent, "Clock Tower Closed Door", PrimitiveType.Cube, p + new Vector3(0, 1.5f, 2.13f), new Vector3(1.45f, 2.8f, 0.2f), dark, true);
    }

    private static void SetRotation(GameObject go, Quaternion rotation)
    {
        if (go != null) go.transform.localRotation = rotation;
    }

    private static GameObject FindLoadedObject(string objectName)
    {
        for (int sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
        {
            Scene scene = SceneManager.GetSceneAt(sceneIndex);
            if (!scene.isLoaded) continue;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject found = FindInHierarchy(roots[i].transform, objectName);
                if (found != null) return found;
            }
        }
        return null;
    }

    private static void PreserveUserFenceObjects(Transform oldRoot)
    {
        List<Transform> fences = new List<Transform>();
        CollectNamedFences(oldRoot, fences);
        for (int i = 0; i < fences.Count; i++)
        {
            Transform fence = fences[i];
            if (fence == null || fence == oldRoot || fence.IsChildOf(oldRoot) == false) continue;
            Undo.SetTransformParent(fence, null, "Preserve User Fence");
            EditorSceneManager.MarkSceneDirty(fence.gameObject.scene);
        }
    }

    private static void CollectNamedFences(Transform current, List<Transform> fences)
    {
        for (int i = 0; i < current.childCount; i++)
        {
            Transform child = current.GetChild(i);
            // Generated legacy perimeter pieces are named Boundary; user fences are retained across rebuilds.
            if (child.name.IndexOf("fence", System.StringComparison.OrdinalIgnoreCase) >= 0)
                fences.Add(child);
            else
                CollectNamedFences(child, fences);
        }
    }

    private static GameObject FindInHierarchy(Transform current, string objectName)
    {
        if (current.name == objectName) return current.gameObject;
        for (int i = 0; i < current.childCount; i++)
        {
            GameObject found = FindInHierarchy(current.GetChild(i), objectName);
            if (found != null) return found;
        }
        return null;
    }

    private static GameObject MakeEmpty(Transform parent, string name, MapPoint p)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = ToWorld(p);
        return go;
    }

    private static GameObject Make(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material mat, bool collider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        Renderer renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = mat;
        if (renderer.bounds.Intersects(roomExclusion))
        {
            Object.DestroyImmediate(go);
            return null;
        }
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.isStatic = true;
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
