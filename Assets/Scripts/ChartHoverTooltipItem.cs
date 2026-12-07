using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 挂在图表数据元素上，鼠标进入/移动时显示提示框。
    /// </summary>
    public class ChartHoverTooltipItem : MonoBehaviour,
        IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler, IPointerClickHandler
    {
        public ChartHoverTooltipView view;
        public string content;

        /// <summary>需要按悬停瞬间的实时数值生成内容时使用（优先于 content）。</summary>
        public System.Func<string> contentProvider;

        public string ResolveContent()
        {
            if (contentProvider == null) return content;
            string value = contentProvider();
            return string.IsNullOrEmpty(value) ? content : value;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (view != null) view.Show(ResolveContent(), eventData.position);
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            if (view != null) view.Show(ResolveContent(), eventData.position);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (view != null) view.Hide();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (view != null) view.Show(ResolveContent(), eventData.position);
        }

        void OnEnable()
        {
            ChartHoverProbe.Register(this);
        }

        void OnDisable()
        {
            if (view != null) view.Hide();
        }

        /// <summary>屏幕坐标是否落在该元素的矩形内（不依赖 EventSystem / GraphicRaycaster）。</summary>
        public bool ContainsScreenPoint(Vector2 screenPoint)
        {
            RectTransform rect = transform as RectTransform;
            if (rect == null) return false;

            Canvas canvas = GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;

            return RectTransformUtility.RectangleContainsScreenPoint(rect, screenPoint, camera);
        }
    }

    /// <summary>
    /// 悬停探测：主动对每个 Canvas 做 GraphicRaycaster 射线检测，按 Canvas 排序从上往下找，
    /// 命中凡是带 ChartHoverTooltipItem 的最上层元素就显示提示框。
    /// 不依赖 EventSystem 的派发，也不依赖元素在场景里的层级顺序。
    /// </summary>
    public sealed class ChartHoverProbe : MonoBehaviour
    {
        static readonly List<ChartHoverTooltipItem> items = new List<ChartHoverTooltipItem>();
        static readonly List<Canvas> canvases = new List<Canvas>();
        static readonly List<RaycastResult> hits = new List<RaycastResult>();

        readonly PointerEventData pointerData = new PointerEventData(null);
        ChartHoverTooltipItem last;

        internal static void Register(ChartHoverTooltipItem item)
        {
            if (item == null || items.Contains(item)) return;
            items.Add(item);

            Canvas canvas = item.GetComponentInParent<Canvas>();
            if (canvas == null || canvases.Contains(canvas)) return;

            // 页面 Canvas 如果本来没有射线组件，补一个，否则这个画布上的元素永远检测不到
            if (canvas.GetComponent<GraphicRaycaster>() == null)
                canvas.gameObject.AddComponent<GraphicRaycaster>();

            canvases.Add(canvas);
        }

        void Update()
        {
            Vector2 pointer = Input.mousePosition;
            ChartHoverTooltipItem hit = Find(pointer);

            if (hit == null)
            {
                if (last != null && last.view != null) last.view.Hide();
                last = null;
                return;
            }

            if (hit.view != null) hit.view.Show(hit.ResolveContent(), pointer);
            last = hit;
        }

        ChartHoverTooltipItem Find(Vector2 pointer)
        {
            canvases.RemoveAll(c => c == null);
            items.RemoveAll(i => i == null);

            if (canvases.Count == 0) return null;

            // 排序大的 Canvas（越上层）优先
            canvases.Sort((a, b) => SortingOrder(b).CompareTo(SortingOrder(a)));

            pointerData.position = pointer;

            for (int c = 0; c < canvases.Count; c++)
            {
                Canvas canvas = canvases[c];
                if (canvas == null || !canvas.isActiveAndEnabled) continue;

                GraphicRaycaster raycaster = canvas.GetComponent<GraphicRaycaster>();
                if (raycaster == null) continue;

                hits.Clear();
                raycaster.Raycast(pointerData, hits);

                for (int i = 0; i < hits.Count; i++)
                {
                    GameObject go = hits[i].gameObject;
                    if (go == null) continue;

                    ChartHoverTooltipItem item = go.GetComponentInParent<ChartHoverTooltipItem>();
                    if (item != null && item.isActiveAndEnabled) return item;
                }
            }

            return null;
        }

        static int SortingOrder(Canvas canvas)
        {
            Canvas root = canvas.rootCanvas;
            return root != null ? root.sortingOrder : 0;
        }
    }
}
