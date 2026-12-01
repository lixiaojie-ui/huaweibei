using Daima;
using UnityEngine;
using UnityEngine.UI;

/// <summary>AgentMain6UI.Build 产出的界面引用，供 AgentMain6Panel 在运行时驱动。</summary>
public sealed class AgentMain6Refs
{
    public Font font;

    public CanvasGroup pageGroup;
    public RectTransform sidebar;
    public RectTransform chatCard;
    public RectTransform reportPanel;
    public Button reportDailyButton;
    public Button reportWeeklyButton;

    public ScrollRect scroll;
    public Scrollbar scrollbar;
    public RectTransform content;

    public InputField input;
    public UIRoundRect inputBg;
    public Button sendButton;
    public CanvasGroup sendGroup;
    public Text sendLabel;

    public Button micButton;
    public UIRoundRect micBg;
    public Text micLabel;
    public UIRoundRect[] micGlyphs;
    public RectTransform[] micPulseRects;
    public CanvasGroup[] micPulseGroups;

    public UIRoundRect voiceBarBg;
    public UIRoundRect[] waveBars;
    public Text voiceHint;
    public Text statusText;
    public Text rightHint;

    public Button newSessionButton;
    public CanvasGroup newSessionGroup;
    public Button closeButton;

    public Button ttsButton;
    public UIRoundRect ttsBg;
    public UIRoundRect ttsDot;
    public Text ttsLabel;

    public UIRoundRect onlineDot;
    public Text onlineLabel;

    public Button[] quickButtons;
    public UIRoundRect[] quickBgs;
    public string[] quickQuestions;

    public UIRoundRect voiceReadyDot;
    public Text voiceReadyLabel;
}
