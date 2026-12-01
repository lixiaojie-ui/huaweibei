#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 只把 Canvas main6/AgentPage 的底色和卡片改成半透明玻璃，运行前运行后一致；
/// 不改文字、布局和位置。
/// 菜单：Tools/华为杯/main6 透明背景
/// </summary>
[InitializeOnLoad]
public static class AgentMain6GlassRefresh
{
    const string PrefKey = "HuaweiBei.AgentMain6.Glass.v6";
    const string MenuPath = "Tools/华为杯/main6 透明背景";

    static AgentMain6GlassRefresh()
    {
        EditorApplication.delayCall += AutoRun;
    }

    [MenuItem(MenuPath)]
    public static void MenuRefresh()
    {
        Run(true);
    }

    static void AutoRun()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += AutoRun;
            return;
        }

        if (EditorPrefs.GetBool(PrefKey, false)) return;
        Run(false);
    }

    static void Run(bool manual)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "SampleScene")
        {
            if (manual) Debug.LogWarning("[AgentMain6Glass] 请先打开 Scenes/SampleScene。");
            return;
        }

        GameObject main6 = FindInScene(scene, "Canvas main6");
        Transform page = main6 != null ? FindChildDeep(main6.transform, "AgentPage") : null;
        if (page == null)
        {
            if (manual) Debug.LogWarning("[AgentMain6Glass] 找不到 Canvas main6/AgentPage。");
            return;
        }

        AgentMain6UI.ApplyGlassBackground(page);
        EditorUtility.SetDirty(page.gameObject);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        EditorPrefs.SetBool(PrefKey, true);

        Debug.Log("[AgentMain6Glass] main6 已改为半透明玻璃背景（可看到下方 3D 建筑）。");
    }

    static Transform FindChildDeep(Transform parent, string name)
    {
        if (parent == null) return null;

        Transform[] all = parent.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == name) return all[i];
        }
        return null;
    }

    static GameObject FindInScene(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform found = FindChildDeep(root.transform, name);
            if (found != null) return found.gameObject;
        }
        return null;
    }
}
#endif
