using System;
using Daima;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Canvas main6 智能体工作台的界面构建（运行时生成，无需改场景）。
/// 设计目标：大屏上文字清晰、语音/键盘都能提问、与 main5 的深色青色风格统一。
/// </summary>
public static class AgentMain6UI
{
    // ---------------- 配色（与 main5 保持一致，字母更大更亮） ----------------
    public static readonly Color Background = Hex("#050D17", 1f);
    public static readonly Color Card = Hex("#0A1826", 0.96f);
    public static readonly Color CardBorder = Hex("#173649", 1f);
    public static readonly Color CardSoft = Hex("#0E2133", 0.78f);
    public static readonly Color CardSoftBorder = Hex("#1B3B52", 0.9f);
    public static readonly Color ChatBody = Hex("#071320", 0.74f);
    public static readonly Color ChatBodyBorder = Hex("#123048", 0.85f);
    public static readonly Color Accent = Hex("#00C3FF", 1f);
    public static readonly Color Accent2 = Hex("#2D7DFF", 1f);
    public static readonly Color AccentSoft = Hex("#7FD8FF", 1f);
    public static readonly Color TextMain = Hex("#ECF7FF", 1f);
    public static readonly Color TextSub = Hex("#C6E4F6", 1f);
    public static readonly Color TextMuted = Hex("#A9C8DB", 1f);
    public static readonly Color TextDim = Hex("#8BADC2", 1f);

    static readonly Color TextSubOld = Hex("#9FC5DB", 1f);
    static readonly Color TextMutedOld = Hex("#6D8EA6", 1f);
    static readonly Color TextDimOld = Hex("#4E6E84", 1f);
    public static readonly Color Green = Hex("#3DDC84", 1f);
    public static readonly Color Amber = Hex("#FFC857", 1f);
    public static readonly Color Red = Hex("#FF6B7A", 1f);
    public static readonly Color RecordingText = Hex("#FFCDD4", 1f);
    public static readonly Color DarkText = Hex("#04151F", 1f);
    public static readonly Color InputFill = Hex("#081722", 0.96f);
    public static readonly Color InputBorder = Hex("#1E4159", 0.95f);

    public const int BodyFontSize = 21;

    public static readonly string[] DefaultQuestions =
    {
        "今天生产情况怎么样？",
        "设备管理有哪些异常？",
        "分析今日能耗趋势",
        "汇总本周质量数据",
        "安环能耗情况怎么样？",
        "生成今日经营日报"
    };

    static readonly string[] DefaultIconChars = { "产", "设", "能", "质", "仓", "检" };
    static readonly string[] Capabilities = { "计划调度", "设备管理", "质量检测", "安环能耗" };
    static readonly Color RecordingWave = Hex("#FF8D99", 1f);

    static Sprite glowSprite;
    static Font cachedFont;

    // ===================================================================== 页面骨架

    public static AgentMain6Refs Build(RectTransform page, Font font)
    {
        var refs = new AgentMain6Refs { font = font };

        Image bg = page.GetComponent<Image>();
        if (bg == null) bg = page.gameObject.AddComponent<Image>();
        bg.sprite = null;
        bg.type = Image.Type.Simple;
        bg.color = Background;
        bg.raycastTarget = true;

        // 页面背景保持不透明，淡入只作用于内容，避免打开瞬间透出大屏底层。
        CanvasGroup pageGroup = page.GetComponent<CanvasGroup>();
        if (pageGroup != null)
        {
            pageGroup.alpha = 1f;
            pageGroup.interactable = true;
            pageGroup.blocksRaycasts = true;
        }

        // 页面底色做一点纵向渐变，比纯色更有层次（不参与淡入）
        UIRoundRect backdrop = NewRR(page, "Backdrop", Hex("#07182A", 1f), 0f);
        Stretch(backdrop.rectTransform, 0f, 0f, 0f, 0f);
        backdrop.color2 = Hex("#040A12", 1f);
        backdrop.gradient = true;
        backdrop.verticalGradient = true;
        backdrop.Refresh();

        // 内容根节点：页面淡入只改这个 CanvasGroup
        GameObject contentGo = NewGo("ContentRoot", page);
        RectTransform contentRoot = contentGo.GetComponent<RectTransform>();
        Stretch(contentRoot, 0f, 0f, 0f, 0f);

        CanvasGroup group = contentGo.AddComponent<CanvasGroup>();
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;
        refs.pageGroup = group;

        // 背景只保留矢量网格装饰，不再使用任何图片/光晕贴图
        AddGrid(contentRoot);

        UIRoundRect topLine = NewRR(contentRoot, "TopLine", Hex("#00C3FF", 0.30f), 0f);
        TopStretch(topLine.rectTransform, 0f, 0f, 0f, 2f);
        topLine.gradient = true;
        topLine.verticalGradient = false;
        topLine.color2 = Hex("#00C3FF", 0.015f);
        topLine.Refresh();

        BuildHeader(contentRoot, font, refs);
        BuildReportPanel(contentRoot, font, refs);
        BuildChat(contentRoot, font, refs);

        return refs;
    }

    public static Font CreateFont()
    {
        if (cachedFont != null) return cachedFont;

        try
        {
            cachedFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "SimSun", "Arial" }, 28);
        }
        catch { }

        if (cachedFont == null)
        {
            try { cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch { }
        }

        if (cachedFont == null)
        {
            try { cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
            catch { }
        }

        return cachedFont;
    }

    /// <summary>
    /// main6 背景：整页透明，直接露出下方 3D 建筑；
    /// 只去掉大块卡片/面板的底，文字、气泡、输入框、按钮等内容保持原样。
    /// </summary>
    public static void ApplyGlassBackground(Transform page)
    {
        if (page == null) return;

        // 整页盖一层带暗的透明遮罩：3D 建筑能透出来，但不会太亮；遮罩仍挡射线。
        Image bg = page.GetComponent<Image>();
        if (bg != null)
        {
            bg.color = new Color(0.020f, 0.051f, 0.090f, 0.42f);
        }

        Transform backdrop = FindDeepByName(page, "Backdrop");
        if (backdrop != null) backdrop.gameObject.SetActive(false);

        DisableRound(page, "Header");
        DisableRound(page, "ChatCard");
        DisableRound(page, "ReportPanel");
        DisableRound(page, "ChatBody");

        EnsureRightTableFrames(page);
        ApplyTextLegibility(page);
    }

    /// <summary>右侧三块（摘要表 / 今日日报 / 本周周报）加统一的深色玻璃框。</summary>
    public static void EnsureRightTableFrames(Transform page)
    {
        if (page == null) return;

        Transform report = FindDeepByName(page, "ReportPanel");
        if (report != null)
        {
            Transform summary = FindDeepByName(report, "SummaryFrame");
            if (summary == null)
            {
                GameObject go = NewGo("SummaryFrame", report);
                RectTransform rt = go.GetComponent<RectTransform>();
                AtTL(rt, 12f, 6f, 436f, 334f);

                UIRoundRect rr = go.AddComponent<UIRoundRect>();
                StyleTableFrame(rr, 14f);
                go.transform.SetAsFirstSibling();
            }
            else
            {
                UIRoundRect rr = summary.GetComponent<UIRoundRect>();
                if (rr != null)
                {
                    rr.enabled = true;
                    StyleTableFrame(rr, 14f);
                }
            }
        }

        StyleTableCard(page, "DailyCard");
        StyleTableCard(page, "WeeklyCard");
    }

    static void StyleTableCard(Transform page, string name)
    {
        Transform card = FindDeepByName(page, name);
        if (card == null) return;

        UIRoundRect rr = card.GetComponent<UIRoundRect>();
        if (rr == null) return;

        rr.enabled = true;
        StyleTableFrame(rr, 14f);
    }

    static void StyleTableFrame(UIRoundRect rr, float radius)
    {
        if (rr == null) return;

        rr.color = new Color(0.043f, 0.133f, 0.200f, 0.62f);
        rr.color2 = new Color(0.024f, 0.075f, 0.122f, 0.62f);
        rr.gradient = true;
        rr.verticalGradient = true;
        rr.radius = radius;
        rr.borderWidth = 1f;
        rr.borderColor = new Color(0.310f, 0.788f, 0.941f, 0.28f);
        rr.raycastTarget = false;
        rr.Refresh();
    }

    /// <summary>遮罩压暗后，把辅助文字整体提亮并拉满不透明度，保证看得清。</summary>
    public static void ApplyTextLegibility(Transform page)
    {
        if (page == null) return;

        Text[] texts = page.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            Text t = texts[i];
            if (t == null) continue;

            Color c = t.color;
            Color target;

            if (ColorClose(c, TextSubOld))
                target = TextSub;
            else if (ColorClose(c, TextMutedOld))
                target = TextMuted;
            else if (ColorClose(c, TextDimOld))
                target = TextDim;
            else
            {
                if (c.a < 0.99f)
                {
                    c.a = 1f;
                    t.color = c;
                }
                continue;
            }

            target.a = 1f;
            t.color = target;
        }
    }

    static bool ColorClose(Color a, Color b)
    {
        const float tol = 0.07f;
        return Mathf.Abs(a.r - b.r) <= tol &&
               Mathf.Abs(a.g - b.g) <= tol &&
               Mathf.Abs(a.b - b.b) <= tol;
    }

    static void DisableRound(Transform root, string name)
    {
        Transform t = FindDeepByName(root, name);
        if (t == null) return;

        UIRoundRect rr = t.GetComponent<UIRoundRect>();
        if (rr != null) rr.enabled = false;
    }

    static void SetRoundAlpha(Transform root, string name, float alpha)
    {
        Transform t = FindDeepByName(root, name);
        if (t == null) return;

        UIRoundRect rr = t.GetComponent<UIRoundRect>();
        if (rr == null) return;

        Color c = rr.color;
        c.a = alpha;
        rr.color = c;

        Color c2 = rr.color2;
        c2.a = alpha;
        rr.color2 = c2;

        rr.Refresh();
    }

    static Transform FindDeepByName(Transform root, string name)
    {
        if (root == null) return null;

        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == name) return all[i];
        }
        return null;
    }

    public static void ApplyResponsive(AgentMain6Refs refs, float pageWidth)
    {
        if (refs == null) return;

        bool showReport = pageWidth >= 1500f;

        if (refs.reportPanel != null && refs.reportPanel.gameObject.activeSelf != showReport)
            refs.reportPanel.gameObject.SetActive(showReport);

        if (refs.chatCard != null)
        {
            refs.chatCard.offsetMin = new Vector2(28f, 24f);
            refs.chatCard.offsetMax = new Vector2(showReport ? -504f : -28f, -128f);
        }
    }

    // ---------------- 顶栏 ----------------

    static void BuildHeader(RectTransform page, Font font, AgentMain6Refs refs)
    {
        GameObject go = NewGo("Header", page);
        RectTransform rt = go.GetComponent<RectTransform>();
        TopStretch(rt, 28f, 28f, 24f, 86f);

        UIRoundRect bg = go.AddComponent<UIRoundRect>();
        bg.color = Card;
        bg.radius = 18f;
        bg.borderWidth = 1f;
        bg.borderColor = CardBorder;
        bg.raycastTarget = false;

        UIRoundRect topEdge = NewRR(rt, "TopEdge", Hex("#8FE7FF", 0.16f), 1f);
        TopStretch(topEdge.rectTransform, 18f, 18f, 1f, 1f);

        // Logo
        GameObject logoGo = NewGo("Logo", rt);
        RectTransform logo = logoGo.GetComponent<RectTransform>();
        AtTL(logo, 22f, 16f, 54f, 54f);

        UIRoundRect ring = NewRR(logo, "Ring", new Color(0f, 0f, 0f, 0f), 27f);
        Stretch(ring.rectTransform, 0f, 0f, 0f, 0f);
        ring.borderWidth = 1.4f;
        ring.borderColor = Hex("#00C3FF", 0.55f);

        UIRoundRect core = NewRR(logo, "Core", Accent, 22f);
        Stretch(core.rectTransform, 5f, 5f, 5f, 5f);
        core.color = Hex("#31D7FF", 1f);
        core.color2 = Hex("#1F6BFF", 1f);
        core.gradient = true;
        core.verticalGradient = true;
        core.Refresh();

        Text ai = Tx(logo, "Text", "AI", 18, DarkText, TextAnchor.MiddleCenter, FontStyle.Bold, font);
        Stretch(ai.rectTransform, 0f, 0f, 0f, 0f);

        UIRoundRect dot = NewRR(logo, "OnlineDot", Green, 5f);
        SetRect(dot.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 0f), new Vector2(-1f, 1f), new Vector2(10f, 10f));
        dot.borderWidth = 2f;
        dot.borderColor = Hex("#0A1826", 1f);

        Text title = Tx(rt, "Title", "统一智能体", 28, TextMain,
                        TextAnchor.MiddleLeft, FontStyle.Bold, font);
        AtTL(title.rectTransform, 92f, 10f, 760f, 36f);
        title.horizontalOverflow = HorizontalWrapMode.Overflow;

        Text sub = Tx(rt, "Subtitle", "HUAWEI CLOUD AGENTARTS · 计划调度 / 设备管理 / 质量检测 / 安环能耗", 13,
                      TextSub, TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtTL(sub.rectTransform, 92f, 48f, 900f, 20f);
        sub.horizontalOverflow = HorizontalWrapMode.Overflow;
        try { sub.gameObject.AddComponent<UILetterSpacing>().SetSpacing(0.9f, false); }
        catch { }

        // 右侧：在线状态 / 语音播报 / 新会话 / 关闭
        GameObject online = NewGo("OnlineStatus", rt);
        RectTransform onlineRect = online.GetComponent<RectTransform>();
        AtRightCenter(onlineRect, 344f, 152f, 34f);

        UIRoundRect onlineBg = online.AddComponent<UIRoundRect>();
        onlineBg.color = Hex("#0B2030", 0.82f);
        onlineBg.radius = 17f;
        onlineBg.borderWidth = 1f;
        onlineBg.borderColor = Hex("#1B3C52", 0.9f);
        onlineBg.raycastTarget = false;

        UIRoundRect onlineDot = NewRR(onlineRect, "Dot", Green, 4f);
        AtLeftCenter(onlineDot.rectTransform, 14f, 0f, 8f, 8f);

        Text onlineLabel = Tx(onlineRect, "Label", "AgentArts 在线", 13, TextSub,
                              TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtLeftCenter(onlineLabel.rectTransform, 30f, 0f, 112f, 20f);
        onlineLabel.horizontalOverflow = HorizontalWrapMode.Overflow;

        refs.onlineDot = onlineDot;
        refs.onlineLabel = onlineLabel;

        // 语音播报开关
        GameObject ttsGo = NewGo("TtsButton", rt);
        RectTransform ttsRect = ttsGo.GetComponent<RectTransform>();
        AtRightCenter(ttsRect, 200f, 128f, 42f);

        UIRoundRect ttsBg = ttsGo.AddComponent<UIRoundRect>();
        ttsBg.color = CardSoft;
        ttsBg.radius = 12f;
        ttsBg.borderWidth = 1f;
        ttsBg.borderColor = CardSoftBorder;
        ttsBg.raycastTarget = true;

        Button ttsButton = ttsGo.AddComponent<Button>();
        ttsButton.targetGraphic = ttsBg;
        ApplyButtonColors(ttsButton);
        ttsButton.navigation = new Navigation { mode = Navigation.Mode.None };

        UIRoundRect ttsDot = NewRR(ttsRect, "Dot", Green, 4f);
        AtLeftCenter(ttsDot.rectTransform, 24f, 0f, 8f, 8f);

        Text ttsLabel = Tx(ttsRect, "Label", "语音播报", 14, TextMain,
                           TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtLeftCenter(ttsLabel.rectTransform, 40f, 0f, 80f, 22f);
        ttsLabel.horizontalOverflow = HorizontalWrapMode.Overflow;

        refs.ttsButton = ttsButton;
        refs.ttsBg = ttsBg;
        refs.ttsDot = ttsDot;
        refs.ttsLabel = ttsLabel;

        // 新会话
        Text newLabel;
        UIRoundRect newBg;
        Button newSession = PillButton(rt, "NewSessionButton", "新会话", 15, 112f, 42f,
                                       CardSoft, CardSoftBorder, TextSub, font, 76f,
                                       out newBg, out newLabel);
        refs.newSessionButton = newSession;
        refs.newSessionGroup = newSession.gameObject.AddComponent<CanvasGroup>();

        // 关闭按钮（右上角 ×，唯一关闭入口）
        Text closeLabel;
        UIRoundRect closeBg;
        Button close = PillButton(rt, "CloseButton", "×", 26, 44f, 44f,
                                  Hex("#122434", 1f), Hex("#28485E", 1f), TextMain, font, 20f,
                                  out closeBg, out closeLabel);
        closeLabel.alignment = TextAnchor.MiddleCenter;
        ApplyHoverLabel(close.gameObject, closeLabel, TextMain, Hex("#FF8D99", 1f));
        refs.closeButton = close;
    }

    // ---------------- 左侧快捷提问栏 ----------------

    static void BuildSidebar(RectTransform page, Font font, AgentMain6Refs refs)
    {
        GameObject sideGo = NewGo("Sidebar", page);
        RectTransform side = sideGo.GetComponent<RectTransform>();
        side.anchorMin = new Vector2(0f, 0f);
        side.anchorMax = new Vector2(0f, 1f);
        side.pivot = new Vector2(0f, 0f);
        side.offsetMin = new Vector2(28f, 24f);
        side.offsetMax = new Vector2(396f, -128f);
        refs.sidebar = side;

        UIRoundRect bg = sideGo.AddComponent<UIRoundRect>();
        bg.color = Card;
        bg.radius = 20f;
        bg.borderWidth = 1f;
        bg.borderColor = CardBorder;
        bg.raycastTarget = false;

        Text title = Tx(side, "QuickTitle", "快捷提问", 19, TextMain,
                        TextAnchor.MiddleLeft, FontStyle.Bold, font);
        AtTL(title.rectTransform, 18f, 18f, 200f, 28f);
        title.horizontalOverflow = HorizontalWrapMode.Overflow;

        Text hint = Tx(side, "QuickHint", "点击直接提问", 12, TextMuted,
                       TextAnchor.MiddleRight, FontStyle.Normal, font);
        SetRect(hint.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-18f, -24f), new Vector2(140f, 18f));
        hint.horizontalOverflow = HorizontalWrapMode.Overflow;

        UIRoundRect line1 = NewRR(side, "QuickLine", Hex("#3C7FA6", 0.22f), 0.5f);
        TopStretch(line1.rectTransform, 18f, 18f, 56f, 1f);

        Color[] colors =
        {
            Hex("#00C3FF", 1f), Hex("#FFA94D", 1f), Hex("#3DDC84", 1f),
            Hex("#B08CFF", 1f), Hex("#4D9EFF", 1f), Hex("#2ED8C3", 1f)
        };

        var buttons = new Button[DefaultQuestions.Length];
        var quickBgs = new UIRoundRect[DefaultQuestions.Length];

        for (int i = 0; i < DefaultQuestions.Length; i++)
        {
            float top = 68f + i * 77f;
            Button button;
            UIRoundRect quickBg;
            BuildQuickCard(side, font, i, DefaultQuestions[i],
                           DefaultIconChars[i % DefaultIconChars.Length],
                           colors[i % colors.Length], top,
                           out button, out quickBg);
            buttons[i] = button;
            quickBgs[i] = quickBg;
        }

        UIRoundRect line2 = NewRR(side, "CapLine", Hex("#3C7FA6", 0.18f), 0.5f);
        TopStretch(line2.rectTransform, 18f, 18f, 537f, 1f);

        Text capTitle = Tx(side, "CapTitle", "能力范围", 15, TextSub,
                           TextAnchor.MiddleLeft, FontStyle.Bold, font);
        AtTL(capTitle.rectTransform, 18f, 552f, 200f, 24f);
        capTitle.horizontalOverflow = HorizontalWrapMode.Overflow;

        for (int i = 0; i < Capabilities.Length; i++)
        {
            int col = i % 2;
            int row = i / 2;
            float x = 16f + col * 174f;
            float top = 586f + row * 44f;

            GameObject chipGo = NewGo("Capability" + i, side);
            RectTransform chip = chipGo.GetComponent<RectTransform>();
            AtTL(chip, x, top, 162f, 36f);

            UIRoundRect chipBg = chipGo.AddComponent<UIRoundRect>();
            chipBg.color = Hex("#0B1E2D", 0.7f);
            chipBg.radius = 10f;
            chipBg.borderWidth = 1f;
            chipBg.borderColor = Hex("#193A50", 0.85f);
            chipBg.raycastTarget = false;

            UIRoundRect chipDot = NewRR(chip, "Dot", Hex("#4FC9F0", 0.75f), 3f);
            AtLeftCenter(chipDot.rectTransform, 13f, 0f, 6f, 6f);

            Text chipLabel = Tx(chip, "Label", Capabilities[i], 13, TextSub,
                                TextAnchor.MiddleLeft, FontStyle.Normal, font);
            AtLeftCenter(chipLabel.rectTransform, 26f, 0f, 124f, 20f);
            chipLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        Text tip = Tx(side, "Tip", "回答由 华为云 AgentArts 统一智能体生成", 12, TextDim,
                      TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtTL(tip.rectTransform, 20f, 726f, 330f, 18f);
        tip.horizontalOverflow = HorizontalWrapMode.Overflow;

        // 底部语音提示卡
        GameObject voiceGo = NewGo("VoiceCard", side);
        RectTransform voice = voiceGo.GetComponent<RectTransform>();
        voice.anchorMin = new Vector2(0f, 0f);
        voice.anchorMax = new Vector2(1f, 0f);
        voice.pivot = new Vector2(0.5f, 0f);
        voice.offsetMin = new Vector2(16f, 18f);
        voice.offsetMax = new Vector2(-16f, 142f);

        UIRoundRect voiceBg = voiceGo.AddComponent<UIRoundRect>();
        voiceBg.color = Hex("#0A2233", 0.9f);
        voiceBg.color2 = Hex("#071726", 0.9f);
        voiceBg.gradient = true;
        voiceBg.verticalGradient = true;
        voiceBg.radius = 16f;
        voiceBg.borderWidth = 1f;
        voiceBg.borderColor = Hex("#1C6E8F", 0.55f);
        voiceBg.raycastTarget = false;

        AddGlow(voice, new Vector2(0.12f, 0.9f), 150f, Hex("#00C3FF", 0.14f));
        MicIcon(voice, "MicIcon", 22f, 22f, 24f, 30f, AccentSoft);

        Text voiceTitle = Tx(voice, "Title", "语音提问", 16, TextMain,
                             TextAnchor.MiddleLeft, FontStyle.Bold, font);
        AtTL(voiceTitle.rectTransform, 56f, 14f, 180f, 24f);
        voiceTitle.horizontalOverflow = HorizontalWrapMode.Overflow;

        Text voiceBody = Tx(voice, "Body", "点击输入框右侧麦克风，直接说出你的问题", 13,
                            TextSub, TextAnchor.UpperLeft, FontStyle.Normal, font);
        AtTL(voiceBody.rectTransform, 56f, 42f, 280f, 36f);

        UIRoundRect readyDot = NewRR(voice, "ReadyDot", Green, 3.5f);
        SetRect(readyDot.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, 0f), new Vector2(57f, 17f), new Vector2(7f, 7f));

        Text ready = Tx(voice, "Ready", "中文语音识别已就绪", 12, Green,
                        TextAnchor.MiddleLeft, FontStyle.Normal, font);
        SetRect(ready.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, 0f), new Vector2(70f, 10f), new Vector2(260f, 20f));
        ready.horizontalOverflow = HorizontalWrapMode.Overflow;

        refs.voiceReadyDot = readyDot;
        refs.voiceReadyLabel = ready;
        refs.quickButtons = buttons;
        refs.quickBgs = quickBgs;
        refs.quickQuestions = DefaultQuestions;
    }

    static void BuildQuickCard(RectTransform side, Font font, int index, string question,
                               string iconChar, Color color, float top,
                               out Button button, out UIRoundRect bg)
    {
        GameObject cardGo = NewGo("QuickButton" + index, side);
        RectTransform card = cardGo.GetComponent<RectTransform>();
        AtTL(card, 16f, top, 336f, 68f);

        bg = cardGo.AddComponent<UIRoundRect>();
        bg.color = Hex("#0D2032", 0.72f);
        bg.radius = 14f;
        bg.borderWidth = 1f;
        bg.borderColor = Hex("#1A3A50", 0.85f);
        bg.raycastTarget = true;

        button = cardGo.AddComponent<Button>();
        button.targetGraphic = bg;
        ApplyButtonColors(button);
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        UIRoundRect iconBg = NewRR(card, "IconBg", WithAlpha(color, 0.14f), 10f);
        AtTL(iconBg.rectTransform, 12f, 14f, 40f, 40f);
        iconBg.borderWidth = 1f;
        iconBg.borderColor = WithAlpha(color, 0.35f);

        Text icon = Tx(iconBg.rectTransform, "IconText", iconChar, 17, color,
                       TextAnchor.MiddleCenter, FontStyle.Bold, font);
        Stretch(icon.rectTransform, 0f, 0f, 0f, 0f);

        Text label = Tx(card, "Label", question, 17, TextMain,
                        TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtTL(label.rectTransform, 64f, 20f, 236f, 28f);
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;

        Text arrow = Tx(card, "Arrow", "›", 20, TextDim,
                        TextAnchor.MiddleRight, FontStyle.Normal, font);
        SetRect(arrow.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(20f, 28f));
        arrow.horizontalOverflow = HorizontalWrapMode.Overflow;

        ApplyHoverLabel(cardGo, label, TextMain, AccentSoft);
    }

    // ---------------- 右侧经营摘要 / 日报周报 ----------------

    static void AddGrid(RectTransform parent)
    {
        Color c = Hex("#4FC9F0", 0.03f);

        for (int i = 1; i < 12; i++)
        {
            UIRoundRect v = NewRR(parent, "GridV" + i, c, 0f);
            RectTransform r = v.rectTransform;
            r.anchorMin = new Vector2(i / 12f, 0f);
            r.anchorMax = new Vector2(i / 12f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(1f, 0f);
        }

        for (int j = 1; j < 8; j++)
        {
            UIRoundRect h = NewRR(parent, "GridH" + j, c, 0f);
            RectTransform r = h.rectTransform;
            r.anchorMin = new Vector2(0f, j / 8f);
            r.anchorMax = new Vector2(1f, j / 8f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(0f, 1f);
        }
    }

    static void BuildReportPanel(RectTransform page, Font font, AgentMain6Refs refs)
    {
        GameObject panelGo = NewGo("ReportPanel", page);
        RectTransform panel = panelGo.GetComponent<RectTransform>();
        panel.anchorMin = new Vector2(1f, 0f);
        panel.anchorMax = new Vector2(1f, 1f);
        panel.pivot = new Vector2(1f, 0f);
        panel.offsetMin = new Vector2(-488f, 24f);
        panel.offsetMax = new Vector2(-28f, -128f);
        refs.reportPanel = panel;

        UIRoundRect bg = panelGo.AddComponent<UIRoundRect>();
        bg.color = Card;
        bg.radius = 20f;
        bg.borderWidth = 1f;
        bg.borderColor = CardBorder;
        bg.raycastTarget = false;

        UIRoundRect accent = NewRR(panel, "ReportAccent", Accent, 1.5f);
        AtTL(accent.rectTransform, 12f, 18f, 3f, 20f);
        accent.color = Hex("#31D7FF", 1f);
        accent.color2 = Hex("#2D7DFF", 0.2f);
        accent.gradient = true;
        accent.verticalGradient = true;
        accent.Refresh();

        Text title = Tx(panel, "ReportTitle", "经营摘要", 18, TextMain,
                        TextAnchor.MiddleLeft, FontStyle.Bold, font);
        AtTL(title.rectTransform, 24f, 14f, 220f, 26f);
        title.horizontalOverflow = HorizontalWrapMode.Overflow;

        GameObject tagGo = NewGo("ReportTag", panel);
        RectTransform tagRect = tagGo.GetComponent<RectTransform>();
        SetRect(tagRect, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-18f, -18f), new Vector2(74f, 22f));

        UIRoundRect tagBg = tagGo.AddComponent<UIRoundRect>();
        tagBg.color = Hex("#0E2A3A", 0.9f);
        tagBg.radius = 11f;
        tagBg.borderWidth = 1f;
        tagBg.borderColor = Hex("#1E5A78", 0.6f);
        tagBg.raycastTarget = false;

        Text tagText = Tx(tagRect, "Text", "大屏汇总", 11, TextSub,
                          TextAnchor.MiddleCenter, FontStyle.Normal, font);
        Stretch(tagText.rectTransform, 0f, 0f, 0f, 0f);
        tagText.horizontalOverflow = HorizontalWrapMode.Overflow;

        Text sub = Tx(panel, "ReportSub", "数据来源 · main1 ~ main5 大屏", 12, TextMuted,
                      TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtTL(sub.rectTransform, 24f, 42f, 400f, 18f);
        sub.horizontalOverflow = HorizontalWrapMode.Overflow;

        Text h0 = Tx(panel, "H0", "模块", 12, TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtTL(h0.rectTransform, 30f, 74f, 100f, 18f);
        Text h1 = Tx(panel, "H1", "核心指标", 12, TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtTL(h1.rectTransform, 140f, 74f, 90f, 18f);
        Text h2 = Tx(panel, "H2", "关键数据", 12, TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtTL(h2.rectTransform, 252f, 74f, 90f, 18f);
        Text h3 = Tx(panel, "H3", "状态", 12, TextMuted, TextAnchor.MiddleRight, FontStyle.Normal, font);
        AtTL(h3.rectTransform, 350f, 74f, 82f, 18f);

        UIRoundRect headLine = NewRR(panel, "ReportHeadLine", Hex("#3C7FA6", 0.25f), 0.5f);
        TopStretch(headLine.rectTransform, 18f, 18f, 96f, 1f);

        string[,] rows =
        {
            { "计划调度", "达成 93.5%", "计划 205t/日", "正常" },
            { "设备管理", "OEE 86.2%", "故障 3 台", "关注" },
            { "质量检测", "合格 98.6%", "抽检 79 批", "正常" },
            { "安环能耗", "用电 18.7万", "运行 28/31", "正常" },
            { "综合运行", "报警 3 项", "缺口 30t", "关注" }
        };

        Color[] dotColors =
        {
            Accent, Amber, Green, Hex("#B08CFF", 1f), Hex("#4D9EFF", 1f)
        };
        bool[] positive = { true, false, true, true, false };

        for (int i = 0; i < rows.GetLength(0); i++)
        {
            float top = 104f + i * 44f;
            GameObject rowGo = NewGo("ReportRow" + i, panel);
            RectTransform row = rowGo.GetComponent<RectTransform>();
            AtTL(row, 12f, top, 436f, 38f);

            UIRoundRect rowBg = rowGo.AddComponent<UIRoundRect>();
            rowBg.color = i % 2 == 0 ? new Color(1f, 1f, 1f, 0.028f) : new Color(1f, 1f, 1f, 0.008f);
            rowBg.radius = 8f;
            rowBg.raycastTarget = false;

            UIRoundRect dot = NewRR(row, "Dot", dotColors[i], 3f);
            AtLeftCenter(dot.rectTransform, 16f, 0f, 6f, 6f);

            Text label = Tx(row, "Label", rows[i, 0], 13, TextSub,
                            TextAnchor.MiddleLeft, FontStyle.Normal, font);
            AtTL(label.rectTransform, 28f, 9f, 100f, 20f);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;

            Text today = Tx(row, "Today", rows[i, 1], 14, TextMain,
                            TextAnchor.MiddleLeft, FontStyle.Normal, font);
            AtTL(today.rectTransform, 128f, 9f, 100f, 20f);
            today.horizontalOverflow = HorizontalWrapMode.Overflow;

            Text week = Tx(row, "Week", rows[i, 2], 14, TextMain,
                           TextAnchor.MiddleLeft, FontStyle.Normal, font);
            AtTL(week.rectTransform, 240f, 9f, 100f, 20f);
            week.horizontalOverflow = HorizontalWrapMode.Overflow;

            Text trend = Tx(row, "Trend", rows[i, 3], 13, positive[i] ? Green : Amber,
                            TextAnchor.MiddleRight, FontStyle.Normal, font);
            AtTL(trend.rectTransform, 350f, 9f, 76f, 20f);
            trend.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        UIRoundRect divider = NewRR(panel, "ReportDivider", Hex("#3C7FA6", 0.18f), 0.5f);
        TopStretch(divider.rectTransform, 18f, 18f, 332f, 1f);

        BuildReportCard(panel, font, "DailyCard", "今日日报", "自动汇总", 352f,
            new[]
            {
                "计划调度 综合达成 93.5%，日计划 205 吨",
                "设备管理 OEE 86.2%，3 台故障处理中",
                "质量检测 一次合格率 98.6%，抽检 79 批",
                "安环能耗 本月用电 18.7 万 kWh，TSP 0.62"
            });

        BuildReportCard(panel, font, "WeeklyCard", "本周周报", "周一至今", 588f,
            new[]
            {
                "计划 本周负荷率 97.1%，10-30 缺口 30 吨",
                "设备 健康度 91.6%，高风险设备 3 台",
                "质量 累计 128 批，合格 126 批，复检 2 批",
                "安环 除尘效率 99.2%，厂界噪声 56 dB"
            });

        Text genHint = Tx(panel, "GenHint", "日报 / 周报由智能体实时生成", 11, TextDim,
                          TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtTL(genHint.rectTransform, 18f, 830f, 420f, 18f);
        genHint.horizontalOverflow = HorizontalWrapMode.Overflow;

        UIRoundRect dailyBg;
        UIRoundRect weeklyBg;
        Text dailyLabel;
        Text weeklyLabel;

        refs.reportDailyButton = ReportButton(panel, "ReportDailyButton", "生成今日日报",
                                              16f, 862f, 202f, 44f, true, font,
                                              out dailyBg, out dailyLabel);
        refs.reportWeeklyButton = ReportButton(panel, "ReportWeeklyButton", "生成本周周报",
                                               230f, 862f, 202f, 44f, false, font,
                                               out weeklyBg, out weeklyLabel);
    }

    static void BuildReportCard(RectTransform panel, Font font, string name, string title,
                                string tag, float top, string[] lines)
    {
        GameObject cardGo = NewGo(name, panel);
        RectTransform card = cardGo.GetComponent<RectTransform>();
        AtTL(card, 16f, top, 428f, 224f);

        UIRoundRect bg = cardGo.AddComponent<UIRoundRect>();
        bg.color = Hex("#0C1F30", 0.82f);
        bg.color2 = Hex("#0A1826", 0.82f);
        bg.gradient = true;
        bg.verticalGradient = true;
        bg.radius = 14f;
        bg.borderWidth = 1f;
        bg.borderColor = Hex("#1A3A50", 0.9f);
        bg.raycastTarget = false;

        Text titleText = Tx(card, "Title", title, 15, TextMain,
                            TextAnchor.MiddleLeft, FontStyle.Bold, font);
        AtTL(titleText.rectTransform, 16f, 10f, 200f, 22f);
        titleText.horizontalOverflow = HorizontalWrapMode.Overflow;

        Text tagText = Tx(card, "Tag", tag, 11, TextMuted,
                          TextAnchor.MiddleRight, FontStyle.Normal, font);
        SetRect(tagText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-16f, -13f), new Vector2(140f, 18f));
        tagText.horizontalOverflow = HorizontalWrapMode.Overflow;

        UIRoundRect line = NewRR(card, "Line", Hex("#3C7FA6", 0.18f), 0.5f);
        TopStretch(line.rectTransform, 16f, 16f, 38f, 1f);

        for (int i = 0; i < lines.Length; i++)
        {
            float y = 52f + i * 24f;

            UIRoundRect dot = NewRR(card, "Dot" + i,
                                    i == 0 ? Green : Hex("#4FC9F0", 0.75f), 2.5f);
            AtTL(dot.rectTransform, 18f, y + 6f, 5f, 5f);

            Text lineText = Tx(card, "Line" + i, lines[i], 13, TextSub,
                               TextAnchor.MiddleLeft, FontStyle.Normal, font);
            AtTL(lineText.rectTransform, 30f, y, 380f, 20f);
            lineText.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        Text footer = Tx(card, "Footer", "数据来源 · main1 ~ main5", 11, TextDim,
                         TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtTL(footer.rectTransform, 16f, 186f, 396f, 18f);
        footer.horizontalOverflow = HorizontalWrapMode.Overflow;
    }

    static Button ReportButton(RectTransform panel, string name, string label,
                               float x, float y, float w, float h, bool primary, Font font,
                               out UIRoundRect bg, out Text labelText)
    {
        GameObject go = NewGo(name, panel);
        RectTransform rt = go.GetComponent<RectTransform>();
        AtTL(rt, x, y, w, h);

        bg = go.AddComponent<UIRoundRect>();
        bg.radius = 12f;
        bg.raycastTarget = true;

        if (primary)
        {
            bg.color = Hex("#2D7DFF", 1f);
            bg.color2 = Hex("#00C3FF", 1f);
            bg.gradient = true;
            bg.verticalGradient = false;
        }
        else
        {
            bg.color = Hex("#0E2232", 0.95f);
            bg.borderWidth = 1f;
            bg.borderColor = Hex("#2A6B8A", 0.75f);
        }

        Button button = go.AddComponent<Button>();
        button.targetGraphic = bg;
        ApplyButtonColors(button);
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        labelText = Tx(rt, "Label", label, 14, primary ? DarkText : AccentSoft,
                       TextAnchor.MiddleCenter,
                       primary ? FontStyle.Bold : FontStyle.Normal, font);
        Stretch(labelText.rectTransform, 6f, 0f, 6f, 0f);
        labelText.horizontalOverflow = HorizontalWrapMode.Overflow;

        return button;
    }

    static Button QuickChip(RectTransform parent, string name, string label, Font font,
                            out UIRoundRect bg)
    {
        GameObject go = NewGo(name, parent);

        bg = go.AddComponent<UIRoundRect>();
        bg.color = CardSoft;
        bg.radius = 12f;
        bg.borderWidth = 1f;
        bg.borderColor = CardSoftBorder;
        bg.raycastTarget = true;

        Button button = go.AddComponent<Button>();
        button.targetGraphic = bg;
        ApplyButtonColors(button);
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        Text text = Tx(go.transform, "Label", label, 13, TextSub,
                       TextAnchor.MiddleCenter, FontStyle.Normal, font);
        Stretch(text.rectTransform, 8f, 0f, 8f, 0f);
        text.horizontalOverflow = HorizontalWrapMode.Overflow;

        LayoutElement element = go.AddComponent<LayoutElement>();
        element.preferredWidth = 168f;
        element.minWidth = 118f;
        element.preferredHeight = 34f;
        element.minHeight = 34f;
        element.flexibleWidth = 0f;
        element.flexibleHeight = 0f;

        ApplyHoverLabel(go, text, TextSub, AccentSoft);
        return button;
    }

    // ---------------- 右侧对话区 ----------------

    static void BuildChat(RectTransform page, Font font, AgentMain6Refs refs)
    {
        GameObject chatGo = NewGo("ChatCard", page);
        RectTransform chat = chatGo.GetComponent<RectTransform>();
        chat.anchorMin = Vector2.zero;
        chat.anchorMax = Vector2.one;
        chat.offsetMin = new Vector2(28f, 24f);
        chat.offsetMax = new Vector2(-504f, -128f);
        refs.chatCard = chat;

        UIRoundRect chatBg = chatGo.AddComponent<UIRoundRect>();
        chatBg.color = Card;
        chatBg.radius = 20f;
        chatBg.borderWidth = 1f;
        chatBg.borderColor = CardBorder;
        chatBg.raycastTarget = false;

        // 卡片标题
        UIRoundRect accent = NewRR(chat, "ChatAccent", Accent, 1.5f);
        AtTL(accent.rectTransform, 12f, 22f, 3f, 20f);
        accent.color = Hex("#31D7FF", 1f);
        accent.color2 = Hex("#2D7DFF", 0.2f);
        accent.gradient = true;
        accent.verticalGradient = true;
        accent.Refresh();

        Text chatTitle = Tx(chat, "ChatTitle", "对话记录", 17, TextMain,
                            TextAnchor.MiddleLeft, FontStyle.Bold, font);
        AtTL(chatTitle.rectTransform, 24f, 18f, 260f, 28f);
        chatTitle.horizontalOverflow = HorizontalWrapMode.Overflow;

        Text meta = Tx(chat, "ChatMeta", "上下文已同步 · 支持语音与文字", 12, TextMuted,
                       TextAnchor.MiddleRight, FontStyle.Normal, font);
        SetRect(meta.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-24f, -22f), new Vector2(360f, 20f));
        meta.horizontalOverflow = HorizontalWrapMode.Overflow;

        UIRoundRect headLine = NewRR(chat, "ChatHeadLine", Hex("#3C7FA6", 0.20f), 0.5f);
        TopStretch(headLine.rectTransform, 20f, 20f, 64f, 1f);

        // 对话主体
        GameObject bodyGo = NewGo("ChatBody", chat);
        RectTransform body = bodyGo.GetComponent<RectTransform>();
        body.anchorMin = Vector2.zero;
        body.anchorMax = Vector2.one;
        body.offsetMin = new Vector2(20f, 214f);
        body.offsetMax = new Vector2(-20f, -78f);

        UIRoundRect bodyBg = bodyGo.AddComponent<UIRoundRect>();
        bodyBg.color = ChatBody;
        bodyBg.radius = 16f;
        bodyBg.borderWidth = 1f;
        bodyBg.borderColor = ChatBodyBorder;
        bodyBg.raycastTarget = false;

        // 滚动区
        GameObject scrollGo = NewGo("ScrollView", body);
        RectTransform scrollRect = scrollGo.GetComponent<RectTransform>();
        scrollRect.anchorMin = Vector2.zero;
        scrollRect.anchorMax = Vector2.one;
        scrollRect.offsetMin = new Vector2(2f, 2f);
        scrollRect.offsetMax = new Vector2(-18f, -2f);

        ScrollRect scroll = scrollGo.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = true;
        scroll.decelerationRate = 0.135f;
        scroll.scrollSensitivity = 46f;
        scroll.elasticity = 0.08f;

        GameObject viewportGo = NewGo("Viewport", scrollGo.transform);
        RectTransform viewport = viewportGo.GetComponent<RectTransform>();
        Stretch(viewport, 0f, 0f, 0f, 0f);

        Image viewportImage = viewportGo.AddComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.001f);
        viewportImage.raycastTarget = true;
        viewportGo.AddComponent<RectMask2D>();

        GameObject contentGo = NewGo("Content", viewportGo.transform);
        RectTransform content = contentGo.GetComponent<RectTransform>();
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        VerticalLayoutGroup layout = contentGo.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(16, 16, 16, 20);
        layout.spacing = 18f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = contentGo.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.content = content;
        scroll.viewport = viewport;

        // 细滚动条
        GameObject barGo = NewGo("Scrollbar", body);
        RectTransform barRect = barGo.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(1f, 0f);
        barRect.anchorMax = new Vector2(1f, 1f);
        barRect.pivot = new Vector2(1f, 0.5f);
        barRect.anchoredPosition = new Vector2(-4f, 0f);
        barRect.sizeDelta = new Vector2(6f, -24f);

        UIRoundRect barTrack = barGo.AddComponent<UIRoundRect>();
        barTrack.color = new Color(1f, 1f, 1f, 0.035f);
        barTrack.radius = 3f;
        barTrack.raycastTarget = true;

        Scrollbar scrollbar = barGo.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
        scrollbar.transition = Selectable.Transition.ColorTint;

        GameObject areaGo = NewGo("SlidingArea", barGo.transform);
        RectTransform area = areaGo.GetComponent<RectTransform>();
        Stretch(area, 1f, 1f, 1f, 1f);

        GameObject handleGo = NewGo("Handle", areaGo.transform);
        RectTransform handle = handleGo.GetComponent<RectTransform>();
        Stretch(handle, 0f, 0f, 0f, 0f);

        UIRoundRect handleBg = handleGo.AddComponent<UIRoundRect>();
        handleBg.color = Hex("#00C3FF", 0.42f);
        handleBg.radius = 3f;
        handleBg.raycastTarget = true;

        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handleBg;

        ColorBlock barColors = scrollbar.colors;
        barColors.normalColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        barColors.highlightedColor = Color.white;
        barColors.pressedColor = new Color(0.6f, 0.6f, 0.6f, 1f);
        barColors.selectedColor = barColors.normalColor;
        barColors.fadeDuration = 0.08f;
        scrollbar.colors = barColors;

        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        refs.scroll = scroll;
        refs.scrollbar = scrollbar;
        refs.content = content;

        // ---------------- 底部输入区 ----------------

        // 快捷问题：全部缩小后排在输入框上方
        GameObject quickGo = NewGo("QuickRow", chat);
        RectTransform quickRect = quickGo.GetComponent<RectTransform>();
        AtBottomStretch(quickRect, 22f, 22f, 172f, 34f);

        HorizontalLayoutGroup quickLayout = quickGo.AddComponent<HorizontalLayoutGroup>();
        quickLayout.padding = new RectOffset(0, 0, 0, 0);
        quickLayout.spacing = 8f;
        quickLayout.childAlignment = TextAnchor.MiddleLeft;
        quickLayout.childControlWidth = true;
        quickLayout.childControlHeight = true;
        quickLayout.childForceExpandWidth = false;
        quickLayout.childForceExpandHeight = false;

        Text quickTitle = Tx(quickRect, "QuickTitle", "快捷提问", 13, TextMuted,
                             TextAnchor.MiddleLeft, FontStyle.Normal, font);
        LayoutElement quickTitleElement = quickTitle.gameObject.AddComponent<LayoutElement>();
        quickTitleElement.preferredWidth = 64f;
        quickTitleElement.minWidth = 54f;
        quickTitleElement.preferredHeight = 34f;
        quickTitleElement.minHeight = 34f;
        quickTitleElement.flexibleWidth = 0f;
        quickTitle.horizontalOverflow = HorizontalWrapMode.Overflow;

        var chips = new Button[DefaultQuestions.Length];
        var chipBgs = new UIRoundRect[DefaultQuestions.Length];
        for (int i = 0; i < DefaultQuestions.Length; i++)
        {
            UIRoundRect chipBg;
            chips[i] = QuickChip(quickRect, "QuickChip" + i, DefaultQuestions[i], font, out chipBg);
            chipBgs[i] = chipBg;
        }

        refs.quickButtons = chips;
        refs.quickBgs = chipBgs;
        refs.quickQuestions = DefaultQuestions;

        GameObject voiceBarGo = NewGo("VoiceBar", chat);
        RectTransform voiceBar = voiceBarGo.GetComponent<RectTransform>();
        AtBottomStretch(voiceBar, 22f, 22f, 136f, 28f);

        UIRoundRect voiceBarBg = voiceBarGo.AddComponent<UIRoundRect>();
        voiceBarBg.color = new Color(0f, 0f, 0f, 0f);
        voiceBarBg.radius = 8f;
        voiceBarBg.raycastTarget = false;
        refs.voiceBarBg = voiceBarBg;

        var waves = new UIRoundRect[5];
        for (int i = 0; i < waves.Length; i++)
        {
            UIRoundRect wave = NewRR(voiceBar, "Wave" + i, TextDim, 2f);
            wave.rectTransform.anchorMin = new Vector2(0f, 0f);
            wave.rectTransform.anchorMax = new Vector2(0f, 0f);
            wave.rectTransform.pivot = new Vector2(0.5f, 0f);
            wave.rectTransform.anchoredPosition = new Vector2(28f + i * 9f, 5f);
            wave.rectTransform.sizeDelta = new Vector2(4f, 3f);
            waves[i] = wave;
        }
        refs.waveBars = waves;

        Text voiceHint = Tx(voiceBar, "VoiceHint",
                            "语音提问 · 点击输入框右侧麦克风，直接说出你的问题", 14,
                            TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal, font);
        voiceHint.rectTransform.anchorMin = new Vector2(0f, 0f);
        voiceHint.rectTransform.anchorMax = new Vector2(1f, 1f);
        voiceHint.rectTransform.offsetMin = new Vector2(72f, 2f);
        voiceHint.rectTransform.offsetMax = new Vector2(-10f, -2f);
        voiceHint.horizontalOverflow = HorizontalWrapMode.Wrap;
        voiceHint.verticalOverflow = VerticalWrapMode.Truncate;
        refs.voiceHint = voiceHint;

        // 输入框 + 发送
        GameObject fieldRow = NewGo("Composer", chat);
        RectTransform field = fieldRow.GetComponent<RectTransform>();
        AtBottomStretch(field, 22f, 22f, 56f, 66f);

        GameObject inputGo = NewGo("InputField", field);
        RectTransform inputRect = inputGo.GetComponent<RectTransform>();
        inputRect.anchorMin = new Vector2(0f, 0f);
        inputRect.anchorMax = new Vector2(1f, 0f);
        inputRect.pivot = new Vector2(0f, 0f);
        inputRect.offsetMin = new Vector2(0f, 0f);
        inputRect.offsetMax = new Vector2(-120f, 66f);

        UIRoundRect inputBg = inputGo.AddComponent<UIRoundRect>();
        inputBg.color = InputFill;
        inputBg.radius = 18f;
        inputBg.borderWidth = 1f;
        inputBg.borderColor = InputBorder;
        inputBg.raycastTarget = true;
        refs.inputBg = inputBg;

        InputField input = inputGo.AddComponent<InputField>();
        input.targetGraphic = inputBg;
        input.transition = Selectable.Transition.None;
        input.lineType = InputField.LineType.MultiLineNewline;
        input.contentType = InputField.ContentType.Standard;
        input.characterLimit = 0;
        input.customCaretColor = true;
        input.caretColor = Accent;
        input.caretWidth = 2;
        input.selectionColor = new Color(0f, 0.765f, 1f, 0.35f);
        input.navigation = new Navigation { mode = Navigation.Mode.None };

        Text inputText = Tx(inputRect, "Text", "", 20, TextMain,
                            TextAnchor.MiddleLeft, FontStyle.Normal, font);
        Stretch(inputText.rectTransform, 22f, 10f, 112f, 10f);
        inputText.supportRichText = false;
        inputText.horizontalOverflow = HorizontalWrapMode.Wrap;
        inputText.verticalOverflow = VerticalWrapMode.Truncate;
        inputText.lineSpacing = 1.1f;

        Text placeholder = Tx(inputRect, "Placeholder", "输入问题，或点击麦克风说话…", 18,
                              Hex("#7E9EB5", 0.95f), TextAnchor.MiddleLeft, FontStyle.Normal, font);
        Stretch(placeholder.rectTransform, 22f, 10f, 112f, 10f);
        placeholder.supportRichText = false;
        placeholder.horizontalOverflow = HorizontalWrapMode.Wrap;
        placeholder.verticalOverflow = VerticalWrapMode.Truncate;

        input.textComponent = inputText;
        input.placeholder = placeholder;
        input.text = string.Empty;
        refs.input = input;

        // 聆听时向外扩散的两圈光晕（放在麦克风按钮下面，向按钮四周扩散）
        var pulseRects = new RectTransform[2];
        var pulseGroups = new CanvasGroup[2];
        for (int i = 0; i < 2; i++)
        {
            GameObject pulseGo = NewGo("MicPulse" + i, inputRect);
            RectTransform pulse = pulseGo.GetComponent<RectTransform>();
            pulse.anchorMin = new Vector2(1f, 0.5f);
            pulse.anchorMax = new Vector2(1f, 0.5f);
            pulse.pivot = new Vector2(0.5f, 0.5f);
            pulse.anchoredPosition = new Vector2(-56f, 0f);
            pulse.sizeDelta = new Vector2(104f, 54f);

            UIRoundRect ring = pulseGo.AddComponent<UIRoundRect>();
            ring.color = new Color(0f, 0f, 0f, 0f);
            ring.radius = 16f;
            ring.borderWidth = 1.6f;
            ring.borderColor = Hex("#FF6B7A", 0.85f);
            ring.raycastTarget = false;

            CanvasGroup pulseGroup = pulseGo.AddComponent<CanvasGroup>();
            pulseGroup.alpha = 0f;
            pulseGroup.blocksRaycasts = false;
            pulseGo.SetActive(true);

            pulseRects[i] = pulse;
            pulseGroups[i] = pulseGroup;
        }
        refs.micPulseRects = pulseRects;
        refs.micPulseGroups = pulseGroups;

        // 麦克风按钮（输入框右侧）
        GameObject micGo = NewGo("MicButton", inputRect);
        RectTransform micRect = micGo.GetComponent<RectTransform>();
        micRect.anchorMin = new Vector2(1f, 0.5f);
        micRect.anchorMax = new Vector2(1f, 0.5f);
        micRect.pivot = new Vector2(1f, 0.5f);
        micRect.anchoredPosition = new Vector2(-8f, 0f);
        micRect.sizeDelta = new Vector2(96f, 48f);

        UIRoundRect micBg = micGo.AddComponent<UIRoundRect>();
        micBg.color = Hex("#10293C", 0.96f);
        micBg.radius = 14f;
        micBg.borderWidth = 1f;
        micBg.borderColor = Hex("#1E5A78", 0.85f);
        micBg.raycastTarget = true;
        refs.micBg = micBg;

        Button micButton = micGo.AddComponent<Button>();
        micButton.targetGraphic = micBg;
        ApplyButtonColors(micButton);
        micButton.navigation = new Navigation { mode = Navigation.Mode.None };

        MicIcon(micRect, "MicGlyph", 12f, 13f, 16f, 22f, AccentSoft);
        Transform micGlyph = micRect.Find("MicGlyph");
        if (micGlyph != null)
            refs.micGlyphs = micGlyph.GetComponentsInChildren<UIRoundRect>(true);

        Text micLabel = Tx(micRect, "MicLabel", "语音", 15, AccentSoft,
                           TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtLeftCenter(micLabel.rectTransform, 36f, 0f, 52f, 22f);
        micLabel.horizontalOverflow = HorizontalWrapMode.Overflow;

        refs.micButton = micButton;
        refs.micLabel = micLabel;

        // 发送
        GameObject sendGo = NewGo("SendButton", field);
        RectTransform sendRect = sendGo.GetComponent<RectTransform>();
        sendRect.anchorMin = new Vector2(1f, 0f);
        sendRect.anchorMax = new Vector2(1f, 0f);
        sendRect.pivot = new Vector2(1f, 0f);
        sendRect.anchoredPosition = Vector2.zero;
        sendRect.sizeDelta = new Vector2(108f, 66f);

        UIRoundRect sendBg = sendGo.AddComponent<UIRoundRect>();
        sendBg.color = Hex("#2D7DFF", 1f);
        sendBg.color2 = Hex("#00C3FF", 1f);
        sendBg.gradient = true;
        sendBg.verticalGradient = false;
        sendBg.radius = 18f;
        sendBg.raycastTarget = true;

        Button sendButton = sendGo.AddComponent<Button>();
        sendButton.targetGraphic = sendBg;
        ApplyButtonColors(sendButton);
        sendButton.navigation = new Navigation { mode = Navigation.Mode.None };

        Text sendLabel = Tx(sendRect, "Label", "发送", 19, DarkText,
                            TextAnchor.MiddleCenter, FontStyle.Bold, font);
        Stretch(sendLabel.rectTransform, 6f, 0f, 6f, 0f);
        sendLabel.horizontalOverflow = HorizontalWrapMode.Overflow;

        CanvasGroup sendGroup = sendGo.AddComponent<CanvasGroup>();
        refs.sendButton = sendButton;
        refs.sendGroup = sendGroup;
        refs.sendLabel = sendLabel;

        // 底部状态行
        GameObject statusGo = NewGo("StatusRow", chat);
        RectTransform statusRect = statusGo.GetComponent<RectTransform>();
        AtBottomStretch(statusRect, 24f, 24f, 22f, 24f);

        Text status = Tx(statusRect, "StatusText", "", 13, TextMuted,
                         TextAnchor.MiddleLeft, FontStyle.Normal, font);
        status.rectTransform.anchorMin = new Vector2(0f, 0f);
        status.rectTransform.anchorMax = new Vector2(1f, 1f);
        status.rectTransform.offsetMin = new Vector2(2f, 0f);
        status.rectTransform.offsetMax = new Vector2(-280f, 0f);
        status.horizontalOverflow = HorizontalWrapMode.Wrap;
        status.verticalOverflow = VerticalWrapMode.Truncate;
        refs.statusText = status;

        Text rightHint = Tx(statusRect, "RightHint", "Enter 发送 · 支持语音提问", 12, TextMuted,
                            TextAnchor.MiddleRight, FontStyle.Normal, font);
        rightHint.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        rightHint.rectTransform.anchorMax = new Vector2(1f, 1f);
        rightHint.rectTransform.offsetMin = new Vector2(0f, 0f);
        rightHint.rectTransform.offsetMax = new Vector2(0f, 0f);
        rightHint.horizontalOverflow = HorizontalWrapMode.Overflow;
        refs.rightHint = rightHint;
    }

    // ===================================================================== 消息气泡

    public static GameObject AddWelcome(RectTransform content, Font font, string agentName,
                                        string greeting, string body, string hint)
    {
        float available = ResolveAvailableWidth(content);
        float bubbleW = Mathf.Min(980f, Mathf.Max(560f, available - 70f));
        float textW = bubbleW - 60f;

        GameObject row = NewRow(content, 280f, "WelcomeRow");
        RectTransform rowRect = row.GetComponent<RectTransform>();

        AddAiAvatar(rowRect, font, 40f);
        AddNameAndTime(rowRect, font, agentName, 52f);

        UIRoundRect bubble = NewRR(rowRect, "Bubble", Hex("#0D2031", 0.96f), 18f);
        bubble.color2 = Hex("#0A1726", 0.96f);
        bubble.gradient = true;
        bubble.verticalGradient = true;
        bubble.radii = new Vector4(8f, 18f, 18f, 18f);
        bubble.borderWidth = 1.2f;
        bubble.borderColor = Hex("#1B6F91", 0.55f);
        bubble.raycastTarget = false;
        AtTL(bubble.rectTransform, 52f, 24f, bubbleW, 120f);

        UIRoundRect accent = NewRR(bubble.rectTransform, "Accent", Hex("#00C3FF", 0.9f), 1.5f);
        AtTL(accent.rectTransform, 12f, 20f, 3f, 48f);
        accent.color = Hex("#31D7FF", 0.95f);
        accent.color2 = Hex("#2D7DFF", 0.05f);
        accent.gradient = true;
        accent.verticalGradient = true;
        accent.Refresh();

        Text greet = Tx(bubble.rectTransform, "Greeting", greeting, 23, TextMain,
                        TextAnchor.UpperLeft, FontStyle.Bold, font);
        AtTL(greet.rectTransform, 28f, 20f, textW, 34f);
        greet.lineSpacing = 1.2f;

        Text bodyText = Tx(bubble.rectTransform, "Body", body, 19, TextSub,
                           TextAnchor.UpperLeft, FontStyle.Normal, font);
        AtTL(bodyText.rectTransform, 28f, 60f, textW, 60f);
        bodyText.lineSpacing = 1.3f;

        UIRoundRect hintDot = NewRR(bubble.rectTransform, "HintDot", Green, 3.5f);
        SetRect(hintDot.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(28f, 0f), new Vector2(7f, 7f));

        Text hintText = Tx(bubble.rectTransform, "Hint", hint, 14, TextSub,
                           TextAnchor.UpperLeft, FontStyle.Normal, font);
        AtTL(hintText.rectTransform, 42f, 0f, textW - 14f, 22f);

        Vector2 greetSize = MeasureText(greet, greeting, textW);
        Vector2 bodySize = MeasureText(bodyText, body, textW);
        float hintH = 20f;

        float greetY = 20f;
        float bodyY = greetY + greetSize.y + 8f;
        float hintY = bodyY + bodySize.y + 14f;
        float bubbleH = hintY + hintH + 20f;

        greet.rectTransform.sizeDelta = new Vector2(textW, greetSize.y + 2f);
        bodyText.rectTransform.anchoredPosition = new Vector2(28f, -bodyY);
        bodyText.rectTransform.sizeDelta = new Vector2(textW, bodySize.y + 2f);
        hintDot.rectTransform.anchoredPosition = new Vector2(28f, -hintY - 7f);
        hintText.rectTransform.anchoredPosition = new Vector2(42f, -hintY);
        hintText.rectTransform.sizeDelta = new Vector2(textW - 14f, hintH);

        accent.rectTransform.sizeDelta = new Vector2(3f, Mathf.Max(24f, bubbleH - 36f));

        bubble.rectTransform.sizeDelta = new Vector2(bubbleW, bubbleH);
        SetRowHeight(row, 24f + bubbleH + 10f);
        return row;
    }

    public static GameObject AddAi(RectTransform content, Font font, string agentName, string text,
                                   Action<string, Text> onSpeak, Action<string, Text> onCopy)
    {
        float available = ResolveAvailableWidth(content);
        bool hasTable = MarkdownTableUI.ContainsTable(text);

        // 带表格的回答允许更宽的气泡，否则 5~6 列会被挤成一团。
        float maxBubble = hasTable
            ? Mathf.Min(1180f, Mathf.Max(420f, available - 70f))
            : Mathf.Min(920f, Mathf.Max(360f, available - 70f));

        GameObject row = NewRow(content, 120f, "AiMessage");
        RectTransform rowRect = row.GetComponent<RectTransform>();

        AddAiAvatar(rowRect, font, 38f);
        AddNameAndTime(rowRect, font, agentName, 52f);

        UIRoundRect bubble = NewRR(rowRect, "Bubble", Hex("#0F2234", 0.96f), 18f);
        bubble.color2 = Hex("#0B1927", 0.96f);
        bubble.gradient = true;
        bubble.verticalGradient = true;
        bubble.radii = new Vector4(6f, 16f, 16f, 16f);
        bubble.borderWidth = 1f;
        bubble.borderColor = Hex("#1E3E55", 0.85f);
        bubble.raycastTarget = false;
        AtTL(bubble.rectTransform, 52f, 24f, maxBubble, 60f);

        float bubbleW;
        float bubbleH;

        if (hasTable)
        {
            float innerWidth, innerHeight;
            MarkdownTableUI.Build(bubble.rectTransform, font, text, maxBubble - 36f,
                                   out innerWidth, out innerHeight);

            bubbleW = Mathf.Clamp(innerWidth + 36f, 150f, maxBubble);
            bubbleH = Mathf.Max(innerHeight + 28f, 58f);
            bubble.rectTransform.sizeDelta = new Vector2(bubbleW, bubbleH);
        }
        else
        {
            Text body = Tx(bubble.rectTransform, "Text", text, BodyFontSize, TextMain,
                           TextAnchor.UpperLeft, FontStyle.Normal, font);
            Stretch(body.rectTransform, 18f, 14f, 18f, 14f);
            body.lineSpacing = 1.3f;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;

            Vector2 measured = MeasureText(body, text, Mathf.Max(80f, maxBubble - 36f));
            bubbleW = Mathf.Clamp(measured.x + 36f, 150f, maxBubble);
            bubbleH = Mathf.Max(measured.y + 30f, 58f);
            bubble.rectTransform.sizeDelta = new Vector2(bubbleW, bubbleH);
        }

        float actionsY = 24f + bubbleH + 6f;

        if (onSpeak != null)
        {
            Text speakLabel;
            Button speak = TextAction(rowRect, "SpeakAction", "朗读", 54f, actionsY, font, out speakLabel);
            string captured = text;
            speak.onClick.AddListener(() => onSpeak(captured, speakLabel));
        }

        if (onCopy != null)
        {
            Text copyLabel;
            Button copy = TextAction(rowRect, "CopyAction", "复制", 112f, actionsY, font, out copyLabel);
            string captured = text;
            copy.onClick.AddListener(() => onCopy(captured, copyLabel));
        }

        SetRowHeight(row, 24f + bubbleH + 6f + 24f);
        return row;
    }

    public static GameObject AddUser(RectTransform content, Font font, string text)
    {
        float available = ResolveAvailableWidth(content);
        float maxBubble = Mathf.Min(860f, Mathf.Max(300f, available - 70f));

        GameObject row = NewRow(content, 100f, "UserMessage");
        RectTransform rowRect = row.GetComponent<RectTransform>();

        Text time = Tx(rowRect, "Time", DateTime.Now.ToString("HH:mm"), 12, TextMuted,
                       TextAnchor.MiddleRight, FontStyle.Normal, font);
        SetRect(time.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(0f, -2f), new Vector2(60f, 18f));
        time.horizontalOverflow = HorizontalWrapMode.Overflow;

        UIRoundRect bubble = NewRR(rowRect, "Bubble", Hex("#0A5F8C", 0.98f), 18f);
        bubble.color2 = Hex("#0E83B2", 0.98f);
        bubble.gradient = true;
        bubble.verticalGradient = false;
        bubble.radii = new Vector4(16f, 6f, 16f, 16f);
        bubble.borderWidth = 1f;
        bubble.borderColor = Hex("#35B9E8", 0.45f);
        bubble.raycastTarget = false;

        Text body = Tx(bubble.rectTransform, "Text", text, BodyFontSize, Hex("#F4FCFF", 1f),
                       TextAnchor.UpperLeft, FontStyle.Normal, font);
        Stretch(body.rectTransform, 18f, 14f, 18f, 14f);
        body.lineSpacing = 1.3f;
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.verticalOverflow = VerticalWrapMode.Overflow;

        Vector2 measured = MeasureText(body, text, Mathf.Max(80f, maxBubble - 36f));
        float bubbleW = Mathf.Clamp(measured.x + 36f, 110f, maxBubble);
        float bubbleH = Mathf.Max(measured.y + 30f, 54f);

        AtTR(bubble.rectTransform, 0f, 20f, bubbleW, bubbleH);
        SetRowHeight(row, 20f + bubbleH + 6f);
        return row;
    }

    public static GameObject AddNotice(RectTransform content, Font font, string text, bool error)
    {
        float available = ResolveAvailableWidth(content);
        float maxBubble = Mathf.Min(1000f, Mathf.Max(360f, available - 70f));

        Color tone = error ? Red : Amber;

        GameObject row = NewRow(content, 100f, error ? "ErrorRow" : "NoticeRow");
        RectTransform rowRect = row.GetComponent<RectTransform>();

        GameObject avatarGo = NewGo("Avatar", rowRect);
        RectTransform avatar = avatarGo.GetComponent<RectTransform>();
        AtTL(avatar, 0f, 3f, 32f, 32f);

        UIRoundRect avatarBg = avatarGo.AddComponent<UIRoundRect>();
        avatarBg.color = WithAlpha(tone, 0.16f);
        avatarBg.radius = 16f;
        avatarBg.borderWidth = 1f;
        avatarBg.borderColor = WithAlpha(tone, 0.5f);
        avatarBg.raycastTarget = false;

        Text mark = Tx(avatar, "Mark", "!", 17, tone, TextAnchor.MiddleCenter, FontStyle.Bold, font);
        Stretch(mark.rectTransform, 0f, 0f, 0f, 0f);

        Text name = Tx(rowRect, "Name", "系统", 13, tone, TextAnchor.MiddleLeft,
                       FontStyle.Normal, font);
        AtTL(name.rectTransform, 44f, 2f, 90f, 18f);
        name.horizontalOverflow = HorizontalWrapMode.Overflow;

        Text time = Tx(rowRect, "Time", DateTime.Now.ToString("HH:mm"), 12, TextMuted,
                       TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtTL(time.rectTransform, 90f, 2f, 60f, 18f);
        time.horizontalOverflow = HorizontalWrapMode.Overflow;

        UIRoundRect bubble = NewRR(rowRect, "Bubble", WithAlpha(tone, 0.10f), 14f);
        bubble.radii = new Vector4(6f, 14f, 14f, 14f);
        bubble.borderWidth = 1f;
        bubble.borderColor = WithAlpha(tone, 0.32f);
        bubble.raycastTarget = false;
        AtTL(bubble.rectTransform, 44f, 24f, maxBubble, 50f);

        Text body = Tx(bubble.rectTransform, "Text", text, 17,
                       error ? Hex("#FFD7DC", 1f) : Hex("#FFE7C4", 1f),
                       TextAnchor.UpperLeft, FontStyle.Normal, font);
        Stretch(body.rectTransform, 16f, 13f, 16f, 13f);
        body.lineSpacing = 1.3f;

        Vector2 measured = MeasureText(body, text, Mathf.Max(80f, maxBubble - 32f));
        float bubbleW = Mathf.Clamp(measured.x + 32f, 180f, maxBubble);
        float bubbleH = Mathf.Max(measured.y + 26f, 44f);
        bubble.rectTransform.sizeDelta = new Vector2(bubbleW, bubbleH);

        SetRowHeight(row, 24f + bubbleH + 8f);
        return row;
    }

    public static GameObject AddThinking(RectTransform content, Font font, string agentName,
                                         out UIRoundRect[] dots)
    {
        GameObject row = NewRow(content, 88f, "ThinkingRow");
        RectTransform rowRect = row.GetComponent<RectTransform>();

        AddAiAvatar(rowRect, font, 38f);
        AddNameAndTime(rowRect, font, agentName, 52f);

        UIRoundRect bubble = NewRR(rowRect, "Bubble", Hex("#0E2030", 0.95f), 16f);
        bubble.radii = new Vector4(6f, 16f, 16f, 16f);
        bubble.borderWidth = 1f;
        bubble.borderColor = Hex("#1C3A50", 0.8f);
        bubble.raycastTarget = false;
        AtTL(bubble.rectTransform, 52f, 24f, 216f, 58f);

        Text label = Tx(bubble.rectTransform, "Label", "正在思考", 17, TextSub,
                        TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtTL(label.rectTransform, 18f, 17f, 110f, 24f);
        label.horizontalOverflow = HorizontalWrapMode.Overflow;

        var result = new UIRoundRect[3];
        for (int i = 0; i < 3; i++)
        {
            UIRoundRect dot = NewRR(bubble.rectTransform, "Dot" + i, AccentSoft, 4f);
            dot.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            dot.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            dot.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            dot.rectTransform.anchoredPosition = new Vector2(136f + i * 16f, 0f);
            dot.rectTransform.sizeDelta = new Vector2(8f, 8f);
            result[i] = dot;
        }

        dots = result;
        return row;
    }

    // ===================================================================== 状态样式

    public static void SetMicListening(AgentMain6Refs refs, bool listening)
    {
        if (refs == null) return;

        if (refs.micBg != null)
        {
            if (listening)
            {
                refs.micBg.color = Hex("#B32236", 0.95f);
                refs.micBg.color2 = Hex("#FF5A6A", 0.9f);
                refs.micBg.gradient = true;
                refs.micBg.verticalGradient = false;
                refs.micBg.borderColor = Hex("#FF8D99", 0.8f);
                refs.micBg.Refresh();
            }
            else
            {
                refs.micBg.color = Hex("#10293C", 0.96f);
                refs.micBg.gradient = false;
                refs.micBg.borderColor = Hex("#1E5A78", 0.85f);
                refs.micBg.Refresh();
            }
        }

        if (refs.micLabel != null)
        {
            refs.micLabel.text = listening ? "聆听中" : "语音";
            refs.micLabel.color = listening ? Color.white : AccentSoft;
        }

        if (refs.micGlyphs != null)
        {
            Color glyphColor = listening ? Color.white : AccentSoft;
            for (int i = 0; i < refs.micGlyphs.Length; i++)
            {
                if (refs.micGlyphs[i] != null) refs.micGlyphs[i].SetFill(glyphColor);
            }
        }

        if (refs.voiceBarBg != null)
        {
            refs.voiceBarBg.color = listening ? Hex("#FF5A6A", 0.07f) : new Color(0f, 0f, 0f, 0f);
            refs.voiceBarBg.borderWidth = listening ? 1f : 0f;
            refs.voiceBarBg.borderColor = Hex("#FF6B7A", 0.22f);
            refs.voiceBarBg.Refresh();
        }

        if (refs.micPulseGroups != null)
        {
            for (int i = 0; i < refs.micPulseGroups.Length; i++)
            {
                if (refs.micPulseGroups[i] == null) continue;
                refs.micPulseGroups[i].alpha = 0f;
                refs.micPulseGroups[i].gameObject.SetActive(listening);
            }
        }

        if (!listening) SetWaveIdle(refs);
    }

    public static void AnimateListening(AgentMain6Refs refs, bool listening, float time)
    {
        if (refs == null || !listening) return;

        if (refs.micPulseGroups != null && refs.micPulseRects != null)
        {
            for (int i = 0; i < refs.micPulseGroups.Length; i++)
            {
                CanvasGroup group = refs.micPulseGroups[i];
                RectTransform rect = refs.micPulseRects[i];
                if (group == null || rect == null) continue;

                float t = Mathf.Repeat(time * 0.9f + i * 0.5f, 1f);
                rect.localScale = Vector3.one * (1f + t * 0.35f);
                group.alpha = (1f - t) * 0.45f;
            }
        }

        if (refs.waveBars != null)
        {
            for (int i = 0; i < refs.waveBars.Length; i++)
            {
                UIRoundRect bar = refs.waveBars[i];
                if (bar == null) continue;

                float wave = Mathf.Sin(time * 8f + i * 0.9f);
                float wave2 = Mathf.Sin(time * 13f + i * 0.4f);
                float h = 7f + Mathf.Abs(wave * 0.6f + wave2 * 0.4f) * 13f;

                bar.rectTransform.sizeDelta = new Vector2(4f, h);
                Color c = RecordingWave;
                c.a = 0.55f + Mathf.Abs(wave) * 0.45f;
                bar.SetFill(c);
            }
        }
    }

    public static void SetWaveIdle(AgentMain6Refs refs)
    {
        if (refs == null || refs.waveBars == null) return;

        for (int i = 0; i < refs.waveBars.Length; i++)
        {
            UIRoundRect bar = refs.waveBars[i];
            if (bar == null) continue;
            bar.rectTransform.sizeDelta = new Vector2(4f, 3f);
            bar.SetFill(TextDim);
        }
    }

    public static void SetTtsStyle(AgentMain6Refs refs, bool on)
    {
        if (refs == null) return;

        if (refs.ttsBg != null)
        {
            refs.ttsBg.color = on ? Hex("#0A2B3B", 0.92f) : CardSoft;
            refs.ttsBg.borderColor = on ? Hex("#00C3FF", 0.42f) : CardSoftBorder;
            refs.ttsBg.Refresh();
        }

        if (refs.ttsDot != null)
        {
            refs.ttsDot.color = on ? Green : TextDim;
            refs.ttsDot.Refresh();
        }

        if (refs.ttsLabel != null)
            refs.ttsLabel.color = on ? TextMain : TextSub;
    }

    public static void SetOnlineStyle(AgentMain6Refs refs, bool online)
    {
        if (refs == null) return;

        if (refs.onlineDot != null)
        {
            refs.onlineDot.color = online ? Green : Amber;
            refs.onlineDot.Refresh();
        }

        if (refs.onlineLabel != null)
        {
            refs.onlineLabel.text = online ? "AgentArts 在线" : "接口未配置";
            refs.onlineLabel.color = online ? TextSub : Amber;
        }
    }

    public static void SetVoiceReady(AgentMain6Refs refs, bool ready)
    {
        if (refs == null) return;

        if (refs.voiceReadyDot != null)
        {
            refs.voiceReadyDot.color = ready ? Green : TextDim;
            refs.voiceReadyDot.Refresh();
        }

        if (refs.voiceReadyLabel != null)
        {
            refs.voiceReadyLabel.text = ready ? "中文语音识别已就绪" : "当前系统不支持语音识别";
            refs.voiceReadyLabel.color = ready ? Green : TextMuted;
        }
    }

    // ===================================================================== 通用 UI 工具

    static GameObject NewGo(string name, Transform parent)
    {
        // 显式带上 CanvasRenderer：否则运行时的 Ring 等自定义 Graphic 会缺 CanvasRenderer，
        // 导致 RectMask2D 裁剪和 GraphicRaycaster 射线检测抛异常（所有按钮都点不动）。
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.layer = parent != null ? parent.gameObject.layer : 5;
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }

    static UIRoundRect NewRR(Transform parent, string name, Color fill, float radius)
    {
        GameObject go = NewGo(name, parent);
        UIRoundRect rr = go.AddComponent<UIRoundRect>();
        rr.color = fill;
        rr.radius = radius;
        rr.raycastTarget = false;
        return rr;
    }

    static Text Tx(Transform parent, string name, string value, int size, Color color,
                   TextAnchor alignment, FontStyle style, Font font)
    {
        GameObject go = NewGo(name, parent);
        Text text = go.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.fontStyle = style;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.lineSpacing = 1f;
        return text;
    }

    static Button PillButton(RectTransform parent, string name, string label, int fontSize,
                             float width, float height, Color fill, Color border, Color labelColor,
                             Font font, float rightOffset, out UIRoundRect bg, out Text labelText)
    {
        GameObject go = NewGo(name, parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        AtRightCenter(rt, rightOffset, width, height);

        bg = go.AddComponent<UIRoundRect>();
        bg.color = fill;
        bg.radius = 12f;
        bg.borderWidth = 1f;
        bg.borderColor = border;
        bg.raycastTarget = true;

        Button button = go.AddComponent<Button>();
        button.targetGraphic = bg;
        ApplyButtonColors(button);
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        labelText = Tx(rt, "Label", label, fontSize, labelColor,
                       TextAnchor.MiddleCenter, FontStyle.Normal, font);
        Stretch(labelText.rectTransform, 8f, 0f, 8f, 0f);
        labelText.horizontalOverflow = HorizontalWrapMode.Overflow;

        return button;
    }

    static Button TextAction(RectTransform parent, string name, string label, float x, float y,
                             Font font, out Text labelText)
    {
        GameObject go = NewGo(name, parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        AtTL(rt, x, y, 50f, 22f);

        UIRoundRect bg = go.AddComponent<UIRoundRect>();
        bg.color = new Color(1f, 1f, 1f, 0.001f);
        bg.radius = 4f;
        bg.raycastTarget = true;

        Button button = go.AddComponent<Button>();
        button.targetGraphic = bg;
        ApplyButtonColors(button);
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        labelText = Tx(rt, "Label", label, 14, TextMuted,
                       TextAnchor.MiddleLeft, FontStyle.Normal, font);
        Stretch(labelText.rectTransform, 2f, 0f, 2f, 0f);
        labelText.horizontalOverflow = HorizontalWrapMode.Overflow;

        ApplyHoverLabel(go, labelText, TextMuted, AccentSoft);
        return button;
    }

    static void ApplyButtonColors(Button button)
    {
        if (button == null) return;

        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        colors.selectedColor = colors.normalColor;
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }

    static void ApplyHoverLabel(GameObject go, Text label, Color normal, Color hover)
    {
        if (go == null || label == null) return;

        AgentHoverLabel hoverLabel = go.AddComponent<AgentHoverLabel>();
        hoverLabel.label = label;
        hoverLabel.normal = normal;
        hoverLabel.hover = hover;
    }

    static void AddAiAvatar(RectTransform row, Font font, float size)
    {
        GameObject root = NewGo("Avatar", row);
        RectTransform rt = root.GetComponent<RectTransform>();
        AtTL(rt, 0f, 2f, size, size);

        UIRoundRect ring = NewRR(rt, "Ring", new Color(0f, 0f, 0f, 0f), size * 0.5f);
        Stretch(ring.rectTransform, 0f, 0f, 0f, 0f);
        ring.borderWidth = 1f;
        ring.borderColor = Hex("#00C3FF", 0.45f);

        UIRoundRect core = NewRR(rt, "Core", Hex("#31D7FF", 1f), size * 0.5f - 3f);
        Stretch(core.rectTransform, 3f, 3f, 3f, 3f);
        core.color2 = Hex("#1F6BFF", 1f);
        core.gradient = true;
        core.verticalGradient = true;
        core.Refresh();

        Text ai = Tx(rt, "Text", "AI", 12, DarkText, TextAnchor.MiddleCenter, FontStyle.Bold, font);
        Stretch(ai.rectTransform, 0f, 0f, 0f, 0f);
    }

    static void AddNameAndTime(RectTransform row, Font font, string name, float x)
    {
        Text nameText = Tx(row, "Name", name, 13, Hex("#7FD8FF", 1f),
                           TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtTL(nameText.rectTransform, x, 2f, 72f, 18f);
        nameText.horizontalOverflow = HorizontalWrapMode.Overflow;

        Text time = Tx(row, "Time", DateTime.Now.ToString("HH:mm"), 12, TextMuted,
                       TextAnchor.MiddleLeft, FontStyle.Normal, font);
        AtTL(time.rectTransform, x + 78f, 3f, 60f, 18f);
        time.horizontalOverflow = HorizontalWrapMode.Overflow;
    }

    static void MicIcon(Transform parent, string name, float left, float top,
                        float w, float h, Color color)
    {
        GameObject root = NewGo(name, parent);
        RectTransform rt = root.GetComponent<RectTransform>();
        AtTL(rt, left, top, w, h);

        UIRoundRect head = NewRR(rt, "Head", color, 4.5f);
        SetRect(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(9f, 15f));

        UIRoundRect stem = NewRR(rt, "Stem", color, 1f);
        SetRect(stem.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(2f, 5f));

        UIRoundRect baseBar = NewRR(rt, "Base", color, 1f);
        SetRect(baseBar.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 1f), new Vector2(13f, 2f));

        UIRoundRect leftArm = NewRR(rt, "ArmL", color, 1f);
        leftArm.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        leftArm.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        leftArm.rectTransform.pivot = new Vector2(0.5f, 0f);
        leftArm.rectTransform.anchoredPosition = new Vector2(-5f, 4f);
        leftArm.rectTransform.sizeDelta = new Vector2(2f, 7f);

        UIRoundRect rightArm = NewRR(rt, "ArmR", color, 1f);
        rightArm.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        rightArm.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        rightArm.rectTransform.pivot = new Vector2(0.5f, 0f);
        rightArm.rectTransform.anchoredPosition = new Vector2(5f, 4f);
        rightArm.rectTransform.sizeDelta = new Vector2(2f, 7f);
    }

    static Image AddGlow(Transform parent, Vector2 anchor, float size, Color color, float pivotY = 0.5f)
    {
        GameObject go = NewGo("Glow", parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, pivotY);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(size, size);

        Image image = go.AddComponent<Image>();
        image.sprite = GlowSprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static Sprite GlowSprite
    {
        get
        {
            if (glowSprite != null) return glowSprite;

            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center) / (size * 0.5f);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }

            texture.Apply();
            glowSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size),
                                       new Vector2(0.5f, 0.5f), 100f);
            return glowSprite;
        }
    }

    static float ResolveAvailableWidth(RectTransform content)
    {
        if (content == null) return 1200f;

        float width = content.rect.width;
        VerticalLayoutGroup layout = content.GetComponent<VerticalLayoutGroup>();
        if (layout != null) width -= layout.padding.left + layout.padding.right;

        if (width <= 1f)
        {
            RectTransform viewport = content.parent as RectTransform;
            if (viewport != null) width = viewport.rect.width - 32f;
        }

        if (width <= 1f) width = 1200f;
        return Mathf.Max(360f, width);
    }

    static Vector2 MeasureText(Text label, string text, float maxWidth)
    {
        if (label == null) return new Vector2(maxWidth, 24f);
        if (string.IsNullOrEmpty(text)) return new Vector2(20f, label.fontSize * 1.4f);

        TextGenerator generator = label.cachedTextGeneratorForLayout;
        float pixelsPerUnit = label.pixelsPerUnit > 0f ? label.pixelsPerUnit : 1f;

        float preferred = generator.GetPreferredWidth(
            text, label.GetGenerationSettings(Vector2.zero)) / pixelsPerUnit;
        float width = Mathf.Clamp(preferred, 30f, maxWidth);

        float height = generator.GetPreferredHeight(
            text, label.GetGenerationSettings(new Vector2(width, 0f))) / pixelsPerUnit;
        if (height <= 0f) height = label.fontSize * 1.5f;

        return new Vector2(width, height);
    }

    static GameObject NewRow(RectTransform content, float initialHeight, string name)
    {
        GameObject row = NewGo(name, content);
        RectTransform rt = row.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, initialHeight);

        CanvasGroup group = row.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        AgentFadeIn fade = row.AddComponent<AgentFadeIn>();
        fade.duration = 0.22f;

        SetRowHeight(row, initialHeight);
        return row;
    }

    static void SetRowHeight(GameObject row, float height)
    {
        LayoutElement element = row.GetComponent<LayoutElement>();
        if (element == null) element = row.AddComponent<LayoutElement>();
        element.minHeight = height;
        element.preferredHeight = height;
        element.flexibleHeight = 0f;
    }

    static void AtTL(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
    }

    static void AtTR(RectTransform rect, float right, float y, float w, float h)
    {
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-right, -y);
        rect.sizeDelta = new Vector2(w, h);
    }

    static void AtLeftCenter(RectTransform rect, float left, float y, float w, float h)
    {
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(left, y);
        rect.sizeDelta = new Vector2(w, h);
    }

    static void AtRightCenter(RectTransform rect, float right, float w, float h)
    {
        rect.anchorMin = new Vector2(1f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(-right, 0f);
        rect.sizeDelta = new Vector2(w, h);
    }

    static void TopStretch(RectTransform rect, float left, float right, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(left, -(top + height));
        rect.offsetMax = new Vector2(-right, -top);
    }

    static void AtBottomStretch(RectTransform rect, float left, float right, float bottom, float height)
    {
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, bottom + height);
    }

    static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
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

    static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    static Color Hex(string hex, float alpha)
    {
        Color color;
        if (!ColorUtility.TryParseHtmlString(hex, out color)) color = Color.white;
        color.a = alpha;
        return color;
    }
}
