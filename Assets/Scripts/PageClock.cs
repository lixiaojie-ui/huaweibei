using System;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 页面顶栏时钟：显示“年月日 + 当天时间”，运行后随现实时间每秒变化。
    /// 编辑器里保持场景中写入的静态文字，不刷新。
    /// </summary>
    [DisallowMultipleComponent]
    public class PageClock : MonoBehaviour
    {
        public Text target;

        float nextPaint;

        public static string Format(DateTime time)
        {
            return time.ToString("yyyy年M月d日 HH:mm:ss");
        }

        void Update()
        {
            if (!Application.isPlaying) return;

            // 每帧改文字会让整块 Canvas 反复重建，降到 1Hz
            if (Time.unscaledTime < nextPaint) return;
            nextPaint = Time.unscaledTime + 1f;

            if (target == null) target = GetComponent<Text>();
            if (target == null) return;

            target.text = Format(DateTime.Now);
        }
    }
}
