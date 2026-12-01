using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Daima
{
    /// <summary>
    /// 「生产计划排程」设备方块入场动画：只对 Eq0_0 ~ Eq4_2 这些方块做淡入 + 回弹缩放，
    /// 行优先依次出现；分组标题、状态文字、面板背景等其它元素保持不动。
    /// 每次切换到第 1 页时重新播放。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EquipmentGridIntro : MonoBehaviour
    {
        const string BlockPrefix = "Eq";
        const float Stagger = 0.028f;
        const float FadeDuration = 0.25f;
        const float ScaleDuration = 0.42f;
        const float StartScale = 0.78f;

        sealed class Block
        {
            public RectTransform rect;
            public CanvasGroup group;
            public Vector3 baseScale;
            public float delay;
        }

        readonly List<Block> blocks = new List<Block>();
        Coroutine running;
        bool captured;

        void OnEnable()
        {
            CaptureBlocks();
            if (blocks.Count == 0) return;
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(PlayIntro());
        }

        void CaptureBlocks()
        {
            if (captured) return;
            captured = true;

            Transform[] all = GetComponentsInChildren<Transform>(true);
            foreach (Transform t in all)
            {
                if (t == transform) continue;
                if (!t.name.StartsWith(BlockPrefix)) continue;
                // 只取最外层方块，忽略方块内部可能出现的 Eq 命名子物体
                if (t.parent != null && t.parent.name.StartsWith(BlockPrefix)) continue;

                RectTransform rect = t as RectTransform;
                if (rect == null) continue;

                CanvasGroup group = t.GetComponent<CanvasGroup>();
                if (group == null) group = t.gameObject.AddComponent<CanvasGroup>();

                blocks.Add(new Block
                {
                    rect = rect,
                    group = group,
                    baseScale = rect.localScale,
                    delay = ParseIndex(t.name) * Stagger
                });
            }

            blocks.Sort((a, b) => a.delay.CompareTo(b.delay));
        }

        /// <summary>把 Eq{行}_{列} 转成行优先序号：Eq0_3 → 3，Eq1_0 → 10。</summary>
        static int ParseIndex(string name)
        {
            int row = 0;
            int col = 0;
            int us = name.IndexOf('_');
            if (us > 2) int.TryParse(name.Substring(2, us - 2), out row);
            if (us >= 0) int.TryParse(name.Substring(us + 1), out col);
            return row * 10 + col;
        }

        IEnumerator PlayIntro()
        {
            float total = 0f;
            for (int i = 0; i < blocks.Count; i++)
            {
                Block b = blocks[i];
                if (b.rect == null) continue;
                b.group.alpha = 0f;
                b.rect.localScale = b.baseScale * StartScale;
                total = Mathf.Max(total, b.delay + ScaleDuration);
            }

            float t = 0f;
            while (t < total)
            {
                t += Time.unscaledDeltaTime;
                for (int i = 0; i < blocks.Count; i++)
                {
                    Block b = blocks[i];
                    if (b.rect == null) continue;

                    float k = Mathf.Clamp01((t - b.delay) / ScaleDuration);
                    b.rect.localScale = Vector3.LerpUnclamped(
                        b.baseScale * StartScale, b.baseScale, EaseOutBack(k));
                    b.group.alpha = Mathf.Clamp01((t - b.delay) / FadeDuration);
                }
                yield return null;
            }

            for (int i = 0; i < blocks.Count; i++)
            {
                Block b = blocks[i];
                if (b.rect == null) continue;
                b.rect.localScale = b.baseScale;
                b.group.alpha = 1f;
            }

            running = null;
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.25f;
            const float c3 = c1 + 1f;
            float p = x - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }
    }

    public static class EquipmentGridIntroBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            Transform panel = null;
            foreach (Transform t in Object.FindObjectsOfType<Transform>(true))
            {
                if (t.name == "Image-生产计划排程") { panel = t; break; }
            }
            if (panel == null) return;

            if (panel.GetComponent<EquipmentGridIntro>() == null)
                panel.gameObject.AddComponent<EquipmentGridIntro>();
        }
    }
}
