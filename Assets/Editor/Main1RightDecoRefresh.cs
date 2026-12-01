#if UNITY_EDITOR
using Daima;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// main1 右侧三张重复的装饰大图（Image logo3/4/5）换成三块渐变色板，
/// 颜色用页面的蓝 / 青绿 / 靛蓝，带细发光边，数据图表和文字不动。
/// 菜单：Tools/华为杯/main1 右侧装饰图换色板
/// </summary>
[InitializeOnLoad]
public static class Main1RightDecoRefresh
{
    const string PrefKey = "HuaweiBei.Main1RightDeco.v1";
    const string MenuPath = "Tools/华为杯/main1 右侧装饰图换色板";

    static readonly string[] Names = { "Image logo3", "Image logo4", "Image logo5" };

    static readonly Color[] TopColors =
    {
        new Color(0.176f, 0.490f, 1.000f, 0.16f),
        new Color(0.180f, 0.850f, 0.760f, 0.14f),
        new Color(0.486f, 0.545f, 1.000f, 0.14f)
    };

    static readonly Color[] AccentColors =
    {
        new Color(0.310f, 0.788f, 0.941f, 0.85f),
        new Color(0.208f, 0.878f, 0.765f, 0.80f),
        new Color(0.545f, 0.608f, 1.000f, 0.80f)
    };

    static Main1RightDecoRefresh()
    {
        EditorApplication.delayCall += AutoRun;
    }

    [MenuItem(MenuPath)]
    public static void MenuRun()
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
            if (manual) Debug.LogWarning("[Main1Deco] 请先打开 Scenes/SampleScene。");
            return;
        }

        GameObject main1 = FindInScene(scene, "Canvas main1");
        if (main1 == null)
        {
            if (manual) Debug.LogWarning("[Main1Deco] 找不到 Canvas main1。");
            return;
        }

        bool changed = false;

        for (int i = 0; i < Names.Length; i++)
        {
            Transform target = FindChildDeep(main1.transform, Names[i]);
            if (target == null) continue;

            Image image = target.GetComponent<Image>();
            if (image != null && image.enabled)
            {
                image.enabled = false;
                EditorUtility.SetDirty(image);
                changed = true;
            }

            UIRoundRect panel = target.GetComponent<UIRoundRect>();
            if (panel == null) panel = target.gameObject.AddComponent<UIRoundRect>();

            Color top = TopColors[i % TopColors.Length];
            panel.color = top;
            panel.color2 = new Color(top.r, top.g, top.b, 0.012f);
            panel.gradient = true;
            panel.verticalGradient = true;
            panel.radius = 20f;
            panel.borderWidth = 1f;
            panel.borderColor = new Color(top.r, top.g, top.b, 0.22f);
            panel.raycastTarget = false;
            panel.Refresh();
            EditorUtility.SetDirty(panel);

            EnsureAccent(target, AccentColors[i % AccentColors.Length]);
            changed = true;
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorPrefs.SetBool(PrefKey, true);
            Debug.Log("[Main1Deco] main1 右侧三张重复装饰图已换成渐变色板。");
        }
    }

    static void EnsureAccent(Transform parent, Color color)
    {
        Transform existing = parent.Find("Accent");
        if (existing == null)
        {
            GameObject go = new GameObject("Accent", typeof(RectTransform), typeof(CanvasRenderer));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            existing = go.transform;
        }

        RectTransform rt = existing as RectTransform;
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(10f, 0f);
        rt.sizeDelta = new Vector2(3f, 250f);

        UIRoundRect line = existing.GetComponent<UIRoundRect>();
        if (line == null) line = existing.gameObject.AddComponent<UIRoundRect>();

        line.color = color;
        line.color2 = new Color(color.r, color.g, color.b, 0.04f);
        line.gradient = true;
        line.verticalGradient = true;
        line.radius = 1.5f;
        line.raycastTarget = false;
        line.Refresh();
        EditorUtility.SetDirty(line);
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
