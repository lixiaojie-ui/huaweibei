using System;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 把 Canvas main5 顶部的「数据更新 … 实时监测」整块复制到 Canvas main1/2/4，
    /// 并让其中的时间随现实时间刷新。
    /// </summary>
    public static class TimeBlockCloner
    {
        static readonly string[] Targets = { "Canvas main1", "Canvas main2", "Canvas main4" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            Transform source = DashboardBindUtil.FindCanvas("Canvas main5");
            if (source == null) return;

            Transform sourceText = FindByPrefix(source, "数据更新");
            if (sourceText == null) return;

            Transform block = sourceText.parent != null && sourceText.parent.childCount > 1
                ? sourceText.parent
                : sourceText;

            for (int i = 0; i < Targets.Length; i++)
            {
                Transform page = DashboardBindUtil.FindCanvas(Targets[i]);
                if (page == null) continue;
                if (FindByPrefix(page, "数据更新") != null) continue;

                GameObject clone = UnityEngine.Object.Instantiate(block.gameObject, page, false);
                clone.name = "__TimeBlock";

                Text text = FindTextByPrefix(clone.transform, "数据更新");
                if (text != null)
                {
                    TimeBlockTick tick = clone.GetComponent<TimeBlockTick>();
                    if (tick == null) tick = clone.AddComponent<TimeBlockTick>();
                    tick.target = text;
                }
            }
        }

        static Transform FindByPrefix(Transform root, string prefix)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                Text text = all[i].GetComponent<Text>();
                if (text != null && text.text != null && text.text.StartsWith(prefix)) return all[i];
            }
            return null;
        }

        static Text FindTextByPrefix(Transform root, string prefix)
        {
            Transform found = FindByPrefix(root, prefix);
            return found != null ? found.GetComponent<Text>() : null;
        }
    }

    /// <summary>「数据更新 yyyy-MM-dd HH:mm」每秒刷新。</summary>
    public class TimeBlockTick : MonoBehaviour
    {
        public Text target;

        float nextPaint;

        void Update()
        {
            if (!Application.isPlaying || target == null) return;

            // 每帧改文字会让整块 Canvas 反复重建，降到 1Hz
            if (Time.unscaledTime < nextPaint) return;
            nextPaint = Time.unscaledTime + 1f;

            target.text = "数据更新 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        }
    }
}
