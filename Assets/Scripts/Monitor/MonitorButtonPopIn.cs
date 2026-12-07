using System.Collections;
using UnityEngine;

namespace Daima
{
    /// <summary>
    /// BtnMonitor 入场动画：缩放弹出 + 回弹缓动（Ease Out Back）。
    /// 初始 0.5 倍且全透明，迅速放大到略超 1.1 倍再回落到 1.0，同时淡入，约 0.42 秒。
    /// 每次该按钮所在页面被激活（OnEnable）时重新播放。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MonitorButtonPopIn : MonoBehaviour
    {
        [Tooltip("初始缩放倍数")]
        public float startScale = 0.5f;
        [Tooltip("缩放回弹时长（秒）")]
        public float duration = 0.42f;
        [Tooltip("淡入时长（秒）")]
        public float fadeDuration = 0.28f;

        RectTransform rect;
        CanvasGroup group;
        Vector3 baseScale;
        Coroutine running;
        bool captured;

        void OnEnable()
        {
            Capture();
            if (rect == null) return;
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Play());
        }

        void Capture()
        {
            if (captured) return;
            captured = true;

            rect = transform as RectTransform;
            if (rect == null) return;

            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();

            baseScale = rect.localScale;
            if (baseScale == Vector3.zero) baseScale = Vector3.one;
        }

        IEnumerator Play()
        {
            group.alpha = 0f;
            rect.localScale = baseScale * startScale;

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                rect.localScale = Vector3.LerpUnclamped(
                    baseScale * startScale, baseScale, EaseOutBack(k));
                group.alpha = Mathf.Clamp01(t / fadeDuration);
                yield return null;
            }

            rect.localScale = baseScale;
            group.alpha = 1f;
            running = null;
        }

        /// <summary>Ease Out Back：先冲过 1（约 1.09~1.1 倍）再回落到 1，形成“Q弹”感。</summary>
        static float EaseOutBack(float x)
        {
            const float c1 = 2.4f;
            const float c3 = c1 + 1f;
            float p = x - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }
    }

    /// <summary>运行时给场景里的 BtnMonitor 自动挂上入场动画（不改场景、无需保存）。</summary>
    public static class MonitorButtonPopInBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            foreach (Transform t in Object.FindObjectsOfType<Transform>(true))
            {
                if (t.name != "BtnMonitor") continue;
                if (t.GetComponent<MonitorButtonPopIn>() == null)
                    t.gameObject.AddComponent<MonitorButtonPopIn>();
                break;
            }
        }
    }
}
