using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 用纯 uGUI 元素搭出 4 个图表（柱状/进度条/折线/调度示意图）。
    /// 不加载任何图片资源，只用 Image 纯色块 + Text + 自绘折线；
    /// 每个数据元都带悬停提示。
    /// </summary>
    public static class DashboardChartFactory
    {
        // ---- 亮青蓝主题：图表用青色系，配深色文字 ----
        public static readonly Color Blue = new Color(0.20f, 0.76f, 0.92f);        // #33C2EB 亮青
        public static readonly Color BlueLight = new Color(0.48f, 0.90f, 0.99f);    // #7AE6FC
        public static readonly Color Violet = new Color(0.16f, 0.80f, 0.70f);       // #29CCB3 青绿
        public static readonly Color VioletLight = new Color(0.42f, 0.92f, 0.84f);  // #6BEBD6
        static Sprite _roundedBar;
        // 圆角柱体精灵（Assets/Resources/bar_round.png，运行时加载）
        public static Sprite RoundedBar { get { if (_roundedBar == null) _roundedBar = Resources.Load<Sprite>("bar_round"); return _roundedBar; } }
        static Sprite _ringSprite;
        // 圆环精灵（Assets/Resources/ring.png），用于圆环 KPI
        public static Sprite RingSprite { get { if (_ringSprite == null) _ringSprite = Resources.Load<Sprite>("ring"); return _ringSprite; } }
        static Sprite _roundedBarGrad;
        // 竖向渐变圆头柱（白底 alpha 上实下虚，颜色由 Image.color 着色）
        public static Sprite RoundedBarGrad { get { if (_roundedBarGrad == null) _roundedBarGrad = Resources.Load<Sprite>("bar_round_grad"); return _roundedBarGrad; } }
        static Sprite _fillGrad;
        // 横向渐变进度条（左深青→右亮青，本身带色，Image.color 需为白色）
        public static Sprite FillGrad { get { if (_fillGrad == null) _fillGrad = Resources.Load<Sprite>("bar_fill_grad"); return _fillGrad; } }
        public static readonly Color Orange = new Color(0.98f, 0.70f, 0.24f);      // #FAB33D
        public static readonly Color Green = new Color(0.26f, 0.87f, 0.62f);       // #42DE9E

        // 产线负荷图：深蓝 / 中蓝 / 浅蓝三条产线 + 缺口红
        public static readonly Color LoadLine1 = new Color(0.16f, 0.40f, 0.68f);  // #2A66AE 1号制粒线
        public static readonly Color LoadLine2 = new Color(0.24f, 0.59f, 0.87f);  // #3D96DE 2号制粒线
        public static readonly Color LoadLine3 = new Color(0.54f, 0.83f, 0.97f);  // #8AD4F7 3号膨化线
        public static readonly Color LoadGap = new Color(1.00f, 0.56f, 0.48f);    // #FF8F7A 产能缺口
        public static readonly Color TextColor = new Color(0.905f, 0.950f, 0.980f);
        public static readonly Color Muted = new Color(0.620f, 0.740f, 0.850f);
        /// <summary>图例文字色，与场景里手工图例（0.84,0.88,0.91）一致。</summary>
        public static readonly Color LegendMuted = new Color(0.840f, 0.880f, 0.910f);
        public static readonly Color GridColor = new Color(0.70f, 0.88f, 1f, 0.10f);
        public static readonly Color Track = new Color(0.42f, 0.55f, 0.68f, 0.35f);
        public static readonly Color EdgeColor = new Color(0.30f, 0.70f, 0.95f, 0.35f);

        // ------------------------------------------------------------------ Image2：AGV 实时调度示意

        class Node
        {
            public string name;
            public float x;
            public float y;
            public string tip;
        }

        public static RectTransform BuildAgvDispatch(RectTransform parent, List<AgvRowData> agvs, Font font,
                                                     AgvKpiData kpi = null, string alertText = null)
        {
            RectTransform root = CreateRoot(parent, "__Table_AGV实时调度", 12f);
            float width = root.rect.width;
            float height = root.rect.height;
            ChartTooltip tooltip = CreateTooltip(root, font);

            float legendX = 0f;
            legendX = Legend(root, font, legendX, 4f, Blue, "配送中");
            legendX = Legend(root, font, legendX, 4f, Orange, "充电中");
            Legend(root, font, legendX, 4f, Green, "待命");

            string executing = kpi != null ? kpi.tasksExecuting.ToString() : "12";
            HeaderKpi(root, font, executing + " 项", "执行中任务", 4f, 20);

            float diagramTop = 32f;
            float diagramHeight = height - diagramTop - 64f;

            Node[] nodes =
            {
                new Node { name = "原料库", x = 0.08f, y = 0.22f, tip = "原料库\n待命 AGV 2 台" },
                new Node { name = "线边仓", x = 0.38f, y = 0.12f, tip = "线边仓\n配送中 AGV 2 台" },
                new Node { name = "装配线", x = 0.35f, y = 0.62f, tip = "装配线\n配送中 AGV 1 台" },
                new Node { name = "成品区", x = 0.68f, y = 0.54f, tip = "成品区\n避让中 AGV 1 台" },
                new Node { name = "充电区", x = 0.82f, y = 0.82f, tip = "充电区\n充电中 AGV 1 台" }
            };

            Vector2[] center = new Vector2[nodes.Length];
            for (int i = 0; i < nodes.Length; i++)
                center[i] = new Vector2(nodes[i].x * width, diagramTop + nodes[i].y * diagramHeight);

            // 连线先画，节点压在上面
            Edge(root, center[0], center[1]);
            Edge(root, center[1], center[2]);
            Edge(root, center[0], center[2]);
            Edge(root, center[2], center[3]);
            Edge(root, center[3], center[1]);

            // AGV 位置点
            DrawAgvDot(root, font, Vector2.Lerp(center[0], center[1], 0.45f), Blue, "AGV-05",
                       tooltip, "AGV-05\n配送料箱\n原料库 → 线边仓\n电量 81%");
            DrawAgvDot(root, font, Vector2.Lerp(center[1], center[2], 0.55f), Blue, "AGV-02",
                       tooltip, "AGV-02\n配送料箱\n线边仓 → 装配线\n电量 76%");
            DrawAgvDot(root, font, Vector2.Lerp(center[2], center[3], 0.50f), Amber(), "AGV-07",
                       tooltip, "AGV-07\n低电量返航\n电量 12%");
            DrawAgvDot(root, font, center[4] + new Vector2(34f, 0f), Orange, "AGV-04",
                       tooltip, "AGV-04\n充电中\n电量 34%");

            for (int i = 0; i < nodes.Length; i++)
                DrawNode(root, font, center[i], nodes[i].name, tooltip, nodes[i].tip);

            // 底部指标：在线车辆 / 平均负载 / 配送达成率 / 车辆完好率
            string[] values =
            {
                kpi != null ? kpi.running + "/" + kpi.total : "8/10",
                kpi != null ? Pct(kpi.avgLoad) : "76%",
                kpi != null ? Pct(kpi.taskExec) : "98.6%",
                kpi != null ? Pct(kpi.onlineRate) : "78%"
            };
            string[] labels = { "在线车辆", "平均负载", "配送达成率", "车辆完好率" };

            float kpiY = height - 56f;
            float column = width / values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                Txt(root, "KpiValue", values[i], 14, TextColor, TextAnchor.MiddleCenter,
                    i * column, kpiY, column, 20f, font, FontStyle.Bold);
                Txt(root, "KpiLabel", labels[i], 9, Muted, TextAnchor.MiddleCenter,
                    i * column, kpiY + 19f, column, 12f, font);
            }

            // AGV 异常提醒（接口 alerts 中 alert_type=AGV 的最新一条），红字常驻
            if (!string.IsNullOrEmpty(alertText))
            {
                Txt(root, "Warning", "● " + alertText, 9,
                    new Color(1f, 0.42f, 0.42f, 1f), TextAnchor.MiddleLeft,
                    0f, height - 18f, width, 12f, font);
            }

            return root;
        }

        static string Pct(float value)
        {
            return value.ToString("0.#") + "%";
        }

        static void DrawNode(RectTransform root, Font font, Vector2 center, string text,
                             ChartTooltip tooltip, string tip)
        {
            const float w = 86f, h = 24f;
            Image border = Img(root, "NodeBorder", new Color(0.30f, 0.70f, 0.95f, 0.55f),
                               center.x - w * 0.5f, center.y - h * 0.5f, w, h, true);
            AttachTooltip(border, tooltip, tip);

            Img(root, "NodeFill", new Color(0.055f, 0.180f, 0.300f, 0.92f),
                center.x - w * 0.5f + 1f, center.y - h * 0.5f + 1f, w - 2f, h - 2f);

            Txt(root, "NodeText", text, 11, TextColor, TextAnchor.MiddleCenter,
                center.x - w * 0.5f, center.y - h * 0.5f, w, h, font);
        }

        static void DrawAgvDot(RectTransform root, Font font, Vector2 position, Color color,
                               string label, ChartTooltip tooltip, string tip)
        {
            Image dot = Img(root, "AgvDot", color, position.x - 3.5f, position.y - 3.5f, 7f, 7f, true);
            AttachTooltip(dot, tooltip, tip);

            Txt(root, "AgvLabel", label, 8, color, TextAnchor.MiddleLeft,
                position.x + 6f, position.y - 7f, 60f, 14f, font);
        }

        static Color Amber()
        {
            return new Color(0.96f, 0.69f, 0.20f, 1f);
        }

        static void Edge(RectTransform root, Vector2 a, Vector2 b)
        {
            Vector2 delta = b - a;
            float length = delta.magnitude;
            if (length < 0.01f) return;

            float angle = Mathf.Atan2(-delta.y, delta.x) * Mathf.Rad2Deg;

            RectTransform rect = Panel(root, "Edge", a.x, a.y, length, 1.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(a.x, -a.y);
            rect.localEulerAngles = new Vector3(0f, 0f, angle);

            var image = rect.gameObject.AddComponent<Image>();
            image.color = EdgeColor;
            image.raycastTarget = false;
        }

        // ------------------------------------------------------------------ Image3：各产线日计划与产能缺口

        public static RectTransform BuildLoadChart(RectTransform parent, List<LoadRowData> rows, Font font,
                                                   LoadKpiData kpi = null)
        {
            RectTransform root = CreateRoot(parent, "__Table_产线日计划与产能缺口", 10f);
            float width = root.rect.width;
            float height = root.rect.height;
            ChartTooltip tooltip = CreateTooltip(root, font);

            float capacityToday = kpi != null && kpi.effectiveCapacity > 0f
                ? kpi.effectiveCapacity
                : (rows != null && rows.Count > 0 ? rows[0].capacity : 0f);

            float legendX = 0f;
            legendX = Legend(root, font, legendX, 6f, LoadLine1, "1号制粒线");
            legendX = Legend(root, font, legendX, 6f, LoadLine2, "2号制粒线");
            legendX = Legend(root, font, legendX, 6f, LoadLine3, "3号膨化线");
            LineLegend(root, font, legendX, 6f, Orange,
                       "日有效产能 " + capacityToday.ToString("0.#") + " t");

            if (rows == null || rows.Count == 0) return root;

            float totalPlan = 0f, totalCapacity = 0f;
            int totalGap = 0;
            foreach (LoadRowData row in rows)
            {
                totalPlan += row.total;
                totalCapacity += row.capacity;
                totalGap += row.gap;
            }
            float overall = kpi != null && kpi.loadRate > 0f
                ? kpi.loadRate
                : (totalCapacity > 0f ? totalPlan * 100f / totalCapacity : 0f);
            HeaderKpi(root, font, overall.ToString("0.0") + "%", "综合负荷率", 4f, 24);

            float top = 50f, bottom = 26f, left = 32f, right = 44f;
            float plotWidth = width - left - right;
            float plotHeight = height - top - bottom;
            const float maxValue = 240f;

            for (int i = 0; i <= 4; i++)
            {
                float value = i * 60f;
                float y = top + plotHeight - value / maxValue * plotHeight;
                Img(root, "Grid", GridColor, left, y, plotWidth, 1f);
                Txt(root, "YLabel", ((int)value).ToString(), 12, Color.white, TextAnchor.MiddleRight,
                    0f, y - 7f, left - 6f, 14f, font);
            }

            int count = rows.Count;
            float slot = plotWidth / count;
            float barWidth = Mathf.Min(30f, slot * 0.46f);

            int peakIndex = 0;
            for (int i = 1; i < count; i++)
                if (rows[i].total > rows[peakIndex].total) peakIndex = i;

            float yBottom = top + plotHeight;

            for (int i = 0; i < count; i++)
            {
                LoadRowData row = rows[i];
                float x = left + slot * i + (slot - barWidth) * 0.5f;

                float h1 = row.line1 / maxValue * plotHeight;
                float h2 = row.line2 / maxValue * plotHeight;
                float h3 = row.line3 / maxValue * plotHeight;

                Image seg1 = Img(root, "BarSeg", LoadLine1, x, yBottom - h1, barWidth, h1, true);
                Image seg2 = Img(root, "BarSeg", LoadLine2, x, yBottom - h1 - h2, barWidth, h2, true);
                Image seg3 = Img(root, "BarSeg", LoadLine3, x, yBottom - h1 - h2 - h3, barWidth, h3, true);

                // 每一段单独可悬停，各自显示当天的产线数据
                AttachTooltip(seg1, tooltip, row.date + " · 1号制粒线\n日计划 " + row.line1 + " t");
                AttachTooltip(seg2, tooltip, row.date + " · 2号制粒线\n日计划 " + row.line2 + " t");
                AttachTooltip(seg3, tooltip, row.date + " · 3号膨化线\n日计划 " + row.line3 + " t");

                // 段间 1px 分隔线
                Color segGap = new Color(0.03f, 0.09f, 0.15f, 0.85f);
                Img(root, "SegGap", segGap, x, yBottom - h1 - 0.5f, barWidth, 1f);
                Img(root, "SegGap", segGap, x, yBottom - h1 - h2 - 0.5f, barWidth, 1f);

                BarValue(root, font, x, yBottom - 11f, barWidth, row.line1, Color.white);
                BarValue(root, font, x, yBottom - h1 - 11f, barWidth, row.line2, Color.white);
                BarValue(root, font, x, yBottom - h1 - h2 - 11f, barWidth, row.line3,
                         new Color(0.04f, 0.18f, 0.28f));

                // 超出日有效产能的部分用红色缺口帽标出
                if (row.gap > 0)
                {
                    float capY = top + plotHeight - row.capacity / maxValue * plotHeight;
                    float gapH = row.gap / maxValue * plotHeight;
                    float stackTop = yBottom - h1 - h2 - h3;
                    Image cap = Img(root, "GapCap", new Color(LoadGap.r, LoadGap.g, LoadGap.b, 0.38f),
                        x, stackTop, barWidth, gapH, true);
                    AttachTooltip(cap, tooltip,
                        row.date + " · 产能缺口\n计划合计 " + row.total + " t\n有效产能 " + row.capacity +
                        " t\n超出 " + row.gap + " t");
                    Img(root, "GapTop", LoadGap, x, stackTop, barWidth, 1.5f);
                    Img(root, "GapBase", LoadGap, x, capY, barWidth, 1f);
                    Txt(root, "GapValue", "+" + row.gap, 8, LoadGap, TextAnchor.MiddleCenter,
                        x, stackTop + gapH * 0.5f - 6f, barWidth, 12f, font, FontStyle.Bold);
                }

                Txt(root, "XLabel", row.date, 9, Muted, TextAnchor.MiddleCenter,
                    left + slot * i, top + plotHeight + 5f, slot, 14f, font);
            }

            // 日有效产能橙色横线（today.capacity.effective_tons）
            float capacityValue = capacityToday;
            float capacityY = top + plotHeight - capacityValue / maxValue * plotHeight;
            Img(root, "CapacityLine", Orange, left, capacityY, plotWidth, 1.5f);
            Txt(root, "CapacityLabel", capacityValue.ToString("0.#") + " t", 9, Orange, TextAnchor.MiddleLeft,
                width - right + 4f, capacityY - 7f, right - 4f, 12f, font);
            if (totalGap > 0)
                Txt(root, "GapTotal", "缺口 " + totalGap + " t", 8, LoadGap, TextAnchor.MiddleLeft,
                    width - right + 4f, capacityY + 3f, right - 4f, 12f, font);

            // 给运行时悬停脚本提供峰值（单位：吨，来自 capacity_summary.peak_tons）
            float peakValue = kpi != null && kpi.peak > 0f ? kpi.peak : rows[peakIndex].total;
            Txt(root, "Peak", "峰值 " + peakValue.ToString("0.#") + " t", 9, Muted, TextAnchor.MiddleRight,
                width - 290f, 26f, 120f, 13f, font);

            return root;
        }

        // ------------------------------------------------------------------ Image3：原地刷新

        /// <summary>
        /// 场景里已经摆好「各产线日计划与产能缺口」图时，只按接口数据改数值、柱高和文字，
        /// 不新建、不删除场景里的对象，也不改用户调过的颜色/字号/间距。
        /// 结构对不上（例如柱子数量变化）时返回 false，调用方应保持场景原样而不是重建。
        /// </summary>
        public static bool TryUpdateLoadChart(RectTransform parent, List<LoadRowData> rows, LoadKpiData kpi = null)
        {
            if (parent == null || rows == null || rows.Count == 0) return false;

            Transform root = FindDeep(parent, "__Table_产线日计划与产能缺口");
            if (root == null) root = parent;

            List<Image> bars = Images(root, "Bar");
            List<Image> segs = Images(root, "BarSeg");
            List<Image> segGaps = Images(root, "SegGap");
            List<Text> values = Texts(root, "BarValue");
            List<Text> xLabels = Texts(root, "XLabel");

            ChartTooltip tooltip = root.GetComponentInChildren<ChartTooltip>(true);

            bool hasBars = bars.Count == rows.Count;

            if (segs.Count != rows.Count * 3 ||
                segGaps.Count != rows.Count * 2 ||
                values.Count != rows.Count * 3)
                return false;

            if (hasBars) bars.Sort(ByX);
            segs.Sort(ByXThenY);
            segGaps.Sort(ByXThenY);
            values.Sort(ByXThenY);
            xLabels.Sort(ByX);

            float yZero, pixelsPerTon;
            if (!TryReadLoadScale(root, out yZero, out pixelsPerTon)) return false;

            List<Image> gapCaps = Images(root, "GapCap");
            List<Image> gapTops = Images(root, "GapTop");
            List<Image> gapBases = Images(root, "GapBase");
            List<Text> gapValues = Texts(root, "GapValue");

            float gapValueTemplateOffset = 0f;
            if (gapCaps.Count > 0 && gapValues.Count > 0)
                gapValueTemplateOffset = gapValues[0].rectTransform.anchoredPosition.y -
                                         gapCaps[0].rectTransform.anchoredPosition.y;

            int totalPlanned = 0, totalCapacity = 0, totalGap = 0;
            int peakIndex = 0;

            for (int i = 0; i < rows.Count; i++)
            {
                LoadRowData row = rows[i];
                RectTransform bar = hasBars ? bars[i].rectTransform : null;

                totalPlanned += row.total;
                totalCapacity += row.capacity;
                totalGap += row.gap;
                if (row.total > rows[peakIndex].total) peakIndex = i;

                float x = hasBars ? bar.anchoredPosition.x : segs[i * 3].rectTransform.anchoredPosition.x;
                float barWidth = hasBars ? bar.sizeDelta.x : segs[i * 3].rectTransform.sizeDelta.x;

                RectTransform seg1 = segs[i * 3].rectTransform;
                RectTransform seg2 = segs[i * 3 + 1].rectTransform;
                RectTransform seg3 = segs[i * 3 + 2].rectTransform;
                RectTransform value1 = values[i * 3].rectTransform;
                RectTransform value2 = values[i * 3 + 1].rectTransform;
                RectTransform value3 = values[i * 3 + 2].rectTransform;

                // 场景里数值标签相对柱子顶部的偏移量，原地刷新时原样保留
                float offset1 = value1.anchoredPosition.y - seg1.anchoredPosition.y;
                float offset2 = value2.anchoredPosition.y - seg2.anchoredPosition.y;
                float offset3 = value3.anchoredPosition.y - seg3.anchoredPosition.y;

                float h1 = Mathf.Max(0f, row.line1 * pixelsPerTon);
                float h2 = Mathf.Max(0f, row.line2 * pixelsPerTon);
                float h3 = Mathf.Max(0f, row.line3 * pixelsPerTon);

                float top1 = yZero + h1;
                float top2 = top1 + h2;
                float top3 = top2 + h3;

                SetSegment(seg1, h1, top1);
                SetSegment(seg2, h2, top2);
                SetSegment(seg3, h3, top3);

                SetY(segGaps[i * 2].rectTransform, top1 + 0.5f);
                SetY(segGaps[i * 2 + 1].rectTransform, top2 + 0.5f);

                values[i * 3].text = row.line1.ToString(CultureInfo.InvariantCulture);
                values[i * 3 + 1].text = row.line2.ToString(CultureInfo.InvariantCulture);
                values[i * 3 + 2].text = row.line3.ToString(CultureInfo.InvariantCulture);

                SetY(value1, top1 + offset1);
                SetY(value2, top2 + offset2);
                SetY(value3, top3 + offset3);

                // 每段一个提示：悬停哪块就显示哪条产线的数据
                EnsureSegmentTooltip(segs[i * 3], tooltip,
                    row.date + " · 1号制粒线\n日计划 " + row.line1 + " t");
                EnsureSegmentTooltip(segs[i * 3 + 1], tooltip,
                    row.date + " · 2号制粒线\n日计划 " + row.line2 + " t");
                EnsureSegmentTooltip(segs[i * 3 + 2], tooltip,
                    row.date + " · 3号膨化线\n日计划 " + row.line3 + " t");

                if (hasBars)
                {
                    // 整根柱的透明命中区：关掉射线，避免挡住分段
                    float totalH = h1 + h2 + h3;
                    bar.sizeDelta = new Vector2(barWidth, totalH);
                    bar.anchoredPosition = new Vector2(x, yZero + totalH);
                    bars[i].raycastTarget = false;

                    var trigger = bars[i].GetComponent<ChartTooltipTrigger>();
                    if (trigger != null)
                        trigger.content = row.date + "\n1号 " + row.line1 + " · 2号 " + row.line2 +
                                          " · 3号 " + row.line3 + " t\n合计 " + row.total +
                                          " t · 产能 " + row.capacity + " t\n负荷 " + row.RateText +
                                          (row.gap > 0 ? " · 缺口 " + row.gap + " t" : "");
                }

                if (xLabels.Count == rows.Count)
                    xLabels[i].text = row.date;

                UpdateGapMarkers(root, x, row, top3, yZero + row.capacity * pixelsPerTon,
                                 pixelsPerTon, gapCaps, gapTops, gapBases, gapValues,
                                 gapValueTemplateOffset);
            }

            // 顶部综合负荷率
            float overall = kpi != null && kpi.loadRate > 0f
                ? kpi.loadRate
                : (totalCapacity > 0 ? totalPlanned * 100f / totalCapacity : 0f);
            Text kpiValue = FirstText(root, "KpiValue");
            if (kpiValue != null)
                kpiValue.text = overall.ToString("0.0", CultureInfo.InvariantCulture) + "%";

            // 日有效产能：优先接口 today.capacity.effective_tons
            float capacityToday = kpi != null && kpi.effectiveCapacity > 0f
                ? kpi.effectiveCapacity
                : (rows[0].capacity > 0 ? rows[0].capacity : 0f);
            float capacityY = yZero + capacityToday * pixelsPerTon;

            Image capacityLine = FirstImage(root, "CapacityLine");
            Text capacityLabel = FirstText(root, "CapacityLabel");
            Text gapTotal = FirstText(root, "GapTotal");

            float labelOffset = capacityLabel != null && capacityLine != null
                ? capacityLabel.rectTransform.anchoredPosition.y - capacityLine.rectTransform.anchoredPosition.y
                : 0f;
            float gapTotalOffset = gapTotal != null && capacityLine != null
                ? gapTotal.rectTransform.anchoredPosition.y - capacityLine.rectTransform.anchoredPosition.y
                : 0f;

            if (capacityLine != null)
                SetY(capacityLine.rectTransform, capacityY);

            if (capacityLabel != null)
            {
                capacityLabel.text = capacityToday.ToString("0.#", CultureInfo.InvariantCulture) + " t";
                SetY(capacityLabel.rectTransform, capacityY + labelOffset);
            }

            if (gapTotal != null)
            {
                gapTotal.gameObject.SetActive(totalGap > 0);
                if (totalGap > 0)
                {
                    gapTotal.text = "缺口 " + totalGap.ToString(CultureInfo.InvariantCulture) + " t";
                    SetY(gapTotal.rectTransform, capacityY + gapTotalOffset);
                }
            }

            // 图例中的产能数值
            foreach (Text legend in root.GetComponentsInChildren<Text>(true))
            {
                if (legend.name != "LegendText" || !legend.text.Contains("产能")) continue;
                legend.text = "日有效产能 " + capacityToday.ToString("0.#", CultureInfo.InvariantCulture) + " t";
                break;
            }

            // 场景里有峰值文字才更新（没有就不新增，保证运行后与场景一致）
            Text peak = FirstText(root, "Peak");
            if (peak != null)
            {
                float peakValue = kpi != null && kpi.peak > 0f ? kpi.peak : rows[peakIndex].total;
                peak.text = "峰值 " + peakValue.ToString("0.#", CultureInfo.InvariantCulture) + " t";
            }

            // Y 轴标签统一白色加大，去掉左上角「吨/日」；所有文字不挡射线，保证每段都能悬停
            foreach (Text label in root.GetComponentsInChildren<Text>(true))
            {
                label.raycastTarget = false;

                if (label.name == "YLabel")
                {
                    label.color = Color.white;
                    label.fontSize = Mathf.RoundToInt(12 * FontScale);
                }
                else if (label.name == "Unit")
                {
                    label.gameObject.SetActive(false);
                }
            }

            RestyleTooltips(root);
            return true;
        }

        static void EnsureSegmentTooltip(Image segment, ChartTooltip tooltip, string content)
        {
            if (segment == null || tooltip == null) return;

            segment.raycastTarget = true;

            var trigger = segment.GetComponent<ChartTooltipTrigger>();
            if (trigger == null) trigger = segment.gameObject.AddComponent<ChartTooltipTrigger>();

            trigger.tooltip = tooltip;
            trigger.content = content;
        }

        static void UpdateGapMarkers(Transform root, float x, LoadRowData row,
                                     float stackTop, float capacityY, float pixelsPerTon,
                                     List<Image> caps, List<Image> tops,
                                     List<Image> bases, List<Text> values,
                                     float valueOffset)
        {
            Image cap = ImageAtX(caps, x);
            Image top = ImageAtX(tops, x);
            Image bottom = ImageAtX(bases, x);
            Text value = TextAtX(values, x);

            if (row.gap <= 0)
            {
                SetActive(cap, false);
                SetActive(top, false);
                SetActive(bottom, false);
                SetActive(value, false);
                return;
            }

            // 场景里有同一套缺口标记时克隆一个，保持用户调好的样式（没有模板就不新增）
            if (cap == null && caps.Count > 0)
            {
                cap = CloneImage(caps[0], root);
                if (cap != null) caps.Add(cap);
            }
            if (top == null && tops.Count > 0)
            {
                top = CloneImage(tops[0], root);
                if (top != null) tops.Add(top);
            }
            if (bottom == null && bases.Count > 0)
            {
                bottom = CloneImage(bases[0], root);
                if (bottom != null) bases.Add(bottom);
            }
            if (value == null && values.Count > 0)
            {
                value = CloneText(values[0], root);
                if (value != null) values.Add(value);
            }

            if (cap != null)
            {
                cap.gameObject.SetActive(true);
                cap.rectTransform.sizeDelta = new Vector2(cap.rectTransform.sizeDelta.x,
                                                           Mathf.Max(0f, row.gap * pixelsPerTon));
                SetPos(cap.rectTransform, x, stackTop);
            }
            if (top != null)
            {
                top.gameObject.SetActive(true);
                SetPos(top.rectTransform, x, stackTop);
            }
            if (bottom != null)
            {
                bottom.gameObject.SetActive(true);
                SetPos(bottom.rectTransform, x, capacityY);
            }
            if (value != null)
            {
                value.gameObject.SetActive(true);
                value.text = "+" + row.gap.ToString(CultureInfo.InvariantCulture);
                SetPos(value.rectTransform, x, stackTop + valueOffset);
            }
        }

        static bool TryReadLoadScale(Transform root, out float yZero, out float pixelsPerTon)
        {
            yZero = 0f;
            pixelsPerTon = 0f;

            List<Image> grids = Images(root, "Grid");
            float yForZero = float.NaN, yForMax = float.NaN, maxValue = 0f;

            foreach (Text label in Texts(root, "YLabel"))
            {
                int value;
                if (!int.TryParse(label.text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                    continue;

                float labelY = label.rectTransform.anchoredPosition.y;
                float gridY = float.NaN;
                float best = 12f;
                for (int i = 0; i < grids.Count; i++)
                {
                    float delta = Mathf.Abs(grids[i].rectTransform.anchoredPosition.y - labelY);
                    if (delta >= best) continue;
                    best = delta;
                    gridY = grids[i].rectTransform.anchoredPosition.y;
                }
                if (float.IsNaN(gridY)) continue;

                if (value == 0) yForZero = gridY;
                if (value > maxValue)
                {
                    maxValue = value;
                    yForMax = gridY;
                }
            }

            if (float.IsNaN(yForZero) || float.IsNaN(yForMax) || maxValue <= 0f) return false;

            yZero = yForZero;
            pixelsPerTon = (yForMax - yForZero) / maxValue;
            return pixelsPerTon > 0.0001f;
        }

        static void SetSegment(RectTransform rect, float height, float topY)
        {
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, Mathf.Max(0f, height));
            SetY(rect, topY);
        }

        static void SetY(RectTransform rect, float y)
        {
            Vector2 position = rect.anchoredPosition;
            rect.anchoredPosition = new Vector2(position.x, y);
        }

        static void SetPos(RectTransform rect, float x, float y)
        {
            rect.anchoredPosition = new Vector2(x, y);
        }

        static void SetActive(Component component, bool active)
        {
            if (component != null) component.gameObject.SetActive(active);
        }

        static Image CloneImage(Image template, Transform parent)
        {
            if (template == null) return null;
            GameObject clone = UnityEngine.Object.Instantiate(template.gameObject, parent, false);
            clone.name = template.gameObject.name;
            clone.SetActive(true);
            return clone.GetComponent<Image>();
        }

        static Text CloneText(Text template, Transform parent)
        {
            if (template == null) return null;
            GameObject clone = UnityEngine.Object.Instantiate(template.gameObject, parent, false);
            clone.name = template.gameObject.name;
            clone.SetActive(true);
            return clone.GetComponent<Text>();
        }

        static Transform FindDeep(Transform parent, string name)
        {
            if (parent == null) return null;
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindDeep(parent.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        static List<Image> Images(Transform root, string name)
        {
            var list = new List<Image>();
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
                if (image.name == name) list.Add(image);
            return list;
        }

        static List<Text> Texts(Transform root, string name)
        {
            var list = new List<Text>();
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
                if (text.name == name) list.Add(text);
            return list;
        }

        static Image FirstImage(Transform root, string name)
        {
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
                if (image.name == name) return image;
            return null;
        }

        static Text FirstText(Transform root, string name)
        {
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
                if (text.name == name) return text;
            return null;
        }

        static Image ImageAtX(List<Image> list, float x)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) continue;
                if (Mathf.Abs(list[i].rectTransform.anchoredPosition.x - x) < 0.75f) return list[i];
            }
            return null;
        }

        static Text TextAtX(List<Text> list, float x)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) continue;
                if (Mathf.Abs(list[i].rectTransform.anchoredPosition.x - x) < 0.75f) return list[i];
            }
            return null;
        }

        static int ByX(Image a, Image b)
        {
            return a.rectTransform.anchoredPosition.x.CompareTo(b.rectTransform.anchoredPosition.x);
        }

        static int ByXThenY(Image a, Image b)
        {
            int ax = Mathf.RoundToInt(a.rectTransform.anchoredPosition.x * 10f);
            int bx = Mathf.RoundToInt(b.rectTransform.anchoredPosition.x * 10f);
            return ax != bx ? ax.CompareTo(bx)
                            : a.rectTransform.anchoredPosition.y.CompareTo(b.rectTransform.anchoredPosition.y);
        }

        static int ByX(Text a, Text b)
        {
            return a.rectTransform.anchoredPosition.x.CompareTo(b.rectTransform.anchoredPosition.x);
        }

        static int ByXThenY(Text a, Text b)
        {
            int ax = Mathf.RoundToInt(a.rectTransform.anchoredPosition.x * 10f);
            int bx = Mathf.RoundToInt(b.rectTransform.anchoredPosition.x * 10f);
            return ax != bx ? ax.CompareTo(bx)
                            : a.rectTransform.anchoredPosition.y.CompareTo(b.rectTransform.anchoredPosition.y);
        }

        static void BarValue(RectTransform root, Font font, float x, float y, float width,
                             int value, Color color)
        {
            Txt(root, "BarValue", value.ToString(), 8, color, TextAnchor.MiddleCenter,
                x, y - 6f, width, 12f, font, FontStyle.Bold);
        }

        // ------------------------------------------------------------------ Image4：各工序配方执行进度

        public static RectTransform BuildRecipeChart(RectTransform parent, List<RecipeRowData> rows, Font font)
        {
            RectTransform root = CreateRoot(parent, "__Table_各工序配方执行进度", 10f);
            float width = root.rect.width;
            float height = root.rect.height;
            ChartTooltip tooltip = CreateTooltip(root, font);

            float legendX = 0f;
            legendX = Legend(root, font, legendX, 6f, new Color(0.55f, 0.65f, 0.78f, 0.55f), "计划批次");
            Legend(root, font, legendX, 6f, Blue, "已完成批次");

            int totalPlanned = 0, totalCompleted = 0;
            foreach (RecipeRowData row in rows)
            {
                totalPlanned += row.planned;
                totalCompleted += row.completed;
            }
            float overall = totalPlanned > 0 ? totalCompleted * 100f / totalPlanned : 0f;
            HeaderKpi(root, font, overall.ToString("0.0") + "%", "配方执行率", 4f, 24);

            float top = 42f;
            float rowHeight = (height - top - 6f) / Mathf.Max(1, rows.Count);
            const float labelWidth = 128f;
            float trackX = labelWidth;
            float trackWidth = width - labelWidth - 54f;
            const float trackHeight = 12f;

            for (int i = 0; i < rows.Count; i++)
            {
                RecipeRowData row = rows[i];
                float y = top + i * rowHeight;

                Txt(root, "Route", row.process, 13, TextColor, TextAnchor.MiddleLeft,
                    0f, y + 2f, labelWidth - 8f, 18f, font);
                Txt(root, "Plan", "计划 " + row.planned + " 批 · 完成 " + row.completed + " 批",
                    9, Muted, TextAnchor.MiddleLeft,
                    0f, y + 20f, labelWidth - 4f, 13f, font);

                float barY = y + 12f;
                Image track = Img(root, "Track", Track, trackX, barY, trackWidth, trackHeight, true);
                float fillWidth = Mathf.Max(2f, trackWidth * row.rate / 100f);
                Image fill = Img(root, "Fill", Color.white, trackX, barY, fillWidth, trackHeight);
                if (FillGrad != null) fill.sprite = FillGrad;   // 横向渐变：左深青→右亮青

                float percentX = trackX + fillWidth + 7f;
                if (percentX + 46f > width) percentX = width - 46f;
                Txt(root, "Percent", row.RateText, 11, BlueLight, TextAnchor.MiddleLeft,
                    percentX, barY - 3f, 44f, 16f, font);

                AttachTooltip(track, tooltip,
                    row.process + "\n计划批次 " + row.planned + " 批\n完成批次 " + row.completed +
                    " 批\n执行进度 " + row.RateText + "\n状态 " + row.status);
            }

            return root;
        }

        // ------------------------------------------------------------------ Image4：原地刷新

        /// <summary>
        /// 场景里已经有生成好的「各工序配方执行进度」图时，只更新数据、不销毁重建，
        /// 这样运行前在场景里调好的柱子样式、配色、字号都会被保留。
        /// 行数对不上或结构缺失时返回 false，由调用方回退到重建。
        /// </summary>
        public static bool TryUpdateRecipeChart(RectTransform parent, List<RecipeRowData> rows)
        {
            if (parent == null || rows == null || rows.Count == 0) return false;

            // 不再依赖根节点名字：直接在整棵子树里找进度轨道，兼容用户改过名字的情况
            var tracks = new List<RectTransform>();
            foreach (Image image in parent.GetComponentsInChildren<Image>(true))
                if (image.name == "Track") tracks.Add(image.rectTransform);

            if (tracks.Count != rows.Count) return false;

            Transform root = tracks[0].parent;

            ChartTooltip tooltip = root.GetComponentInChildren<ChartTooltip>(true);

            tracks.Sort((a, b) => b.anchoredPosition.y.CompareTo(a.anchoredPosition.y));

            float rootWidth = ((RectTransform)root).rect.width;
            int totalPlanned = 0, totalCompleted = 0;

            for (int i = 0; i < rows.Count; i++)
            {
                RectTransform track = tracks[i];
                RecipeRowData row = rows[i];
                float y = track.anchoredPosition.y;
                float trackX = track.anchoredPosition.x;
                float trackWidth = track.rect.width;

                totalPlanned += row.planned;
                totalCompleted += row.completed;

                Text route = NearestText(root, "Route", y, 20f);
                if (route != null) route.text = row.process;

                Text plan = NearestText(root, "Plan", y, 20f);
                if (plan != null)
                    plan.text = "计划 " + row.planned + " 批 · 完成 " + row.completed + " 批";

                float fillWidth = Mathf.Max(2f, trackWidth * row.rate / 100f);
                Image fill = NearestImage(root, "Fill", y, 2f);
                if (fill != null)
                {
                    Vector2 size = fill.rectTransform.sizeDelta;
                    fill.rectTransform.sizeDelta = new Vector2(fillWidth, size.y);
                }

                float percentX = trackX + fillWidth + 7f;
                if (percentX + 46f > rootWidth) percentX = rootWidth - 46f;
                Text percent = NearestText(root, "Percent", y, 20f);
                if (percent != null)
                {
                    percent.text = row.RateText;
                    percent.rectTransform.anchoredPosition =
                        new Vector2(percentX, percent.rectTransform.anchoredPosition.y);
                }

                // 已由 ChartHoverBootstrap 挂上统一大号提示框时不再重复绑定，避免同时弹出两个提示
                Image trackImage = track.GetComponent<Image>();
                if (trackImage != null && trackImage.GetComponent<ChartHoverTooltipItem>() == null)
                    EnsureSegmentTooltip(trackImage, tooltip,
                        row.process + "\n计划批次 " + row.planned + " 批\n完成批次 " + row.completed +
                        " 批\n执行进度 " + row.RateText + "\n状态 " + row.status);
            }

            float overall = totalPlanned > 0 ? totalCompleted * 100f / totalPlanned : 0f;
            foreach (Text t in root.GetComponentsInChildren<Text>(true))
                if (t.name == "KpiValue") { t.text = overall.ToString("0.0") + "%"; break; }

            RestyleTooltips(root);
            return true;
        }

        /// <summary>把场景里已有的提示框统一成当前尺寸和字号（原地刷新时用，避免沿用旧版小字号）。</summary>
        public static void RestyleTooltips(Transform root)
        {
            if (root == null) return;

            foreach (ChartTooltip tip in root.GetComponentsInChildren<ChartTooltip>(true))
            {
                if (tip.panel != null)
                {
                    tip.panel.sizeDelta = new Vector2(375f, 100f);

                    var background = tip.panel.GetComponent<Image>();
                    if (background != null) background.raycastTarget = false;
                }

                if (tip.label != null)
                {
                    tip.label.fontSize = 18;
                    tip.label.rectTransform.sizeDelta = new Vector2(361f, 90f);
                    tip.label.rectTransform.anchoredPosition = new Vector2(7f, -5f);
                }
            }
        }

        // ---------------------------------------------------------------- 场景静态图表的悬停提示

        /// <summary>确保图表下有可用的提示框：能复用就用场景里的，坏了就新建一个。</summary>
        public static ChartTooltip EnsureTooltip(RectTransform parent, Font font)
        {
            if (parent == null) return null;

            foreach (ChartTooltip tip in parent.GetComponentsInChildren<ChartTooltip>(true))
            {
                if (tip.panel == null || tip.label == null || tip.panel == parent) continue;

                // 场景里保存的 bounds/canvas 会失效，这里重新绑一次，顺带修好坏掉的提示框
                tip.Init(parent, parent.GetComponentInParent<Canvas>());
                return tip;
            }

            return CreateTooltip(parent, font);
        }

        /// <summary>给场景里手写的 AGV 调度图挂上悬停提示（车辆点、工序节点）。</summary>
        public static void BindAgvTooltips(RectTransform parent, AgvKpiData kpi, Font font)
        {
            if (parent == null) return;
            if (font == null) font = DashboardTablesController.LoadBuiltinFont();
            if (font == null) return;

            ChartTooltip tooltip = EnsureTooltip(parent, font);
            if (tooltip == null) return;

            string kpiLine = kpi != null
                ? "在线 " + kpi.running + "/" + kpi.total + " 台 · 平均负载 " + Pct(kpi.avgLoad)
                : "AGV 运行中";

            foreach (Image image in parent.GetComponentsInChildren<Image>(true))
            {
                if (image.name == "AgvDot")
                {
                    Text label = NearestSiblingText(image.transform, "AgvLabel");
                    EnsureHover(image, tooltip, (label != null ? label.text : "AGV") + "\n" + kpiLine);
                }
                else if (image.name == "NodeBorder")
                {
                    Text label = NearestSiblingText(image.transform, "NodeText");
                    EnsureHover(image, tooltip,
                        (label != null ? label.text : "节点") + "\n" +
                        (kpi != null ? "执行中任务 " + kpi.tasksExecuting + " 项" : "AGV 调度节点"));
                }
            }

            RestyleTooltips(parent);
        }

        /// <summary>给场景里手写的物料库存环形图挂上悬停提示。</summary>
        public static void BindInventoryTooltips(RectTransform parent, InventoryKpiData kpi, Font font)
        {
            if (parent == null) return;
            if (font == null) font = DashboardTablesController.LoadBuiltinFont();
            if (font == null) return;

            ChartTooltip tooltip = EnsureTooltip(parent, font);
            if (tooltip == null) return;

            List<Text> values = Texts(parent, "RingValue");
            List<Text> labels = Texts(parent, "RingLabel");
            values.Sort(ByYDesc);
            labels.Sort(ByYDesc);

            for (int i = 0; i < values.Count && i < labels.Count; i++)
            {
                string content = labels[i].text + "\n库存 " + values[i].text;

                string arcName = "RingArc" + (i + 1);
                foreach (Image arc in parent.GetComponentsInChildren<Image>(true))
                {
                    if (arc.name == arcName || arc.name.StartsWith(arcName + "("))
                        EnsureHover(arc, tooltip, content);
                }
            }

            RestyleTooltips(parent);
        }

        static int ByYDesc(Text a, Text b)
        {
            return b.rectTransform.anchoredPosition.y.CompareTo(a.rectTransform.anchoredPosition.y);
        }

        static Text NearestSiblingText(Transform node, string name)
        {
            Transform scope = node.parent;
            if (scope == null) return null;

            float y = ((RectTransform)node).anchoredPosition.y;
            Text best = null;
            float bestDelta = 60f;

            foreach (Text t in scope.GetComponentsInChildren<Text>(true))
            {
                if (t.name != name) continue;
                float delta = Mathf.Abs(t.rectTransform.anchoredPosition.y - y);
                if (delta < bestDelta) { bestDelta = delta; best = t; }
            }

            return best;
        }

        static void EnsureHover(Image target, ChartTooltip tooltip, string content)
        {
            if (target == null || tooltip == null) return;

            target.raycastTarget = true;

            var trigger = target.GetComponent<ChartTooltipTrigger>();
            if (trigger == null) trigger = target.gameObject.AddComponent<ChartTooltipTrigger>();

            trigger.tooltip = tooltip;
            trigger.content = content;
        }

        static Text NearestText(Transform root, string name, float y, float tolerance)
        {
            Text best = null;
            float bestDelta = tolerance;
            foreach (Text t in root.GetComponentsInChildren<Text>(true))
            {
                if (t.name != name) continue;
                float delta = Mathf.Abs(t.rectTransform.anchoredPosition.y - y);
                if (delta < bestDelta) { bestDelta = delta; best = t; }
            }
            return best;
        }

        static Image NearestImage(Transform root, string name, float y, float tolerance)
        {
            Image best = null;
            float bestDelta = tolerance;
            foreach (Image img in root.GetComponentsInChildren<Image>(true))
            {
                if (img.name != name) continue;
                float delta = Mathf.Abs(img.rectTransform.anchoredPosition.y - y);
                if (delta < bestDelta) { bestDelta = delta; best = img; }
            }
            return best;
        }

        // ------------------------------------------------------------------ Image5：物料库存趋势

        public static RectTransform BuildInventoryChart(RectTransform parent, List<InventoryRowData> rows, Font font,
                                                        InventoryKpiData kpi = null)
        {
            RectTransform root = CreateRoot(parent, "__Table_物料库存趋势", 8f);
            float width = root.rect.width;
            float height = root.rect.height;

            float legendX = 0f;
            legendX = Legend(root, font, legendX, 2f, Blue, "原材料");
            legendX = Legend(root, font, legendX, 2f, Orange, "线边库存");
            Legend(root, font, legendX, 2f, Green, "成品");

            // 当前库存优先取 today.kpi，接口不可用时回退到最后一天的明细
            int total, raw, lineSide, finished;
            if (kpi != null && kpi.total > 0)
            {
                total = kpi.total;
                raw = kpi.raw;
                lineSide = kpi.lineSide;
                finished = kpi.finished;
            }
            else if (rows != null && rows.Count > 0)
            {
                InventoryRowData last = rows[rows.Count - 1];
                total = last.Total;
                raw = last.raw;
                lineSide = last.lineSide;
                finished = last.finished;
            }
            else
            {
                total = raw = lineSide = finished = 0;
            }

            HeaderKpi(root, font, total.ToString("N0"), "当前总库存", 4f, 22);

            // 只保留三个圆环 KPI，不画折线 / 网格 / 坐标轴
            if (total > 0)
            {
                float ringSize = Mathf.Min(124f, height - 56f);
                if (ringSize < 60f) ringSize = 60f;

                float ringGap = 26f;
                float allWidth = ringSize * 3f + ringGap * 2f;
                float originX = (width - allWidth) * 0.5f;
                float originY = Mathf.Max(50f, (height - ringSize) * 0.5f + 14f);

                const float rawNorm = 1600f, lineNorm = 1000f, finishedNorm = 800f;
                DrawRing(root, font, originX, originY, ringSize, raw / rawNorm, Blue, raw.ToString("N0"), "原材料");
                DrawRing(root, font, originX + ringSize + ringGap, originY, ringSize, lineSide / lineNorm, Orange, lineSide.ToString("N0"), "线边库存");
                DrawRing(root, font, originX + (ringSize + ringGap) * 2f, originY, ringSize, finished / finishedNorm, Green, finished.ToString("N0"), "成品");
            }

            return root;
        }

        /// <summary>
        /// 圆环 KPI：ring.png 用 Filled/Radial360 填充进度，中间放数值 + 标签。
        /// </summary>
        static void DrawRing(RectTransform root, Font font, float x, float y, float size,
                             float percent, Color color, string value, string label)
        {
            Sprite ring = RingSprite;

            Image track = Img(root, "RingTrack", new Color(0.30f, 0.55f, 0.75f, 0.22f), x, y, size, size);
            Image arc = Img(root, "RingArc", color, x, y, size, size);

            if (ring != null)
            {
                track.sprite = ring;
                track.type = Image.Type.Filled;
                track.fillMethod = Image.FillMethod.Radial360;
                track.fillOrigin = 2;
                track.fillAmount = 1f;

                arc.sprite = ring;
                arc.type = Image.Type.Filled;
                arc.fillMethod = Image.FillMethod.Radial360;
                arc.fillOrigin = 2;
                arc.fillAmount = Mathf.Clamp01(percent);
            }

            int valueFont = Mathf.Max(12, Mathf.RoundToInt(size * 0.19f));
            int labelFont = Mathf.Max(9, Mathf.RoundToInt(size * 0.10f));

            Txt(root, "RingValue", value, valueFont, TextColor, TextAnchor.MiddleCenter,
                x, y + size * 0.33f, size, size * 0.26f, font, FontStyle.Bold);
            Txt(root, "RingLabel", label, labelFont, Muted, TextAnchor.MiddleCenter,
                x, y + size * 0.58f, size, size * 0.20f, font);
        }

        static void DrawSeries(RectTransform root, List<InventoryRowData> rows,
                               System.Func<InventoryRowData, int> selector, Color color,
                               float left, float top, float plotWidth, float plotHeight,
                               float maxValue)
        {
            var points = new List<Vector2>();
            for (int i = 0; i < rows.Count; i++)
            {
                float x = rows.Count > 1 ? (float)i / (rows.Count - 1) : 0f;
                float y = Mathf.Clamp01(selector(rows[i]) / maxValue);
                points.Add(new Vector2(x, y));
            }

            RectTransform rect = Panel(root, "Line", left, top, plotWidth, plotHeight);
            var graphic = rect.gameObject.AddComponent<UILineGraphic>();
            graphic.color = color;
            graphic.raycastTarget = false;
            graphic.SetData(points, 2f, 4f, color);
        }

        static void DrawEndLabel(RectTransform root, Font font, int value, Color color,
                                 float width, float left, float top, float plotHeight,
                                 float maxValue, float right)
        {
            float y = top + plotHeight - Mathf.Clamp01(value / maxValue) * plotHeight;
            Txt(root, "EndLabel", value.ToString(), 9, color, TextAnchor.MiddleLeft,
                left + (width - left - right) + 4f, y - 7f, right - 4f, 14f, font);
        }

        // ------------------------------------------------------------------ 公共构建工具

        static RectTransform CreateRoot(RectTransform parent, string name, float padding)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;

            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
            return rect;
        }

        static RectTransform Panel(Transform parent, string name, float x, float y, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;

            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        static Image Img(Transform parent, string name, Color color,
                         float x, float y, float width, float height, bool raycast = false)
        {
            RectTransform rect = Panel(parent, name, x, y, width, height);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        /// <summary>运行时代码生成图表时的整体字号放大系数（与场景里手工版本对齐）。</summary>
        public const float FontScale = 1.35f;

        static Text Txt(Transform parent, string name, string content, int size, Color color,
                        TextAnchor align, float x, float y, float width, float height,
                        Font font, FontStyle style = FontStyle.Normal)
        {
            RectTransform rect = Panel(parent, name, x, y, width, height);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = Mathf.RoundToInt(size * FontScale);
            text.color = color;
            text.raycastTarget = false;
            text.alignment = align;
            text.fontStyle = style;
            text.text = content;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.resizeTextForBestFit = false;
            return text;
        }

        static ChartTooltip CreateTooltip(RectTransform root, Font font)
        {
            RectTransform panel = Panel(root, "Tooltip", 0f, 0f, 226f, 100f);

            var background = panel.gameObject.AddComponent<Image>();
            background.color = new Color(0.050f, 0.140f, 0.240f, 0.96f);
            background.raycastTarget = false;

            Text label = Txt(panel, "Text", "", 12, TextColor, TextAnchor.UpperLeft,
                             7f, 5f, 212f, 90f, font);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;

            var tooltip = panel.gameObject.AddComponent<ChartTooltip>();
            tooltip.panel = panel;
            tooltip.label = label;
            tooltip.Init(root, root.GetComponentInParent<Canvas>());
            return tooltip;
        }

        static void AttachTooltip(Image target, ChartTooltip tooltip, string content)
        {
            if (target == null || tooltip == null) return;

            var trigger = target.gameObject.AddComponent<ChartTooltipTrigger>();
            trigger.tooltip = tooltip;
            trigger.content = content;
        }

        static float Legend(RectTransform root, Font font, float x, float y, Color color, string text)
        {
            Img(root, "LegendDot", color, x, y + 4f, 8f, 8f);
            Txt(root, "LegendText", text, 11, LegendMuted, TextAnchor.MiddleLeft, x + 13f, y, 92f, 16f, font);

            return x + 13f + text.Length * 11f + 18f;
        }

        static float LineLegend(RectTransform root, Font font, float x, float y, Color color, string text)
        {
            Img(root, "LegendLine", color, x, y + 6f, 14f, 2f);
            Txt(root, "LegendText", text, 10, LegendMuted, TextAnchor.MiddleLeft, x + 19f, y, 130f, 16f, font);

            return x + 19f + text.Length * 10f + 14f;
        }

        static void HeaderKpi(RectTransform root, Font font, string value, string label,
                              float rightPadding, int valueSize)
        {
            float width = 120f;
            float x = root.rect.width - rightPadding - width;

            Txt(root, "KpiValue", value, valueSize, TextColor, TextAnchor.MiddleRight,
                x, 0f, width, 30f, font, FontStyle.Bold);
            Txt(root, "KpiLabel", label, 10, Muted, TextAnchor.MiddleRight,
                x, 30f, width, 14f, font);
        }
    }
}
