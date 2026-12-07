using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 监控热点标签的科技感动画：
    /// 下方的引导箭头轻微上下浮动，一颗光点沿箭头向下循环流动。
    /// 只改 Transform 和 CanvasGroup，开销很小。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MonitorHotspotPulse : MonoBehaviour
    {
        [Header("绑定的子物体")]
        public RectTransform leader;
        public RectTransform pulseDot;
        public CanvasGroup pulseDotGroup;

        [Tooltip("光点沿引导线移动的距离")]
        public float travel = 26f;

        [Tooltip("每个热点错开相位，避免所有箭头同步闪动")]
        public float phase;

        Vector2 leaderHome;
        bool captured;

        void Awake()
        {
            if (leader != null)
            {
                leaderHome = leader.anchoredPosition;
                captured = true;
            }
        }

        void OnEnable()
        {
            if (!captured && leader != null)
            {
                leaderHome = leader.anchoredPosition;
                captured = true;
            }

            if (pulseDot != null) pulseDot.anchoredPosition = Vector2.zero;
            if (pulseDotGroup != null) pulseDotGroup.alpha = 0f;
        }

        void Update()
        {
            float t = Time.unscaledTime + phase;

            if (leader != null)
            {
                leader.anchoredPosition = leaderHome +
                    new Vector2(0f, Mathf.Sin(t * 2.2f) * 2f);
            }

            if (pulseDot == null) return;

            float k = Mathf.Repeat(t * 0.65f, 1f);
            pulseDot.anchoredPosition = new Vector2(0f, -k * travel);

            float a = Mathf.Sin(k * Mathf.PI);
            if (pulseDotGroup != null) pulseDotGroup.alpha = a;
            pulseDot.localScale = Vector3.one * (0.7f + 0.35f * a);
        }
    }
}
