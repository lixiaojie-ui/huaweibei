using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 让 Canvas main2 / Image-设备维修效率 更醒目：
/// 四段堆叠改为高对比青蓝系（亮青 / 科技蓝 / 青绿 / 珊瑚红，无黄无紫），
/// 段加描边、轨道加深、总时长加粗提亮，图例同步，目标线由琥珀改浅青。
/// 只改颜色与描边，不动布局与数据绑定。
/// </summary>
[InitializeOnLoad]
public static class Main2RepairBoost
{
    const string Key = "Main2RepairBoost_Done_v3";

    // 回到原来的柔和冷色系，只把琥珀黄换成浅天蓝，无黄无紫
    static readonly Color[] Palette =
    {
        new Color(0.369f, 0.784f, 0.910f, 1f),  // #5EC8E8 响应 柔和青
        new Color(0.298f, 0.561f, 0.796f, 1f),  // #4C8FCB 诊断 柔和蓝
        new Color(0.333f, 0.749f, 0.686f, 1f),  // #55BFAF 维修 柔和青绿
        new Color(0.541f, 0.831f, 0.969f, 1f)   // #8AD4F7 验收 浅天蓝
    };

    // 轨道保持低透明，绝不能遮住分段
    static readonly Color TrackColor = new Color(0.5f, 0.75f, 0.9f, 0.12f);
    static readonly Color LightCyan = new Color(0.498f, 0.839f, 1f, 1f);           // #7FD6FF

    static Main2RepairBoost()
    {
        EditorApplication.delayCall += () =>
        {
            if (SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, true);
            Run();
        };
    }

    [MenuItem("工具/配色/突出 main2 设备维修效率")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        Transform repair = null;
        foreach (var go in scene.GetRootGameObjects())
        {
            repair = FindDeep(go.transform, "Image-设备维修效率");
            if (repair != null) break;
        }
        if (repair == null)
        {
            Debug.LogWarning("[RepairBoost] 未找到 Image-设备维修效率。");
            return;
        }

        int changed = 0;

        // 20 段共用父物体：按行（y）分组，行内按 x 对应 响应/诊断/维修/验收
        List<Image> segs = Images(repair, "repSeg");
        segs.Sort((a, b) =>
        {
            float dy = b.rectTransform.anchoredPosition.y - a.rectTransform.anchoredPosition.y;
            if (Mathf.Abs(dy) > 1f) return dy > 0f ? 1 : -1;
            return a.rectTransform.anchoredPosition.x.CompareTo(b.rectTransform.anchoredPosition.x);
        });

        float lastY = float.NaN;
        int index = 0;
        foreach (Image seg in segs)
        {
            float y = seg.rectTransform.anchoredPosition.y;
            if (float.IsNaN(lastY) || Mathf.Abs(y - lastY) > 1f)
            {
                index = 0;
                lastY = y;
            }
            Color c = Palette[Mathf.Min(index, Palette.Length - 1)];
            index++;

            if (seg.color != c) { seg.color = c; changed++; }

            // 分段是矩形条，若挂了灰色贴图会被乘法压暗，直接去掉
            if (seg.sprite != null) { seg.sprite = null; changed++; }

            // 撤掉上一版加的描边，恢复干净的平面分段
            Outline o = seg.GetComponent<Outline>();
            if (o != null)
            {
                UnityEngine.Object.DestroyImmediate(o);
                changed++;
            }
            EditorUtility.SetDirty(seg);
        }

        // 图例圆点与文字同步
        List<Image> dots = Images(repair, "dot");
        dots.Sort((a, b) => a.rectTransform.anchoredPosition.x.CompareTo(b.rectTransform.anchoredPosition.x));
        for (int i = 0; i < dots.Count && i < Palette.Length; i++)
            if (dots[i].color != Palette[i]) { dots[i].color = Palette[i]; EditorUtility.SetDirty(dots[i]); changed++; }

        List<Text> legends = Texts(repair, "lg");
        legends.Sort((a, b) => a.rectTransform.anchoredPosition.x.CompareTo(b.rectTransform.anchoredPosition.x));
        for (int i = 0; i < legends.Count && i < Palette.Length; i++)
            if (legends[i].color != Palette[i]) { legends[i].color = Palette[i]; EditorUtility.SetDirty(legends[i]); changed++; }

        // 轨道加深，亮段更突出
        foreach (Image tr in Images(repair, "track"))
        {
            if (tr.color != TrackColor) { tr.color = TrackColor; changed++; }
            tr.transform.SetAsFirstSibling(); // 轨道永远压在分段下面，避免遮挡
            EditorUtility.SetDirty(tr);
        }

        // 总时长恢复常规字重与柔和亮色
        foreach (Text t in Texts(repair, "total"))
        {
            t.fontStyle = FontStyle.Normal;
            t.color = new Color(0.906f, 0.949f, 0.980f, 1f);
            EditorUtility.SetDirty(t);
            changed++;
        }

        // 目标线/标签等残留黄橙统一改浅青
        foreach (Graphic g in repair.GetComponentsInChildren<Graphic>(true))
        {
            Color c = g.color;
            if (c.r > 0.55f && c.g > 0.35f && c.b < 0.5f && c.r > c.b * 1.5f)
            {
                g.color = new Color(LightCyan.r, LightCyan.g, LightCyan.b, c.a);
                EditorUtility.SetDirty(g);
                changed++;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[RepairBoost] 设备维修效率已增强，改动 " + changed + " 处（记得 Ctrl+S 保存场景）。");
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

    static List<Image> Images(Transform root, string name)
    {
        var list = new List<Image>();
        foreach (Image img in root.GetComponentsInChildren<Image>(true))
            if (img.name == name) list.Add(img);
        return list;
    }

    static List<Text> Texts(Transform root, string name)
    {
        var list = new List<Text>();
        foreach (Text t in root.GetComponentsInChildren<Text>(true))
            if (t.name == name) list.Add(t);
        return list;
    }
}
