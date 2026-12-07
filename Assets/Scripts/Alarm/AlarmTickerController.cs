using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// Canvas main2 设备问题横向滚动条：常驻显示在 TOP 正下方、左右侧栏之间的中间区域。
    /// 文字超出条外会被遮罩裁掉，滚进条内才显示；无需点击按钮，也没有关闭按钮。
    /// </summary>
    [AddComponentMenu("Main2/Alarm Ticker")]
    public class AlarmTickerController : MonoBehaviour
    {
        [Header("滚动条")]
        public RectTransform content;
        public Text textA;
        public Text textB;

        [Header("滚动参数")]
        public float speed = 56f;
        public float loopGap = 120f;

        float itemWidth;
        bool measured;

        void OnEnable()
        {
            measured = false;
            itemWidth = 0f;
            if (content != null) content.anchoredPosition = Vector2.zero;
        }

        void Update()
        {
            Scroll();
        }

        void Scroll()
        {
            if (!measured) Measure();

            if (!measured || content == null) return;

            Vector2 pos = content.anchoredPosition;
            pos.x -= speed * Time.unscaledDeltaTime;
            if (pos.x <= -itemWidth) pos.x += itemWidth;
            content.anchoredPosition = pos;
        }

        void Measure()
        {
            if (textA == null || textB == null) return;

            float width = textA.preferredWidth;
            if (width <= 1f) return;

            itemWidth = Mathf.Ceil(width + loopGap);

            RectTransform a = textA.rectTransform;
            a.sizeDelta = new Vector2(Mathf.Ceil(width), a.sizeDelta.y);
            a.anchoredPosition = Vector2.zero;

            RectTransform b = textB.rectTransform;
            b.sizeDelta = new Vector2(Mathf.Ceil(width), b.sizeDelta.y);
            b.anchoredPosition = new Vector2(itemWidth, 0f);

            measured = true;
        }
    }
}
