using System;
using UnityEngine;

/// <summary>
/// 生产计划排程甘特图：运行时把 NowLine 放在真实当前时间位置，自动刷新。
/// 不改保存好的场景内容。
/// </summary>
[DisallowMultipleComponent]
public sealed class ScheduleNowLineRuntime : MonoBehaviour
{
    const float LeftW = 78f;
    const float RightPad = 8f;
    const float StartHour = 6f;
    const float HourSpan = 18f;

    RectTransform rt;
    float lastHour = -999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        RectTransform[] all = Resources.FindObjectsOfTypeAll<RectTransform>();
        for (int i = 0; i < all.Length; i++)
        {
            RectTransform t = all[i];
            if (t == null || t.name != "NowLine") continue;
            if (!t.gameObject.scene.IsValid()) continue;
            if (t.GetComponent<ScheduleNowLineRuntime>() == null)
                t.gameObject.AddComponent<ScheduleNowLineRuntime>();
        }
    }

    void Awake()
    {
        rt = (RectTransform)transform;
        Move();
    }

    void OnEnable()
    {
        if (rt != null) Move();
    }

    void Update()
    {
        float hour = (float)DateTime.Now.TimeOfDay.TotalHours;
        if (Mathf.Abs(hour - lastHour) >= 0.1f) Move();
    }

    void Move()
    {
        if (rt == null) rt = (RectTransform)transform;

        float hour = (float)DateTime.Now.TimeOfDay.TotalHours;
        lastHour = hour;

        RectTransform parent = rt.parent as RectTransform;
        float width = parent != null && parent.rect.width > 1f ? parent.rect.width : 545.76f;
        float timeline = width - LeftW - RightPad;

        Vector2 p = rt.anchoredPosition;
        p.x = LeftW + Mathf.Clamp01((hour - StartHour) / HourSpan) * timeline;
        rt.anchoredPosition = p;
    }
}
