using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 零配置启动器：场景加载后自动给「报警1」「报警2」挂上跑马灯，
/// 不需要手动拖组件。如果以后想改速度等参数，直接在 Inspector 里选中
/// 报警1/报警2 上的 MarqueeTextScroller 调即可（运行时修改需在 Play 模式下）。
/// </summary>
public static class AlarmMarqueeAutoSetup
{
    private static readonly string[] TargetNames = { "报警1", "报警2", "报警 1", "报警 2" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Setup()
    {
        GameObject[] all = Object.FindObjectsOfType<GameObject>(true);
        for (int i = 0; i < all.Length; i++)
        {
            GameObject go = all[i];
            if (go == null || !IsTarget(go.name)) continue;

            Graphic graphic = go.GetComponent<Graphic>();
            if (graphic == null) graphic = go.GetComponentInChildren<Graphic>(true);
            if (graphic == null) continue;

            if (graphic.GetComponent<MarqueeTextScroller>() == null)
            {
                graphic.gameObject.AddComponent<MarqueeTextScroller>();
                Debug.Log("[AlarmMarquee] 已给 " + graphic.name + " 启用跑马灯");
            }
        }
    }

    private static bool IsTarget(string objectName)
    {
        for (int i = 0; i < TargetNames.Length; i++)
            if (objectName == TargetNames[i]) return true;
        return false;
    }
}
