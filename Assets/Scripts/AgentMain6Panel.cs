using System.Collections;
using System.Text.RegularExpressions;
using Daima;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Canvas main6（统一智能体工作台）的运行时控制器。
/// 页面在打开时用 AgentMain6UI 整体重建，支持：
///   · 键盘输入（Enter 发送，中文输入法正常使用）
///   · 语音提问（Windows 语音识别，识别结果自动填入/发送）
///   · 语音播报（Windows 自带中文语音）
///   · 右上角 × 关闭，关闭后回到 main1；打开期间隐藏底部导航环。
/// </summary>
[DisallowMultipleComponent]
public class AgentMain6Panel : MonoBehaviour
{
    [Header("接口（可留空，运行时自动查找/沿用场景里的 AgentClient）")]
    public AgentArtsChat agent;

    // 下面这些字段是旧版场景/构建器的序列化接口，保留以兼容旧场景，运行时会被重新赋值。
    [HideInInspector] public InputField inputField;
    [HideInInspector] public Button sendButton;
    [HideInInspector] public Button newSessionButton;
    [HideInInspector] public Button closeButton;
    [HideInInspector] public ScrollRect scroll;
    [HideInInspector] public RectTransform content;
    [HideInInspector] public Text statusText;
    [HideInInspector] public Button[] quickButtons = new Button[0];

    [Header("字体（场景构建器会自动填入，可手动换）")]
    public Font uiFont;

    [Header("文案")]
    public string agentName = "统一智能体";
    public string welcomeGreeting = "你好，我是工厂统一智能体";
    [TextArea(2, 4)]
    public string welcomeBody = AgentMain6ModuleData.WelcomeBody;
    public string welcomeHint = "直接输入文字，或点击输入框右侧麦克风用语音提问。";
    public string statusReadyText = "已连接 AgentArts · Enter 发送 · 语音提问已就绪";
    public string statusThinkingText = "统一智能体正在思考…";
    public string notConfiguredHint = "尚未配置 AgentArts 接口：请选中场景里的 AgentClient，填写 Invoke Url 和 Api Key。";
    public string idleVoiceHint = "语音提问 · 点击输入框右侧麦克风，直接说出你的问题";

    [Header("语音")]
    [Tooltip("语音识别完成后，如果输入框原本为空，直接发送")]
    public bool autoSendVoice = true;

    const string AutoReadPrefsKey = "AgentMain6.AutoRead";
    const int MaxDisplayChars = 8000;
    const int MaxSpeechChars = 500;

    static Font cachedRuntimeFont;
    static readonly Regex Whitespace = new Regex(@"\s+");
    static readonly Regex BoldStar = new Regex(@"\*\*(.*?)\*\*", RegexOptions.Singleline);
    static readonly Regex BoldUnderline = new Regex(@"__(.*?)__", RegexOptions.Singleline);
    static readonly Regex InlineCode = new Regex(@"`([^`]*)`");
    static readonly Regex Heading = new Regex(@"(?m)^\s{0,3}#{1,6}\s*");
    static readonly Regex BlockQuote = new Regex(@"(?m)^\s{0,3}>\s?");
    static readonly Regex CodeFence = new Regex(@"(?m)^\s*```.*$");

    AgentMain6Refs ui;
    AgentVoiceInput voice;
    AgentTtsPlayer tts;

    GameObject[] navigationRoots;

    bool built;
    bool wired;
    bool useBakedLayout;
    bool voiceEventsHooked;
    bool sending;
    bool listening;
    bool autoRead;
    bool suppressVoiceComplete;
    bool voiceGotResult;
    bool notConfiguredShown;
    bool voiceErrorShown;

    string voiceBaseText = string.Empty;
    string voiceHypothesis = string.Empty;
    string lastVoiceAppliedText = string.Empty;

    GameObject typingRow;
    UIRoundRect[] thinkingDots;
    Coroutine thinkingRoutine;

    Text speakingActionLabel;

    float lastResponsiveCheck;

    // ===================================================================== 生命周期

    void Awake()
    {
        if (string.IsNullOrEmpty(agentName)) agentName = "统一智能体";

        CacheNavigationRoots();
        autoRead = PlayerPrefs.GetInt(AutoReadPrefsKey, 1) == 1;

        EnsurePage();
    }

    /// <summary>
    /// 优先使用场景里已经烘焙好的页面（这样在编辑器里改的颜色/文字/布局运行后原样保留）；
    /// 场景里找不到可用页面时，才按代码重建。
    /// </summary>
    void EnsurePage()
    {
        if (built) return;
        built = true;

        if (TryBindBakedPage())
        {
            useBakedLayout = true;
        }
        else
        {
            useBakedLayout = false;
            ConfigureCanvasScaler();
            RebuildPage();
        }

        EnsureVoiceTools();
        WireUI();
        SyncLegacyReferences();
        ApplyInitialVisuals();
    }

    void OnEnable()
    {
        SetNavigationVisible(false);

        if (ui == null) EnsurePage();
        if (ui == null) return;

        sending = false;
        listening = false;
        StopThinking();
        RemoveTyping();
        SetBusyUI(false);
        AgentMain6UI.SetMicListening(ui, false);

        SetStatus(statusReadyText, AgentMain6UI.TextMuted);
        RefreshOnline();
        RefreshVoiceAvailability();
        AgentMain6UI.SetTtsStyle(ui, autoRead);

        if (ui.pageGroup != null && !useBakedLayout) ui.pageGroup.alpha = 0f;
        StartCoroutine(CoOpenPage());
    }

    void OnDisable()
    {
        sending = false;
        StopThinking();
        RemoveTyping();
        StopVoice(false);
        StopSpeaking(false);
        SetBusyUI(false);
        SetNavigationVisible(true);
    }

    void OnDestroy()
    {
        StopVoice(false);
        StopSpeaking(false);
    }

    void Update()
    {
        if (ui == null) return;

        AnimateThinkingDots();

        if (listening)
        {
            AgentMain6UI.AnimateListening(ui, true, Time.unscaledTime);
        }

        HandleEnterSend();
        PollTts();

        if (Time.unscaledTime - lastResponsiveCheck > 0.5f)
        {
            lastResponsiveCheck = Time.unscaledTime;
            ApplyResponsive();
        }
    }

    // ===================================================================== 页面构建

    void ConfigureCanvasScaler()
    {
        CanvasScaler scaler = GetComponentInParent<CanvasScaler>();
        if (scaler == null) return;

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;
    }

    void RebuildPage()
    {
        AgentArtsChat existing = agent;
        if (existing == null) existing = GetComponentInChildren<AgentArtsChat>(true);

        string url = existing != null ? existing.invokeUrl : string.Empty;
        string key = existing != null ? existing.apiKey : string.Empty;
        string userId = existing != null ? existing.userId : "unity-main6-001";
        string display = existing != null ? existing.displayName : agentName;
        int timeout = existing != null ? existing.timeoutSeconds : 120;

        // 清掉旧版页面（旧 AgentClient / 旧输入框等），保留 AgentPage 本身和它的背景 Image。
        // 先隐藏再 Destroy：避免在点击导航按钮的事件里 DestroyImmediate，也避免旧 UI 闪一下。
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child == null) continue;
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        // 新的 AgentArts 客户端（沿用原来填好的接口地址和 Key）
        GameObject clientGo = new GameObject("AgentClient", typeof(RectTransform));
        clientGo.transform.SetParent(transform, false);
        RectTransform clientRect = clientGo.GetComponent<RectTransform>();
        clientRect.anchorMin = Vector2.zero;
        clientRect.anchorMax = Vector2.one;
        clientRect.offsetMin = Vector2.zero;
        clientRect.offsetMax = Vector2.zero;

        AgentArtsChat client = clientGo.AddComponent<AgentArtsChat>();
        client.invokeUrl = url ?? string.Empty;
        client.apiKey = key ?? string.Empty;
        client.userId = string.IsNullOrEmpty(userId) ? "unity-main6-001" : userId;
        client.displayName = string.IsNullOrEmpty(display) ? agentName : display;
        client.timeoutSeconds = timeout > 0 ? timeout : 120;
        client.showTestWindow = false;
        agent = client;

        Font font = ResolveRuntimeFont();
        ui = AgentMain6UI.Build((RectTransform)transform, font);
    }

    void EnsureVoiceTools()
    {
        if (voice == null)
        {
            voice = GetComponent<AgentVoiceInput>();
            if (voice == null) voice = gameObject.AddComponent<AgentVoiceInput>();

            if (!voiceEventsHooked)
            {
                voiceEventsHooked = true;
                voice.Hypothesis += OnVoiceHypothesis;
                voice.FinalResult += OnVoiceResult;
                voice.Failed += OnVoiceFailed;
                voice.ListeningChanged += OnVoiceListeningChanged;
            }
        }

        if (tts == null)
        {
            tts = GetComponent<AgentTtsPlayer>();
            if (tts == null) tts = gameObject.AddComponent<AgentTtsPlayer>();
        }
    }

    void ApplyInitialVisuals()
    {
        if (ui == null) return;

        AgentMain6UI.SetTtsStyle(ui, autoRead);
        AgentMain6UI.SetOnlineStyle(ui, agent != null && agent.HasConfig);
        AgentMain6UI.SetVoiceReady(ui, voice != null && voice.IsSupported);
        AgentMain6UI.SetMicListening(ui, false);
        AgentMain6UI.ApplyGlassBackground(transform);
    }

    /// <summary>把场景里已经烘焙好的页面接到运行时逻辑上（不重建、不覆盖手工修改）。</summary>
    bool TryBindBakedPage()
    {
        InputField bakedInput = FindComponent<InputField>("InputField");
        Button bakedSend = FindComponent<Button>("SendButton");
        Button bakedClose = FindComponent<Button>("CloseButton");
        ScrollRect bakedScroll = FindComponent<ScrollRect>("ScrollView");

        if (bakedInput == null || bakedSend == null || bakedClose == null ||
            bakedScroll == null || bakedScroll.content == null)
            return false;

        if (agent == null) agent = GetComponentInChildren<AgentArtsChat>(true);
        if (agent == null)
        {
            GameObject clientGo = new GameObject("AgentClient", typeof(RectTransform));
            clientGo.transform.SetParent(transform, false);
            agent = clientGo.AddComponent<AgentArtsChat>();
            agent.showTestWindow = false;
        }

        AgentMain6Refs r = new AgentMain6Refs();
        r.scroll = bakedScroll;
        r.content = bakedScroll.content;
        r.input = bakedInput;
        r.inputBg = bakedInput.GetComponent<UIRoundRect>();
        r.sendButton = bakedSend;
        r.sendGroup = bakedSend.GetComponent<CanvasGroup>();
        r.sendLabel = FindTextUnder(bakedSend.transform, "Label");
        r.closeButton = bakedClose;

        r.newSessionButton = FindComponent<Button>("NewSessionButton");
        if (r.newSessionButton != null)
            r.newSessionGroup = r.newSessionButton.GetComponent<CanvasGroup>();

        r.ttsButton = FindComponent<Button>("TtsButton");
        if (r.ttsButton != null)
        {
            r.ttsBg = r.ttsButton.GetComponent<UIRoundRect>();
            r.ttsDot = FindRoundUnder(r.ttsButton.transform, "Dot");
            r.ttsLabel = FindTextUnder(r.ttsButton.transform, "Label");
        }

        Transform online = FindChild("OnlineStatus");
        if (online != null)
        {
            r.onlineDot = FindRoundUnder(online, "Dot");
            r.onlineLabel = FindTextUnder(online, "Label");
        }

        r.micButton = FindComponent<Button>("MicButton");
        if (r.micButton != null)
        {
            r.micBg = r.micButton.GetComponent<UIRoundRect>();
            r.micLabel = FindTextUnder(r.micButton.transform, "MicLabel");

            Transform glyph = FindChildUnder(r.micButton.transform, "MicGlyph");
            if (glyph != null) r.micGlyphs = glyph.GetComponentsInChildren<UIRoundRect>(true);
        }

        var pulseRects = new System.Collections.Generic.List<RectTransform>();
        var pulseGroups = new System.Collections.Generic.List<CanvasGroup>();
        for (int i = 0; i < 2; i++)
        {
            Transform pulse = FindChild("MicPulse" + i);
            if (pulse == null) continue;
            pulseRects.Add(pulse as RectTransform);
            pulseGroups.Add(pulse.GetComponent<CanvasGroup>());
        }
        r.micPulseRects = pulseRects.ToArray();
        r.micPulseGroups = pulseGroups.ToArray();

        Transform voiceBar = FindChild("VoiceBar");
        if (voiceBar != null)
        {
            r.voiceBarBg = voiceBar.GetComponent<UIRoundRect>();
            r.voiceHint = FindTextUnder(voiceBar, "VoiceHint");

            var waves = new System.Collections.Generic.List<UIRoundRect>();
            for (int i = 0; i < 5; i++)
            {
                UIRoundRect wave = FindRoundUnder(voiceBar, "Wave" + i);
                if (wave != null) waves.Add(wave);
            }
            r.waveBars = waves.ToArray();
        }

        r.statusText = FindComponent<Text>("StatusText");
        r.rightHint = FindComponent<Text>("RightHint");
        r.chatCard = FindChild("ChatCard") as RectTransform;
        r.reportPanel = FindChild("ReportPanel") as RectTransform;
        r.reportDailyButton = FindComponent<Button>("ReportDailyButton");
        r.reportWeeklyButton = FindComponent<Button>("ReportWeeklyButton");

        var quickButtons = new System.Collections.Generic.List<Button>();
        var quickQuestions = new System.Collections.Generic.List<string>();
        for (int i = 0; i < 8; i++)
        {
            Button chip = FindComponent<Button>("QuickChip" + i);
            if (chip == null) chip = FindComponent<Button>("QuickButton" + i);
            if (chip == null) continue;

            Text label = chip.GetComponentInChildren<Text>(true);
            string question = label != null ? label.text : string.Empty;
            if (string.IsNullOrEmpty(question) && i < AgentMain6UI.DefaultQuestions.Length)
                question = AgentMain6UI.DefaultQuestions[i];
            if (string.IsNullOrEmpty(question)) continue;

            quickButtons.Add(chip);
            quickQuestions.Add(question);
        }

        r.quickButtons = quickButtons.ToArray();
        r.quickQuestions = quickQuestions.ToArray();
        r.quickBgs = new UIRoundRect[quickButtons.Count];
        for (int i = 0; i < quickButtons.Count; i++)
            r.quickBgs[i] = quickButtons[i].GetComponent<UIRoundRect>();

        Transform contentRoot = FindChild("ContentRoot");
        if (contentRoot != null) r.pageGroup = contentRoot.GetComponent<CanvasGroup>();
        else r.pageGroup = GetComponent<CanvasGroup>();

        Text anyText = GetComponentInChildren<Text>(true);
        r.font = anyText != null ? anyText.font : null;
        if (r.font == null) r.font = ResolveRuntimeFont();

        // 把场景里手改过的欢迎语读回来，点击“新会话”时也不会变回旧文案。
        Text greetingText = FindComponent<Text>("Greeting");
        if (greetingText != null && !string.IsNullOrEmpty(greetingText.text))
            welcomeGreeting = greetingText.text;

        Text bodyText = FindComponent<Text>("Body");
        if (bodyText != null && !string.IsNullOrEmpty(bodyText.text))
            welcomeBody = bodyText.text;

        Text hintText = FindComponent<Text>("Hint");
        if (hintText != null && !string.IsNullOrEmpty(hintText.text))
            welcomeHint = hintText.text;

        ui = r;
        return true;
    }

    Transform FindChild(string name)
    {
        Transform[] all = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == name) return all[i];
        }
        return null;
    }

    T FindComponent<T>(string name) where T : Component
    {
        Transform found = FindChild(name);
        return found != null ? found.GetComponent<T>() : null;
    }

    static Transform FindChildUnder(Transform parent, string name)
    {
        if (parent == null) return null;

        Transform[] all = parent.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == name) return all[i];
        }
        return null;
    }

    static Text FindTextUnder(Transform parent, string name)
    {
        Transform found = FindChildUnder(parent, name);
        return found != null ? found.GetComponent<Text>() : null;
    }

    static UIRoundRect FindRoundUnder(Transform parent, string name)
    {
        Transform found = FindChildUnder(parent, name);
        return found != null ? found.GetComponent<UIRoundRect>() : null;
    }

    void WireUI()
    {
        if (wired || ui == null) return;
        wired = true;

        if (ui.sendButton != null) ui.sendButton.onClick.AddListener(SendCurrent);
        if (ui.micButton != null) ui.micButton.onClick.AddListener(ToggleVoice);
        if (ui.newSessionButton != null) ui.newSessionButton.onClick.AddListener(NewSession);
        if (ui.closeButton != null) ui.closeButton.onClick.AddListener(Close);
        if (ui.ttsButton != null) ui.ttsButton.onClick.AddListener(ToggleAutoRead);
        if (ui.reportDailyButton != null) ui.reportDailyButton.onClick.AddListener(GenerateDailyReport);
        if (ui.reportWeeklyButton != null) ui.reportWeeklyButton.onClick.AddListener(GenerateWeeklyReport);
        if (ui.input != null) ui.input.onEndEdit.AddListener(OnInputEndEdit);

        if (ui.quickButtons == null || ui.quickQuestions == null) return;

        for (int i = 0; i < ui.quickButtons.Length && i < ui.quickQuestions.Length; i++)
        {
            Button button = ui.quickButtons[i];
            if (button == null) continue;

            string question = ui.quickQuestions[i];
            button.onClick.AddListener(() => Ask(question));
        }
    }

    void SyncLegacyReferences()
    {
        if (ui == null) return;

        inputField = ui.input;
        sendButton = ui.sendButton;
        newSessionButton = ui.newSessionButton;
        closeButton = ui.closeButton;
        scroll = ui.scroll;
        content = ui.content;
        statusText = ui.statusText;
        quickButtons = ui.quickButtons;
    }

    Font ResolveRuntimeFont()
    {
        if (uiFont != null) return uiFont;
        if (cachedRuntimeFont != null) return cachedRuntimeFont;
        cachedRuntimeFont = AgentMain6UI.CreateFont();
        return cachedRuntimeFont;
    }

    IEnumerator CoOpenPage()
    {
        yield return null;

        if (ui == null) yield break;

        Canvas.ForceUpdateCanvases();

        if (!useBakedLayout && ui.content != null && ui.content.childCount == 0)
            ShowWelcome();

        if (!useBakedLayout) ApplyResponsive();
        RefreshVoiceAvailability();
        ScrollToBottom();

        if (!useBakedLayout && ui.pageGroup != null)
            StartCoroutine(CoFade(ui.pageGroup, 0f, 1f, 0.22f));

        FocusInput();
    }

    IEnumerator CoFade(CanvasGroup group, float from, float to, float duration)
    {
        if (group == null) yield break;

        float elapsed = 0f;
        group.alpha = from;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            if (group == null) yield break;
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        if (group != null) group.alpha = to;
    }

    void ApplyResponsive()
    {
        if (useBakedLayout) return;
        if (ui == null || ui.reportPanel == null) return;

        RectTransform page = transform as RectTransform;
        float width = page != null ? page.rect.width : 1920f;
        if (width <= 1f) width = 1920f;

        bool wantReport = width >= 1500f;
        if (ui.reportPanel.gameObject.activeSelf != wantReport)
            AgentMain6UI.ApplyResponsive(ui, width);
    }

    // ===================================================================== 输入与发送

    void HandleEnterSend()
    {
        if (sending || ui == null || ui.input == null) return;
        if (!ui.input.isFocused) return;

        // 中文输入法正在选词时，回车是上屏，不发送。
        if (!string.IsNullOrEmpty(Input.compositionString)) return;

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            SendCurrent();
    }

    // 兼容单行 InputField：回车会触发 onEndEdit；新版多行输入框走上面的 Update。
    void OnInputEndEdit(string value)
    {
        if (sending) return;
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            SendCurrent();
    }

    public void SendCurrent()
    {
        if (sending || ui == null || ui.input == null) return;

        string question = CleanQuestion(ui.input.text);
        if (question.Length == 0)
        {
            SetStatus("请先输入问题，或点击麦克风说话。", AgentMain6UI.TextMuted);
            FocusInput();
            return;
        }

        ui.input.text = string.Empty;
        StartCoroutine(CoStripStrayNewline());
        Ask(question);
    }

    IEnumerator CoStripStrayNewline()
    {
        yield return null;
        if (ui == null || ui.input == null) yield break;
        if (ui.input.text != null && ui.input.text.Trim().Length == 0)
            ui.input.text = string.Empty;
    }

    /// <summary>发送一个问题；快捷提问和语音识别都走这里。</summary>
    public void Ask(string question)
    {
        if (sending) return;
        if (ui == null) EnsurePage();
        if (ui == null) return;

        string q = CleanQuestion(question);
        if (q.Length == 0) return;

        if (agent == null) agent = GetComponentInChildren<AgentArtsChat>(true);

        if (agent == null || !agent.HasConfig)
        {
            ShowNotConfigured();
            return;
        }

        StopVoice(false);
        StopSpeaking(false);
        SetVoiceBar(idleVoiceHint, AgentMain6UI.TextMuted);

        AgentMain6UI.AddUser(ui.content, ui.font, q);
        ScrollToBottom();

        sending = true;
        SetBusyUI(true);
        SetStatus(statusThinkingText, AgentMain6UI.TextSub);
        typingRow = AgentMain6UI.AddThinking(ui.content, ui.font, agentName, out thinkingDots);
        StartThinking();
        ScrollToBottom();

        agent.Send(q,
            answer =>
            {
                if (this == null) return;

                RemoveTyping();
                FinishSending();

                string display = ToDisplayText(answer);
                if (string.IsNullOrEmpty(display)) display = "（智能体没有返回内容）";
                AddAiMessage(display);
            },
            error =>
            {
                if (this == null) return;

                RemoveTyping();
                FinishSending();
                AddNotice("请求失败：" + error, true);
                SetStatus("请求失败，请检查网络或接口配置后重试。", AgentMain6UI.Red);
            });
    }

    void AddAiMessage(string display)
    {
        if (ui == null || string.IsNullOrEmpty(display)) return;

        AgentMain6UI.AddAi(ui.content, ui.font, agentName, display, OnSpeakAction, OnCopyAction);
        ScrollToBottom();

        if (autoRead) SpeakOrStop(display, null);
    }

    void FinishSending()
    {
        sending = false;
        StopThinking();
        SetBusyUI(false);
        SetStatus(statusReadyText, AgentMain6UI.TextMuted);
        if (!listening) SetVoiceBar(idleVoiceHint, AgentMain6UI.TextMuted);
        FocusInput();
    }

    void SetBusyUI(bool busy)
    {
        sending = busy;
        if (ui == null) return;

        if (ui.sendButton != null) ui.sendButton.interactable = !busy;
        if (ui.sendGroup != null) ui.sendGroup.alpha = busy ? 0.5f : 1f;

        bool micOk = voice != null && voice.IsSupported;
        if (ui.micButton != null) ui.micButton.interactable = !busy && micOk;

        if (ui.newSessionButton != null) ui.newSessionButton.interactable = !busy;
        if (ui.newSessionGroup != null) ui.newSessionGroup.alpha = busy ? 0.5f : 1f;
    }

    void StartThinking()
    {
        StopThinking();
        thinkingRoutine = StartCoroutine(CoThinking());
    }

    void StopThinking()
    {
        if (thinkingRoutine != null)
        {
            StopCoroutine(thinkingRoutine);
            thinkingRoutine = null;
        }

        thinkingDots = null;
    }

    IEnumerator CoThinking()
    {
        float start = Time.unscaledTime;
        int last = -1;

        while (sending)
        {
            int seconds = Mathf.FloorToInt(Time.unscaledTime - start);
            if (seconds != last)
            {
                last = seconds;
                SetStatus(seconds <= 0 ? statusThinkingText : statusThinkingText + "  " + seconds + "s",
                          AgentMain6UI.TextSub);
            }
            yield return null;
        }
    }

    void RemoveTyping()
    {
        if (typingRow != null)
        {
            Destroy(typingRow);
            typingRow = null;
        }
        thinkingDots = null;
    }

    void AnimateThinkingDots()
    {
        if (thinkingDots == null) return;

        for (int i = 0; i < thinkingDots.Length; i++)
        {
            UIRoundRect dot = thinkingDots[i];
            if (dot == null) continue;

            float phase = Mathf.Sin(Time.unscaledTime * 4.2f - i * 0.8f);
            Color color = AgentMain6UI.AccentSoft;
            color.a = 0.22f + 0.78f * Mathf.Clamp01(phase);
            dot.SetFill(color);
        }
    }

    void ShowWelcome()
    {
        if (ui == null || ui.content == null) return;

        AgentMain6UI.AddWelcome(ui.content, ui.font, agentName, welcomeGreeting, welcomeBody, welcomeHint);
        ScrollToBottom();
    }

    public void NewSession()
    {
        if (sending)
        {
            SetStatus("上一条回答还在处理中，请稍候再新建会话。", AgentMain6UI.Amber);
            return;
        }

        StopVoice(false);
        StopSpeaking(false);

        if (agent != null) agent.NewSession();

        if (ui != null && ui.content != null)
        {
            for (int i = ui.content.childCount - 1; i >= 0; i--)
                Destroy(ui.content.GetChild(i).gameObject);
        }

        typingRow = null;
        thinkingDots = null;

        SetStatus(statusReadyText, AgentMain6UI.TextMuted);
        SetVoiceBar(idleVoiceHint, AgentMain6UI.TextMuted);
        StartCoroutine(CoShowWelcomeNextFrame());
        FocusInput();
    }

    IEnumerator CoShowWelcomeNextFrame()
    {
        yield return null;
        if (ui == null || ui.content == null) yield break;
        Canvas.ForceUpdateCanvases();
        if (ui.content.childCount == 0) ShowWelcome();
    }

    public void Close()
    {
        StopVoice(false);
        StopSpeaking(false);

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
            canvas.gameObject.SetActive(false);
        else if (transform.parent != null)
            transform.parent.gameObject.SetActive(false);

        // 回到第一页，避免看起来所有页面都被关掉。
        TilePanelSwitcher.OpenPage(1);
    }

    void ShowNotConfigured()
    {
        SetStatus("AgentArts 接口未配置", AgentMain6UI.Amber);
        AgentMain6UI.SetOnlineStyle(ui, false);

        if (notConfiguredShown) return;
        notConfiguredShown = true;
        AddNotice(notConfiguredHint, false);
    }

    void AddNotice(string text, bool error)
    {
        if (ui == null || string.IsNullOrEmpty(text)) return;
        AgentMain6UI.AddNotice(ui.content, ui.font, text, error);
        ScrollToBottom();
    }

    void GenerateDailyReport()
    {
        if (sending)
        {
            SetStatus("正在等待回答，请稍候再生成日报。", AgentMain6UI.Amber);
            return;
        }

        Ask("请根据计划调度、设备管理、质量检测、安环能耗大屏的数据，生成一份今日日报，包含关键指标、异常闭环情况和明日建议。");
    }

    void GenerateWeeklyReport()
    {
        if (sending)
        {
            SetStatus("正在等待回答，请稍候再生成周报。", AgentMain6UI.Amber);
            return;
        }

        Ask("请根据计划调度、设备管理、质量检测、安环能耗大屏的数据，生成一份本周周报，包含关键指标、异常闭环情况、趋势分析和下周建议。");
    }

    /// <summary>把 main6 右侧摘要/日报周报的文字更新为 main1~main5 的四个模块数据。</summary>
    void RefreshModuleData()
    {
        if (ui == null) return;

        welcomeBody = AgentMain6ModuleData.WelcomeBody;

        Text subtitle = FindComponent<Text>("Subtitle");
        if (subtitle != null) subtitle.text = AgentMain6ModuleData.HeaderSubtitle;

        Text welcome = FindComponent<Text>("Body");
        if (welcome != null) welcome.text = AgentMain6ModuleData.WelcomeBody;

        Transform tag = FindChild("ReportTag");
        Text tagText = tag != null ? FindTextUnder(tag, "Text") : null;
        if (tagText != null) tagText.text = AgentMain6ModuleData.ReportTag;

        Text reportSub = FindComponent<Text>("ReportSub");
        if (reportSub != null) reportSub.text = AgentMain6ModuleData.ReportSub;

        for (int i = 0; i < AgentMain6ModuleData.Headers.Length; i++)
        {
            Text header = FindComponent<Text>("H" + i);
            if (header != null) header.text = AgentMain6ModuleData.Headers[i];
        }

        for (int i = 0; i < AgentMain6ModuleData.Rows.GetLength(0); i++)
        {
            Transform row = FindChild("ReportRow" + i);
            if (row == null) continue;

            SetTextUnder(row, "Label", AgentMain6ModuleData.Rows[i, 0], AgentMain6UI.TextSub);
            SetTextUnder(row, "Today", AgentMain6ModuleData.Rows[i, 1], AgentMain6UI.TextMain);
            SetTextUnder(row, "Week", AgentMain6ModuleData.Rows[i, 2], AgentMain6UI.TextMain);

            Text trend = FindTextUnder(row, "Trend");
            if (trend != null)
            {
                trend.text = AgentMain6ModuleData.Rows[i, 3];
                trend.color = AgentMain6ModuleData.Good[i]
                    ? AgentMain6UI.Green
                    : AgentMain6UI.Amber;
            }

            UIRoundRect dot = FindRoundUnder(row, "Dot");
            if (dot != null) dot.SetFill(AgentMain6ModuleData.DotColors[i]);
        }

        RefreshModuleCard("DailyCard", AgentMain6ModuleData.DailyLines);
        RefreshModuleCard("WeeklyCard", AgentMain6ModuleData.WeeklyLines);
    }

    void RefreshModuleCard(string cardName, string[] lines)
    {
        Transform card = FindChild(cardName);
        if (card == null) return;

        for (int i = 0; i < lines.Length; i++)
        {
            Text line = FindTextUnder(card, "Line" + i);
            if (line != null) line.text = lines[i];
        }

        Text footer = FindTextUnder(card, "Footer");
        if (footer != null) footer.text = AgentMain6ModuleData.CardFooter;
    }

    static void SetTextUnder(Transform parent, string name, string text, Color color)
    {
        Text label = FindTextUnder(parent, name);
        if (label == null) return;
        label.text = text;
        label.color = color;
    }

    void SetStatus(string message, Color color)
    {
        if (ui == null || ui.statusText == null) return;
        ui.statusText.text = message ?? string.Empty;
        ui.statusText.color = color;
    }

    void FocusInput()
    {
        if (ui == null || ui.input == null) return;
        if (!ui.input.gameObject.activeInHierarchy) return;

        ui.input.ActivateInputField();
        ui.input.caretPosition = ui.input.text != null ? ui.input.text.Length : 0;
    }

    void ScrollToBottom()
    {
        if (ui == null || ui.scroll == null || !isActiveAndEnabled) return;
        StartCoroutine(CoScrollToBottom());
    }

    IEnumerator CoScrollToBottom()
    {
        yield return null;
        if (ui == null || ui.scroll == null) yield break;
        Canvas.ForceUpdateCanvases();
        ui.scroll.verticalNormalizedPosition = 0f;
    }

    void RefreshOnline()
    {
        if (ui == null) return;

        bool online = agent != null && agent.HasConfig;
        AgentMain6UI.SetOnlineStyle(ui, online);

        if (!online)
            SetStatus("AgentArts 接口未配置，请在 AgentClient 上填写 Invoke Url 和 Api Key。",
                      AgentMain6UI.Amber);
    }

    // ===================================================================== 语音提问

    void ToggleVoice()
    {
        if (sending)
        {
            SetStatus("正在等待回答，请稍后再使用语音。", AgentMain6UI.Amber);
            return;
        }

        if (listening)
        {
            StopVoice(true);
            return;
        }

        if (voice == null) return;

        if (!voice.IsSupported)
        {
            SetStatus("当前系统不支持语音识别，可直接输入文字。", AgentMain6UI.Amber);
            RefreshVoiceAvailability();
            return;
        }

        StopSpeaking(false);

        if (ui.input != null) ui.input.DeactivateInputField();

        string currentInput = ui.input != null ? (ui.input.text ?? string.Empty) : string.Empty;

        // 输入框里还是上一轮语音留下的文字时，新一轮从空白开始，
        // 避免「上次说的话 + 这次说的话」越叠越长；手动打的字则保留。
        if (currentInput.Length > 0 && currentInput == lastVoiceAppliedText)
        {
            currentInput = string.Empty;
            if (ui.input != null) ui.input.text = string.Empty;
        }

        voiceBaseText = CleanQuestion(currentInput);
        lastVoiceAppliedText = currentInput;
        voiceGotResult = false;
        voiceHypothesis = string.Empty;

        string error;
        if (!voice.StartListening(out error))
        {
            SetStatus(error, AgentMain6UI.Red);
            SetVoiceBar(error, AgentMain6UI.Red);
            FocusInput();
            return;
        }

        listening = true;
        SetListeningUI(true);
        AgentMain6UI.SetVoiceReady(ui, true);
        SetStatus("正在聆听，请说话…（停顿约 2 秒自动发送）", AgentMain6UI.RecordingText);
        SetVoiceBar("正在聆听，请说话…", AgentMain6UI.RecordingText);
    }

    void StopVoice(bool updateStatus)
    {
        string partial = CleanQuestion(voiceHypothesis);
        string baseText = voiceBaseText;

        suppressVoiceComplete = true;

        if (voice != null && voice.IsListening)
            voice.StopListening();

        suppressVoiceComplete = false;

        // 停止时把最后一段（Vosk 的 FinalResult）也取出来，避免只保留实时部分。
        if (voice != null)
        {
            string final = CleanQuestion(voice.LastResultText);
            if (final.Length > partial.Length) partial = final;
        }

        listening = false;
        voiceGotResult = false;
        voiceHypothesis = string.Empty;
        SetListeningUI(false);

        if (updateStatus)
        {
            if (partial.Length > 0 && ui != null && ui.input != null)
            {
                string combined = baseText.Length > 0 ? baseText + " " + partial : partial;
                ui.input.text = combined;
                ui.input.caretPosition = combined.Length;
                lastVoiceAppliedText = combined;
                SetStatus("已停止聆听，识别内容已填入输入框，可编辑后发送。",
                          AgentMain6UI.TextMuted);
                SetVoiceBar(idleVoiceHint, AgentMain6UI.TextMuted);
                FocusInput();
            }
            else
            {
                SetStatus("已停止聆听。", AgentMain6UI.TextMuted);
                SetVoiceBar(idleVoiceHint, AgentMain6UI.TextMuted);
                FocusInput();
            }
        }
        else if (ui != null && ui.input != null)
        {
            // 取消聆听（发送问题、切页等）时，把输入框恢复成开始说话前的文字。
            ui.input.text = baseText;
            ui.input.caretPosition = baseText.Length;
            lastVoiceAppliedText = baseText;
        }
    }

    void SetListeningUI(bool on)
    {
        listening = on;
        if (ui == null) return;

        AgentMain6UI.SetMicListening(ui, on);
    }

    void SetVoiceBar(string text, Color color)
    {
        if (ui == null || ui.voiceHint == null) return;
        ui.voiceHint.text = text ?? string.Empty;
        ui.voiceHint.color = color;
    }

    void RefreshVoiceAvailability()
    {
        if (ui == null) return;

        bool supported = voice != null && voice.IsSupported;
        AgentMain6UI.SetVoiceReady(ui, supported);

        if (ui.micButton != null)
            ui.micButton.interactable = !sending && supported;

        if (!listening)
        {
            SetVoiceBar(supported ? idleVoiceHint : "语音识别不可用，可直接输入文字。",
                        supported ? AgentMain6UI.TextMuted : AgentMain6UI.Amber);
        }
    }

    void OnVoiceHypothesis(string text)
    {
        if (!listening) return;

        if (ui != null && ui.input != null)
        {
            string current = ui.input.text ?? string.Empty;

            // 用户在聆听过程中手动改/删了输入框（比如把上一句删掉）：
            // 以当前内容为新的起点，同时重置识别缓存，旧文字不会再被加回来。
            if (current != lastVoiceAppliedText)
            {
                voiceBaseText = CleanQuestion(current);
                voiceHypothesis = string.Empty;
                if (voice != null) voice.ResetTranscript();
                lastVoiceAppliedText = current;
                return;
            }
        }

        voiceHypothesis = text ?? string.Empty;

        // 实时把「正在说的话」写进对话框，用户能立刻看到识别效果。
        string spoken = CleanQuestion(voiceHypothesis);
        if (ui != null && ui.input != null)
        {
            string combined = voiceBaseText.Length > 0
                ? voiceBaseText + " " + spoken
                : spoken;
            ui.input.text = combined;
            ui.input.caretPosition = combined.Length;
            lastVoiceAppliedText = combined;
        }

        string preview = voiceHypothesis.Trim();
        if (preview.Length > 46) preview = preview.Substring(0, 46) + "…";

        SetVoiceBar(preview.Length == 0 ? "正在聆听，请说话…" : "正在聆听：" + preview,
                    AgentMain6UI.RecordingText);
        SetStatus("正在聆听…停顿约 2.4 秒自动发送，再点一次麦克风可提前结束",
                  AgentMain6UI.RecordingText);
    }

    void OnVoiceResult(string text)
    {
        if (!listening) return;

        string spoken = CleanQuestion(text);
        if (spoken.Length == 0) return;

        voiceGotResult = true;

        string baseText = voiceBaseText;
        string combined = baseText.Length > 0 ? baseText + " " + spoken : spoken;

        if (ui.input != null)
        {
            ui.input.text = combined;
            ui.input.caretPosition = combined.Length;
            lastVoiceAppliedText = combined;
        }

        listening = false;
        suppressVoiceComplete = true;
        if (voice != null && voice.IsListening) voice.StopListening();
        suppressVoiceComplete = false;
        SetListeningUI(false);

        bool autoSend = autoSendVoice && baseText.Length == 0;

        voiceGotResult = false;
        voiceHypothesis = string.Empty;

        if (autoSend)
        {
            SetStatus("识别完成，正在发送…", AgentMain6UI.AccentSoft);
            SetVoiceBar("识别完成：" + spoken, AgentMain6UI.TextSub);
            StartCoroutine(CoSendVoiceNextFrame());
        }
        else
        {
            SetStatus("识别完成，可编辑后按 Enter 发送。", AgentMain6UI.TextMuted);
            SetVoiceBar(idleVoiceHint, AgentMain6UI.TextMuted);
            FocusInput();
        }
    }

    IEnumerator CoSendVoiceNextFrame()
    {
        yield return null;
        if (sending) yield break;
        SendCurrent();
    }

    void OnVoiceListeningChanged(bool isListeningNow)
    {
        if (isListeningNow) return;

        bool handled = suppressVoiceComplete;
        listening = false;
        SetListeningUI(false);

        if (handled) return;

        if (!voiceGotResult)
        {
            SetStatus("没有听到语音，请再试一次。", AgentMain6UI.Amber);
            SetVoiceBar("没有听到语音，可直接输入文字或再试一次。", AgentMain6UI.Amber);
        }

        voiceGotResult = false;
        voiceHypothesis = string.Empty;
        FocusInput();
    }

    void OnVoiceFailed(string message)
    {
        listening = false;
        SetListeningUI(false);

        string detail = string.IsNullOrEmpty(message) ? "未知原因" : message;
        SetStatus("语音识别不可用，可直接输入文字。", AgentMain6UI.Red);
        SetVoiceBar("语音识别不可用：" + detail, AgentMain6UI.Red);
        FocusInput();

        if (ui != null)
        {
            if (ui.voiceReadyLabel != null)
            {
                ui.voiceReadyLabel.text = "语音识别暂不可用";
                ui.voiceReadyLabel.color = AgentMain6UI.Amber;
            }
            if (ui.voiceReadyDot != null)
            {
                ui.voiceReadyDot.color = AgentMain6UI.Amber;
                ui.voiceReadyDot.Refresh();
            }
        }

        if (voiceErrorShown) return;
        voiceErrorShown = true;

        AddNotice(
            "语音识别暂时不可用：" + detail +
            "\n请检查 Windows『设置 → 隐私和安全性 → 麦克风』是否允许桌面应用使用麦克风，或直接输入文字。",
            true);
    }

    // ===================================================================== 语音播报

    void ToggleAutoRead()
    {
        autoRead = !autoRead;

        PlayerPrefs.SetInt(AutoReadPrefsKey, autoRead ? 1 : 0);
        PlayerPrefs.Save();

        if (ui != null) AgentMain6UI.SetTtsStyle(ui, autoRead);

        if (!autoRead) StopSpeaking(false);

        SetStatus(autoRead ? "已开启语音播报，新回答会自动朗读。" : "已关闭语音播报。",
                  AgentMain6UI.TextMuted);
    }

    void OnSpeakAction(string text, Text label)
    {
        SpeakOrStop(text, label);
    }

    void SpeakOrStop(string text, Text actionLabel)
    {
        if (tts == null) return;

        if (actionLabel != null && actionLabel == speakingActionLabel && tts.IsSpeaking)
        {
            StopSpeaking(true);
            return;
        }

        if (speakingActionLabel != null)
        {
            speakingActionLabel.text = "朗读";
            speakingActionLabel.color = AgentMain6UI.TextMuted;
            speakingActionLabel = null;
        }

        string speech = CleanSpeech(text);
        if (speech.Length == 0) return;

        if (!tts.Speak(speech))
        {
            SetStatus("语音播报不可用：" + (string.IsNullOrEmpty(tts.LastError) ? "未知原因" : tts.LastError),
                      AgentMain6UI.Amber);
            return;
        }

        speakingActionLabel = actionLabel;
        if (actionLabel != null)
        {
            actionLabel.text = "停止";
            actionLabel.color = AgentMain6UI.AccentSoft;
            SetStatus("正在朗读回答…（点击消息下方“停止”可中断）", AgentMain6UI.TextSub);
        }
        else
        {
            SetStatus("正在朗读回答…（可在右上角关闭“语音播报”）", AgentMain6UI.TextSub);
        }
    }

    void StopSpeaking(bool userInitiated)
    {
        if (tts != null) tts.Stop();

        if (speakingActionLabel != null)
        {
            speakingActionLabel.text = "朗读";
            speakingActionLabel.color = AgentMain6UI.TextMuted;
            speakingActionLabel = null;
        }

        if (userInitiated)
            SetStatus("已停止朗读。", AgentMain6UI.TextMuted);
    }

    void PollTts()
    {
        if (tts == null) return;

        bool faulted;
        if (!tts.ConsumeFinished(out faulted)) return;

        if (speakingActionLabel != null)
        {
            speakingActionLabel.text = "朗读";
            speakingActionLabel.color = AgentMain6UI.TextMuted;
            speakingActionLabel = null;
        }

        if (faulted)
        {
            SetStatus("语音播报失败：" + (string.IsNullOrEmpty(tts.LastError) ? "系统语音组件异常" : tts.LastError),
                      AgentMain6UI.Amber);

            autoRead = false;
            PlayerPrefs.SetInt(AutoReadPrefsKey, 0);
            PlayerPrefs.Save();
            if (ui != null) AgentMain6UI.SetTtsStyle(ui, false);
            return;
        }

        if (!sending) SetStatus(statusReadyText, AgentMain6UI.TextMuted);
    }

    void OnCopyAction(string text, Text label)
    {
        if (string.IsNullOrEmpty(text)) return;

        GUIUtility.systemCopyBuffer = text;
        SetStatus("已复制到剪贴板。", AgentMain6UI.TextMuted);
        StartCoroutine(CoFlashLabel(label, "已复制", 1.2f));
    }

    IEnumerator CoFlashLabel(Text label, string flash, float seconds)
    {
        if (label == null) yield break;

        label.text = flash;
        label.color = AgentMain6UI.Green;

        yield return new WaitForSecondsRealtime(seconds);

        if (label == null) yield break;
        if (label.text == flash)
        {
            label.text = "复制";
            label.color = AgentMain6UI.TextMuted;
        }
    }

    // ===================================================================== 导航环显隐

    void CacheNavigationRoots()
    {
        navigationRoots = new[]
        {
            FindDeep("circle"),
            FindDeep("annulus")
        };
    }

    void SetNavigationVisible(bool visible)
    {
        if (navigationRoots == null) return;

        for (int i = 0; i < navigationRoots.Length; i++)
        {
            if (navigationRoots[i] != null)
                navigationRoots[i].SetActive(visible);
        }
    }

    static GameObject FindDeep(string name)
    {
        Transform[] all = Object.FindObjectsOfType<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == name) return all[i].gameObject;
        }
        return null;
    }

    // ===================================================================== 文本处理

    static string CleanQuestion(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        string value = text.Replace("\r", " ").Replace("\n", " ").Trim();
        value = Whitespace.Replace(value, " ");
        return value.Trim();
    }

    static string CleanSpeech(string text)
    {
        string value = MarkdownTableUI.ToSpeechText(ToDisplayText(text));
        if (string.IsNullOrEmpty(value)) return string.Empty;

        value = value.Replace("\r", "\n").Replace('\r', '\n');
        value = value.Replace("\n", "，");
        value = Whitespace.Replace(value, " ").Trim();

        if (value.Length > MaxSpeechChars)
            value = value.Substring(0, MaxSpeechChars) + "……";

        return value;
    }

    /// <summary>把模型常见的 Markdown 标记去掉，uGUI Text 显示更干净。</summary>
    public static string ToDisplayText(string source)
    {
        if (string.IsNullOrEmpty(source)) return string.Empty;

        string value = source.Replace("\r\n", "\n").Replace('\r', '\n');
        value = CodeFence.Replace(value, string.Empty);
        value = BoldStar.Replace(value, "$1");
        value = BoldUnderline.Replace(value, "$1");
        value = InlineCode.Replace(value, "$1");
        value = BlockQuote.Replace(value, string.Empty);
        value = Heading.Replace(value, string.Empty);
        value = value.Replace("**", string.Empty).Replace("__", string.Empty);

        if (value.Length > MaxDisplayChars)
            value = value.Substring(0, MaxDisplayChars) + "\n…（回答过长，已截断显示）";

        return value.Trim();
    }
}
