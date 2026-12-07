#if UNITY_EDITOR
using System.Collections.Generic;
using Daima;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 在场景里生成「饲料智慧工厂数字孪生」全局标题（独立 Canvas，编辑模式可见、运行也可见）。
/// 生成后就是普通场景对象，文字/大小/颜色都可以直接在 Hierarchy / Inspector 里改。
/// 只在场景里没有标题时自动生成；手动菜单可强制重建。
/// </summary>
[InitializeOnLoad]
public static class FactoryTitleBuilder
{
    const string RootName = "[FactoryTitle]";
    const string StyleKey = "Huaweibei.FactoryTitle.Style.v2";

    static FactoryTitleBuilder()
    {
        EditorApplication.delayCall += AutoBuild;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += AutoBuild;
        };
    }

    static void AutoBuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += AutoBuild;
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        // 删掉旧版监控页里重复的 MonitorTitle（带黑色底板的那个）
        RemoveLegacyMonitorTitles(scene);

        GameObject existing = FindInScene(scene, RootName);
        if (existing != null)
        {
            // 已有标题：只保证它挂在 Canvas 下面，不覆盖用户改过的文字/大小/颜色
            EnsureInsideCanvas(existing);
            return;
        }

        Build(scene);
    }

    [MenuItem("Tools/华为杯/生成全局标题")]
    static void BuildFromMenu()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        GameObject old = FindInScene(scene, RootName);
        if (old != null)
        {
            // 已存在时只做归位，不覆盖用户自己改过的标题
            EnsureInsideCanvas(old);
            Selection.activeGameObject = old;
            return;
        }

        Build(scene);
    }

    static void Build(Scene scene)
    {
        Font font = DashboardTablesController.LoadBuiltinFont();
        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        if (font == null)
        {
            Debug.LogError("[FactoryTitle] 找不到可用字体");
            return;
        }

        GameObject parentCanvas = GameObject.Find("Canvas");
        GameObject canvasGo = new GameObject(RootName,
            typeof(RectTransform), typeof(Canvas));
        canvasGo.layer = 5;

        if (parentCanvas != null)
        {
            SetNestedUnderCanvas(canvasGo, parentCanvas);
        }
        else
        {
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 250;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
        }

        GameObject root = new GameObject("TitleRoot",
            typeof(RectTransform), typeof(CanvasRenderer));
        root.layer = 5;
        root.transform.SetParent(canvasGo.transform, false);

        RectTransform rootRt = root.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.pivot = new Vector2(0.5f, 0.5f);
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        GameObject textGo = new GameObject("Title",
            typeof(RectTransform), typeof(CanvasRenderer));
        textGo.layer = 5;
        textGo.transform.SetParent(root.transform, false);

        Text title = textGo.AddComponent<Text>();
        title.font = font;
        title.text = "饲料智慧工厂数字孪生";
        title.fontSize = 30;
        title.fontStyle = FontStyle.Bold;
        title.alignment = TextAnchor.MiddleCenter;
        title.color = new Color32(223, 243, 255, 255);
        title.raycastTarget = false;
        title.horizontalOverflow = HorizontalWrapMode.Overflow;
        title.verticalOverflow = VerticalWrapMode.Overflow;

        RectTransform titleRt = textGo.GetComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0.5f, 1f);
        titleRt.anchorMax = new Vector2(0.5f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.anchoredPosition = new Vector2(0f, -16f);
        titleRt.sizeDelta = new Vector2(960f, 48f);

        Shadow shadow = textGo.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0.04f, 0.08f, 0.55f);
        shadow.effectDistance = new Vector2(1f, -1f);

        Selection.activeGameObject = textGo;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[FactoryTitle] 全局标题已生成到场景，可直接修改文字/大小/颜色。");
    }

    /// <summary>一次性把标题样式调轻，和页面里的小字号青色 UI 协调；之后不再覆盖手动修改。</summary>
    static void TryRestyle(GameObject title)
    {
        if (EditorPrefs.GetBool(StyleKey, false)) return;
        EditorPrefs.SetBool(StyleKey, true);

        Transform t = title.transform.Find("TitleRoot/Title");
        Text text = t != null ? t.GetComponent<Text>() : title.GetComponentInChildren<Text>(true);
        if (text == null) return;

        text.fontSize = 30;
        text.fontStyle = FontStyle.Bold;
        text.color = new Color32(223, 243, 255, 255);

        Outline outline = text.GetComponent<Outline>();
        if (outline != null) Object.DestroyImmediate(outline);

        Shadow shadow = text.GetComponent<Shadow>();
        if (shadow == null) shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0.04f, 0.08f, 0.55f);
        shadow.effectDistance = new Vector2(1f, -1f);

        RectTransform rt = text.rectTransform;
        rt.anchoredPosition = new Vector2(0f, -16f);
        rt.sizeDelta = new Vector2(960f, 48f);

        EditorSceneManager.MarkSceneDirty(text.gameObject.scene);
        EditorSceneManager.SaveScene(text.gameObject.scene);
        Debug.Log("[FactoryTitle] 标题样式已调轻，和页面字体协调。");
    }

    static void EnsureInsideCanvas(GameObject title)
    {
        if (title == null) return;
        if (title.transform.parent != null &&
            title.transform.parent.GetComponentInParent<Canvas>() != null)
            return;

        GameObject parentCanvas = GameObject.Find("Canvas");
        if (parentCanvas == null) return;

        SetNestedUnderCanvas(title, parentCanvas);

        // 嵌套 Canvas 上的 CanvasScaler 不生效，移除避免警告
        CanvasScaler scaler = title.GetComponent<CanvasScaler>();
        if (scaler != null) Object.DestroyImmediate(scaler);

        EditorSceneManager.MarkSceneDirty(title.scene);
        EditorSceneManager.SaveScene(title.scene);
        Debug.Log("[FactoryTitle] 已把 [FactoryTitle] 放回 Canvas 节点下。");
    }

    static void SetNestedUnderCanvas(GameObject title, GameObject parentCanvas)
    {
        title.transform.SetParent(parentCanvas.transform, false);

        RectTransform rt = title.GetComponent<RectTransform>();
        if (rt == null) rt = title.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;

        Canvas canvas = title.GetComponent<Canvas>();
        if (canvas == null) canvas = title.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 250;
    }

    /// <summary>删除旧版监控层里重复的标题（MonitorTitle，带黑色底板那套）。</summary>
    static void RemoveLegacyMonitorTitles(Scene scene)
    {
        if (!scene.IsValid()) return;

        var hits = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
            CollectNamed(root.transform, "MonitorTitle", hits);

        if (hits.Count == 0) return;

        for (int i = 0; i < hits.Count; i++)
            if (hits[i] != null) Object.DestroyImmediate(hits[i]);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[FactoryTitle] 已删除监控页里重复的 MonitorTitle。");
    }

    static void CollectNamed(Transform root, string name, List<GameObject> hits)
    {
        if (root == null) return;
        if (root.name == name) hits.Add(root.gameObject);

        for (int i = 0; i < root.childCount; i++)
            CollectNamed(root.GetChild(i), name, hits);
    }

    static GameObject FindInScene(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform found = FindRecursive(root.transform, name);
            if (found != null) return found.gameObject;
        }
        return null;
    }

    static Transform FindRecursive(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindRecursive(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }
}
#endif
