using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 只提亮 Canvas left2 / Image2（设备负载与异常预警）的柱图与文字颜色，不重建、不改布局。
/// 当前负载柱 #00B4D8，峰值负载柱 #8E44AD，顶部“最高”#00FFFF，中风险 #00C3FF。
/// </summary>
[InitializeOnLoad]
public static class Main2Left2Image2Brighten
{
    // 不做 SessionState 一次性限制：这里只写绝对基线值（宽 14、渐变柱贴图），
    // 每次打开工程都校准一遍，防止场景又被改回 180 宽 / 2.2 整屏截图。

    // 柱宽：场景基线是 14px（与提交版本一致）。当前场景被改成了 180px，
    // 16 根柱子互相重叠，看起来像一大片糊掉的色块，这里每次打开都复位。
    const float BarWidth = 14f;

    static readonly Color CYAN = new Color(0f, 0.70588f, 0.84706f, 1f);   // #00B4D8 当前
    static readonly Color BLUE = new Color(0.23137f, 0.56078f, 0.90980f, 1f); // #3B8FE8 峰值（科技蓝）
    static readonly Color KPI = new Color(0f, 1f, 1f, 1f);                // #00FFFF 顶部强调
    static readonly Color MID = new Color(0f, 0.76471f, 1f, 1f);          // #00C3FF 中风险
    static readonly Color TXT = new Color(0.906f, 0.949f, 0.980f, 1f);    // #E7F2FA
    static readonly Color SUBTXT = new Color(0.624f, 0.765f, 0.831f, 1f); // #9FC3D4
    static readonly Color GRID = new Color(0.353f, 0.647f, 0.804f, 0.28f);

    static Main2Left2Image2Brighten()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                // Play 模式下改色会在退出时丢失，等回到编辑模式再提亮
                EditorApplication.playModeStateChanged += OnPlayModeChanged;
                Debug.Log("[Main2] 当前处于 Play 模式，退出 Play 后自动提亮 left2/Image2。");
                return;
            }
            Apply(true);
        };
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.delayCall += () => Apply(true);
    }

    [MenuItem("工具/配色/提亮 main2 left2 Image2 负载柱图")]
    public static void ApplyMenu() { Apply(true); }

    static void Apply(bool logMissing)
    {
        Transform slot = FindSlot();
        if (slot == null)
        {
            if (logMissing) Debug.LogWarning("[Main2] 没找到 Canvas left2/Image2，提亮跳过。");
            return;
        }

        int changed = 0;
        var bars = new List<Graphic>();

        foreach (Graphic g in slot.GetComponentsInChildren<Graphic>(true))
        {
            string n = g.name;

            if (n.Trim() == "Bar")
            {
                // 场景里存在一个名字带尾随空格的 "Bar "（第一根柱子），这里一并收集并修正名字，
                // 否则它会用错贴图、且不参与下面的宽度/颜色归一化。
                if (n != "Bar")
                {
                    g.gameObject.name = "Bar";
                    EditorUtility.SetDirty(g.gameObject);
                    changed++;
                }
                bars.Add(g);
                continue;
            }

            Color? target = null;
            if (g is Text)
            {
                Text t = (Text)g;
                if (n == "kpi") target = KPI;
                else if (n == "lv" && t.text != null && t.text.Contains("中")) target = MID;
                else if (g.color.r > 0.55f && g.color.g > 0.35f && g.color.b < 0.5f && g.color.r > g.color.b * 1.5f)
                    target = MID; // 黄/橙一律改柔和蓝，红色高风险不受影响
                else
                {
                    // 只提亮点暗的文字，彩色状态字（绿/橙/红）保持不动
                    float lum = (g.color.r + g.color.g + g.color.b) / 3f;
                    if (lum < 0.62f)
                        target = n.StartsWith("bx") ? TXT : SUBTXT;
                }
            }
            else if (n.Contains("grid") || n.Contains("Axis") || n.Contains("axis"))
            {
                target = GRID;
            }

            if (target.HasValue && g.color != target.Value)
            {
                g.color = target.Value;
                EditorUtility.SetDirty(g);
                changed++;
            }
        }

        // 柱按 x 坐标排序后两两一组：当前 / 峰值
        bars.Sort((a, b) =>
            ((RectTransform)a.transform).anchoredPosition.x.CompareTo(
            ((RectTransform)b.transform).anchoredPosition.x));
        for (int i = 0; i < bars.Count; i++)
        {
            Graphic g = bars[i];
            Color c = (i % 2 == 0) ? CYAN : BLUE;

            // 宽度复位到基线 14px：高度保留，只改宽度，避免柱子重叠糊成一团
            RectTransform barRect = (RectTransform)g.transform;
            if (!Mathf.Approximately(barRect.sizeDelta.x, BarWidth))
            {
                barRect.sizeDelta = new Vector2(BarWidth, barRect.sizeDelta.y);
                EditorUtility.SetDirty(g);
                changed++;
            }

            // 圆柱形 + 竖向渐变（上浅下深），主色保持 #00B4D8 / #3B8FE8（青蓝双色系）。
            // 渐变直接烘进贴图，Image.color 必须为白色，否则会被二次乘色压暗。
            Image img = g as Image;
            Sprite grad = (i % 2 == 0) ? CyanCapsule : BlueCapsule;
            if (img != null && img.sprite != grad)
            {
                img.sprite = grad;
                img.type = Image.Type.Simple;
                EditorUtility.SetDirty(img);
                changed++;
            }

            if (g.color != Color.white)
            {
                g.color = Color.white;
                EditorUtility.SetDirty(g);
                changed++;
            }

            // UIRoundRect 等带第二渐变色的组件，同步提亮 color2，否则上半截仍然暗
            System.Reflection.FieldInfo f = g.GetType().GetField("color2");
            if (f != null && f.FieldType == typeof(Color))
            {
                Color top = Brighten(c);
                f.SetValue(g, top);
                EditorUtility.SetDirty(g);
                changed++;
            }

            if (i < 4)
            {
                Debug.Log("[Main2] 诊断 Bar" + i + " type=" + g.GetType().Name +
                          " color=" + g.color + " 有color2=" + (f != null) +
                          " components=" + string.Join(",", g.GetComponents<Component>().Select(c2 => c2.GetType().Name).ToArray()));
            }
        }

        if (changed > 0)
        {
            Scene scene = slot.gameObject.scene;
            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
        }
        Debug.Log("[Main2] left2/Image2 负载柱图提亮完成，改动 " + changed + " 处（记得 Ctrl+S 保存场景）。");
    }

    static Transform FindSlot()
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform canvas = FindByName(root.transform, "Canvas left2");
            if (canvas == null) continue;
            Transform slot = FindDirectChild(canvas, "Image2");
            if (slot != null) return slot;
        }
        return null;
    }

    static Transform FindDirectChild(Transform parent, string name)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform c = parent.GetChild(i);
            if (Normalize(c.name) == Normalize(name)) return c;
        }
        return null;
    }

    static Transform FindByName(Transform root, string name)
    {
        if (Normalize(root.name) == Normalize(name)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform r = FindByName(root.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }

    static string Normalize(string s)
    {
        return string.IsNullOrEmpty(s) ? "" : s.Replace(" ", "").ToLowerInvariant();
    }

    static Sprite _cyanCapsule, _blueCapsule;
    static Sprite CyanCapsule { get { return GradientCapsule("main2_bar_cyan_grad", CYAN, ref _cyanCapsule); } }
    static Sprite BlueCapsule { get { return GradientCapsule("main2_bar_blue_grad", BLUE, ref _blueCapsule); } }

    /// <summary>
    /// 生成圆柱（胶囊）形竖向渐变贴图：底部 = 主色×0.75，顶部 = 主色向白色提亮 45%，
    /// 主色不变，只有明暗渐变。整图 Simple 拉伸，不 9-slice，保证渐变连续。
    /// </summary>
    static Sprite GradientCapsule(string fileName, Color main, ref Sprite cache)
    {
        if (cache != null) return cache;

        string path = "Assets/Resources/" + fileName + ".png";        const int W = 24, H = 256, R = 12;
        Color top = Color.Lerp(main, Color.white, 0.45f);
        Color bottom = main * 0.75f; bottom.a = 1f;

        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        for (int y = 0; y < H; y++)
        {
            float t = y / (float)(H - 1);
            Color row = Color.Lerp(bottom, top, t);
            for (int x = 0; x < W; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float cx = Mathf.Clamp(px, R, W - R);
                float cy = Mathf.Clamp(py, R, H - R);
                float dist = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                float a = Mathf.Clamp01(R + 0.5f - dist);
                tex.SetPixel(x, y, new Color(row.r, row.g, row.b, a));
            }
        }
        tex.Apply();
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.SaveAndReimport();

        cache = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        return cache;
    }

    static Color Brighten(Color c)
    {
        return new Color(Mathf.Min(1f, c.r * 1.25f + 0.08f),
                         Mathf.Min(1f, c.g * 1.25f + 0.08f),
                         Mathf.Min(1f, c.b * 1.25f + 0.08f), 1f);
    }
}
