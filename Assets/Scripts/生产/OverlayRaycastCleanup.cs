using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// HUD 装饰层（BOTTOM/TOP/background 等全屏 Image）默认开启 Raycast，
    /// 会把 3D 世界空间悬浮按钮的点击全部拦住。
    /// 这里在启动时关掉“非交互”图形的 Raycast，按钮类（Selectable/ScrollRect/EventTrigger）保持不动。
    /// </summary>
    public static class OverlayRaycastCleanup
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            int disabled = 0;

            foreach (Canvas canvas in Object.FindObjectsOfType<Canvas>(true))
            {
                if (canvas == null) continue;
                if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                if (canvas.gameObject.name != "Canvas") continue;

                foreach (Graphic graphic in canvas.GetComponentsInChildren<Graphic>(true))
                {
                    if (graphic == null || !graphic.raycastTarget) continue;

                    // 有交互职能的保留：按钮/滑块等在 Selectable 上，滚动区域在 ScrollRect 上。
                    // 这里必须连同“当前未激活”的父级一起检查：导航环启动时可能还是隐藏状态，
                    // 用 GetComponentInParent 不带 includeInactive 会漏掉按钮，把导航的 Raycast 关掉。
                    if (HasInteractiveParent(graphic)) continue;

                    graphic.raycastTarget = false;
                    disabled++;
                }
            }

            Debug.Log("[OverlayRaycastCleanup] 关闭了 " + disabled + " 个装饰 UI 的 Raycast。");
        }

        /// <summary>自身或任意父级是否具备交互职责（忽略激活状态）。</summary>
        static bool HasInteractiveParent(Graphic graphic)
        {
            Transform t = graphic != null ? graphic.transform : null;
            while (t != null)
            {
                if (t.GetComponent<Selectable>() != null) return true;
                if (t.GetComponent<ScrollRect>() != null) return true;
                if (t.GetComponent<EventTrigger>() != null) return true;
                t = t.parent;
            }
            return false;
        }
    }
}
