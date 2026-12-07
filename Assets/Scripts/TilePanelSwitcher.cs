using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 大屏页签切换：点击 TileButtonN 显示 Canvas mainN，其它页面隐藏。
    /// 选中按钮整体变为 #00F8FF，并重播该页面的图表入场动画。
    /// </summary>
    public static class TilePanelSwitcher
    {
        sealed class ButtonEntry
        {
            public int index;
            public Button button;
            public Graphic[] graphics;
            public Color[] colors;
        }

        /// <summary>当前显示的页面编号（1~6），供其他脚本判断是否处于某个页面。</summary>
        public static int CurrentIndex { get; private set; }

        /// <summary>切页完成后触发，参数为新的页面编号。</summary>
        public static event System.Action<int> PageChanged;

        static Dictionary<int, GameObject> currentPages;
        static List<ButtonEntry> currentEntries;
        static readonly List<RectTransform> navRects = new List<RectTransform>();
        static readonly List<Button> navButtons = new List<Button>();
        static readonly List<int> navTargets = new List<int>();
        static readonly List<RaycastResult> navHits = new List<RaycastResult>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            // circle / annulus 是径向菜单的装饰背景，Raycast 会挡住中心的 Button robot
            DisableRaycastBlocker("circle");
            DisableRaycastBlocker("annulus");

            // 收集 Canvas mainN
            var pages = new Dictionary<int, GameObject>();
            Canvas[] canvases = Object.FindObjectsOfType<Canvas>(true);

            foreach (Canvas canvas in canvases)
            {
                if (canvas == null) continue;

                int index = ParsePageIndex(canvas.gameObject.name);
                if (index <= 0 || pages.ContainsKey(index)) continue;

                pages[index] = canvas.gameObject;
            }

            // 兜底：页面不一定是 Canvas 组件，也可能是同名的普通 GameObject
            Transform[] transforms = Object.FindObjectsOfType<Transform>(true);
            foreach (Transform t in transforms)
            {
                if (t == null) continue;

                int index = ParsePageIndex(t.name);
                if (index <= 0 || pages.ContainsKey(index)) continue;

                pages[index] = t.gameObject;
            }

            if (pages.Count == 0) return;
            currentPages = pages;

            // 收集 TileButtonN，并记录每个按钮所有 Graphic 的原始颜色
            var entries = new List<ButtonEntry>();
            Button[] buttons = Object.FindObjectsOfType<Button>(true);

            foreach (Button button in buttons)
            {
                if (button == null) continue;

                int index = ParseIndex(button.gameObject.name, "TileButton");
                if (index <= 0 &&
                    string.Equals(button.gameObject.name, "Button robot", System.StringComparison.OrdinalIgnoreCase))
                {
                    index = 6;   // Button robot 对应 Canvas main6

                    if (!pages.ContainsKey(6))
                        Debug.LogWarning("[TilePanelSwitcher] 找到 Button robot，但场景里没有 Canvas main6，点击不会切页。");
                }

                if (index <= 0 || !pages.ContainsKey(index)) continue;

                Graphic[] graphics = button.GetComponentsInChildren<Graphic>(true);
                var colors = new Color[graphics.Length];

                for (int i = 0; i < graphics.Length; i++)
                {
                    if (graphics[i] != null) colors[i] = graphics[i].color;
                }

                // 页签图片在场景里可能被历史脚本关过 Raycast，这里统一恢复，
                // 否则运行时鼠标点不到导航按钮。
                if (button.targetGraphic != null) button.targetGraphic.raycastTarget = true;

                entries.Add(new ButtonEntry
                {
                    index = index,
                    button = button,
                    graphics = graphics,
                    colors = colors
                });

                int target = index;
                navButtons.Add(button);
                navTargets.Add(index);
                button.onClick.AddListener(() => SwitchPage(target));
            }

            currentEntries = entries;

            // 导航环（circle / annulus）提到所有页面之上，避免被页面里的整屏图片盖住导致点不动
            LiftNavOnTop();
            InstallNavGuard();

            // 起始页面固定为 TileButton1 / Canvas main1
            int initial = pages.ContainsKey(1) ? 1 : MinKey(pages);
            CurrentIndex = initial;
            ShowPage(pages, initial);
            // 初始配色直接使用场景里保存的颜色，不再强制改成青色/白色，
            // 保证运行后的画面与运行前在场景里调好的完全一致。
            ChartEntranceAnimator.PlayPage(pages[initial]);
            ApplyNavVisibility(initial);
        }

        /// <summary>外部脚本切页（例如关闭智能体页面后回到第一页）。</summary>
        public static void OpenPage(int index)
        {
            if (currentPages == null || !currentPages.ContainsKey(index)) return;
            SwitchPage(index);
        }

        /// <summary>切页（按钮点击与兜底点击共用同一套流程）。</summary>
        static void SwitchPage(int target)
        {
            if (currentPages == null || !currentPages.ContainsKey(target)) return;

            CurrentIndex = target;
            ShowPage(currentPages, target);
            SetSelected(currentEntries, target);
            ChartEntranceAnimator.PlayPage(currentPages[target]);

            if (PageChanged != null) PageChanged(target);

            // 放在切页流程最后：避免其它 PageChanged 订阅者（如告警面板关闭时）
            // 又把 circle / annulus 重新显示出来。
            ApplyNavVisibility(target);

            Debug.Log("[TilePanelSwitcher] 切换到页面 " + target);
        }

        /// <summary>
        /// main6（智能体页）打开后，把径向菜单的装饰环 circle / annulus 隐藏，其它页面恢复显示。
        /// 装饰环被提到 sortingOrder 300 的最上层，若不隐藏会盖在智能体页面上。
        /// </summary>
        static void ApplyNavVisibility(int index)
        {
            bool visible = index != 6;
            SetActiveDeep("circle", visible);
            SetActiveDeep("annulus", visible);
        }

        static void SetActiveDeep(string objectName, bool active)
        {
            GameObject go = FindDeep(objectName);
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        /// <summary>把底部导航环单独提成最高层的 Canvas，页面内容再也盖不住它。</summary>
        static void LiftNavOnTop()
        {
            Lift("circle");
            Lift("annulus");
        }

        static void Lift(string objectName)
        {
            // 注意：AfterSceneLoad 时 circle / annulus 可能还没被激活，
            // GameObject.Find 找不到未激活物体，会导致导航环永远升不到最上层、
            // NavClickGuard 也没有可用的 navRects。这里用包含未激活物体的查找。
            GameObject go = FindDeep(objectName);
            if (go == null) return;

            // 先激活再挂 Canvas：给未激活物体 AddComponent<Canvas> 后，
            // overrideSorting / sortingOrder 不会生效，导航环仍会被页面整屏图盖住。
            if (!go.activeSelf) go.SetActive(true);

            Canvas canvas = go.GetComponent<Canvas>();
            if (canvas == null) canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 300;

            if (go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();

            RectTransform rect = go.transform as RectTransform;
            if (rect != null && !navRects.Contains(rect)) navRects.Add(rect);
        }

        static void InstallNavGuard()
        {
            GameObject go = new GameObject("[NavClickGuard]");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<NavClickGuard>();
        }

        /// <summary>
        /// 兜底：指针在导航环范围内、但这次点击被别的 UI 吃掉（没有命中任何按钮）时，
        /// 直接按离指针最近的导航按钮切页，保证导航永远可用。
        /// </summary>
        public static bool TryHandleNavClick(Vector2 screenPosition)
        {
            if (EventSystem.current == null) return false;
            if (navRects.Count == 0 || navButtons.Count == 0) return false;

            bool inside = false;
            for (int i = 0; i < navRects.Count; i++)
            {
                if (navRects[i] == null) continue;
                // 导航环被隐藏（例如打开了 AI 工作台页面）时不再兜底切页，
                // 否则工作台里的空白处点击会被误判成点了导航。
                if (!navRects[i].gameObject.activeInHierarchy) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(navRects[i], screenPosition, null))
                {
                    inside = true;
                    break;
                }
            }
            if (!inside) return false;

            PointerEventData data = new PointerEventData(EventSystem.current) { position = screenPosition };
            navHits.Clear();
            EventSystem.current.RaycastAll(data, navHits);

            for (int i = 0; i < navHits.Count; i++)
            {
                GameObject hit = navHits[i].gameObject;
                if (hit != null && hit.GetComponentInParent<Button>() != null)
                    return false;   // 正常按钮已经处理过了
            }

            Button nearest = null;
            int nearestIndex = 0;
            float best = float.MaxValue;

            for (int i = 0; i < navButtons.Count; i++)
            {
                Button button = navButtons[i];
                if (button == null) continue;

                RectTransform rect = button.transform as RectTransform;
                if (rect != null && RectTransformUtility.RectangleContainsScreenPoint(rect, screenPosition, null))
                {
                    nearest = button;
                    nearestIndex = navTargets[i];
                    break;
                }

                Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, button.transform.position);
                float distance = Vector2.Distance(screen, screenPosition);
                if (distance < best)
                {
                    best = distance;
                    nearest = button;
                    nearestIndex = navTargets[i];
                }
            }

            if (nearest == null || best > 160f) return false;

            Debug.Log("[TilePanelSwitcher] 导航被遮挡，兜底切换到页面 " + nearestIndex);
            SwitchPage(nearestIndex);
            return true;
        }

        static void ShowPage(Dictionary<int, GameObject> pages, int index)
        {
            foreach (KeyValuePair<int, GameObject> pair in pages)
            {
                if (pair.Value != null)
                    pair.Value.SetActive(pair.Key == index);
            }
        }

        static void SetSelected(List<ButtonEntry> entries, int index)
        {
            Color cyan = new Color(0f, 248f / 255f, 1f, 1f);

            foreach (ButtonEntry entry in entries)
            {
                for (int i = 0; i < entry.graphics.Length; i++)
                {
                    Graphic graphic = entry.graphics[i];
                    if (graphic == null) continue;

                    if (entry.index == index)
                    {
                        Color c = cyan;
                        c.a = entry.colors[i].a;
                        graphic.color = c;
                    }
                    else
                    {
                        // 未选中的按钮统一恢复为白色（只保留原来的 alpha）
                        Color white = Color.white;
                        white.a = entry.colors[i].a;
                        graphic.color = white;
                    }
                }
            }
        }

        static int MinKey(Dictionary<int, GameObject> pages)
        {
            int min = int.MaxValue;
            foreach (int key in pages.Keys)
                if (key < min) min = key;
            return min;
        }

        /// <summary>关掉装饰物自身的 Raycast，避免挡住它下面的按钮。</summary>
        static void DisableRaycastBlocker(string objectName)
        {
            GameObject go = FindDeep(objectName);
            if (go == null) return;

            Image image = go.GetComponent<Image>();
            if (image != null) image.raycastTarget = false;
        }

        /// <summary>在所有已加载场景里按名字查找，包含未激活物体。</summary>
        static GameObject FindDeep(string objectName)
        {
            Transform[] all = Object.FindObjectsOfType<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == objectName) return all[i].gameObject;
            }
            return null;
        }

        /// <summary>从 "Canvas mainN" / "CanvasMainN" 里取出页面编号。</summary>
        static int ParsePageIndex(string name)
        {
            int index = ParseIndex(name, "Canvas main");
            if (index > 0) return index;

            return ParseIndex(name, "CanvasMain");
        }

        /// <summary>从 "TileButton3" / "Canvas main3" 里取出编号 3。</summary>
        static int ParseIndex(string name, string prefix)
        {
            if (string.IsNullOrEmpty(name) ||
                !name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase)) return 0;

            string rest = name.Substring(prefix.Length).Trim();
            int value = 0;
            int digits = 0;

            for (int i = 0; i < rest.Length && char.IsDigit(rest[i]); i++)
            {
                value = value * 10 + (rest[i] - '0');
                digits++;
            }

            return digits > 0 ? value : 0;
        }
    }

    /// <summary>导航兜底点击：正常情况下按钮自己会响应，这里只处理“点击被别的 UI 吃掉”的情况。</summary>
    public sealed class NavClickGuard : MonoBehaviour
    {
        void Update()
        {
            if (!Input.GetMouseButtonUp(0)) return;
            TilePanelSwitcher.TryHandleNavClick(Input.mousePosition);
        }
    }
}
