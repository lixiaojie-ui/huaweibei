using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 挂在按钮上：点一下面板从右侧滑入，再点一下滑出屏幕；
/// 打开另一个按钮的面板时，当前面板自动滑出。
/// 面板留空时，该按钮只作为“关闭全部”按钮使用（调用 CloseAll）。
/// </summary>
public class PanelSwitcher : MonoBehaviour
{
    [Tooltip("这个按钮要控制的面板；留空表示不打开任何面板")]
    [SerializeField] private GameObject panel;

    [Tooltip("滑动时长（秒）")]
    [SerializeField] private float duration = 0.25f;

    private static readonly List<PanelSwitcher> all = new List<PanelSwitcher>();
    private static PanelSwitcher opened;

    // 所有 PanelSwitcher 控制的面板，用来判断点到的按钮是不是在面板内部。
    private static readonly List<Transform> panelRoots = new List<Transform>();

    // 右上角的三个子页签：面板滑入后会盖住它们，需要保持在面板之上。
    private static readonly string[] TabNames = { "chanxianzonglan", "shenchandonghua", "shebeixinxi" };

    private Vector2 restPos;
    private bool restCached;

    /// <summary>
    /// 面板打开时，点场景里任意其他按钮都要把面板收起来。
    /// 原来只有“另一个 PanelSwitcher 面板打开”才会自动关闭，
    /// 点到成品机械臂这类不控制面板的按钮时，一混/二混/预混料面板会一直留着。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void HookAllButtons()
    {
        panelRoots.Clear();
        PanelSwitcher[] switchers = Object.FindObjectsOfType<PanelSwitcher>(true);
        for (int i = 0; i < switchers.Length; i++)
        {
            if (switchers[i] != null && switchers[i].panel != null)
                panelRoots.Add(switchers[i].panel.transform);
        }

        Button[] buttons = Object.FindObjectsOfType<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button clicked = buttons[i];
            if (clicked == null) continue;
            clicked.onClick.AddListener(() => OnAnyButtonClicked(clicked));
        }
    }

    private static void OnAnyButtonClicked(Button clicked)
    {
        if (opened == null || clicked == null) return;

        // 点的是这个面板自己的开关按钮：交给 Toggle 处理（再点一下收起）。
        if (clicked.transform == opened.transform) return;

        // 点的是面板内部的按钮（子页签、面板里的操作按钮等），不要收起。
        for (int i = 0; i < panelRoots.Count; i++)
        {
            Transform root = panelRoots[i];
            if (root == null) continue;
            if (clicked.transform == root || clicked.transform.IsChildOf(root)) return;
        }

        // 点页签切页面时，按钮所在画布会被关掉；滑出协程会被中断，
        // 面板会卡在屏幕中间。这里直接隐藏，不再等 0.25 秒的滑出动画。
        opened.HideImmediate();
    }

    /// <summary>不播放滑出动画，立刻隐藏面板。</summary>
    private void HideImmediate()
    {
        if (panel == null) return;
        if (opened == this) opened = null;
        panel.SetActive(false);
    }

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    private void Awake()
    {
        if (panel != null) panel.SetActive(false);
    }

    public void Toggle()
    {
        if (panel == null) return;

        if (panel.activeSelf) Close();
        else
        {
            if (opened != null && opened != this) opened.Close();
            Open();
        }
    }

    /// <summary>所有面板一起右滑出屏幕。</summary>
    public static void CloseAllPanels()
    {
        for (int i = all.Count - 1; i >= 0; i--)
            all[i].Close();
    }

    private void Open()
    {
        var rt = panel.GetComponent<RectTransform>();
        panel.SetActive(true);
        opened = this;

        // 面板从右侧滑入时盖住了右上角的三个子页签按钮，
        // 点 shebeixinxi 等会先命中面板（面板没有点击处理），看起来像没反应。
        // 把页签移到同级最后，让它们显示和接收点击都在面板之上。
        BringTabsToFront();

        if (rt == null) return;

        if (!restCached)
        {
            restPos = rt.anchoredPosition;
            restCached = true;
        }

        // 按钮所在画布已经关掉时不能启动协程（例如脚本直接调用 Toggle），
        // 直接把面板放到位，避免报 "Coroutine couldn't be started"。
        if (!isActiveAndEnabled)
        {
            rt.anchoredPosition = restPos;
            return;
        }

        var start = restPos + new Vector2(rt.rect.width, 0f);
        rt.anchoredPosition = start;

        StopAllCoroutines();
        StartCoroutine(Slide(rt, start, restPos, false));
    }

    /// <summary>把三个子页签移到 Canvas 同级最后，避免被滑入的信息面板挡住。</summary>
    private void BringTabsToFront()
    {
        // 面板挂在 Canvas main3 的 panels 容器下，页签是 Canvas main3 的直接子物体。
        // 只把页签移到 Canvas main3 的最后，就能整体排在 panels 容器之上。
        Canvas canvas = panel.GetComponentInParent<Canvas>();
        Transform scope = canvas != null ? canvas.transform : panel.transform.parent;
        if (scope == null) return;

        for (int i = 0; i < TabNames.Length; i++)
        {
            Transform tab = FindChild(scope, TabNames[i]);
            if (tab != null) tab.SetAsLastSibling();
        }
    }

    private static Transform FindChild(Transform parent, string name)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name == name) return child;
        }
        return null;
    }

    private void Close()
    {
        if (panel == null) return;
        if (opened == this) opened = null;

        var rt = panel.GetComponent<RectTransform>();
        if (rt == null || !restCached || !isActiveAndEnabled)
        {
            // 点页签切走页面时，按钮所在的画布可能已经被一起关掉，
            // 这时不能启动协程，直接收起面板。
            panel.SetActive(false);
            return;
        }

        var end = restPos + new Vector2(rt.rect.width, 0f);

        StopAllCoroutines();
        StartCoroutine(Slide(rt, rt.anchoredPosition, end, true));
    }

    private IEnumerator Slide(RectTransform rt, Vector2 from, Vector2 to, bool hideAtEnd)
    {
        float t = 0f;
        float d = Mathf.Max(duration, 0.01f);

        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / d;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
            rt.anchoredPosition = Vector2.LerpUnclamped(from, to, k);
            yield return null;
        }

        rt.anchoredPosition = to;
        if (hideAtEnd) panel.SetActive(false);
    }
}
