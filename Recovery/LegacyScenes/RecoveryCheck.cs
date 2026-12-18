using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using BoingKit;
using System.Linq;
using System;

public static class RecoveryCheck
{
    [MenuItem("Tools/Paint Roller/Open start scene")]
    public static void OpenStartScene()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene("Assets/Paint Roll 3D/Scenes/menu.unity");
    }

    [MenuItem("Tools/Paint Roller/Validate project")]
    public static void Validate()
    {
        int missing = 0, bad = 0, tiles = 0, levels = 0;
        void Check(GameObject go)
        {
            var count = go.GetComponentsInChildren<Component>(true).Count(c => !c);
            if (count != 0) Debug.LogError("Missing scripts on " + go.name + ": " + count);
            missing += count;
        }
        foreach (var path in new[] {"menu","LevelLoader"})
        {
            string file = "Assets/Paint Roll 3D/Scenes/" + path + ".unity";
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(file);
            bool loaded = scene.isLoaded;
            if (!loaded) scene = EditorSceneManager.OpenScene(file, OpenSceneMode.Additive);
            try { foreach (var go in scene.GetRootGameObjects()) Check(go); }
            finally { if (!loaded) EditorSceneManager.CloseScene(scene, true); }
        }
        for (int i = 1; i <= LevelSpawner.LastLevel; ++i)
        {
            if (i == LevelSpawner.MissingLevel) continue;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/levels/Level" + i + ".prefab");
            if (!prefab) throw new Exception("Missing Level" + i);
            levels++;
            Check(prefab);
            var player = prefab.GetComponentInChildren<RotateScript>();
            int count = prefab.GetComponentsInChildren<BoingReactorFieldCPUSampler>().Length;
            tiles += count;
            if (!player || !player.Top || !player.Bottom || !player.Child || player.Child.childCount < 2 ||
                !prefab.GetComponentInChildren<spawnObjects>() || !prefab.GetComponentInChildren<Camera>() || count == 0)
            {
                Debug.LogError("Invalid references on " + prefab.name);
                bad++;
            }
            if (i % 10 == 0) EditorUtility.UnloadUnusedAssetsImmediate();
        }
        foreach (var id in AssetDatabase.FindAssets("t:Material",new[]{"Assets"}))
        {
            var path = AssetDatabase.GUIDToAssetPath(id);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat || !mat.shader || mat.shader.name=="Hidden/InternalErrorShader") { Debug.LogError("Check shader " + path); bad++; }
        }
        Debug.Log($"RECOVERY levels={levels} tiles={tiles} missing={missing} invalid={bad}");
        if (missing + bad != 0) throw new Exception("Project validation failed");
    }
}
