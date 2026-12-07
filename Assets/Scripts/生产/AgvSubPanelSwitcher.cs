using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// AGV 面板里的 AGV1~AGV5 子按钮：点哪个按钮，就只显示对应的 AGV-1~AGV-5 子面板。
/// 面板和按钮都在 AGV小车 面板下，保持互斥显示。
/// </summary>
public class AgvSubPanelSwitcher : MonoBehaviour
{
    [Tooltip("AGV1~AGV5 按钮，顺序对应 AGV-1~AGV-5")]
    [SerializeField] private Button[] tabs;

    [Tooltip("AGV-1~AGV-5 子面板，顺序对应 AGV1~AGV5")]
    [SerializeField] private GameObject[] pages;

    [Tooltip("打开 AGV 面板时默认显示第几个（从 0 开始）")]
    [SerializeField] private int defaultIndex;

    private void Awake()
    {
        if (tabs != null)
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] == null) continue;

                int index = i;
                tabs[i].onClick.AddListener(() => Show(index));
            }
        }

        Show(defaultIndex);
    }

    /// <summary>只显示指定索引的子面板。</summary>
    public void Show(int index)
    {
        if (pages == null || pages.Length == 0) return;

        index = Mathf.Clamp(index, 0, pages.Length - 1);
        for (int i = 0; i < pages.Length; i++)
        {
            if (pages[i] != null)
                pages[i].SetActive(i == index);
        }
    }
}
