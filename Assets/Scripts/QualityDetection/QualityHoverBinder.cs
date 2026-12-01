using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// Canvas main4（质量检测）图表悬停提示：
    /// 工段×检测项合格率矩阵、实时批次检测趋势（柱+折线）、检测项能力雷达。
    /// 只读取场景里已有的文字，不重新算数据，提示框沿用图表统一样式（226×100 / 字号12）。
    /// </summary>
    public static class QualityHoverBinder
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            Transform canvas = DashboardBindUtil.FindCanvas("Canvas main4");
            if (canvas == null) return;

            Font font = DashboardTablesController.LoadBuiltinFont();

            BindMatrix(canvas, font);
            BindBars(canvas, font);
            BindRadar(canvas, font);
        }

        // ---------------------------------------------------------------- 矩阵

        static void BindMatrix(Transform canvas, Font font)
        {
            List<Transform> cells = FindAll(canvas, "qdMxCell");
            if (cells.Count == 0) return;

            Transform zoneCard = null;
            var zoneTargets = new List<RectTransform>();
            var zoneContents = new List<string>();

            for (int i = 0; i < cells.Count; i++)
            {
                Transform cell = cells[i];
                int row, column;
                if (!ParsePair(cell.name, "qdMxCell", out row, out column)) continue;

                Transform card = FindCard(cell);
                if (card == null) continue;

                RectTransform host = card as RectTransform;
                if (host == null) continue;
                ChartTooltip tooltip = DashboardChartFactory.EnsureTooltip(host, font);
                if (tooltip == null) continue;

                string rowName = TextOf(card, "qdMxRow" + row);
                string colName = TextOf(card, "qdMxHead" + column);
                string value = TextOf(card, "qdMxTxt" + row + "_" + column);
                if (string.IsNullOrEmpty(value)) value = NearestText(cell, "qdMxTxt");

                float score;
                if (!float.TryParse(value.Replace("%", "").Trim(), out score)) score = -1f;

                string content =
                    (string.IsNullOrEmpty(rowName) ? "工段 " + (row + 1) : rowName) + " · " +
                    (string.IsNullOrEmpty(colName) ? "检测项 " + (column + 1) : colName) + "\n" +
                    "合格率 " + (string.IsNullOrEmpty(value) ? "—" : value) + "%\n" +
                    "判定 " + Grade(score);

                Attach(cell, tooltip, content);
                Transform valueText = Find(card, "qdMxTxt" + row + "_" + column);
                if (valueText != null) Attach(valueText, tooltip, content);

                zoneCard = card;
                RectTransform cellRect = cell as RectTransform;
                if (cellRect != null) zoneTargets.Add(cellRect);
                zoneContents.Add(content);
            }

            // 整张矩阵铺一层透明命中区：任意位置都能显示最近格子的信息（解决个别格子被挡的问题）
            InstallZone(zoneCard, font, zoneTargets, zoneContents, false);
        }

        static string Grade(float score)
        {
            if (score < 0f) return "—";
            if (score >= 99f) return "达标（≥99.0%）";
            if (score >= 97f) return "关注（97.0%~99.0%）";
            if (score >= 96f) return "预警（96.0%~97.0%）";
            return "异常（<96.0%）";
        }

        // ---------------------------------------------------------------- 柱 + 折线

        static void BindBars(Transform canvas, Font font)
        {
            List<Transform> bars = FindAll(canvas, "qdRtBar");
            if (bars.Count == 0) return;

            List<Text> values = FindTexts(canvas, "qdRtVal");
            List<Text> rates = FindTexts(canvas, "qdRtRate");

            Transform zoneCard = null;
            var zoneTargets = new List<RectTransform>();
            var zoneContents = new List<string>();

            for (int i = 0; i < bars.Count; i++)
            {
                Transform bar = bars[i];
                Transform card = FindCard(bar);
                if (card == null) continue;
                RectTransform host = card as RectTransform;
                if (host == null) continue;

                ChartTooltip tooltip = DashboardChartFactory.EnsureTooltip(host, font);
                if (tooltip == null) continue;

                int index;
                if (!int.TryParse(bar.name.Substring("qdRtBar".Length), out index)) index = i + 1;

                string batch = NearestTextOf(bar, values);
                string rate = NearestTextOf(bar, rates);

                string content = "第 " + index + " 批检测\n" +
                    "检测批次 " + (string.IsNullOrEmpty(batch) ? "—" : batch) + " 批\n" +
                    "一次合格率 " + (string.IsNullOrEmpty(rate) ? "—" : rate);

                Attach(bar, tooltip, content);

                zoneCard = card;
                RectTransform barRect = bar as RectTransform;
                if (barRect != null) zoneTargets.Add(barRect);
                zoneContents.Add(content);
            }

            // 趋势图整条高度都可悬停：按鼠标 X 找最近的柱子
            InstallZone(zoneCard, font, zoneTargets, zoneContents, true);
        }

        /// <summary>铺一张透明的全卡命中层，由 QualityHoverZone 统一按位置判断显示哪块数据。</summary>
        static void InstallZone(Transform card, Font font, List<RectTransform> targets, List<string> contents, bool nearestByX)
        {
            if (card == null || targets.Count == 0) return;

            ChartTooltip tooltip = DashboardChartFactory.EnsureTooltip(card as RectTransform, font);
            if (tooltip == null) return;

            GameObject zone = new GameObject("__HoverZone", typeof(RectTransform), typeof(Image));
            zone.transform.SetParent(card, false);

            RectTransform rt = zone.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image image = zone.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;

            zone.transform.SetAsLastSibling();

            QualityHoverZone hover = zone.AddComponent<QualityHoverZone>();
            hover.tooltip = tooltip;
            hover.targets = targets.ToArray();
            hover.contents = contents.ToArray();
            hover.nearestByX = nearestByX;
        }

        // ---------------------------------------------------------------- 雷达

        static void BindRadar(Transform canvas, Font font)
        {
            List<Transform> dots = FindAll(canvas, "qdRadarDot");
            if (dots.Count == 0) return;

            for (int i = 0; i < dots.Count; i++)
            {
                Transform dot = dots[i];
                Transform card = FindCard(dot);
                if (card == null) continue;
                RectTransform host = card as RectTransform;
                if (host == null) continue;

                ChartTooltip tooltip = DashboardChartFactory.EnsureTooltip(host, font);
                if (tooltip == null) continue;

                int index;
                if (!int.TryParse(dot.name.Substring("qdRadarDot".Length), out index)) index = i;

                string name = First(
                    TextOf(card, "qdRadarName" + index),
                    TextOf(card, "qdRadarName" + (index - 1)),
                    TextOf(card, "qdRadarName" + (index + 1)));
                string score = First(
                    TextOf(card, "qdRadarScore" + index),
                    TextOf(card, "qdRadarScore" + (index - 1)),
                    TextOf(card, "qdRadarScore" + (index + 1)));
                string unit = First(
                    TextOf(card, "qdRadarScoreUnit" + index),
                    TextOf(card, "qdRadarScoreUnit" + (index - 1)),
                    TextOf(card, "qdRadarScoreUnit" + (index + 1)));

                string content =
                    (string.IsNullOrEmpty(name) ? "检测项 " + (index + 1) : name) + "\n" +
                    "能力评分 " + (string.IsNullOrEmpty(score) ? "—" : score) +
                    (string.IsNullOrEmpty(unit) ? " 分" : " " + unit);

                Attach(dot, tooltip, content);
            }
        }

        // ---------------------------------------------------------------- 工具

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

        static bool ParsePair(string objectName, string prefix, out int a, out int b)
        {
            a = 0; b = 0;
            if (string.IsNullOrEmpty(objectName) || !objectName.StartsWith(prefix)) return false;

            string rest = objectName.Substring(prefix.Length);
            int split = rest.IndexOf('_');
            if (split <= 0) return false;

            return int.TryParse(rest.Substring(0, split), out a) &&
                   int.TryParse(rest.Substring(split + 1), out b);
        }

        static Transform FindCard(Transform target)
        {
            Transform t = target;
            for (int i = 0; i < 8 && t != null; i++)
            {
                if (t.name.StartsWith("Card-")) return t;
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

        static List<Transform> FindAll(Transform root, string prefix)
        {
            List<Transform> list = new List<Transform>();
            if (root == null) return list;

            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name.StartsWith(prefix)) list.Add(all[i]);
            return list;
        }

        static List<Text> FindTexts(Transform root, string prefix)
        {
            List<Text> list = new List<Text>();
            if (root == null) return list;

            Text[] all = root.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name.StartsWith(prefix)) list.Add(all[i]);
            return list;
        }

        static string TextOf(Transform root, string name)
        {
            Transform t = Find(root, name);
            if (t == null) return "";
            Text text = t.GetComponent<Text>();
            return text != null ? text.text : "";
        }

        static string First(string a, string b, string c)
        {
            if (!string.IsNullOrEmpty(a)) return a;
            if (!string.IsNullOrEmpty(b)) return b;
            return c ?? "";
        }

        static string NearestText(Transform target, string prefix)
        {
            Transform[] all = target.root.GetComponentsInChildren<Transform>(true);
            string best = "";
            float bestDistance = float.MaxValue;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || !all[i].name.StartsWith(prefix)) continue;
                float distance = (all[i].position - target.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    Text text = all[i].GetComponent<Text>();
                    if (text != null) best = text.text;
                }
            }
            return best;
        }

        static string NearestTextOf(Transform target, List<Text> texts)
        {
            string best = "";
            float bestDistance = float.MaxValue;
            for (int i = 0; i < texts.Count; i++)
            {
                Text text = texts[i];
                if (text == null) continue;
                float distance = (text.transform.position - target.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = text.text;
                }
            }
            return best;
        }
    }
}
