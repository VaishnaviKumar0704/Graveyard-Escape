using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ScatterBonesEditor
{
    private const string RootName = "Scattered Bones";
    private const int TargetCount = 70;
    private const float GroundY = 0.005f;
    private const float PathWidth = 4f;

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

    [MenuItem("Tools/Scatter Bones")]
    private static void ScatterBones()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject graveyard = FindObject(scene, "Generated Graveyard");
        if (graveyard == null)
        {
            EditorUtility.DisplayDialog("Scatter Bones", "Open the graveyard scene with its Generated Graveyard first.", "OK");
            return;
        }

        List<GameObject> skullPrefabs = new List<GameObject>();
        List<GameObject> bonePrefabs = new List<GameObject>();
        LoadBonePrefabs(skullPrefabs, bonePrefabs);
        if (skullPrefabs.Count == 0 || bonePrefabs.Count == 0)
        {
            EditorUtility.DisplayDialog("Scatter Bones", "At least one prefab name containing 'skull' and one containing 'bone' must exist under Assets.", "OK");
            return;
        }

        Bounds roomBounds = GetObjectBounds(FindObject(scene, "Generated Room"), 1.0f);
        Bounds towerBounds = GetObjectBounds(FindObject(scene, "Clock Tower"), 1.5f);
        Bounds towerBaseBounds = GetObjectBounds(FindObject(scene, "Clock Tower Base"), 1.5f);
        Bounds gateBounds = GetObjectBounds(FindObject(scene, "ExitGate"), 3f);
        Bounds houseBounds = GetObjectBounds(FindObject(scene, "House"), 1f);
        List<Vector2> positions = ChoosePositions(graveyard.transform.position, roomBounds, houseBounds, towerBounds, towerBaseBounds, gateBounds);
        if (positions.Count < TargetCount)
        {
            EditorUtility.DisplayDialog("Scatter Bones", "Could not find 70 safe ground positions. The existing Scattered Bones group was kept.", "OK");
            return;
        }
        GameObject oldRoot = FindObject(scene, RootName);
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot);
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Scatter Bones");
        root.transform.position = graveyard.transform.position;
        var random = new System.Random(unchecked((int)DateTime.UtcNow.Ticks));
        var usedPrefabs = new Dictionary<string, int>();

        for (int i = 0; i < positions.Count; i++)
        {
            List<GameObject> category = i % 2 == 0 ? skullPrefabs : bonePrefabs;
            GameObject prefab = category[random.Next(category.Count)];
            string prefabPath = AssetDatabase.GetAssetPath(prefab);
            if (!usedPrefabs.ContainsKey(prefabPath)) usedPrefabs[prefabPath] = 0;
            usedPrefabs[prefabPath]++;
            GameObject item = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(item, "Scatter Bone Prop");
            item.name = "Scattered " + prefab.name + " " + (i + 1).ToString("000");
            item.transform.SetParent(root.transform, false);
            Vector2 map = positions[i];
            item.transform.localPosition = new Vector3(-map.x, 0f, -5f - map.y);
            item.transform.localRotation = Quaternion.Euler((float)random.NextDouble() * 360f,
                (float)random.NextDouble() * 360f, (float)random.NextDouble() * 360f);
            float scale = 0.82f + (float)random.NextDouble() * 0.36f;
            item.transform.localScale = Vector3.one * scale;

            Renderer[] renderers = item.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds visualBounds = renderers[0].bounds;
                for (int r = 1; r < renderers.Length; r++) visualBounds.Encapsulate(renderers[r].bounds);
                item.transform.position += Vector3.up * (root.transform.position.y + GroundY - visualBounds.min.y);
            }
            foreach (Collider collider in item.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (Renderer renderer in renderers)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        List<string> usedNames = new List<string>();
        foreach (KeyValuePair<string, int> used in usedPrefabs)
            usedNames.Add(used.Key + " x" + used.Value);
        Debug.Log("Scattered " + positions.Count + " skull/bone props. Prefabs used: " + string.Join(", ", usedNames), root);
    }

    private static void LoadBonePrefabs(List<GameObject> skulls, List<GameObject> bones)
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            bool isSkull = name.IndexOf("skull", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isBone = name.IndexOf("bone", StringComparison.OrdinalIgnoreCase) >= 0;
            if ((!isSkull && !isBone) || !seen.Add(path)) continue;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;
            if (isSkull) skulls.Add(prefab);
            else bones.Add(prefab);
        }
    }

    private static List<Vector2> ChoosePositions(Vector3 graveyardOrigin, Bounds room, Bounds house,
        Bounds tower, Bounds towerBase, Bounds gate)
    {
        var positions = new List<Vector2>(TargetCount);
        var random = new System.Random(unchecked((int)DateTime.UtcNow.Ticks) ^ 0x51C0);
        for (int attempt = 0; attempt < 100000 && positions.Count < TargetCount; attempt++)
        {
            float u = -50.5f + (float)random.NextDouble() * 57f;
            float v = -9.5f + (float)random.NextDouble() * 51f;
            if (NearAnyPath(u, v)) continue;
            if (Mathf.Abs(u + 28.7f) < 6f && v > 37.5f) continue;
            if (Vector2.Distance(new Vector2(u, v), new Vector2(-42f, 34f)) < 5.2f) continue;
            if (Vector2.Distance(new Vector2(u, v), new Vector2(-3.9f, 15.5f)) < 5f) continue;
            Vector3 world = new Vector3(-u, 0.005f, -5f - v) + graveyardOrigin;
            if (ContainsPlanar(room, world) || ContainsPlanar(house, world) || ContainsPlanar(tower, world) ||
                ContainsPlanar(towerBase, world) || ContainsPlanar(gate, world)) continue;
            positions.Add(new Vector2(u, v));
        }
        return positions;
    }

    private static bool NearAnyPath(float u, float v)
    {
        Vector2 point = new Vector2(u, v);
        float clearance = PathWidth * 0.5f + 0.5f;
        for (int p = 0; p < Paths.Length; p++)
            for (int i = 0; i < Paths[p].Length - 1; i++)
            {
                Vector2 a = new Vector2(Paths[p][i].u, Paths[p][i].v);
                Vector2 b = new Vector2(Paths[p][i + 1].u, Paths[p][i + 1].v);
                Vector2 segment = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(point - a, segment) / segment.sqrMagnitude);
                if (Vector2.Distance(point, a + segment * t) < clearance) return true;
            }
        return false;
    }

    private static bool ContainsPlanar(Bounds bounds, Vector3 point)
    {
        if (bounds.size == Vector3.zero) return false;
        return point.x >= bounds.min.x && point.x <= bounds.max.x && point.z >= bounds.min.z && point.z <= bounds.max.z;
    }

    private static Bounds GetObjectBounds(GameObject target, float margin)
    {
        if (target == null) return new Bounds();
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
        bool found = false;
        Bounds bounds = new Bounds(target.transform.position, Vector3.zero);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (!found) { bounds = renderers[i].bounds; found = true; }
            else bounds.Encapsulate(renderers[i].bounds);
        }
        for (int i = 0; i < colliders.Length; i++)
        {
            if (!found) { bounds = colliders[i].bounds; found = true; }
            else bounds.Encapsulate(colliders[i].bounds);
        }
        if (!found) return new Bounds();
        bounds.Expand(new Vector3(margin * 2f, 0f, margin * 2f));
        return bounds;
    }

    private static GameObject FindObject(Scene scene, string objectName)
    {
        if (!scene.IsValid() || !scene.isLoaded) return null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform found = FindTransform(root.transform, objectName);
            if (found != null) return found.gameObject;
        }
        return null;
    }

    private static Transform FindTransform(Transform current, string objectName)
    {
        if (current.name == objectName) return current;
        for (int i = 0; i < current.childCount; i++)
        {
            Transform found = FindTransform(current.GetChild(i), objectName);
            if (found != null) return found;
        }
        return null;
    }
}
