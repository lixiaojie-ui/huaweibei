using System;
using Daima;
using UnityEngine;

/// <summary>
/// 运行时让「本周排产计划」里的 TodayTint 跟随真实今天（周一=0），
/// 并做轻微呼吸；同时同步当天表头高亮。不改保存好的场景内容。
/// </summary>
[DisallowMultipleComponent]
public sealed class TodayTintRuntime : MonoBehaviour
{
    static readonly Color WeekdayColor = new Color(0.906f, 0.949f, 0.980f, 1f);
    static readonly Color DateColor = new Color(0.435f, 0.545f, 0.620f, 1f);
    static readonly Color CountColor = new Color(0.620f, 0.737f, 0.812f, 1f);
    static readonly Color TodayColor = new Color(0.235f, 0.851f, 1.000f, 1f);

    RectTransform rt;
    UIRoundRect rr;
    float baseA;
    float baseA2;
    int lastIndex = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        RectTransform[] all = Resources.FindObjectsOfTypeAll<RectTransform>();
        for (int i = 0; i < all.Length; i++)
        {
            RectTransform t = all[i];
            if (t == null || t.name != "TodayTint") continue;
            if (!t.gameObject.scene.IsValid()) continue;
            if (t.GetComponent<TodayTintRuntime>() == null)
                t.gameObject.AddComponent<TodayTintRuntime>();
        }
    }

    void Awake()
    {
        rt = (RectTransform)transform;
        rr = GetComponent<UIRoundRect>();
        if (rr != null)
        {
            baseA = rr.color.a;
            baseA2 = rr.color2.a;
        }
        ApplyToday();
    }

    void OnEnable()
    {
        if (rt != null) ApplyToday();
    }

    void Update()
    {
        int idx = TodayIndex();
        if (idx != lastIndex) ApplyToday();

        if (rr == null) return;

        float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 1.6f);
        Color c = rr.color;
        c.a = Mathf.Lerp(baseA * 0.6f, baseA * 1.5f, k);
        rr.color = c;

        Color c2 = rr.color2;
        c2.a = Mathf.Lerp(baseA2 * 0.6f, baseA2 * 1.5f, k);
        rr.color2 = c2;

        rr.SetVerticesDirty();
    }

    static int TodayIndex()
    {
        return ((int)DateTime.Now.DayOfWeek + 6) % 7;
    }

    void ApplyToday()
    {
        if (rt == null) rt = (RectTransform)transform;

        int idx = TodayIndex();
        lastIndex = idx;

        float colW = 545.76f / 7f;
        RectTransform parentRt = rt.parent as RectTransform;
        if (parentRt != null && parentRt.rect.width > 1f) colW = parentRt.rect.width / 7f;

        Vector2 p = rt.anchoredPosition;
        p.x = idx * colW + 2f;
        rt.anchoredPosition = p;

        Transform parent = rt.parent;
        if (parent == null) return;

        for (int i = 0; i < 7; i++)
        {
            bool today = i == idx;
            SetText(parent, "Weekday" + i, today ? TodayColor : WeekdayColor);
            SetText(parent, "Date" + i, today ? TodayColor : DateColor);
            SetText(parent, "Count" + i, today ? TodayColor : CountColor);
        }
    }

    static void SetText(Transform parent, string name, Color color)
    {
        Transform t = parent.Find(name);
        if (t == null) return;

        UnityEngine.UI.Text text = t.GetComponent<UnityEngine.UI.Text>();
        if (text != null) text.color = color;
    }
}
