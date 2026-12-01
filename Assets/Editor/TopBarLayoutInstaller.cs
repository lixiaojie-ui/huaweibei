#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Daima;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 顶栏布局整理（写入场景，运行前后都生效）：
/// 1) 把「数据更新 … 实时监测」块复制到 Canvas main1 / main2 / main4 右上角；
/// 2) 把「安环在线 …」这句只属于安环页的文字收进 Canvas main5，避免在所有页面都显示。
/// </summary>
[InitializeOnLoad]
public static class TopBarLayoutInstaller
{
    const string PrefKey = "HuaweiBei.TopBarLayout.Installed.v1";
    static readonly string[] TimePages = { "Canvas main1", "Canvas main2", "Canvas main4" };

    static TopBarLayoutInstaller()
    {
        EditorApplication.delayCall += () => Install(false);
    }

    [MenuItem("Tools/华为杯/整理顶栏布局")]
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

        // 1) 复制「数据更新」时间块
        Transform source = FindTextByPrefix(roots, "数据更新");
        if (source != null)
        {
            Transform block = source.parent != null && source.parent.childCount > 1
                ? source.parent
                : source;

            for (int i = 0; i < TimePages.Length; i++)
            {
                GameObject page = FindByName(roots, TimePages[i]);
                if (page == null) continue;
                if (FindTextByPrefix(new List<GameObject> { page }, "数据更新") != null) continue;

                GameObject clone = UnityEngine.Object.Instantiate(block.gameObject, page.transform, false);
                clone.name = "__TimeBlock";

                Transform cloned = FindTextByPrefix(new List<GameObject> { clone }, "数据更新");
                if (cloned != null)
                {
                    Text text = cloned.GetComponent<Text>();
                    if (text != null) text.text = "数据更新 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm");

                    TimeBlockTick tick = clone.GetComponent<TimeBlockTick>();
                    if (tick == null) tick = clone.AddComponent<TimeBlockTick>();
                    tick.target = text;
                }

                Undo.RegisterCreatedObjectUndo(clone, "Create Time Block");
                changed = true;
            }
        }

        // 2) 「安环在线」只在安环页显示
        Transform envLine = FindTextByPrefix(roots, "安环在线");
        if (envLine != null)
        {
            GameObject main5 = FindByName(roots, "Canvas main5");
            if (main5 != null && !envLine.IsChildOf(main5.transform))
            {
                Undo.SetTransformParent(envLine, main5.transform, "Move Env Line");
                changed = true;
            }
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        EditorPrefs.SetBool(PrefKey, true);
        Debug.Log("[TopBarLayoutInstaller] 顶栏布局整理完成");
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

    static Transform FindTextByPrefix(List<GameObject> roots, string prefix)
    {
        for (int i = 0; i < roots.Count; i++)
        {
            Text[] texts = roots[i].GetComponentsInChildren<Text>(true);
            for (int k = 0; k < texts.Length; k++)
            {
                Text t = texts[k];
                if (t == null || t.text == null) continue;
                if (t.text.StartsWith(prefix)) return t.transform;
            }
        }
        return null;
    }
}
#endif
