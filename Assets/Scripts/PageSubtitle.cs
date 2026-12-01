using System;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 页面左上角的“口径信息”文字。
    /// autoShift=true 时（计划调度页）运行后自动显示生产日与当前班次；其余页面由数据接口写入。
    /// </summary>
    [DisallowMultipleComponent]
    public class PageSubtitle : MonoBehaviour
    {
        public Text target;
        public bool autoShift;
        public string key;

        float nextPaint;

        /// <summary>按 key 找到页面口径文字并写入（找不到就跳过，不会报错）。</summary>
        public static void SetText(string key, string content)
        {
            PageSubtitle[] all = FindObjectsOfType<PageSubtitle>(true);
            for (int i = 0; i < all.Length; i++)
            {
                PageSubtitle item = all[i];
                if (item == null) continue;
                if (!string.IsNullOrEmpty(key) && item.key != key) continue;

                Text text = item.target != null ? item.target : item.GetComponent<Text>();
                if (text != null) text.text = content;
                return;
            }
        }

        public static string ShiftLine(DateTime time)
        {
            int hour = time.Hour;
            if (hour >= 8 && hour < 16) return "生产日 " + time.ToString("MM-dd") + " · 早班 08:00-16:00";
            if (hour >= 16) return "生产日 " + time.ToString("MM-dd") + " · 中班 16:00-24:00";
            return "生产日 " + time.AddDays(-1).ToString("MM-dd") + " · 夜班 00:00-08:00";
        }

        void Update()
        {
            if (!Application.isPlaying || !autoShift) return;

            // 每帧改文字会让整块 Canvas 反复重建，降到 1Hz
            if (Time.unscaledTime < nextPaint) return;
            nextPaint = Time.unscaledTime + 1f;

            if (target == null) target = GetComponent<Text>();
            if (target == null) return;

            target.text = ShiftLine(DateTime.Now);
        }
    }
}
