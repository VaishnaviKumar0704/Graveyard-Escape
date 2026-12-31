using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class BuildBoundaryForestEditor
{
    private const string RootName = "Boundary Forest";
    private const int MaximumTreeCount = 250;
    private const float MinimumFenceGap = 2f;
    private const float MaximumFenceGap = 15f;
    private const float GroundExtension = 15.5f;

    private static readonly string[] TreePrefabPaths =
    {
        "Assets/Happy Little Trees - Free nature pack by Nebula/Prefabs/Trees/Oak/OakDead_006.prefab",
        "Assets/Happy Little Trees - Free nature pack by Nebula/Prefabs/Trees/Birch/BirchDead_009.prefab",
        "Assets/Happy Little Trees - Free nature pack by Nebula/Prefabs/Trees/Spruce/SpruceDead.prefab"
    };

    [MenuItem("Tools/Build Boundary Forest")]
    private static void BuildBoundaryForest()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("Build Boundary Forest", "Open the graveyard scene first.", "OK");
            return;
        }

        GameObject graveyard = FindInScene(scene, "Generated Graveyard");
        if (graveyard == null)
        {
            EditorUtility.DisplayDialog("Build Boundary Forest", "The scene needs its existing Generated Graveyard and fence first.", "OK");
            return;
        }

        List<GameObject> prefabs = LoadDeadTreePrefabs();
        if (prefabs.Count == 0)
        {
            EditorUtility.DisplayDialog("Build Boundary Forest", "No imported dead tree prefabs were found.", "OK");
            return;
        }

        Bounds fenceBounds;
        int fencePieces;
        if (!TryGetFenceBounds(graveyard, out fenceBounds, out fencePieces))
        {
            EditorUtility.DisplayDialog("Build Boundary Forest", "Could not find the graveyard fence or its perimeter boundaries.", "OK");
            return;
        }

        GameObject oldRoot = FindInScene(scene, RootName);
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot);

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Boundary Forest");
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
        SceneManager.MoveGameObjectToScene(root, scene);

        Transform groundRoot = new GameObject("Forest Ground").transform;
        groundRoot.SetParent(root.transform, false);
        Undo.RegisterCreatedObjectUndo(groundRoot.gameObject, "Build Boundary Forest Ground");
        CreateForestGround(groundRoot, fenceBounds, GetGroundY(graveyard), FindGroundMaterial(graveyard));

        Transform treeRoot = new GameObject("Dead Trees").transform;
        treeRoot.SetParent(root.transform, false);
        Undo.RegisterCreatedObjectUndo(treeRoot.gameObject, "Build Boundary Forest Trees");

        Bounds roomBounds;
        bool hasRoomBounds = TryGetSceneObjectBounds(FindInScene(scene, "Generated Room"), out roomBounds);
        if (hasRoomBounds) ExpandPlanar(ref roomBounds, 3.5f, 3.5f);

        List<Bounds> pathExclusions = GatherPathExclusions(graveyard);
        Bounds exitKeepOut;
        bool hasExitKeepOut = TryMakeExitKeepOut(graveyard, fenceBounds, out exitKeepOut);

        System.Random random = new System.Random(470231);
        List<Vector3> plantedPositions = new List<Vector3>(MaximumTreeCount);
        HashSet<Material> instancedMaterials = new HashSet<Material>();
        float groundY = GetGroundY(graveyard) + 0.01f;
        float minX = fenceBounds.min.x - MaximumFenceGap;
        float maxX = fenceBounds.max.x + MaximumFenceGap;
        float minZ = fenceBounds.min.z - MaximumFenceGap;
        float maxZ = fenceBounds.max.z + MaximumFenceGap;

        const int attemptLimit = 50000;
        for (int attempt = 0; attempt < attemptLimit && plantedPositions.Count < MaximumTreeCount; attempt++)
        {
            float x = Mathf.Lerp(minX, maxX, (float)random.NextDouble());
            float z = Mathf.Lerp(minZ, maxZ, (float)random.NextDouble());
            Vector2 point = new Vector2(x, z);
            if (!InFenceDistanceBand(point, fenceBounds)) continue;
            if (hasRoomBounds && ContainsPlanar(roomBounds, point)) continue;
            if (hasExitKeepOut && ContainsPlanar(exitKeepOut, point)) continue;
            if (InsideAnyBounds(pathExclusions, point)) continue;

            float minimumSpacing = Mathf.Lerp(2.35f, 3.15f, (float)random.NextDouble());
            bool tooClose = false;
            for (int i = 0; i < plantedPositions.Count; i++)
            {
                float dx = x - plantedPositions[i].x;
                float dz = z - plantedPositions[i].z;
                if (dx * dx + dz * dz < minimumSpacing * minimumSpacing)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            GameObject prefab = prefabs[random.Next(prefabs.Count)];
            GameObject tree = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
            if (tree == null) continue;
            Undo.RegisterCreatedObjectUndo(tree, "Plant Boundary Tree");
            tree.transform.SetParent(treeRoot, false);
            tree.transform.localPosition = new Vector3(x, groundY, z);
            tree.transform.localRotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            float scale = Mathf.Lerp(0.8f, 1.4f, (float)random.NextDouble());
            tree.transform.localScale = prefab.transform.localScale * scale;
            ConfigureTree(tree, instancedMaterials);
            plantedPositions.Add(point);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        foreach (Material material in instancedMaterials)
            if (material != null && material.enableInstancing) AssetDatabase.SaveAssetIfDirty(material);
        Selection.activeGameObject = root;
        Debug.Log("Boundary Forest built with " + plantedPositions.Count + " dead trees, " + fencePieces + " fence pieces, no tree colliders, and tree shadows disabled.", root);
        if (plantedPositions.Count < 140)
            Debug.LogWarning("Only " + plantedPositions.Count + " trees fit after respecting the room, paths, gate, and spacing clearances.", root);
    }

    private static List<GameObject> LoadDeadTreePrefabs()
    {
        List<GameObject> prefabs = new List<GameObject>(TreePrefabPaths.Length);
        for (int i = 0; i < TreePrefabPaths.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TreePrefabPaths[i]);
            if (prefab == null) continue;
            if (prefab.GetComponentsInChildren<Renderer>(true).Length == 0) continue;
            if (prefab.name.IndexOf("Dead", StringComparison.OrdinalIgnoreCase) < 0) continue;
            prefabs.Add(prefab);
        }
        return prefabs;
    }

    private static bool TryGetFenceBounds(GameObject graveyard, out Bounds bounds, out int pieces)
    {
        bounds = new Bounds();
        pieces = 0;
        bool found = false;
        Renderer[] renderers = graveyard.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.gameObject.activeInHierarchy || !HasFenceName(renderer.transform, graveyard.transform)) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
            pieces++;
        }
        if (found) return true;

        Collider[] colliders = graveyard.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider collider = colliders[i];
            if (collider == null || !collider.gameObject.activeInHierarchy ||
                collider.gameObject.name.IndexOf("Invisible Outer Boundary", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (!found) { bounds = collider.bounds; found = true; }
            else bounds.Encapsulate(collider.bounds);
            pieces++;
        }
        if (found) return true;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.gameObject.activeInHierarchy ||
                renderer.gameObject.name.IndexOf("Combined Path Border", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
            pieces++;
        }
        return found;
    }

    private static bool HasFenceName(Transform item, Transform stopAt)
    {
        for (Transform current = item; current != null; current = current.parent)
        {
            if (current.name.IndexOf("Fence", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (current == stopAt) break;
        }
        return false;
    }

    private static List<Bounds> GatherPathExclusions(GameObject graveyard)
    {
        List<Bounds> exclusions = new List<Bounds>();
        Renderer[] renderers = graveyard.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.gameObject.activeInHierarchy) continue;
            string name = renderer.gameObject.name;
            if (name.IndexOf("Path", StringComparison.OrdinalIgnoreCase) < 0) continue;
            Bounds bounds = renderer.bounds;
            ExpandPlanar(ref bounds, 2.5f, 2.5f);
            exclusions.Add(bounds);
        }
        return exclusions;
    }

    private static bool TryMakeExitKeepOut(GameObject graveyard, Bounds fenceBounds, out Bounds keepOut)
    {
        Bounds gateBounds;
        bool found = false;
        gateBounds = new Bounds();
        Renderer[] renderers = graveyard.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.gameObject.activeInHierarchy ||
                renderer.gameObject.name.IndexOf("Exit Gate", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (!found) { gateBounds = renderer.bounds; found = true; }
            else gateBounds.Encapsulate(renderer.bounds);
        }
        if (!found)
        {
            keepOut = new Bounds();
            return false;
        }

        Vector3 gate = gateBounds.center;
        float left = Mathf.Abs(gate.x - fenceBounds.min.x);
        float right = Mathf.Abs(fenceBounds.max.x - gate.x);
        float near = Mathf.Abs(gate.z - fenceBounds.min.z);
        float far = Mathf.Abs(fenceBounds.max.z - gate.z);
        float nearest = Mathf.Min(Mathf.Min(left, right), Mathf.Min(near, far));
        const float reach = 27f;
        const float halfWidth = 10f;
        if (nearest == near)
            keepOut = PlanarBounds(gate.x - halfWidth, gate.x + halfWidth, fenceBounds.min.z - reach, fenceBounds.min.z + 4f);
        else if (nearest == far)
            keepOut = PlanarBounds(gate.x - halfWidth, gate.x + halfWidth, fenceBounds.max.z - 4f, fenceBounds.max.z + reach);
        else if (nearest == left)
            keepOut = PlanarBounds(fenceBounds.min.x - reach, fenceBounds.min.x + 4f, gate.z - halfWidth, gate.z + halfWidth);
        else
            keepOut = PlanarBounds(fenceBounds.max.x - 4f, fenceBounds.max.x + reach, gate.z - halfWidth, gate.z + halfWidth);
        return true;
    }

    private static bool TryGetSceneObjectBounds(GameObject target, out Bounds bounds)
    {
        bounds = new Bounds();
        if (target == null) return false;
        bool found = false;
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            if (!found) { bounds = renderers[i].bounds; found = true; }
            else bounds.Encapsulate(renderers[i].bounds);
        }
        Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] == null) continue;
            if (!found) { bounds = colliders[i].bounds; found = true; }
            else bounds.Encapsulate(colliders[i].bounds);
        }
        return found;
    }

    private static bool InFenceDistanceBand(Vector2 point, Bounds fence)
    {
        float dx = point.x < fence.min.x ? fence.min.x - point.x : point.x > fence.max.x ? point.x - fence.max.x : 0f;
        float dz = point.y < fence.min.z ? fence.min.z - point.y : point.y > fence.max.z ? point.y - fence.max.z : 0f;
        float distance = Mathf.Sqrt(dx * dx + dz * dz);
        return distance >= MinimumFenceGap && distance <= MaximumFenceGap;
    }

    private static bool ContainsPlanar(Bounds bounds, Vector2 point)
    {
        return point.x >= bounds.min.x && point.x <= bounds.max.x && point.y >= bounds.min.z && point.y <= bounds.max.z;
    }

    private static bool InsideAnyBounds(List<Bounds> boundsList, Vector2 point)
    {
        for (int i = 0; i < boundsList.Count; i++)
            if (ContainsPlanar(boundsList[i], point)) return true;
        return false;
    }

    private static Bounds PlanarBounds(float minX, float maxX, float minZ, float maxZ)
    {
        Bounds bounds = new Bounds(new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f),
            new Vector3(Mathf.Max(0f, maxX - minX), 2000f, Mathf.Max(0f, maxZ - minZ)));
        return bounds;
    }

    private static void ExpandPlanar(ref Bounds bounds, float x, float z)
    {
        Vector3 min = bounds.min;
        Vector3 max = bounds.max;
        bounds.SetMinMax(new Vector3(min.x - x, -1000f, min.z - z), new Vector3(max.x + x, 1000f, max.z + z));
    }

    private static void CreateForestGround(Transform parent, Bounds fence, float y, Material sourceMaterial)
    {
        Material material = sourceMaterial;
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader) { name = "Boundary Forest Ground" };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(0.16f, 0.18f, 0.17f));
            if (material.HasProperty("_Color")) material.SetColor("_Color", new Color(0.16f, 0.18f, 0.17f));
        }

        float left = fence.min.x - GroundExtension;
        float right = fence.max.x + GroundExtension;
        float bottom = fence.min.z - GroundExtension;
        float top = fence.max.z + GroundExtension;
        float seam = 0.12f;
        List<Vector3> vertices = new List<Vector3>(16);
        List<int> triangles = new List<int>(24);
        AddQuad(vertices, triangles, left, fence.min.x + seam, bottom, top, y);
        AddQuad(vertices, triangles, fence.max.x - seam, right, bottom, top, y);
        AddQuad(vertices, triangles, fence.min.x, fence.max.x, bottom, fence.min.z + seam, y);
        AddQuad(vertices, triangles, fence.min.x, fence.max.x, fence.max.z - seam, top, y);

        Mesh mesh = new Mesh { name = "Boundary Forest Ground Mesh" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        GameObject ground = new GameObject("Forest Ground Surface");
        Undo.RegisterCreatedObjectUndo(ground, "Create Boundary Forest Ground Surface");
        ground.transform.SetParent(parent, false);
        ground.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = ground.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private static void AddQuad(List<Vector3> vertices, List<int> triangles, float minX, float maxX, float minZ, float maxZ, float y)
    {
        if (maxX <= minX || maxZ <= minZ) return;
        int start = vertices.Count;
        vertices.Add(new Vector3(minX, y, minZ));
        vertices.Add(new Vector3(minX, y, maxZ));
        vertices.Add(new Vector3(maxX, y, maxZ));
        vertices.Add(new Vector3(maxX, y, minZ));
        triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
        triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
    }

    private static float GetGroundY(GameObject graveyard)
    {
        Transform[] children = graveyard.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name.IndexOf("Dead Grass Ground Patch", StringComparison.OrdinalIgnoreCase) < 0) continue;
            Renderer renderer = children[i].GetComponent<Renderer>();
            if (renderer != null) return renderer.bounds.max.y;
        }
        return graveyard.transform.position.y + 0.005f;
    }

    private static Material FindGroundMaterial(GameObject graveyard)
    {
        Transform[] children = graveyard.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name.IndexOf("Dead Grass Ground Patch", StringComparison.OrdinalIgnoreCase) < 0) continue;
            Renderer renderer = children[i].GetComponent<Renderer>();
            if (renderer != null && renderer.sharedMaterial != null) return renderer.sharedMaterial;
        }
        return null;
    }

    private static void ConfigureTree(GameObject tree, HashSet<Material> instancedMaterials)
    {
        Collider[] colliders = tree.GetComponentsInChildren<Collider>(true);
        for (int i = colliders.Length - 1; i >= 0; i--)
            if (colliders[i] != null) Undo.DestroyObjectImmediate(colliders[i]);

        Renderer[] renderers = tree.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Material[] materials = renderer.sharedMaterials;
            for (int m = 0; m < materials.Length; m++)
            {
                Material material = materials[m];
                if (material == null || !instancedMaterials.Add(material) || material.enableInstancing) continue;
                Undo.RecordObject(material, "Enable Boundary Tree GPU Instancing");
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
            }
        }
    }

    private static GameObject FindInScene(Scene scene, string name)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject result = FindInHierarchy(roots[i].transform, name);
            if (result != null) return result;
        }
        return null;
    }

    private static GameObject FindInHierarchy(Transform root, string name)
    {
        if (root.name == name) return root.gameObject;
        for (int i = 0; i < root.childCount; i++)
        {
            GameObject result = FindInHierarchy(root.GetChild(i), name);
            if (result != null) return result;
        }
        return null;
    }
}
