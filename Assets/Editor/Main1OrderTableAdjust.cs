#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Canvas main1 / Image-订单明细 / Content：
///   1) 前两列（订单号、饲料品种）按最新接口缓存里的订单数据刷新；
///   2) Content 里所有列的字体统一改成 16。
/// 菜单：Tools/华为杯/main1订单明细 前两列+字号16
/// </summary>
[InitializeOnLoad]
public static class Main1OrderTableAdjust
{
    const string PrefKey = "HuaweiBei.Main1OrderTable.v6";
    const string MenuPath = "Tools/华为杯/main1订单明细 前两列+字体对齐";

    static Main1OrderTableAdjust()
    {
        EditorApplication.delayCall += AutoRun;
    }

    [MenuItem(MenuPath)]
    public static void MenuRun()
    {
        Run(true);
    }

    static void AutoRun()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += AutoRun;
            return;
        }

        if (EditorPrefs.GetBool(PrefKey, false)) return;
        Run(false);
    }

    struct OrderRow
    {
        public string orderNo;
        public string product;
    }

    static void Run(bool manual)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "SampleScene")
        {
            if (manual) Debug.LogWarning("[Main1OrderTable] 请先打开 Scenes/SampleScene。");
            return;
        }

        GameObject main1 = FindInScene(scene, "Canvas main1");
        if (main1 == null)
        {
            if (manual) Debug.LogWarning("[Main1OrderTable] 找不到 Canvas main1。");
            return;
        }

        Transform image = FindChildDeep(main1.transform, "Image-订单明细");
        if (image == null)
        {
            if (manual) Debug.LogWarning("[Main1OrderTable] Canvas main1 里找不到 Image-订单明细。");
            return;
        }

        Transform content = FindOrderContent(image);
        if (content == null)
        {
            if (manual) Debug.LogWarning("[Main1OrderTable] Image-订单明细 里找不到带 Row_01 的 Content。");
            return;
        }

        Canvas.ForceUpdateCanvases();

        // Row_01 保持 18 号字；Row_02~Row_20 全部按 Row_01 的字体复制。
        SetFirstRowFontSize(content, 18);
        CopyFirstRowLayout(content);
        CopyFirstRowFonts(content);

        List<OrderRow> orders = LoadOrders();
        if (orders.Count == 0)
        {
            Debug.LogWarning("[Main1OrderTable] 没有读到订单缓存，只改了字号。");
        }
        else
        {
            for (int i = 0; i < orders.Count; i++)
            {
                Transform row = content.Find("Row_" + (i + 1).ToString("00"));
                if (row == null) break;

                SetOrderCell(row, "C_订单号", orders[i].orderNo, true);
                SetProductCell(row, "C_产品型号", orders[i].product);
            }
        }

        EditorUtility.SetDirty(content);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        EditorPrefs.SetBool(PrefKey, true);

        Debug.Log("[Main1OrderTable] main1 订单明细：Row_01 保持 18 号字，Row_02~Row_20 已全部按 Row_01 复制。");
    }

    static void SetFirstRowFontSize(Transform content, int size)
    {
        Transform first = content.Find("Row_01");
        if (first == null) first = content.Find("Row_1");
        if (first == null) return;

        Text[] texts = first.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] == null) continue;
            texts[i].fontSize = size;
            EditorUtility.SetDirty(texts[i]);
        }
    }

    static void CopyFirstRowLayout(Transform content)
    {
        Transform first = content.Find("Row_01");
        if (first == null) first = content.Find("Row_1");
        if (first == null) return;

        for (int i = 0; i < content.childCount; i++)
        {
            Transform row = content.GetChild(i);
            if (row == null || row == first) continue;
            if (!row.name.StartsWith("Row_")) continue;
            if (row.name.EndsWith("_dup")) continue;

            CopyLayout(first, row, true);
        }
    }

    static void CopyLayout(Transform source, Transform target, bool isRowRoot)
    {
        CopyRect(source as RectTransform, target as RectTransform, isRowRoot);
        CopyFont(source.GetComponent<Text>(), target.GetComponent<Text>());

        for (int i = 0; i < source.childCount; i++)
        {
            Transform child = source.GetChild(i);
            Transform match = target.Find(child.name);
            if (match == null) continue;

            CopyLayout(child, match, false);
        }
    }

    static void CopyRect(RectTransform source, RectTransform target, bool isRowRoot)
    {
        if (source == null || target == null) return;

        target.anchorMin = source.anchorMin;
        target.anchorMax = source.anchorMax;
        target.pivot = source.pivot;
        target.sizeDelta = source.sizeDelta;

        Vector2 pos = source.anchoredPosition;
        // 行与行之间必须保持原来的纵向间距，只复制横向位置。
        if (isRowRoot) pos.y = target.anchoredPosition.y;
        target.anchoredPosition = pos;

        target.localRotation = source.localRotation;
        target.localScale = source.localScale;
        EditorUtility.SetDirty(target);
    }

    static void CopyFont(Text source, Text target)
    {
        if (source == null || target == null) return;

        target.font = source.font;
        target.fontSize = source.fontSize;
        target.fontStyle = source.fontStyle;
        target.alignment = source.alignment;
        target.lineSpacing = source.lineSpacing;
        target.horizontalOverflow = source.horizontalOverflow;
        target.verticalOverflow = source.verticalOverflow;
        target.alignByGeometry = source.alignByGeometry;
        target.resizeTextForBestFit = source.resizeTextForBestFit;
        target.resizeTextMinSize = source.resizeTextMinSize;
        target.resizeTextMaxSize = source.resizeTextMaxSize;
        EditorUtility.SetDirty(target);
    }

    /// <summary>按行内 Text 顺序强制复制第一行字体，兜住层级差异导致的漏拷。</summary>
    static void CopyFirstRowFonts(Transform content)
    {
        Transform first = content.Find("Row_01");
        if (first == null) first = content.Find("Row_1");
        if (first == null) return;

        Text[] sourceTexts = first.GetComponentsInChildren<Text>(true);

        for (int i = 0; i < content.childCount; i++)
        {
            Transform row = content.GetChild(i);
            if (row == null || row == first) continue;
            if (!row.name.StartsWith("Row_")) continue;
            if (row.name.EndsWith("_dup")) continue;

            Text[] targetTexts = row.GetComponentsInChildren<Text>(true);
            int count = Mathf.Min(sourceTexts.Length, targetTexts.Length);

            for (int k = 0; k < count; k++)
                CopyFont(sourceTexts[k], targetTexts[k]);
        }
    }

    static Transform FindOrderContent(Transform image)
    {
        Transform[] all = image.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null || t.name != "Content") continue;
            if (t.Find("Row_01") != null || t.Find("Row_1") != null) return t;
        }

        // 兜底：直接找 Row_01 的父节点
        Transform row = FindChildDeep(image, "Row_01");
        return row != null ? row.parent : null;
    }

    static void SetOrderCell(Transform row, string cellName, string full, bool shortOrder)
    {
        Transform cell = row.Find(cellName);
        if (cell == null) return;

        Text label = FindCellLabel(cell);
        if (label != null)
        {
            label.text = shortOrder ? "***" + ShortOrderNo(full) : full;
            EditorUtility.SetDirty(label);
        }

        InputField input = cell.GetComponentInChildren<InputField>(true);
        if (input != null)
        {
            input.text = full;
            EditorUtility.SetDirty(input);
        }
    }

    static void SetProductCell(Transform row, string cellName, string full)
    {
        Transform cell = row.Find(cellName);
        if (cell == null) return;

        Text label = FindCellLabel(cell);
        string display = FitMiddleEllipsis(label, full);

        if (label != null)
        {
            label.text = display;
            EditorUtility.SetDirty(label);
        }

        InputField input = cell.GetComponentInChildren<InputField>(true);
        if (input != null)
        {
            input.text = full;
            EditorUtility.SetDirty(input);
        }
    }

    static Text FindCellLabel(Transform cell)
    {
        Transform label = cell.Find("Label");
        if (label != null)
        {
            Text text = label.GetComponent<Text>();
            if (text != null) return text;
        }
        return cell.GetComponentInChildren<Text>(true);
    }

    static string ShortOrderNo(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        int dash = value.LastIndexOf('-');
        return dash >= 0 && dash < value.Length - 1 ? value.Substring(dash + 1) : value;
    }

    static string FitMiddleEllipsis(Text label, string value)
    {
        const string mark = "***";
        const int tailLen = 4;

        if (string.IsNullOrEmpty(value)) return value;

        int maxHead = Mathf.Min(4, value.Length - tailLen - 1);
        if (maxHead < 1) return value;

        string tail = value.Substring(value.Length - tailLen).TrimStart(' ');
        float maxWidth = label != null ? label.rectTransform.rect.width : 0f;

        if (label != null && maxWidth > 0f)
        {
            for (int head = maxHead; head >= 1; head--)
            {
                string candidate = value.Substring(0, head) + mark + tail;
                label.text = candidate;
                if (label.preferredWidth <= maxWidth) return candidate;
            }
            return mark + tail;
        }

        return value.Substring(0, maxHead) + mark + tail;
    }

    static List<OrderRow> LoadOrders()
    {
        var list = new List<OrderRow>();

        try
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath,
                                                        "../Library/plan_dashboard_cache.json"));
            if (!File.Exists(path)) return list;

            string json = File.ReadAllText(path, Encoding.UTF8);
            Match array = Regex.Match(json,
                "\"orders\"\\s*:\\s*\\[(.*?)\\]\\s*,\\s*\"capacity\"",
                RegexOptions.Singleline);
            string section = array.Success ? array.Groups[1].Value : json;

            MatchCollection matches = Regex.Matches(section,
                "\"order_no\"\\s*:\\s*\"([^\"]+)\"[^{}]*?\"product_name\"\\s*:\\s*\"([^\"]+)\"",
                RegexOptions.Singleline);

            for (int i = 0; i < matches.Count; i++)
            {
                list.Add(new OrderRow
                {
                    orderNo = matches[i].Groups[1].Value,
                    product = matches[i].Groups[2].Value
                });
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[Main1OrderTable] 读取订单缓存失败：" + e.Message);
        }

        return list;
    }

    static Transform FindChildDeep(Transform parent, string name)
    {
        if (parent == null) return null;

        Transform[] all = parent.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == name) return all[i];
        }
        return null;
    }

    static GameObject FindInScene(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform found = FindChildDeep(root.transform, name);
            if (found != null) return found.gameObject;
        }
        return null;
    }
}
#endif
