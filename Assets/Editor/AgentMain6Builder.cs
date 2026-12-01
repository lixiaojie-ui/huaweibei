#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 在编辑器中重建 Canvas main6（统一智能体工作台），并把它烘焙进场景。
/// 只在手动点菜单时执行，不再自动重建，避免覆盖你在场景里手工调过的颜色/文字/布局。
/// 菜单：Tools/华为杯/重建统一智能体页面(main6)
/// </summary>
public static class AgentMain6Builder
{
    const string MenuPath = "Tools/华为杯/重建统一智能体页面(main6)";
    const string FontPath = "Assets/fonts/kniuheiti-medium.ttf";

    static readonly Color PageBackground = Hex("#050D17");

    [MenuItem(MenuPath)]
    public static void RebuildMenu()
    {
        Build(true);
    }

    static void Build(bool manual)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[AgentMain6] Play 模式下不修改场景，请先退出 Play。");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "SampleScene")
        {
            if (manual)
                Debug.LogWarning("[AgentMain6] 请先打开 Scenes/SampleScene，再重建智能体页面。");
            return;
        }

        GameObject main6 = FindInScene(scene, "Canvas main6");
        if (main6 == null)
        {
            if (manual)
                Debug.LogError("[AgentMain6] 当前场景里没有 Canvas main6，无法重建智能体页面。");
            return;
        }

        // 重建时保留已经填好的接口地址和 Key。
        AgentArtsChat oldClient = main6.GetComponentInChildren<AgentArtsChat>(true);
        string oldUrl = oldClient != null ? oldClient.invokeUrl : string.Empty;
        string oldKey = oldClient != null ? oldClient.apiKey : string.Empty;
        string oldUser = oldClient != null ? oldClient.userId : "unity-main6-001";
        string oldName = oldClient != null ? oldClient.displayName : "统一智能体";
        int oldTimeout = oldClient != null ? oldClient.timeoutSeconds : 120;

        main6.SetActive(true);

        for (int i = main6.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = main6.transform.GetChild(i);
            if (child != null) Object.DestroyImmediate(child.gameObject);
        }

        RectTransform mainRect = main6.GetComponent<RectTransform>();
        if (mainRect != null)
        {
            mainRect.localScale = Vector3.one;
            mainRect.anchoredPosition = Vector2.zero;
            mainRect.sizeDelta = Vector2.zero;
        }

        ConfigureCanvasScaler(main6);
        BuildPage(main6, oldUrl, oldKey, oldUser, oldName, oldTimeout);

        Canvas.ForceUpdateCanvases();

        // 运行时由 Button robot / TilePanelSwitcher 打开，保存为隐藏状态。
        main6.SetActive(false);
        EditorUtility.SetDirty(main6);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("[AgentMain6] 统一智能体工作台已重建并保存（矢量界面，无贴图）。\n" +
                  "选中 Canvas main6/AgentPage/AgentClient，填写 Invoke Url 和 Api Key 即可使用。");
    }

    static void ConfigureCanvasScaler(GameObject main6)
    {
        CanvasScaler scaler = main6.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = main6.AddComponent<CanvasScaler>();

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;
    }

    static void BuildPage(GameObject main6, string url, string key, string userId,
                          string displayName, int timeout)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (font == null)
        {
            try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
        }
        if (font == null)
        {
            try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
        }

        GameObject page = NewUI("AgentPage", main6.transform);
        Stretch((RectTransform)page.transform, 0f, 0f, 0f, 0f);

        Image pageImage = page.GetComponent<Image>();
        if (pageImage == null) pageImage = page.AddComponent<Image>();
        pageImage.sprite = null;
        pageImage.color = PageBackground;
        pageImage.raycastTarget = true;

        GameObject clientGo = NewUI("AgentClient", page.transform);
        Stretch((RectTransform)clientGo.transform, 0f, 0f, 0f, 0f);

        AgentArtsChat client = clientGo.AddComponent<AgentArtsChat>();
        client.invokeUrl = url ?? string.Empty;
        client.apiKey = key ?? string.Empty;
        client.userId = string.IsNullOrEmpty(userId) ? "unity-main6-001" : userId;
        client.displayName = string.IsNullOrEmpty(displayName) ? "统一智能体" : displayName;
        client.timeoutSeconds = timeout > 0 ? timeout : 120;
        client.showTestWindow = false;

        AgentMain6Panel panel = page.AddComponent<AgentMain6Panel>();
        panel.agent = client;
        panel.agentName = "统一智能体";
        panel.uiFont = font;

        Canvas.ForceUpdateCanvases();

        AgentMain6Refs refs = AgentMain6UI.Build((RectTransform)page.transform, font);
        AgentMain6UI.ApplyGlassBackground(page.transform);

        Canvas.ForceUpdateCanvases();

        RectTransform pageRect = (RectTransform)page.transform;
        if (pageRect.rect.width > 1f)
            AgentMain6UI.ApplyResponsive(refs, pageRect.rect.width);

        // 编辑状态也烘焙一条欢迎语，让运行前后画面一致。
        GameObject welcome = AgentMain6UI.AddWelcome(
            refs.content, font, panel.agentName,
            panel.welcomeGreeting, panel.welcomeBody, panel.welcomeHint);

        if (welcome != null)
        {
            CanvasGroup welcomeGroup = welcome.GetComponent<CanvasGroup>();
            if (welcomeGroup != null) welcomeGroup.alpha = 1f;
        }

        panel.inputField = refs.input;
        panel.sendButton = refs.sendButton;
        panel.newSessionButton = refs.newSessionButton;
        panel.closeButton = refs.closeButton;
        panel.scroll = refs.scroll;
        panel.content = refs.content;
        panel.statusText = refs.statusText;
        panel.quickButtons = refs.quickButtons;

        Canvas.ForceUpdateCanvases();

        EditorUtility.SetDirty(panel);
        EditorUtility.SetDirty(client);
        EditorUtility.SetDirty(clientGo);
        EditorUtility.SetDirty(page);
    }

    // ---------------- 通用 UI 工具 ----------------

    static GameObject NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.layer = parent != null ? parent.gameObject.layer : 5;
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }

    static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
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

    static Transform FindRecursive(Transform parent, string name)
    {
        if (parent == null) return null;
        if (parent.name == name) return parent;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindRecursive(parent.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }

    static Color Hex(string hex)
    {
        Color color;
        if (!ColorUtility.TryParseHtmlString(hex, out color)) color = Color.white;
        return color;
    }
}
#endif
