#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Daima;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 在 SampleScene 中给各页面安装顶栏时间：
/// 优先复用场景里已有的“xxxx年xx月”文字；没有则在 Canvas main1/2/4/5 右上角各建一个。
/// 安装后写入场景，运行前显示静态时间，运行后由 PageClock 每秒刷新。
/// </summary>
[InitializeOnLoad]
public static class PageClockInstaller
{
    const string PrefKey = "HuaweiBei.PageClock.Installed.v3";
    static readonly string[] PageNames = { "Canvas main1", "Canvas main2", "Canvas main4", "Canvas main5" };

    static PageClockInstaller()
    {
        EditorApplication.delayCall += () => Install(false);
    }

    [MenuItem("Tools/华为杯/安装顶栏时间")]
    static void InstallMenu()
    {
        Install(true);
    }

    static void Install(bool force)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!force && EditorPrefs.GetBool(PrefKey, false)) return;

        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "SampleScene") return;

        List<GameObject> roots = new List<GameObject>(scene.GetRootGameObjects());
        bool changed = false;

        // 1) 场景里已有日期文字时，直接接管（通常在顶部栏，所有页面通用）
        Text existing = FindDateText(roots);
        if (existing != null)
        {
            Attach(existing);
            changed = true;
        }
        else
        {
            // 2) 没有则给每个页面在右上角各建一个
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            if (font != null)
            {
                for (int i = 0; i < PageNames.Length; i++)
                {
                    GameObject page = FindByName(roots, PageNames[i]);
                    if (page == null) continue;

                    Text text = FindClockUnder(page.transform);
                    if (text == null) text = CreateClock(page.transform, font);
                    if (text != null)
                    {
                        Attach(text);
                        changed = true;
                    }
                }
            }
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        EditorPrefs.SetBool(PrefKey, true);
        Debug.Log("[PageClockInstaller] 顶栏时间已安装：" + (existing != null ? "复用场景原有日期文字" : "已写入各页面右上角"));
    }

    static void Attach(Text text)
    {
        PageClock clock = text.GetComponent<PageClock>();
        if (clock == null) clock = text.gameObject.AddComponent<PageClock>();
        clock.target = text;
    }

    static GameObject FindByName(List<GameObject> roots, string name)
    {
        for (int i = 0; i < roots.Count; i++)
        {
            Transform[] all = roots[i].GetComponentsInChildren<Transform>(true);
            for (int k = 0; k < all.Length; k++)
            {
                if (all[k] != null && all[k].name == name) return all[k].gameObject;
            }
        }
        return null;
    }

    static Text FindDateText(List<GameObject> roots)
    {
        Text best = null;
        float bestScore = float.MinValue;

        for (int i = 0; i < roots.Count; i++)
        {
            Text[] texts = roots[i].GetComponentsInChildren<Text>(true);
            for (int k = 0; k < texts.Length; k++)
            {
                Text t = texts[k];
                if (t == null) continue;
                if (t.GetComponent<PageClock>() != null)
                {
                    best = t;
                    continue;
                }

                string s = t.text ?? "";
                if (!Regex.IsMatch(s, @"\d{4}\s*年\s*\d{1,2}\s*月")) continue;

                RectTransform rt = t.rectTransform;
                float score = rt.anchorMin.y + rt.anchorMax.y; // 越靠上优先
                if (score > bestScore)
                {
                    bestScore = score;
                    best = t;
                }
            }
        }
        return best;
    }

    static Text FindClockUnder(Transform page)
    {
        Transform t = page.Find("__PageClock");
        return t != null ? t.GetComponent<Text>() : null;
    }

    static Text CreateClock(Transform page, Font font)
    {
        GameObject go = new GameObject("__PageClock", typeof(RectTransform), typeof(Text));
        go.layer = page.gameObject.layer;
        go.transform.SetParent(page, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-24f, -12f);
        rt.sizeDelta = new Vector2(430f, 32f);

        Text text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = 22;
        text.color = new Color(0.85f, 0.94f, 1f, 1f);
        text.alignment = TextAnchor.MiddleRight;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.text = PageClock.Format(DateTime.Now);

        Undo.RegisterCreatedObjectUndo(go, "Create Page Clock");
        return text;
    }
}
#endif
