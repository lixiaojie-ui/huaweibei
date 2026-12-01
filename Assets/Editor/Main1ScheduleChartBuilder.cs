#if UNITY_EDITOR
using System;
using Daima;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// main1 左下卡片：生产计划排程 - 设备运行阵列图。
/// 按五段工段分行排布设备方块，用颜色区分运行 / 待机 / 检修。
/// 菜单：Tools/华为杯/main1 生产计划排程
/// </summary>
[InitializeOnLoad]
public static class Main1ScheduleChartBuilder
{
    const string PrefKey = "HuaweiBei.Main1ScheduleChart.v22";
    const string MenuPath = "Tools/华为杯/main1 生产计划排程甘特";
    const string CardName = "Image-生产计划排程甘特图";

    const float W = 545.76f;
    const float H = 261.38f;
    const float RowY0 = 56f;
    const float RowH = 30f;
    const float LabelW = 72f;
    const float IconX0 = 96f;
    const float IconW = 50f;
    const float IconGap = 6f;

    static readonly Color Ink = new Color(0.906f, 0.949f, 0.980f, 1f);
    static readonly Color Sub = new Color(0.620f, 0.737f, 0.812f, 1f);
    static readonly Color Dim = new Color(0.570f, 0.680f, 0.760f, 1f);
    static readonly Color Cyan = new Color(0.235f, 0.851f, 1.000f, 1f);
    static readonly Color Kicker = new Color(0.380f, 0.620f, 0.750f, 1f);
    static readonly Color Grid = new Color(0.494f, 0.804f, 0.961f, 0.14f);
    static readonly Color Green = new Color(0.435f, 0.890f, 0.627f, 1f);

    static readonly Color Waiting = new Color(0.427f, 0.557f, 0.651f, 1f);
    static readonly Color Delayed = new Color(1.000f, 0.561f, 0.416f, 1f);

    struct EquipRow
    {
        public string name;
        public string[] codes;
        public int[] states; // 0 运行，1 待机，2 检修
    }

    static readonly EquipRow[] EquipRows =
    {
        new EquipRow
        {
            name = "原料与前处理",
            codes = new[] { "T1", "T2", "T3", "T4" },
            states = new[] { 0, 0, 0, 1 }
        },
        new EquipRow
        {
            name = "一混配料与发酵",
            codes = new[] { "F1", "F2", "F3", "F4", "F5" },
            states = new[] { 0, 0, 0, 0, 2 }
        },
        new EquipRow
        {
            name = "二混配料与混合",
            codes = new[] { "H1", "H2", "H3" },
            states = new[] { 0, 0, 0 }
        },
        new EquipRow
        {
            name = "烘干包装与码垛",
            codes = new[] { "D1", "P1", "P2", "P3", "P4", "S1" },
            states = new[] { 0, 0, 0, 0, 0, 1 }
        },
        new EquipRow
        {
            name = "动力控制与环保",
            codes = new[] { "A1", "E1", "W1" },
            states = new[] { 0, 0, 0 }
        }
    };

    static Font font;

    static Main1ScheduleChartBuilder()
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

        // 不再自动重建：避免覆盖场景中手动调整过的内容，需要时用菜单手动执行。
        return;
    }

    static void Run(bool manual)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "SampleScene")
        {
            if (manual) Debug.LogWarning("[Main1Sch] 请先打开 Scenes/SampleScene。");
            return;
        }

        GameObject main1 = FindInScene(scene, "Canvas main1");
        if (main1 == null)
        {
            if (manual) Debug.LogWarning("[Main1Sch] 找不到 Canvas main1。");
            return;
        }

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (font == null) return;

        Transform oldCard = FindChildDeep(main1.transform, CardName);
        if (oldCard == null) oldCard = FindChildDeep(main1.transform, "Image-生产计划排程甘特");
        if (oldCard == null) oldCard = FindChildDeep(main1.transform, "Image-本周排产计划");
        if (oldCard == null) oldCard = FindChildDeep(main1.transform, "Image-生产进度甘特");
        if (oldCard == null) oldCard = FindChildDeep(main1.transform, "Image-AGV实时调度");
        if (oldCard == null)
        {
            if (manual) Debug.LogWarning("[Main1Sch] 找不到卡片。");
            return;
        }

        Transform title = FindChildDeep(main1.transform, "生产计划排程甘特");
        if (title == null) title = FindChildDeep(main1.transform, "本周排产计划");
        if (title == null) title = FindChildDeep(main1.transform, "生产进度甘特");
        if (title == null) title = FindChildDeep(main1.transform, "AGV实时调度");

        if (title != null)
        {
            Text titleText = title.GetComponent<Text>();
            if (titleText != null)
            {
                titleText.text = "生产计划排程甘特";
                EditorUtility.SetDirty(titleText);
            }
            title.gameObject.name = "生产计划排程甘特";
            title.gameObject.SetActive(false);
            EditorUtility.SetDirty(title.gameObject);
        }

        // 完整删除旧卡片，再按原布局参数创建新的甘特图卡片。
        RectTransform oldRect = oldCard as RectTransform;
        Transform parent = oldCard.parent;
        int siblingIndex = oldCard.GetSiblingIndex();
        int layer = oldCard.gameObject.layer;
        Vector2 anchorMin = oldRect.anchorMin;
        Vector2 anchorMax = oldRect.anchorMax;
        Vector2 anchoredPosition = oldRect.anchoredPosition;
        Vector2 sizeDelta = oldRect.sizeDelta;
        Vector2 pivot = oldRect.pivot;
        Vector3 localPosition = oldCard.localPosition;
        Quaternion localRotation = oldCard.localRotation;
        Vector3 localScale = oldCard.localScale;
        Image oldImage = oldCard.GetComponent<Image>();
        Color cardColor = new Color(0.055f, 0.180f, 0.300f, 0.42f);
        bool raycastTarget = oldImage == null || oldImage.raycastTarget;

        UnityEngine.Object.DestroyImmediate(oldCard.gameObject);

        GameObject cardGo = new GameObject(CardName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        cardGo.layer = layer;
        cardGo.transform.SetParent(parent, false);
        cardGo.transform.SetSiblingIndex(siblingIndex);

        RectTransform cardRect = cardGo.GetComponent<RectTransform>();
        cardRect.anchorMin = anchorMin;
        cardRect.anchorMax = anchorMax;
        cardRect.pivot = pivot;
        cardRect.sizeDelta = sizeDelta;
        cardRect.anchoredPosition = anchoredPosition;
        cardGo.transform.localPosition = localPosition;
        cardGo.transform.localRotation = localRotation;
        cardGo.transform.localScale = localScale;

        Image cardImage = cardGo.GetComponent<Image>();
        cardImage.color = cardColor;
        cardImage.raycastTarget = raycastTarget;

        BuildSchedule(cardGo.transform);

        EditorUtility.SetDirty(cardGo);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        EditorPrefs.SetBool(PrefKey, true);

        Debug.Log("[Main1Sch] 旧卡片已删除，生产计划排程甘特图已按原位置重新创建。");
    }

    static void BuildSchedule(Transform card)
    {
        GameObject rootGo = NewUI("排程甘特内容", card);
        RectTransform root = rootGo.GetComponent<RectTransform>();
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = new Vector2(10f, 10f);
        root.offsetMax = new Vector2(-10f, -10f);

        Color lineColor = new Color(0.35f, 0.75f, 0.95f, 0.30f);

        UIRoundRect mark1 = RR(root, "TitleMark1", Cyan, 0f, 4f, 4f, 14f);
        mark1.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 18f);
        UIRoundRect mark2 = RR(root, "TitleMark2", new Color(Cyan.r, Cyan.g, Cyan.b, 0.65f), 7f, 4f, 3f, 14f);
        mark2.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 18f);
        Text title = Tx(root, "HeadTitle", "生产计划排程 · 设备运行", 18, Ink, 17f, 0f, 340f, 24f,
                        TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.Bold;
        HLine(root, "TitleLine", 0f, 29f, W, lineColor);

        Text hero = Tx(root, "HeroValue", "18/21", 20, Ink, W - 120f, 32f, 120f, 22f,
                       TextAnchor.MiddleRight);
        hero.fontStyle = FontStyle.Bold;
        Tx(root, "HeroLabel", "台设备运行中", 11, Sub, W - 160f, 53f, 160f, 14f,
           TextAnchor.MiddleRight);

        string[] legend = { "运行", "待机", "检修" };
        Color[] legendColors = { Cyan, Waiting, Delayed };
        for (int i = 0; i < legend.Length; i++)
        {
            float x = i * 62f;
            Color lc = legendColors[i];
            RR(root, "LegendSquare" + i, new Color(lc.r, lc.g, lc.b, 0.24f), x, 40f, 8f, 8f);
            Tx(root, "LegendText" + i, legend[i], 10, Sub, x + 13f, 35f, 48f, 17f,
               TextAnchor.MiddleLeft);
        }

        for (int r = 0; r < EquipRows.Length; r++) BuildEquipRow(root, r);

        RR(root, "StatusDot", Delayed, 0f, 219f, 5f, 5f);
        Tx(root, "Status", "设备利用率 86% · 1 台检修（发酵罐 F5）· 2 台待机（T4、S1）", 11, Sub,
           12f, 210f, W - 12f, 18f, TextAnchor.MiddleLeft);
    }

    static void BuildEquipRow(Transform root, int r)
    {
        EquipRow row = EquipRows[r];
        float top = RowY0 + r * RowH;
        int run = 0;

        Tx(root, "Group" + r, row.name, 12, Ink, 0f, top + 5f, LabelW + 8f, 18f, TextAnchor.MiddleLeft);

        for (int e = 0; e < row.states.Length; e++)
        {
            int st = row.states[e];
            if (st == 0) run++;

            Color c = st == 0 ? Cyan : st == 1 ? Waiting : Delayed;
            float a = st == 0 ? 0.20f : st == 1 ? 0.06f : 0.32f;

            UIRoundRect icon = RR(root, "Eq" + r + "_" + e, new Color(c.r, c.g, c.b, a),
                                  IconX0 + e * (IconW + IconGap), top + 5f, IconW, 20f);
            icon.borderWidth = 1f;
            icon.borderColor = new Color(c.r, c.g, c.b, st == 2 ? 0.95f : 0.55f);
            icon.radius = 3f;
            icon.Refresh();

            Tx(icon.rectTransform, "Code", row.codes[e], 11, st == 1 ? Sub : Ink,
               0f, 0f, IconW, 20f, TextAnchor.MiddleCenter);
        }

        Tx(root, "Run" + r, "运行 " + run + "/" + row.states.Length, 11, Sub,
           434f, top + 5f, 100f, 18f, TextAnchor.MiddleLeft);
    }

    static void DestroyChild(Transform parent, string name)
    {
        Transform child = FindChildDeep(parent, name);
        if (child != null) UnityEngine.Object.DestroyImmediate(child.gameObject);
    }

    // ---------------- 工具 ----------------

    static GameObject NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.layer = parent != null ? parent.gameObject.layer : 5;
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }

    static UIRoundRect RR(Transform parent, string name, Color color, float x, float y, float w, float h)
    {
        GameObject go = NewUI(name, parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);

        UIRoundRect rr = go.AddComponent<UIRoundRect>();
        rr.color = color;
        rr.radius = 4f;
        rr.raycastTarget = false;
        return rr;
    }

    static Text Tx(Transform parent, string name, string content, int size, Color color,
                   float x, float y, float w, float h, TextAnchor align)
    {
        GameObject go = NewUI(name, parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);

        Text text = go.AddComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        return text;
    }

    static void HLine(Transform parent, string name, float x, float y, float w, Color color)
    {
        RR(parent, name, color, x, y, w, 1f);
    }

    static void VLine(Transform parent, string name, float x, float y, float h, Color color)
    {
        RR(parent, name, color, x, y, 1f, h);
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
