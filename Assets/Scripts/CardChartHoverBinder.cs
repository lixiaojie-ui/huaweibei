using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// Canvas main2 右侧两张卡的悬停提示：
    /// 1) 综合达成率走势（trendArea）：标题 + 目标 + 当前值
    /// 2) 设备维修效率（rowLbl 行）：工序 + 处理时长 + 目标 + 是否超标
    /// 提示框沿用统一样式（226×100、字号 12≈16px）。
    /// </summary>
    public static class CardChartHoverBinder
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            Transform canvas = DashboardBindUtil.FindCanvas("Canvas main2");
            if (canvas == null) return;

            Font font = DashboardTablesController.LoadBuiltinFont();

            BindTrendArea(canvas, font);
            BindRepairRows(canvas, font);
            BindRepairTracks(canvas, font);
        }

        static void BindTrendArea(Transform canvas, Font font)
        {
            Transform area = Find(canvas, "trendArea");
            if (area == null) return;

            Transform card = FindCard(area);
            if (card == null) return;

            ChartTooltip tooltip = DashboardChartFactory.EnsureTooltip(card as RectTransform, font);
            if (tooltip == null) return;

            string title = Clean(TextOf(card, "trendTitle"));
            string target = Clean(TextOf(card, "targetLbl"));
            string current = Clean(TextOf(card, "endLbl"));

            string content =
                (string.IsNullOrEmpty(title) ? "综合达成率走势" : title) + "\n" +
                "当前 " + (string.IsNullOrEmpty(current) ? "—" : current) + "\n" +
                (string.IsNullOrEmpty(target) ? "目标 —" : target);

            Attach(area, tooltip, content);
        }

        static void BindRepairRows(Transform canvas, Font font)
        {
            Text[] all = canvas.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Text row = all[i];
                if (row == null || row.name != "rowLbl") continue;

                Transform card = FindCard(row.transform);
                if (card == null || !IsRepairCard(card)) continue;

                ChartTooltip tooltip = DashboardChartFactory.EnsureTooltip(card as RectTransform, font);
                if (tooltip == null) continue;

                string total = NearestHourText(card, row.transform);
                string target = TargetText(card);

                string content = Clean(row.text) + "\n" +
                    "处理时长 " + (string.IsNullOrEmpty(total) ? "—" : total) + "\n" +
                    (string.IsNullOrEmpty(target) ? "目标 —" : target);

                string extra = Overrun(total, target);
                if (!string.IsNullOrEmpty(extra)) content += "\n" + extra;

                Attach(row.transform, tooltip, content);
            }
        }

        static void BindRepairTracks(Transform canvas, Font font)
        {
            Transform[] all = canvas.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform track = all[i];
                if (track == null || track.name != "track") continue;

                Transform card = FindCard(track);
                if (card == null || !IsRepairCard(card)) continue;

                ChartTooltip tooltip = DashboardChartFactory.EnsureTooltip(card as RectTransform, font);
                if (tooltip == null) continue;

                string label = Clean(NearestText(card, track, "rowLbl"));
                string total = NearestHourText(card, track);
                string target = TargetText(card);

                string content = (string.IsNullOrEmpty(label) ? "设备维修" : label) + "\n" +
                    "处理时长 " + (string.IsNullOrEmpty(total) ? "—" : total) + "\n" +
                    (string.IsNullOrEmpty(target) ? "目标 —" : target);

                string extra = Overrun(total, target);
                if (!string.IsNullOrEmpty(extra)) content += "\n" + extra;

                Attach(track, tooltip, content);
            }
        }

        static string NearestText(Transform card, Transform anchor, string name)
        {
            Text[] all = card.GetComponentsInChildren<Text>(true);
            string best = "";
            float bestDistance = float.MaxValue;
            for (int i = 0; i < all.Length; i++)
            {
                Text text = all[i];
                if (text == null || text.name != name) continue;

                float distance = Mathf.Abs(text.transform.position.y - anchor.position.y);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = text.text;
                }
            }
            return best;
        }

        static string NearestHourText(Transform card, Transform row)
        {
            Text[] all = card.GetComponentsInChildren<Text>(true);
            string best = "";
            float bestDistance = float.MaxValue;
            for (int i = 0; i < all.Length; i++)
            {
                Text text = all[i];
                if (text == null || text.transform == row) continue;

                string value = Clean(text.text);
                bool isTotal = text.name == "total";
                if (!isTotal && !Regex.IsMatch(value, @"^\d+(\.\d+)?\s*h$")) continue;

                float distance = Mathf.Abs(text.transform.position.y - row.position.y) * 10f
                               + Mathf.Abs(text.transform.position.x - row.position.x);
                if (!isTotal) distance += 1000f; // 优先取名为 total 的合计文字
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = value;
                }
            }
            return best;
        }

        static string TargetText(Transform card)
        {
            Text[] all = card.GetComponentsInChildren<Text>(true);
            string fallback = "";
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].text == null) continue;

                string value = Clean(all[i].text);
                if (!value.Contains("目标")) continue;

                // 优先「目标 2.5 h」这种带小时数的，避免取到 KPI 的「目标 ≤3 项」
                if (Regex.IsMatch(value, @"\d+(\.\d+)?\s*h")) return value;
                if (fallback == "" && value.Length <= 12) fallback = value;
            }
            return fallback;
        }

        static bool IsRepairCard(Transform card)
        {
            return card != null && card.name.Contains("维修");
        }

        /// <summary>去掉 Unity 富文本标签（<size=9><color=#...> 等），提示框按纯文本显示。</summary>
        static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return Regex.Replace(text, "<[^>]*>", "").Trim();
        }

        static string Overrun(string total, string target)
        {
            float a, b;
            if (!TryHour(total, out a) || !TryHour(target, out b)) return "";

            float diff = a - b;
            if (diff > 0.05f) return "超出目标 " + diff.ToString("0.0") + " h";
            if (diff < -0.05f) return "低于目标 " + (-diff).ToString("0.0") + " h";
            return "达成目标";
        }

        static bool TryHour(string text, out float value)
        {
            value = 0f;
            if (string.IsNullOrEmpty(text)) return false;

            Match match = Regex.Match(text, @"\d+(\.\d+)?");
            return match.Success && float.TryParse(match.Value, out value);
        }

        static void Attach(Transform target, ChartTooltip tooltip, string content)
        {
            if (target == null) return;

            Graphic graphic = target.GetComponent<Graphic>();
            if (graphic == null) return;
            graphic.raycastTarget = true;

            ChartTooltipTrigger trigger = target.GetComponent<ChartTooltipTrigger>();
            if (trigger == null) trigger = target.gameObject.AddComponent<ChartTooltipTrigger>();
            trigger.tooltip = tooltip;
            trigger.content = content;
        }

        static Transform FindCard(Transform target)
        {
            Transform t = target;
            for (int i = 0; i < 6 && t != null; i++)
            {
                if (t.name.StartsWith("Image")) return t;
                t = t.parent;
            }
            return null;
        }

        static Transform Find(Transform root, string name)
        {
            if (root == null) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name == name) return all[i];
            return null;
        }

        static string TextOf(Transform root, string name)
        {
            Transform t = Find(root, name);
            if (t == null) return "";
            Text text = t.GetComponent<Text>();
            return text != null ? text.text : "";
        }
    }
}
