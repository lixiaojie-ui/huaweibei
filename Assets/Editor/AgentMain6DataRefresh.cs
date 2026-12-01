#if UNITY_EDITOR
using Daima;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 只更新 Canvas main6 已烘焙页面里“经营摘要 / 日报周报 / 标题 / 快捷问题”的文字，
/// 取自 AgentMain6ModuleData（对应 Canvas main1~main5 的口径）。
/// 不重建页面、不移动控件，所以手工调过的布局/颜色会保留。
/// 自动执行一次；也可用菜单：Tools/华为杯/刷新 main6 数据总结
/// </summary>
[InitializeOnLoad]
public static class AgentMain6DataRefresh
{
    const string PrefKey = "HuaweiBei.AgentMain6.ModuleData.v2";
    const string MenuPath = "Tools/华为杯/刷新 main6 数据总结";

    static AgentMain6DataRefresh()
    {
        EditorApplication.delayCall += AutoRun;
    }

    [MenuItem(MenuPath)]
    public static void MenuRefresh()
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

    static void Run(bool manual)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "SampleScene")
        {
            if (manual) Debug.LogWarning("[AgentMain6Data] 请先打开 Scenes/SampleScene。");
            return;
        }

        GameObject main6 = FindInScene(scene, "Canvas main6");
        Transform page = main6 != null ? FindChildDeep(main6.transform, "AgentPage") : null;
        if (page == null)
        {
            if (manual) Debug.LogWarning("[AgentMain6Data] 场景里没有 Canvas main6/AgentPage。");
            return;
        }

        bool changed = false;

        changed |= SetText(page, "Subtitle", AgentMain6ModuleData.HeaderSubtitle);
        changed |= SetText(page, "Body", AgentMain6ModuleData.WelcomeBody);

        Transform tag = FindChildDeep(page, "ReportTag");
        if (tag != null) changed |= SetText(tag, "Text", AgentMain6ModuleData.ReportTag);

        changed |= SetText(page, "ReportSub", AgentMain6ModuleData.ReportSub);

        for (int i = 0; i < AgentMain6ModuleData.Headers.Length; i++)
            changed |= SetText(page, "H" + i, AgentMain6ModuleData.Headers[i]);

        for (int i = 0; i < AgentMain6ModuleData.Rows.GetLength(0); i++)
        {
            Transform row = FindChildDeep(page, "ReportRow" + i);
            if (row == null) continue;

            changed |= SetText(row, "Label", AgentMain6ModuleData.Rows[i, 0], AgentMain6UI.TextSub, true);
            changed |= SetText(row, "Today", AgentMain6ModuleData.Rows[i, 1], AgentMain6UI.TextMain, true);
            changed |= SetText(row, "Week", AgentMain6ModuleData.Rows[i, 2], AgentMain6UI.TextMain, true);

            Text trend = FindText(row, "Trend");
            if (trend != null)
            {
                Color color = AgentMain6ModuleData.Good[i] ? AgentMain6UI.Green : AgentMain6UI.Amber;
                if (trend.text != AgentMain6ModuleData.Rows[i, 3] || trend.color != color)
                {
                    trend.text = AgentMain6ModuleData.Rows[i, 3];
                    trend.color = color;
                    changed = true;
                }
            }

            UIRoundRect dot = FindRound(row, "Dot");
            if (dot != null)
            {
                dot.SetFill(AgentMain6ModuleData.DotColors[i]);
                EditorUtility.SetDirty(dot);
                changed = true;
            }
        }

        changed |= RefreshCard(page, "DailyCard", AgentMain6ModuleData.DailyLines);
        changed |= RefreshCard(page, "WeeklyCard", AgentMain6ModuleData.WeeklyLines);

        for (int i = 0; i < 8; i++)
        {
            Transform chip = FindChildDeep(page, "QuickChip" + i);
            if (chip == null) chip = FindChildDeep(page, "QuickButton" + i);
            if (chip == null) continue;

            Text label = chip.GetComponentInChildren<Text>(true);
            if (label == null) continue;

            string question = AgentMain6ModuleData.NormalizeQuestion(label.text);
            if (question != label.text)
            {
                label.text = question;
                EditorUtility.SetDirty(label);
                changed = true;
            }
        }

        AgentMain6Panel panel = page.GetComponent<AgentMain6Panel>();
        if (panel != null && panel.welcomeBody != AgentMain6ModuleData.WelcomeBody)
        {
            panel.welcomeBody = AgentMain6ModuleData.WelcomeBody;
            EditorUtility.SetDirty(panel);
            changed = true;
        }

        EditorPrefs.SetBool(PrefKey, true);

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[AgentMain6Data] main6 四模块数据已更新（计划调度/设备管理/质量检测/安环能耗）。");
        }
    }

    static bool RefreshCard(Transform page, string cardName, string[] lines)
    {
        Transform card = FindChildDeep(page, cardName);
        if (card == null) return false;

        bool changed = false;

        for (int i = 0; i < lines.Length; i++)
            changed |= SetText(card, "Line" + i, lines[i], AgentMain6UI.TextSub, false);

        changed |= SetText(card, "Footer", AgentMain6ModuleData.CardFooter, AgentMain6UI.TextDim, false);
        return changed;
    }

    static bool SetText(Transform root, string name, string value)
    {
        return SetText(root, name, value, Color.clear, false);
    }

    static bool SetText(Transform root, string name, string value, Color color, bool applyColor)
    {
        Text text = FindText(root, name);
        if (text == null) return false;

        bool changed = false;
        if (text.text != value)
        {
            text.text = value;
            EditorUtility.SetDirty(text);
            changed = true;
        }
        if (applyColor && text.color != color)
        {
            text.color = color;
            EditorUtility.SetDirty(text);
            changed = true;
        }
        return changed;
    }

    static Text FindText(Transform root, string name)
    {
        Transform found = FindChildDeep(root, name);
        return found != null ? found.GetComponent<Text>() : null;
    }

    static UIRoundRect FindRound(Transform root, string name)
    {
        Transform found = FindChildDeep(root, name);
        return found != null ? found.GetComponent<UIRoundRect>() : null;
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
