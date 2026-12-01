using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 整卡透明命中层：鼠标在卡片任意位置移动时，按图形实际矩形判断命中哪个元素，
    /// 命中不到时取 90px 内最近的元素，显示预先绑定好的真实数据。
    /// </summary>
    public class DataHoverZone : MonoBehaviour, IPointerMoveHandler, IPointerExitHandler
    {
        public ChartTooltip tooltip;
        public readonly List<RectTransform> elements = new List<RectTransform>();
        public readonly List<string> contents = new List<string>();

        RectTransform zone;

        void Awake()
        {
            zone = transform as RectTransform;
        }

        public static DataHoverZone Bind(Transform card, ChartTooltip tooltip)
        {
            if (card == null || tooltip == null) return null;

            Transform existing = card.Find("__DataHoverZone");
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject("__DataHoverZone", typeof(RectTransform), typeof(Image));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(card, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.SetAsLastSibling();

                Image image = go.GetComponent<Image>();
                image.color = new Color(0f, 0f, 0f, 0f);
                image.raycastTarget = true;
            }

            DataHoverZone hover = go.GetComponent<DataHoverZone>();
            if (hover == null) hover = go.AddComponent<DataHoverZone>();
            hover.tooltip = tooltip;
            hover.elements.Clear();
            hover.contents.Clear();
            return hover;
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            if (tooltip == null) return;

            int hit = -1;
            for (int i = 0; i < elements.Count; i++)
            {
                RectTransform el = elements[i];
                if (el == null || !el.gameObject.activeInHierarchy) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(el, eventData.position, eventData.pressEventCamera))
                {
                    hit = i;
                    break;
                }
            }

            if (hit < 0)
            {
                float best = 90f * 90f;
                Vector2 origin = eventData.position;
                for (int i = 0; i < elements.Count; i++)
                {
                    RectTransform el = elements[i];
                    if (el == null || !el.gameObject.activeInHierarchy) continue;

                    Vector2 center = RectTransformUtility.WorldToScreenPoint(eventData.pressEventCamera, el.TransformPoint(el.rect.center));
                    float distance = (center - origin).sqrMagnitude;
                    if (distance < best)
                    {
                        best = distance;
                        hit = i;
                    }
                }
            }

            if (hit < 0) tooltip.Hide();
            else tooltip.Show(contents[hit], eventData.position);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (tooltip != null) tooltip.Hide();
        }
    }
}
