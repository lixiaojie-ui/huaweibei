using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// Canvas main2 右侧两张卡的悬停提示：
    /// 1) 综合达成率走势（trendArea）：标题 + 目标 + 当前值
    /// 2) 设备维修效率（rowLbl 行）：工序 + 处理时长 + 目标 + 是否超标
    /// 提示框统一使用 ChartHoverTooltipView（18px、宽 375、行高 27），
    /// 内容在悬停瞬间读取，数据刷新后不会停留在旧值。
    /// </summary>
    public static class CardChartHoverBinder
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            Transform canvas = DashboardBindUtil.FindCanvas("Canvas main2");
            if (canvas == null) return;

            ChartHoverTooltipView view = ChartHoverBootstrap.GetSharedView(canvas);
            if (view == null) return;

            BindTrendArea(canvas, view);
            BindRepairRows(canvas, view);
            BindRepairTracks(canvas, view);
        }

        static void BindTrendArea(Transform canvas, ChartHoverTooltipView view)
        {
            Transform area = Find(canvas, "trendArea");
            if (area == null) return;

            Transform card = FindCard(area);
            if (card == null) return;

            Attach(area, view, delegate
            {
                string title = Clean(TextOf(card, "trendTitle"));
                string target = Clean(TextOf(card, "targetLbl"));
                string current = Clean(TextOf(card, "endLbl"));

                return (string.IsNullOrEmpty(title) ? "综合达成率走势" : title) + "\n" +
                       "当前 " + (string.IsNullOrEmpty(current) ? "—" : current) + "\n" +
                       (string.IsNullOrEmpty(target) ? "目标 —" : target);
            });
        }

        static void BindRepairRows(Transform canvas, ChartHoverTooltipView view)
        {
            Text[] all = canvas.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Text row = all[i];
                if (row == null || row.name != "rowLbl") continue;

                Transform card = FindCard(row.transform);
                if (card == null || !IsRepairCard(card)) continue;

                Transform rowTransform = row.transform;
                Attach(rowTransform, view, delegate
                {
                    string total = NearestHourText(card, rowTransform);
                    string target = TargetText(card);

                    string content = Clean(row.text) + "\n" +
                        "处理时长 " + (string.IsNullOrEmpty(total) ? "—" : total) + "\n" +
                        (string.IsNullOrEmpty(target) ? "目标 —" : target);

                    string extra = Overrun(total, target);
                    if (!string.IsNullOrEmpty(extra)) content += "\n" + extra;
                    return content;
                });
            }
        }

        static void BindRepairTracks(Transform canvas, ChartHoverTooltipView view)
        {
            Transform[] all = canvas.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform track = all[i];
                if (track == null || track.name != "track") continue;

                Transform card = FindCard(track);
                if (card == null || !IsRepairCard(card)) continue;

                Transform trackTransform = track;
                Attach(trackTransform, view, delegate
                {
                    string label = Clean(NearestText(card, trackTransform, "rowLbl"));
                    string total = NearestHourText(card, trackTransform);
                    string target = TargetText(card);

                    string content = (string.IsNullOrEmpty(label) ? "设备维修" : label) + "\n" +
                        "处理时长 " + (string.IsNullOrEmpty(total) ? "—" : total) + "\n" +
                        (string.IsNullOrEmpty(target) ? "目标 —" : target);

                    string extra = Overrun(total, target);
                    if (!string.IsNullOrEmpty(extra)) content += "\n" + extra;
                    return content;
                });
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

        static void Attach(Transform target, ChartHoverTooltipView view, System.Func<string> provider)
        {
            if (target == null || view == null) return;

            Graphic graphic = target.GetComponent<Graphic>();
            if (graphic == null) return;
            graphic.raycastTarget = true;

            ChartHoverTooltipItem item = target.GetComponent<ChartHoverTooltipItem>();
            if (item == null) item = target.gameObject.AddComponent<ChartHoverTooltipItem>();
            item.view = view;
            item.contentProvider = provider;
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
