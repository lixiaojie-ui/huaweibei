using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 图表悬停区：覆盖整张图，鼠标在任意位置都能命中最近的数据块。
    /// 用于质量检测页的「实时批次检测趋势」（按 X 轴找最近柱）和「合格率矩阵」（按方块范围找格子）。
    /// </summary>
    public class QualityHoverZone : MonoBehaviour, IPointerMoveHandler, IPointerExitHandler
    {
        public ChartTooltip tooltip;
        public RectTransform[] targets;
        public string[] contents;
        public bool nearestByX;

        public void OnPointerMove(PointerEventData eventData)
        {
            if (tooltip == null || targets == null || targets.Length == 0) return;

            Camera cam = eventData.pressEventCamera;

            if (nearestByX)
            {
                int best = -1;
                float bestDistance = float.MaxValue;
                float minY = float.MaxValue;
                float maxY = float.MinValue;

                for (int i = 0; i < targets.Length; i++)
                {
                    RectTransform rt = targets[i];
                    if (rt == null) continue;

                    Vector3 world = rt.TransformPoint(rt.rect.center);
                    Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, world);
                    minY = Mathf.Min(minY, screen.y - rt.rect.height * 0.5f);
                    maxY = Mathf.Max(maxY, screen.y + rt.rect.height * 2.4f);

                    float distance = Mathf.Abs(screen.x - eventData.position.x);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = i;
                    }
                }

                if (best >= 0 && eventData.position.y >= minY - 20f && eventData.position.y <= maxY)
                {
                    Show(best, eventData.position);
                }
                else
                {
                    tooltip.Hide();
                }
                return;
            }

            for (int i = 0; i < targets.Length; i++)
            {
                RectTransform rt = targets[i];
                if (rt == null) continue;

                if (RectTransformUtility.RectangleContainsScreenPoint(rt, eventData.position, cam))
                {
                    Show(i, eventData.position);
                    return;
                }
            }

            // 点在格子缝隙里：取最近的格子（限制在 40px 内）
            int nearest = -1;
            float nearestDistance = 40f * 40f;
            for (int i = 0; i < targets.Length; i++)
            {
                RectTransform rt = targets[i];
                if (rt == null) continue;

                Vector3 world = rt.TransformPoint(rt.rect.center);
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, world);
                float distance = (screen - eventData.position).sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = i;
                }
            }

            if (nearest >= 0) Show(nearest, eventData.position);
            else tooltip.Hide();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (tooltip != null) tooltip.Hide();
        }

        void Show(int index, Vector2 position)
        {
            if (contents == null || index < 0 || index >= contents.Length) return;
            if (string.IsNullOrEmpty(contents[index])) return;
            tooltip.Show(contents[index], position);
        }
    }
}
