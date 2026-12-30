using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildGraveyardEditor
{
    private const string RootName = "Generated Graveyard";
    private const float GroundY = 0.005f;
    private const float PathWidth = 4f;
    private static Bounds roomExclusion;
    private static Vector3 roomOrigin;

    private struct MapPoint
    {
        public float u, v;
        public MapPoint(float u, float v) { this.u = u; this.v = v; }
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

        GameObject previous = GameObject.Find(RootName);
        if (previous != null) Undo.DestroyObjectImmediate(previous);
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Graveyard");
        root.transform.position = roomOrigin;
        Transform yard = root.transform;

        Material earth = Mat("Cold Graveyard Dirt", new Color(0.20f, 0.21f, 0.20f));
        Material grass = Mat("Dead Blue Grey Grass", new Color(0.22f, 0.25f, 0.22f));
        Material path = Mat("Packed Cemetery Path", new Color(0.28f, 0.27f, 0.24f));
        Material stoneA = Mat("Weathered Headstone", new Color(0.38f, 0.40f, 0.39f));
        Material stoneB = Mat("Dark Headstone", new Color(0.27f, 0.30f, 0.30f));
        Material stoneC = Mat("Pale Headstone", new Color(0.45f, 0.45f, 0.42f));
        Material iron = Mat("Cold Rusted Iron", new Color(0.22f, 0.19f, 0.17f), 0.35f);
        Material bark = Mat("Bare Tree Bark", new Color(0.20f, 0.20f, 0.19f));
        Material towerMat = Mat("Clock Tower Stone", new Color(0.31f, 0.33f, 0.34f));
        Material clock = Mat("Clock Face", new Color(0.62f, 0.62f, 0.56f));
        Material dark = Mat("Deep Recess", new Color(0.07f, 0.085f, 0.09f));

        BuildGround(yard, earth, grass);
        BuildPaths(yard, path, iron);
        BuildFence(yard, iron);
        BuildTower(yard, towerMat, clock, dark);
        BuildExitGate(yard, iron);
        MakeEmpty(yard, "FireSpot", new MapPoint(-3.9f, 15.5f));
        MakeEmpty(yard, "TokenSpot", new MapPoint(-44.8f, -6f));
        FillPlots(yard, stoneA, stoneB, stoneC, iron, bark);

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

    private static void BuildPaths(Transform parent, Material path, Material edge)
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
                List<Vector2> blocked = new List<Vector2>();
                CollectCrossings(a, b, horizontal, blocked);
                List<Vector2> spans = OpenSpans(delta.magnitude, blocked);
                Vector3 side = horizontal ? Vector3.forward * (PathWidth * 0.5f + 0.075f) : Vector3.right * (PathWidth * 0.5f + 0.075f);
                Vector3 along = delta.normalized;
                for (float start = 0f; start < delta.magnitude; start += 1.8f)
                {
                    float end = Mathf.Min(start + 1.8f, delta.magnitude);
                    Vector3 pathMid = wa + along * ((start + end) * 0.5f);
                    Vector3 pathSize = horizontal ? new Vector3(end - start, 0.035f, PathWidth) : new Vector3(PathWidth, 0.035f, end - start);
                    Make(parent, "Path " + route + " Segment " + i, PrimitiveType.Cube, pathMid, pathSize, path, false);
                }
                for (int span = 0; span < spans.Count; span++)
                {
                    for (float start = spans[span].x; start < spans[span].y; start += 1.8f)
                    {
                        float end = Mathf.Min(start + 1.8f, spans[span].y);
                        Vector3 edgeMid = wa + along * ((start + end) * 0.5f) + Vector3.up * 0.42f;
                        AddPathEdge(parent, "Path Edge", edgeMid + side, end - start, horizontal, edge);
                        AddPathEdge(parent, "Path Edge", edgeMid - side, end - start, horizontal, edge);
                    }
                }
            }
        }
    }

    private static void CollectCrossings(MapPoint a, MapPoint b, bool horizontal, List<Vector2> blocked)
    {
        float lo = horizontal ? Mathf.Min(a.u, b.u) : Mathf.Min(a.v, b.v);
        float hi = horizontal ? Mathf.Max(a.u, b.u) : Mathf.Max(a.v, b.v);
        for (int r = 0; r < Paths.Length; r++)
            for (int i = 0; i < Paths[r].Length - 1; i++)
            {
                MapPoint c = Paths[r][i], d = Paths[r][i + 1];
                bool otherHorizontal = Mathf.Abs(c.v - d.v) < 0.001f;
                if (horizontal == otherHorizontal) continue;
                float coord = horizontal ? c.u : c.v;
                float cross = horizontal ? a.v : a.u;
                float otherLo = horizontal ? Mathf.Min(c.v, d.v) : Mathf.Min(c.u, d.u);
                float otherHi = horizontal ? Mathf.Max(c.v, d.v) : Mathf.Max(c.u, d.u);
                if (coord < lo || coord > hi || cross < otherLo || cross > otherHi) continue;
                float along = horizontal ? Mathf.Abs(coord - a.u) : Mathf.Abs(coord - a.v);
                blocked.Add(new Vector2(along - PathWidth * 0.5f - 0.12f, along + PathWidth * 0.5f + 0.12f));
            }
    }

    private static List<Vector2> OpenSpans(float length, List<Vector2> blocked)
    {
        blocked.Sort((x, y) => x.x.CompareTo(y.x));
        List<Vector2> spans = new List<Vector2>();
        float cursor = 0f;
        for (int i = 0; i < blocked.Count; i++)
        {
            float start = Mathf.Clamp(blocked[i].x, 0f, length);
            float end = Mathf.Clamp(blocked[i].y, 0f, length);
            if (start > cursor + 0.2f) spans.Add(new Vector2(cursor, start));
            cursor = Mathf.Max(cursor, end);
        }
        if (length > cursor + 0.2f) spans.Add(new Vector2(cursor, length));
        return spans;
    }

    private static void AddPathEdge(Transform parent, string name, Vector3 p, float length, bool horizontal, Material mat)
    {
        Vector3 size = horizontal ? new Vector3(length, 0.84f, 0.15f) : new Vector3(0.15f, 0.84f, length);
        Make(parent, name, PrimitiveType.Cube, p, size, mat, true);
    }

    private static void BuildFence(Transform parent, Material iron)
    {
        // Perimeter is u=-52..8 and v=-11..43.4, with a four metre gate opening.
        FenceRun(parent, "West Boundary", new MapPoint(-52, 16.2f), 54.4f, false, iron);
        FenceRun(parent, "East Boundary", new MapPoint(8, 16.2f), 54.4f, false, iron);
        FenceRun(parent, "South Boundary", new MapPoint(-22, -11), 60f, true, iron);
        FenceRun(parent, "North Boundary West", new MapPoint(-41.35f, 43.4f), 21.3f, true, iron);
        FenceRun(parent, "North Boundary East", new MapPoint(-9.35f, 43.4f), 34.7f, true, iron);
    }

    private static void FenceRun(Transform parent, string name, MapPoint center, float length, bool alongU, Material mat)
    {
        Vector3 c = ToWorld(center);
        Vector3 railSize = alongU ? new Vector3(length, 0.14f, 0.14f) : new Vector3(0.14f, 0.14f, length);
        Make(parent, name + " Lower Rail", PrimitiveType.Cube, c + Vector3.up * 0.45f, railSize, mat, true);
        Make(parent, name + " Upper Rail", PrimitiveType.Cube, c + Vector3.up * 1.9f, railSize, mat, true);
        int count = Mathf.CeilToInt(length / 1.15f);
        for (int i = 0; i <= count; i++)
        {
            float offset = -length * 0.5f + length * i / count;
            Vector3 p = c + (alongU ? Vector3.left : Vector3.back) * offset + Vector3.up * 1.1f;
            Make(parent, name + " Picket", PrimitiveType.Cube, p, new Vector3(0.09f, 2.2f, 0.09f), mat, true);
        }
    }

    private static void BuildExitGate(Transform parent, Material iron)
    {
        Vector3 center = ToWorld(new MapPoint(-28.7f, 43.4f));
        for (int side = 0; side < 2; side++)
        {
            float x = (side == 0 ? -1f : 1f) * 1f;
            Make(parent, "Exit Gate Closed Leaf " + (side == 0 ? "Left" : "Right"), PrimitiveType.Cube,
                center + new Vector3(x, 1.35f, 0), new Vector3(2f, 2.7f, 0.18f), iron, true);
            for (int i = 0; i < 5; i++)
                Make(parent, "Exit Gate Bar", PrimitiveType.Cube, center + new Vector3(x - 0.8f + i * 0.4f, 1.35f, -0.11f), new Vector3(0.07f, 2.6f, 0.08f), iron, false);
        }
        Make(parent, "Exit Gate Latch", PrimitiveType.Cube, center + new Vector3(0, 1.4f, -0.15f), new Vector3(0.15f, 0.45f, 0.12f), iron, false);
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

    private static void FillPlots(Transform parent, Material stoneA, Material stoneB, Material stoneC, Material iron, Material bark)
    {
        System.Random random = new System.Random(12483);
        int placed = 0, attempts = 0;
        while (placed < 110 && attempts++ < 1800)
        {
            float u = -50f + (float)random.NextDouble() * 56f;
            float v = -9f + (float)random.NextDouble() * 50f;
            if (NearPath(u, v, 3.6f) || Distance(u, v, -42, 34) < 5f || Distance(u, v, -28.7f, 43.4f) < 3f ||
                Distance(u, v, -44.8f, -6f) < 2f || Distance(u, v, -3.9f, 15.5f) < 2f) continue;
            int shape = placed % 3;
            Material stone = shape == 0 ? stoneA : shape == 1 ? stoneB : stoneC;
            float h = 0.8f + (float)random.NextDouble() * 0.65f;
            Vector3 p = ToWorld(new MapPoint(u, v));
            Bounds graveBounds = new Bounds(roomOrigin + p + Vector3.up * (h * 0.5f), new Vector3(0.9f, h + 0.45f, 0.45f));
            if (graveBounds.Intersects(roomExclusion)) continue;
            if (shape == 0) Make(parent, "Headstone Rectangular", PrimitiveType.Cube, p + Vector3.up * h * 0.5f, new Vector3(0.72f, h, 0.22f), stone, true);
            else if (shape == 1)
            {
                Make(parent, "Headstone Arched", PrimitiveType.Cube, p + Vector3.up * h * 0.4f, new Vector3(0.72f, h * 0.8f, 0.22f), stone, true);
                Make(parent, "Headstone Arch Cap", PrimitiveType.Sphere, p + Vector3.up * h * 0.8f, new Vector3(0.72f, 0.36f, 0.22f), stone, false);
            }
            else Make(parent, "Headstone Tapered", PrimitiveType.Cylinder, p + Vector3.up * h * 0.5f, new Vector3(0.56f, h * 0.5f, 0.22f), stone, true);
            if (placed % 4 == 0) BuildCross(parent, p + Vector3.up * (h + 0.35f), iron, placed / 4 < 5, placed / 4);
            placed++;
        }

        // Low tombs are kept clear of every path.
        int tombs = 0;
        for (int i = 0; i < 16 && tombs < 12; i++)
        {
            float u = -49f + (i % 4) * 13.5f;
            float v = -5f + (i / 4) * 11.5f;
            if (NearPath(u, v, 5f) || Distance(u, v, -42, 34) < 6f) continue;
            Vector3 p = ToWorld(new MapPoint(u, v));
            Bounds tombBounds = new Bounds(roomOrigin + p + Vector3.up * 0.65f, new Vector3(2.5f, 1.4f, 1.55f));
            if (tombBounds.Intersects(roomExclusion)) continue;
            Make(parent, "Old Tomb Plinth", PrimitiveType.Cube, p + Vector3.up * 0.55f, new Vector3(2.3f, 1.1f, 1.35f), stoneB, true);
            Make(parent, "Old Tomb Lid", PrimitiveType.Cube, p + Vector3.up * 1.18f, new Vector3(2.45f, 0.18f, 1.5f), stoneA, false);
            tombs++;
        }

        // A deterministic scatter of broad, bare trees interrupts long views between plots.
        int trees = 0;
        for (int i = 0; i < 230 && trees < 64; i++)
        {
            float u = -50f + (float)random.NextDouble() * 56f;
            float v = -9f + (float)random.NextDouble() * 50f;
            if (NearPath(u, v, 5.4f) || Distance(u, v, -42, 34) < 7f || Distance(u, v, -28.7f, 43.4f) < 4f) continue;
            BuildTree(parent, ToWorld(new MapPoint(u, v)), bark, trees);
            trees++;
        }
    }

    private static void BuildCross(Transform parent, Vector3 p, Material mat, bool inverted, int index)
    {
        GameObject cross = new GameObject(inverted ? "Cross Upside Down " + index.ToString("00") : "Grave Cross " + index.ToString("00"));
        cross.transform.SetParent(parent, false);
        cross.transform.localPosition = p;
        if (inverted) cross.transform.localRotation = Quaternion.Euler(0, 0, 180);
        Make(cross.transform, "Cross Stem", PrimitiveType.Cube, new Vector3(0, 0.26f, 0), new Vector3(0.12f, 0.62f, 0.12f), mat, false);
        Make(cross.transform, "Cross Arms", PrimitiveType.Cube, new Vector3(0, 0.32f, 0), new Vector3(0.42f, 0.12f, 0.12f), mat, false);
    }

    private static void BuildTree(Transform parent, Vector3 p, Material bark, int index)
    {
        float height = 5.2f + (index % 4) * 0.45f;
        Bounds treeBounds = new Bounds(roomOrigin + p + Vector3.up * (height * 0.5f), new Vector3(4.4f, height + 1.5f, 4.4f));
        if (treeBounds.Intersects(roomExclusion)) return;
        Make(parent, "Bare Tree Trunk", PrimitiveType.Cylinder, p + Vector3.up * height * 0.5f, new Vector3(0.42f, height * 0.5f, 0.42f), bark, true);
        SetRotation(Make(parent, "Bare Tree Branch", PrimitiveType.Cylinder, p + new Vector3(-0.75f, height * 0.68f, 0), new Vector3(0.18f, 1.8f, 0.18f), bark, false), Quaternion.Euler(0, 0, 48));
        SetRotation(Make(parent, "Bare Tree Branch", PrimitiveType.Cylinder, p + new Vector3(0.85f, height * 0.78f, 0.08f), new Vector3(0.17f, 2f, 0.17f), bark, false), Quaternion.Euler(0, 0, -46));
        SetRotation(Make(parent, "Bare Tree Branch", PrimitiveType.Cylinder, p + new Vector3(-0.15f, height * 0.92f, 0.2f), new Vector3(0.14f, 1.6f, 0.14f), bark, false), Quaternion.Euler(25, 0, 18));
    }

    private static void SetRotation(GameObject go, Quaternion rotation)
    {
        if (go != null) go.transform.localRotation = rotation;
    }

    private static bool NearPath(float u, float v, float margin)
    {
        for (int r = 0; r < Paths.Length; r++)
            for (int i = 0; i < Paths[r].Length - 1; i++)
            {
                MapPoint a = Paths[r][i], b = Paths[r][i + 1];
                float d;
                if (Mathf.Abs(a.u - b.u) < 0.001f) d = Mathf.Abs(u - a.u);
                else d = Mathf.Abs(v - a.v);
                float low = Mathf.Min(a.u, b.u), high = Mathf.Max(a.u, b.u);
                float lowV = Mathf.Min(a.v, b.v), highV = Mathf.Max(a.v, b.v);
                if (Mathf.Abs(a.u - b.u) < 0.001f)
                {
                    if (v >= lowV && v <= highV && d < margin) return true;
                }
                else if (u >= low && u <= high && d < margin) return true;
            }
        return false;
    }

    private static float Distance(float u, float v, float x, float y) { return Vector2.Distance(new Vector2(u, v), new Vector2(x, y)); }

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
