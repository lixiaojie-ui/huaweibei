#if UNITY_EDITOR
using Daima;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Canvas main2 设备问题滚动条构建器：
///   · 删除 BtnAlarm 警戒三角按钮及其点击逻辑；
///   · 在 TOP 正下方、左右两块侧栏（Canvas left2 / right2）之间的中间区域常驻一条横向跑马灯，
///     一直显示本页设备出现的问题，无需点击、也没有关闭按钮；
///   · 文字超出滚动条会被 RectMask2D 裁掉，滚进条内才显示；
///   · 同时移除旧版「设备告警中心」整页内容（AlarmOverlay / AlarmRuntime）。
/// 菜单：Tools → 华为杯 → 生成 main2 设备问题滚动条（可重复执行，先删旧再重建）。
/// </summary>
[InitializeOnLoad]
public static class Main2AlarmBuilder
{
    const string PrefKey = "HuaweiBei.Main2AlarmTicker.Built.v6";
    const string ButtonName = "BtnAlarm";
    const string TickerName = "AlarmTicker";
    const string RuntimeName = "AlarmTickerRuntime";
    const string LegacyOverlayName = "AlarmOverlay";
    const string LegacyRuntimeName = "AlarmRuntime";

    // 滚动条尺寸：只占左右侧栏之间的中间区域（左侧栏右边界约 581，右侧栏左边界约 1312）
    // 顶部装饰条像素高度约 96，向上收到 y=93，贴着装饰条下沿
    const float BarWidth = 680f;
    const float BarHeight = 42f;
    const float BarTopOffset = 88f;
    const float BarLeft = -14f;

    // ------------------------------------------------------------- 配色（与 main2 现有风格一致）
    static readonly Color INK = new Color32(207, 238, 251, 255);
    static readonly Color SUB = new Color32(143, 214, 242, 255);
    static readonly Color CYAN = new Color32(47, 196, 255, 255);
    static readonly Color RED = new Color32(255, 107, 112, 255);
    static readonly Color GLASS = new Color32(5, 17, 28, 212);
    static readonly Color GLASS_BOTTOM = new Color32(3, 9, 16, 232);
    static readonly Color LINE = new Color32(47, 196, 255, 70);

    // ------------------------------------------------------------- 设备问题（与 main2 页内数据一致）
    static readonly string[] IssueText =
    {
        "CNC-02 数控加工中心 · 主轴温度 78.6°C，超过阈值 75°C <color=#8FD6F2>（15:04 发生 · 处理中）</color>",
        "HYD-04 液压站 · 液压油位 18.2%，低于下限 25% <color=#8FD6F2>（14:38 发生 · 待处理）</color>",
        "WLD-05 焊接工位 · 焊接电流波动 ±8.4%，超过允许 ±5% <color=#8FD6F2>（13:52 发生 · 处理中）</color>",
        "AGV-07 搬运机器人 · 电池 SOC 低于 15%，已完成换电 <color=#8FD6F2>（12:26 发生 · 已完成）</color>",
        "GRD-04 磨床 · 砂轮剩余寿命 36h，低于预警值 48h <color=#8FD6F2>（重点风险）</color>",
        "CNC-02 主轴轴承磨损，剩余寿命 68h，建议本周安排保养 <color=#8FD6F2>（预测性维护）</color>"
    };

    static Main2AlarmBuilder()
    {
        EditorApplication.delayCall += AutoBuild;
        EditorSceneManager.sceneOpened += OnSceneOpened;

        // 如果编译后马上进了 Play，补一次；运行结束回到编辑模式时也会再试
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += AutoBuild;
        };
    }

    static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        AutoBuild();
    }

    static void AutoBuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += AutoBuild;
            return;
        }

        if (EditorPrefs.GetBool(PrefKey, false)) return;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "SampleScene") return;

        Build(false);
    }

    [MenuItem("Tools/华为杯/生成 main2 设备问题滚动条")]
    static void BuildFromMenu()
    {
        Build(true);
    }

    static void Build(bool manual)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "SampleScene")
        {
            if (manual) Debug.LogWarning("[Main2AlarmTicker] 请先打开 Assets/Scenes/SampleScene。");
            return;
        }

        GameObject main2 = FindDeep(scene, "Canvas main2");
        if (main2 == null)
        {
            Debug.LogError("[Main2AlarmTicker] 找不到 Canvas main2");
            return;
        }

        Font font = LoadFont();
        if (font == null)
        {
            Debug.LogError("[Main2AlarmTicker] 找不到可用字体");
            return;
        }

        RemoveOld(main2.transform);
        BuildTicker(main2.transform, font);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        EditorPrefs.SetBool(PrefKey, true);

        Debug.Log("[Main2AlarmTicker] 设备问题滚动条已常驻显示并保存场景；BtnAlarm 与旧告警页面已移除。");
    }

    // ============================================================= 滚动条

    static void BuildTicker(Transform main2, Font font)
    {
        GameObject barGo = NewUI(TickerName, main2);
        RectTransform bar = barGo.GetComponent<RectTransform>();
        bar.anchorMin = new Vector2(0.5f, 1f);
        bar.anchorMax = new Vector2(0.5f, 1f);
        bar.pivot = new Vector2(0.5f, 1f);
        bar.anchoredPosition = new Vector2(BarLeft, -BarTopOffset);
        bar.sizeDelta = new Vector2(BarWidth, BarHeight);
        bar.SetAsLastSibling();

        AlarmTickerController controller = barGo.AddComponent<AlarmTickerController>();

        // ---------------------------------------------------------- 玻璃底
        GameObject bgGo = NewUI("Bg", bar);
        RectTransform bgRt = bgGo.GetComponent<RectTransform>();
        Stretch(bgRt);

        UIRoundRect bg = bgGo.AddComponent<UIRoundRect>();
        bg.color = GLASS;
        bg.color2 = GLASS_BOTTOM;
        bg.gradient = true;
        bg.verticalGradient = true;
        bg.radius = 8f;
        bg.borderWidth = 1.2f;
        bg.borderColor = LINE;
        bg.raycastTarget = false;

        Fill(bar, "TopLine", 12f, 0f, BarWidth - 24f, 1.5f, new Color32(47, 196, 255, 110));
        Fill(bar, "BottomLine", 12f, BarHeight - 1.5f, BarWidth - 24f, 1.5f,
            new Color32(47, 196, 255, 45));

        // ---------------------------------------------------------- 左侧「告警」标签
        RectTransform tag = At(bar, "Tag", 8f, 8f, 58f, BarHeight - 16f);
        UIRoundRect tagBg = tag.gameObject.AddComponent<UIRoundRect>();
        tagBg.color = new Color32(255, 107, 112, 30);
        tagBg.borderColor = new Color32(255, 107, 112, 130);
        tagBg.borderWidth = 1f;
        tagBg.radius = 5f;
        tagBg.raycastTarget = false;

        Text tagText = T(tag, "Text", "告警", 13, new Color32(255, 168, 168, 255),
            TextAnchor.MiddleCenter, 0f, 0f, 58f, BarHeight - 16f, FontStyle.Bold);
        Stretch(tagText.rectTransform);
        AddShadow(tagText);

        // ---------------------------------------------------------- 滚动视口（超出部分裁掉）
        const float viewportX = 74f;
        const float viewportRight = 14f;
        float viewportW = BarWidth - viewportX - viewportRight;

        RectTransform viewport = At(bar, "Viewport", viewportX, 6f, viewportW, BarHeight - 12f);
        RectMask2D mask = viewport.gameObject.AddComponent<RectMask2D>();
        mask.padding = Vector4.zero;

        GameObject contentGo = NewUI("Content", viewport);
        RectTransform content = contentGo.GetComponent<RectTransform>();
        content.anchorMin = new Vector2(0f, 0f);
        content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 0.5f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        string message = string.Join("　　<color=#FF6B70>●</color>　　", IssueText) + "　　　";

        Text textA = BuildMarqueeText(content, "TextA", message, font);
        Text textB = BuildMarqueeText(content, "TextB", message, font);

        controller.content = content;
        controller.textA = textA;
        controller.textB = textB;
    }

    static Text BuildMarqueeText(Transform parent, string name, string message, Font font)
    {
        GameObject go = NewUI(name, parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(100f, BarHeight - 12f);

        Text text = go.AddComponent<Text>();
        text.font = font;
        text.text = message;
        text.fontSize = 15;
        text.color = INK;
        text.fontStyle = FontStyle.Normal;
        text.alignment = TextAnchor.MiddleLeft;
        text.supportRichText = true;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.lineSpacing = 1f;
        return text;
    }

    // ============================================================= 工具

    static void AddShadow(Text text)
    {
        if (text == null) return;
        Shadow shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
        shadow.effectDistance = new Vector2(1f, -1f);
        shadow.useGraphicAlpha = true;
    }

    static void RemoveOld(Transform main2)
    {
        DestroyIfExists(main2, TickerName);
        DestroyIfExists(main2, RuntimeName);
        DestroyIfExists(main2, LegacyOverlayName);
        DestroyIfExists(main2, LegacyRuntimeName);
        DestroyIfExists(main2, ButtonName);
    }

    static void DestroyIfExists(Transform root, string name)
    {
        Transform found = FindChild(root, name);
        if (found != null) Object.DestroyImmediate(found.gameObject);
    }

    static GameObject NewUI(string name, Transform parent)
    {
        // 必须显式带 CanvasRenderer：UIRoundRect 的 [RequireComponent] 在编辑器
        // AddComponent 时不会自动补，缺了会导致整块 Canvas 重建报错、所有按钮点不动。
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        return go;
    }

    static RectTransform At(Transform parent, string name, float x, float y, float w, float h)
    {
        GameObject go = NewUI(name, parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static Text T(Transform parent, string name, string content, int size, Color color,
                  TextAnchor anchor, float x, float y, float w, float h,
                  FontStyle style = FontStyle.Normal, bool rich = false)
    {
        RectTransform rt = At(parent, name, x, y, w, h);
        Text text = rt.gameObject.AddComponent<Text>();
        text.font = LoadFont();
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.fontStyle = style;
        text.alignment = anchor;
        text.supportRichText = rich;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    static void Fill(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        RectTransform rt = At(parent, name, x, y, w, h);
        Image image = rt.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    static GameObject FindDeep(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform found = FindChild(root.transform, name);
            if (found != null) return found.gameObject;
        }
        return null;
    }

    static Transform FindChild(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChild(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }

    static Font cachedFont;

    static Font LoadFont()
    {
        if (cachedFont != null) return cachedFont;

        cachedFont = DashboardTablesController.LoadBuiltinFont();
        if (cachedFont == null)
            cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return cachedFont;
    }
}
#endif
