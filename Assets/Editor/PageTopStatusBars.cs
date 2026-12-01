#if UNITY_EDITOR
using Daima;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Canvas main1 / main2 / main4 / main5 顶部信息：纯文字，无背景、无外框、无图标。
///   Pos Y = -30，行高 46；
///   左边：模块名 + 运行摘要；右边：数据更新时间 + 系统在线。
/// 菜单：Tools/华为杯/添加页面顶栏信息行
/// </summary>
[InitializeOnLoad]
public static class PageTopStatusBars
{
    const string PrefKey = "HuaweiBei.PageTopStatusBars.v4";
    const string MenuPath = "Tools/华为杯/添加页面顶栏信息行";
    const string BarName = "__TopStatusBar";

    struct BarInfo
    {
        public string page;
        public string module;
        public string summary;
        public string time;
    }

    static readonly BarInfo[] Bars =
    {
        new BarInfo
        {
            page = "Canvas main1", module = "计划调度",
            summary = "5 条产线 · 综合达成 93.5%",
            time = "数据更新 2026-11-01 11:42:18"
        },
        new BarInfo
        {
            page = "Canvas main2", module = "设备管理",
            summary = "29/37 台运行 · OEE 86.2%",
            time = "数据更新 2026-11-06 11:20:00"
        },
        new BarInfo
        {
            page = "Canvas main4", module = "质量检测",
            summary = "6 个工段 · 一次合格率 98.6%",
            time = "数据更新 2026-11-10 11:42:18"
        },
        new BarInfo
        {
            page = "Canvas main5", module = "安环能耗",
            summary = "28/31 台运行 · 本月用电 18.7 万 kWh",
            time = "数据更新 2026-11-10 11:20:00"
        }
    };

    static readonly Color Ink = new Color(0.933f, 0.973f, 1f, 1f);
    static readonly Color Sub = new Color(0.714f, 0.827f, 0.890f, 1f);
    static readonly Color Accent = new Color(0.498f, 0.847f, 1f, 1f);
    static readonly Color Green = new Color(0.624f, 0.906f, 0.769f, 1f);

    static PageTopStatusBars()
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
            if (manual) Debug.LogWarning("[PageTopBars] 请先打开 Scenes/SampleScene。");
            return;
        }

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (font == null) return;

        bool changed = false;

        for (int i = 0; i < Bars.Length; i++)
        {
            GameObject page = FindInScene(scene, Bars[i].page);
            if (page == null) continue;

            Transform pageT = page.transform;

            HideOldHeader(pageT, Bars[i].page);

            PageClock[] clocks = page.GetComponentsInChildren<PageClock>(true);
            for (int k = 0; k < clocks.Length; k++)
            {
                if (clocks[k] != null && clocks[k].enabled)
                {
                    clocks[k].enabled = false;
                    EditorUtility.SetDirty(clocks[k]);
                    changed = true;
                }
            }

            Transform old = FindChildDeep(pageT, BarName);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
                changed = true;
            }

            CreateBar(pageT, font, Bars[i]);
            changed = true;
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[PageTopBars] 顶栏文字已更新：纯文字、左右分开、无背景（PosY -30）。");
        }

        EditorPrefs.SetBool(PrefKey, true);
    }

    static void HideOldHeader(Transform page, string pageName)
    {
        string[] names;

        if (pageName == "Canvas main4")
        {
            names = new[]
            {
                "__PageSubtitle", "mTagR", "mTagRText", "mHeadRight",
                "qdPageAccent", "qdPageTitle", "qdPageEn", "qdPagePill",
                "qdLiveDot", "qdLiveTx", "qdLiveSub", "qdUpdate"
            };
        }
        else if (pageName == "Canvas main5")
        {
            names = new[]
            {
                "mTagL", "mTagLText", "mHeadLeft", "mHeadRight",
                "mTagR", "mTagRText", "mTitle", "mTitleEn"
            };
        }
        else
        {
            names = new[] { "__PageSubtitle", "mTagR", "mTagRText", "mHeadRight" };
        }

        for (int i = 0; i < names.Length; i++)
        {
            Transform t = FindChildDeep(page, names[i]);
            if (t == null || !t.gameObject.activeSelf) continue;

            t.gameObject.SetActive(false);
            EditorUtility.SetDirty(t.gameObject);
        }
    }

    static void CreateBar(Transform page, Font font, BarInfo info)
    {
        GameObject root = new GameObject(BarName, typeof(RectTransform), typeof(CanvasRenderer));
        root.layer = page.gameObject.layer;
        root.transform.SetParent(page, false);

        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(-72f, 46f);
        rt.anchoredPosition = new Vector2(0f, -30f);   // Pos Y < -25

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 400;

        // 左边：模块名 + 摘要（单独文字，无底框）
        Text module = NewText("Module", root.transform, info.module, 20, Ink,
                              TextAnchor.MiddleLeft, font, FontStyle.Bold);
        SetRect(module.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(100f, 32f));

        Text summary = NewText("Summary", root.transform, info.summary, 15, Sub,
                               TextAnchor.MiddleLeft, font, FontStyle.Normal);
        RectTransform sr = summary.rectTransform;
        sr.anchorMin = new Vector2(0f, 0f);
        sr.anchorMax = new Vector2(1f, 1f);
        sr.offsetMin = new Vector2(120f, 0f);
        sr.offsetMax = new Vector2(-500f, 0f);

        // 右边：时间 + 系统在线（单独文字，无底框）
        Text time = NewText("Time", root.transform, info.time, 15, Accent,
                            TextAnchor.MiddleRight, font, FontStyle.Normal);
        SetRect(time.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f), new Vector2(-104f, 0f), new Vector2(380f, 24f));

        Text status = NewText("Status", root.transform, "系统在线", 13, Green,
                              TextAnchor.MiddleRight, font, FontStyle.Normal);
        SetRect(status.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(76f, 24f));
    }

    static Text NewText(string name, Transform parent, string content, int size,
                        Color color, TextAnchor anchor, Font font, FontStyle style)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.layer = parent != null ? parent.gameObject.layer : 5;
        if (parent != null) go.transform.SetParent(parent, false);

        Text text = go.AddComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = anchor;
        text.fontStyle = style;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        return text;
    }

    static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
                        Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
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
