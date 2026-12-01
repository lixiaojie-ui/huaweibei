using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Canvas main4 / Canvas right1 / Card-实时检测记录 的表格行距修复。
///
/// 历史问题：旧版本脚本每次启动 Unity 都会把行位置在“当前值”上再乘一次缩放系数，
/// 导致行高从 26 一路被放大到 253.42（content 高 7095.66），行与行之间空得越来越远。
/// 这里不再做叠加缩放，而是直接按绝对行高写死：取被放大后行高的一半（约 126.71），
/// 多次运行结果完全一致（幂等），不会再次变大。
/// </summary>
[InitializeOnLoad]
public static class Main4LogMatchMain1
{
    // 行高：原始 26 → 被旧脚本放大到 253.42 → 减半 126.71 → 再减半 63.35
    const float RowH = 63.354f;
    const int RowCount = 28;

    static Main4LogMatchMain1()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Run();
        };
    }

    [MenuItem("工具/配色/main4 检测记录表行距减半")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Scene scene = SceneManager.GetActiveScene();
        Transform main4 = FindRoot(scene, "Canvas main4");
        if (main4 == null)
        {
            Debug.LogWarning("[Main4Log] 找不到 Canvas main4，未做任何修改。");
            return;
        }

        Transform card = FindDeep(main4, "Card-实时检测记录");
        Transform content = card != null ? FindDeep(card, "qdTableContent") : null;
        if (content == null)
        {
            Debug.LogWarning("[Main4Log] main4 里找不到 qdTableContent，未做任何修改。");
            return;
        }

        int changed = 0;

        // 单元格：按 qdTd{行}_{列} 解析行号，直接写成绝对行高
        foreach (Text t in content.GetComponentsInChildren<Text>(true))
        {
            if (t == null || !t.name.StartsWith("qdTd")) continue;

            int row;
            if (!ParseRow(t.name, out row)) continue;

            RectTransform rt = t.rectTransform;
            Vector2 pos = new Vector2(rt.anchoredPosition.x, -row * RowH);
            Vector2 size = new Vector2(rt.sizeDelta.x, RowH);

            if (rt.anchoredPosition != pos || rt.sizeDelta != size)
            {
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
                EditorUtility.SetDirty(rt);
                changed++;
            }
        }

        // 行分隔线：跟随绝对行高
        foreach (Image img in content.GetComponentsInChildren<Image>(true))
        {
            if (img == null || !img.name.StartsWith("qdTrLine")) continue;

            int row;
            if (!ParseRow(img.name, out row)) continue;

            RectTransform rt = img.rectTransform;
            Vector2 pos = new Vector2(rt.anchoredPosition.x, -(row * RowH + RowH - 1f));
            Vector2 size = new Vector2(rt.sizeDelta.x, 1f);

            if (rt.anchoredPosition != pos || rt.sizeDelta != size)
            {
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
                EditorUtility.SetDirty(rt);
                changed++;
            }
        }

        // 滚动内容总高
        RectTransform contentRt = content as RectTransform;
        if (contentRt != null)
        {
            float targetH = RowCount * RowH;
            if (!Mathf.Approximately(contentRt.sizeDelta.y, targetH))
            {
                contentRt.sizeDelta = new Vector2(contentRt.sizeDelta.x, targetH);
                EditorUtility.SetDirty(contentRt);
                changed++;
            }
        }

        if (changed > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[Main4Log] 检测记录表行距已减半：行高=" + RowH.ToString("0.##") +
                      "，共 " + RowCount + " 行，改动 " + changed + " 处（记得 Ctrl+S 保存场景）。");
        }
    }

    static bool ParseRow(string objectName, out int row)
    {
        row = 0;

        string prefix = objectName.StartsWith("qdTd") ? "qdTd" : "qdTrLine";
        string rest = objectName.Substring(prefix.Length);

        int split = rest.IndexOf('_');
        if (split >= 0) rest = rest.Substring(0, split);

        return int.TryParse(rest, out row);
    }

    static Transform FindRoot(Scene scene, string name)
    {
        foreach (var go in scene.GetRootGameObjects())
        {
            Transform r = FindDeep(go.transform, name);
            if (r != null) return r;
        }
        return null;
    }

    static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform c in root)
        {
            Transform r = FindDeep(c, name);
            if (r != null) return r;
        }
        return null;
    }
}
