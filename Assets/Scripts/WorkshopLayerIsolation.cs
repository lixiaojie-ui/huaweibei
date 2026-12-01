using UnityEngine;

namespace Daima
{
    /// <summary>
    /// 性能修复：场景里烘焙的“车间场景 (1)”只用于车间特写相机（Camera），
    /// 但它同时落在主相机视锥里（被前方厂房遮住却仍然全量绘制，约 8700 个渲染器）。
    /// 运行时把它放到独立 Layer，主相机剔除该层，车间相机保留，画面完全不变。
    /// </summary>
    public static class WorkshopLayerIsolation
    {
        const string WorkshopRootName = "车间场景 (1)";
        const string DuplicateRootName = "车间场景";
        const int WorkshopLayer = 30;   // 31 已被 TechBackground 占用

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            Transform workshopRoot = null;
            Transform duplicateRoot = null;

            foreach (Transform t in Object.FindObjectsOfType<Transform>(true))
            {
                if (t.name == WorkshopRootName) workshopRoot = t;
                else if (t.name == DuplicateRootName && t.parent == null) duplicateRoot = t;
            }

            if (workshopRoot == null) return;

            // 兜底：如果场景里还残留着完全没用的根节点副本（两个相机都看不到），运行时关掉它
            if (duplicateRoot != null)
            {
                duplicateRoot.gameObject.SetActive(false);
                Debug.Log("[PerfFix] 已停用重复的根节点『车间场景』（车间特写使用的是『车间场景 (1)』）。");
            }

            SetLayerRecursively(workshopRoot.gameObject, WorkshopLayer);

            int bit = 1 << WorkshopLayer;
            Camera main = Camera.main;
            if (main != null)
                main.cullingMask &= ~bit;

            foreach (Camera cam in Object.FindObjectsOfType<Camera>(true))
            {
                if (cam == null || cam == main) continue;
                if (cam.gameObject.name == "Camera")
                    cam.cullingMask |= bit;
            }
        }

        static void SetLayerRecursively(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            Transform tr = go.transform;
            for (int i = 0; i < tr.childCount; i++)
                SetLayerRecursively(tr.GetChild(i).gameObject, layer);
        }
    }
}
