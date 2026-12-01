#if UNITY_EDITOR
using System.Collections.Generic;
using Daima;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 在 Canvas left1/left2/left4/left5 左上角安装“口径信息”文字，写入场景。
/// 运行前为静态文字，运行后：计划调度页自动显示生产日/班次，设备页与安环页由接口数据刷新。
/// </summary>
[InitializeOnLoad]
public static class PageSubtitleInstaller
{
    const string PrefKey = "HuaweiBei.PageSubtitle.Installed.v5";

    struct Entry
    {
        public string page;
        public string initial;
        public bool autoShift;
    }

    static readonly Entry[] Entries =
    {
        new Entry { page = "Canvas main1", initial = "计划在线 5 条产线 · 综合达成 93.5%", autoShift = false },
        new Entry { page = "Canvas main2", initial = "设备在线 —/— 台 · 异常 — 台", autoShift = false },
        new Entry { page = "Canvas main4", initial = "质检在线 6 个工段 · 今日抽检 79 批", autoShift = false },
    };

    static PageSubtitleInstaller()
    {
        EditorApplication.delayCall += () => Install(false);
    }

    [MenuItem("Tools/华为杯/安装页面口径文字")]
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

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (font == null) return;

        List<GameObject> roots = new List<GameObject>(scene.GetRootGameObjects());
        bool changed = false;

        for (int i = 0; i < Entries.Length; i++)
        {
            GameObject page = FindByName(roots, Entries[i].page);
            if (page == null) continue;

            Transform existing = page.transform.Find("__PageSubtitle");
            Text text;
            if (existing != null)
            {
                text = existing.GetComponent<Text>();
            }
            else
            {
                text = Create(page.transform, font, Entries[i].initial);
                changed = true;
            }
            if (text == null) continue;

            PageSubtitle subtitle = text.GetComponent<PageSubtitle>();
            if (subtitle == null) subtitle = text.gameObject.AddComponent<PageSubtitle>();
            subtitle.target = text;
            subtitle.autoShift = Entries[i].autoShift;
            subtitle.key = Entries[i].page.Replace("Canvas ", "");

            if (!Application.isPlaying) text.text = Entries[i].initial;

            // 清掉旧版本装在 leftN 下的重复文字
            string leftName = Entries[i].page.Replace("Canvas main", "Canvas left");
            GameObject leftPage = FindByName(roots, leftName);
            if (leftPage != null)
            {
                Transform duplicate = leftPage.transform.Find("__PageSubtitle");
                if (duplicate != null)
                {
                    Undo.DestroyObjectImmediate(duplicate.gameObject);
                    changed = true;
                }
            }
        }

        // 安环能耗页保持原有手写口径文字，不再叠加脚本生成的文字
        string[] cleanupPages = { "Canvas left5", "Canvas main5" };
        for (int i = 0; i < cleanupPages.Length; i++)
        {
            GameObject page = FindByName(roots, cleanupPages[i]);
            if (page == null) continue;

            Transform duplicate = page.transform.Find("__PageSubtitle");
            if (duplicate != null)
            {
                Undo.DestroyObjectImmediate(duplicate.gameObject);
                changed = true;
            }
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        EditorPrefs.SetBool(PrefKey, true);
        Debug.Log("[PageSubtitleInstaller] 页面口径文字已安装");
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

    static Text Create(Transform page, Font font, string content)
    {
        GameObject go = new GameObject("__PageSubtitle", typeof(RectTransform), typeof(Text));
        go.layer = page.gameObject.layer;
        go.transform.SetParent(page, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(16f, -10f);
        rt.sizeDelta = new Vector2(520f, 26f);

        Text text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = 18;
        text.color = new Color(0.56f, 0.82f, 1f, 1f);
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.text = content;

        Undo.RegisterCreatedObjectUndo(go, "Create Page Subtitle");
        return text;
    }
}
#endif
