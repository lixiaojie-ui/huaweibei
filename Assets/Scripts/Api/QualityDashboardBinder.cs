using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 质量检测页(Canvas main4)数据绑定：
    /// 定时拉取 GET /api/quality/dashboard，把真实数据写进总览环、KPI、矩阵、趋势、雷达、记录表。
    /// 数据签名变化时才重绘，保证「数据变了图才变」。
    /// </summary>
    public class QualityDashboardBinder : MonoBehaviour
    {
        const float RefreshSeconds = 10f;
        const int TrendBars = 14;
        const int TableRows = 28;
        const int TableCols = 7;

        static readonly Color Teal = new Color(0.318f, 0.847f, 0.965f, 1f);
        static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
        static readonly Color Warn = new Color(0.925f, 0.702f, 0.290f, 1f);
        static readonly Color Red = new Color(0.945f, 0.427f, 0.427f, 1f);

        Transform canvas;
        string lastSignature;
        float barCeiling;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            Transform c = DashboardBindUtil.FindCanvas("Canvas main4");
            if (c == null) return;
            if (c.GetComponentInChildren<QualityDashboardBinder>(true) != null) return;
            c.gameObject.AddComponent<QualityDashboardBinder>();
        }

        void Start()
        {
            if (!Application.isPlaying) return;

            canvas = DashboardBindUtil.FindCanvas("Canvas main4");
            if (canvas == null)
            {
                Debug.LogWarning("[QualityDashboard] 找不到 Canvas main4。");
                return;
            }

            // 关掉原本的随机走数，趋势图改由真实数据驱动
            QDRollingTrend[] rolls = canvas.GetComponentsInChildren<QDRollingTrend>(true);
            for (int i = 0; i < rolls.Length; i++)
            {
                if (rolls[i] != null) rolls[i].enabled = false;
            }

            CacheBarCeiling();
            StartCoroutine(Loop());
        }

        IEnumerator Loop()
        {
            while (true)
            {
                bool hasData = LoadAndApply();
                // 数据还没到时 1 秒后重试，拿到后按 RefreshSeconds 刷新
                yield return new WaitForSecondsRealtime(hasData ? RefreshSeconds : 1f);
            }
        }

        bool LoadAndApply()
        {
            try
            {
                QualityDashboardRoot root = QualityDashboardApi.Load();
                if (root == null || root.overview == null) return false;

                string sig = Signature(root);
                if (sig == lastSignature) return true;

                Apply(root);
                lastSignature = sig;
                Debug.Log("[QualityDashboard] 已绑定质量数据：" + root.overview.stat_date);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[QualityDashboard] 拉取失败：" + e.Message);
                return false;
            }
        }

        static string Signature(QualityDashboardRoot root)
        {
            QualityOverview ov = root.overview;
            string tail = "";
            if (root.trend != null && root.trend.Length > 0)
            {
                QualityTrendPoint p = root.trend[root.trend.Length - 1];
                tail = p.stat_date + "/" + p.batches + "/" + p.first_pass_rate;
            }
            string rec = "";
            if (root.records != null && root.records.Length > 0) rec = root.records[0].record_time;
            return ov.stat_date + "|" + ov.batches + "|" + ov.passed_batches + "|" + ov.failed_batches +
                   "|" + ov.pass_rate + "|" + ov.quality_index + "|" + tail + "|" + rec;
        }

        // ================================================================ 写入

        void Apply(QualityDashboardRoot root)
        {
            if (canvas == null) return;

            ApplyOverview(root.overview);
            ApplyKeyMetrics(root.overview);
            ApplyMatrix(root);
            ApplyTrend(root.trend);
            ApplyRadar(root);
            ApplyRecords(root);
        }

        void ApplyOverview(QualityOverview ov)
        {
            // 顶部 4 张 KPI：检测批次 / 合格批次 / 不良批次 / 复检放行
            DashboardBindUtil.SetText(canvas, "qdKpiValue0", DashboardBindUtil.Int0(ov.batches));
            DashboardBindUtil.SetText(canvas, "qdKpiValue1", DashboardBindUtil.Int0(ov.passed_batches));
            DashboardBindUtil.SetText(canvas, "qdKpiValue2", DashboardBindUtil.Int0(ov.failed_batches));
            DashboardBindUtil.SetText(canvas, "qdKpiValue3", DashboardBindUtil.Int0(ov.failed_batches));

            DashboardBindUtil.SetText(canvas, "qdKpiDelta0", "今日累计");
            DashboardBindUtil.SetText(canvas, "qdKpiDelta1", "通过率 " + DashboardBindUtil.Pct1(ov.pass_rate));
            DashboardBindUtil.SetText(canvas, "qdKpiDelta2",
                "占比 " + DashboardBindUtil.Pct1(ov.batches > 0f ? ov.failed_batches / ov.batches * 100f : 0f));
            DashboardBindUtil.SetText(canvas, "qdKpiDelta3", "复检后放行");

            // 总览环形：一次合格率
            DashboardBindUtil.SetText(canvas, "qdRingValueTx", DashboardBindUtil.Pct1(ov.pass_rate));
            DashboardBindUtil.SetText(canvas, "qdRingSub", "目标 ≥98.0%");

            Transform ring = DashboardBindUtil.FindChildRecursive(canvas, "qdRingValue");
            if (ring != null)
            {
                UIRingGraphic g = ring.GetComponent<UIRingGraphic>();
                if (g != null)
                    g.SetData(new[] { ov.pass_rate, Mathf.Max(0f, 100f - ov.pass_rate) },
                              new[] { Teal, Clear }, 0.13f, 90f, 360f, 0f);
            }

            DashboardBindUtil.SetText(canvas, "qdYieldSum",
                "近24小时检测 " + DashboardBindUtil.Int0(ov.items_checked) + " 项 · 异常 " +
                DashboardBindUtil.Int0(ov.abnormal_items) + " 项 · 客户端投诉 " +
                DashboardBindUtil.Int0(ov.complaints) + " 项");

            DashboardBindUtil.SetText(canvas, "qdPillTx", string.IsNullOrEmpty(ov.grade) ? "—" : ov.grade);
        }

        void ApplyKeyMetrics(QualityOverview ov)
        {
            float[] values = { ov.moisture_pct, ov.uniformity_cv, ov.packaging_damage_rate };
            float[] limits = { 12.5f, 5.0f, 0.8f };

            for (int i = 0; i < values.Length; i++)
            {
                float v = values[i];
                float limit = limits[i];
                bool ok = v <= limit;

                DashboardBindUtil.SetText(canvas, "qdKeyValue" + i, DashboardBindUtil.Fix1(v));
                DashboardBindUtil.SetText(canvas, "qdKeyMargin" + i,
                    "余量 " + DashboardBindUtil.Fix1(Mathf.Max(0f, limit - v)) + "%");
                DashboardBindUtil.SetText(canvas, "qdKeyFlag" + i, ok ? "达标" : "关注");

                Transform dot = DashboardBindUtil.FindChildRecursive(canvas, "qdKeyDot" + i);
                if (dot != null)
                {
                    Image img = dot.GetComponent<Image>();
                    if (img != null) img.color = ok ? Teal : Warn;
                }

                Transform fill = DashboardBindUtil.FindChildRecursive(canvas, "qdKeyFill" + i);
                if (fill != null)
                {
                    float ratio = limit > 0f ? Mathf.Clamp01(v / limit) : 0f;
                    Vector3 s = fill.localScale;
                    fill.localScale = new Vector3(Mathf.Max(0.01f, ratio), s.y, s.z);
                }
            }
        }

        void ApplyMatrix(QualityDashboardRoot root)
        {
            QualityMatrixRow[] rows = root.matrix;
            if (rows != null)
            {
                for (int r = 0; r < rows.Length; r++)
                {
                    DashboardBindUtil.SetText(canvas, "qdMxRow" + r, rows[r].section_name);
                    QualityMatrixCell[] items = rows[r].items;
                    if (items == null) continue;

                    for (int c = 0; c < items.Length; c++)
                    {
                        DashboardBindUtil.SetText(canvas, "qdMxTxt" + r + "_" + c,
                            DashboardBindUtil.Pct1(items[c].pass_rate));
                    }
                }

                QualityMatrixCell[] heads = rows.Length > 0 ? rows[0].items : null;
                if (heads != null)
                {
                    for (int c = 0; c < heads.Length; c++)
                        DashboardBindUtil.SetText(canvas, "qdMxHead" + c, heads[c].item);
                }
            }

            QualityMatrixSummary sum = root.matrix_summary;
            if (sum != null)
            {
                DashboardBindUtil.SetText(canvas, "qdMxFoot",
                    "均值 " + DashboardBindUtil.Pct1(sum.average) + " · 低于97% " +
                    DashboardBindUtil.Int0(sum.below_97_cells) + " 个 · 较上周 " +
                    DashboardBindUtil.Signed1(sum.week_delta) + "%");
            }
        }

        void ApplyTrend(QualityTrendPoint[] trend)
        {
            if (trend == null || trend.Length == 0) return;

            int start = Mathf.Max(0, trend.Length - TrendBars);
            int count = trend.Length - start;

            float maxBatches = 1f;
            for (int i = 0; i < count; i++)
                maxBatches = Mathf.Max(maxBatches, trend[start + i].batches);

            for (int i = 0; i < TrendBars; i++)
            {
                Transform bar = DashboardBindUtil.FindChildRecursive(canvas, "qdRtBar" + i);
                bool has = i < count;

                if (bar != null)
                {
                    RectTransform rt = bar as RectTransform;
                    if (rt != null)
                    {
                        float h = has ? barCeiling * trend[start + i].batches / maxBatches : 2f;
                        rt.sizeDelta = new Vector2(rt.sizeDelta.x, Mathf.Max(2f, h));
                    }

                    UIRoundRect rr = bar.GetComponent<UIRoundRect>();
                    if (rr != null) rr.Refresh();
                }

                DashboardBindUtil.SetText(canvas, "qdRtVal" + i,
                    has ? DashboardBindUtil.Int0(trend[start + i].batches) : "");
            }

            // 合格率折线：按 96%~100% 映射到 0~1
            Transform lineT = DashboardBindUtil.FindChildRecursive(canvas, "qdRtLine");
            if (lineT != null)
            {
                UILineGraphic line = lineT.GetComponent<UILineGraphic>();
                if (line != null)
                {
                    var pts = new List<Vector2>(count);
                    for (int i = 0; i < count; i++)
                    {
                        float rate = trend[start + i].first_pass_rate;
                        float y = Mathf.Clamp01((rate - 96f) / 4f);
                        float x = count > 1 ? (float)i / (count - 1) : 0.5f;
                        pts.Add(new Vector2(x, y));
                    }
                    line.SetData(pts, 2f, 4f, Teal);
                }
            }

            QualityTrendPoint last = trend[trend.Length - 1];
            DashboardBindUtil.SetText(canvas, "qdRtNow", DashboardBindUtil.Int0(last.batches));
            DashboardBindUtil.SetText(canvas, "qdRtNowLabel",
                "当前批次 · " + DashboardBindUtil.Pct1(last.first_pass_rate) + " 合格");
            DashboardBindUtil.SetText(canvas, "qdRtFoot",
                "近 " + count + " 日批次与一次合格率 · 数据源 质量检测库");
        }

        void ApplyRadar(QualityDashboardRoot root)
        {
            QualityRadarItem[] radar = root.radar;
            if (radar == null || radar.Length == 0) return;

            var poly = new List<Vector2>(radar.Length);
            for (int i = 0; i < radar.Length; i++)
            {
                QualityRadarItem it = radar[i];
                float score = Mathf.Clamp(it.score, 0f, 100f);

                DashboardBindUtil.SetText(canvas, "qdRadarName" + i, it.item);
                DashboardBindUtil.SetText(canvas, "qdRadarLabel" + i, it.item);
                DashboardBindUtil.SetText(canvas, "qdRadarActual" + i,
                    DashboardBindUtil.Fix1(it.measured) + (it.unit ?? ""));
                DashboardBindUtil.SetText(canvas, "qdRadarScore" + i, DashboardBindUtil.Plain0(score));

                Transform dot = DashboardBindUtil.FindChildRecursive(canvas, "qdRadarDot" + i);
                if (dot != null)
                {
                    Image img = dot.GetComponent<Image>();
                    if (img != null) img.color = score >= 95f ? Teal : (score >= 90f ? Warn : Red);
                }

                float a = Mathf.Deg2Rad * (90f - i * 60f);
                float k = score / 100f * 0.46f;
                poly.Add(new Vector2(0.5f + Mathf.Cos(a) * k, 0.5f + Mathf.Sin(a) * k));
            }

            Transform fillT = DashboardBindUtil.FindChildRecursive(canvas, "qdRadarFill");
            if (fillT != null)
            {
                UIRadarFillGraphic fill = fillT.GetComponent<UIRadarFillGraphic>();
                if (fill != null)
                    fill.SetData(poly, new Vector2(0.5f, 0.5f),
                                 new Color(0.318f, 0.847f, 0.965f, 0.40f),
                                 new Color(0.212f, 0.898f, 0.729f, 0.12f));
            }

            Transform edgeT = DashboardBindUtil.FindChildRecursive(canvas, "qdRadarEdge");
            if (edgeT != null)
            {
                UILineGraphic edge = edgeT.GetComponent<UILineGraphic>();
                if (edge != null)
                {
                    var loop = new List<Vector2>(poly);
                    loop.Add(poly[0]);
                    edge.SetData(loop, 2f, 4f, Teal);
                }
            }

            DashboardBindUtil.SetText(canvas, "qdRadarFoot",
                "综合质量指数 " + DashboardBindUtil.Fix1(root.overview.quality_index));
        }

        void ApplyRecords(QualityDashboardRoot root)
        {
            QualityRecord[] recs = root.records;
            int n = recs != null ? Mathf.Min(recs.Length, TableRows) : 0;

            for (int r = 0; r < TableRows; r++)
            {
                bool has = r < n;
                QualityRecord rec = has ? recs[r] : null;

                DashboardBindUtil.SetText(canvas, "qdTd" + r + "_0", has ? rec.record_time : "");
                DashboardBindUtil.SetText(canvas, "qdTd" + r + "_1", has ? rec.batch_no : "");
                DashboardBindUtil.SetText(canvas, "qdTd" + r + "_2", has ? rec.section_name : "");
                DashboardBindUtil.SetText(canvas, "qdTd" + r + "_3", has ? rec.device_name : "");
                DashboardBindUtil.SetText(canvas, "qdTd" + r + "_4", has ? rec.item_name : "");
                DashboardBindUtil.SetText(canvas, "qdTd" + r + "_5", has ? rec.measured_text : "");
                DashboardBindUtil.SetText(canvas, "qdTd" + r + "_6", has ? rec.judgment : "");
            }

            int passed = 0, failed = 0;
            for (int i = 0; i < n; i++)
            {
                if (recs[i].judgment == "合格") passed++;
                else failed++;
            }

            DashboardBindUtil.SetText(canvas, "qdTableFoot",
                "共 " + n + " 条 · 合格 " + passed + " · 不合格 " + failed + " · 滚动更新");

            // 文字填完后按真实文本宽度重新分列，保证每一列左右对齐、不串列
            AlignTableColumns();
        }

        /// <summary>
        /// 按「表头 + 所有数据行」的实际文本宽度重新计算 7 列的起止位置：
        /// 每列留出左右内边距，剩余宽度按比例分摊，文字不再溢出到相邻列。
        /// </summary>
        void AlignTableColumns()
        {
            Transform head = DashboardBindUtil.FindChildRecursive(canvas, "qdTableHead");
            Transform content = DashboardBindUtil.FindChildRecursive(canvas, "qdTableContent");
            if (head == null || content == null) return;

            RectTransform headRt = head as RectTransform;
            float innerW = headRt != null ? headRt.sizeDelta.x : 538f;
            if (innerW <= 0f) innerW = 538f;

            const float pad = 10f;
            float[] need = new float[TableCols];

            for (int c = 0; c < TableCols; c++)
            {
                float w = 0f;
                Text th = DashboardBindUtil.FindText(canvas, "qdTh" + c);
                if (th != null) w = th.preferredWidth;

                for (int r = 0; r < TableRows; r++)
                {
                    Text td = DashboardBindUtil.FindText(canvas, "qdTd" + r + "_" + c);
                    if (td != null) w = Mathf.Max(w, td.preferredWidth);
                }

                need[c] = w + pad;
            }

            float sum = 0f;
            for (int c = 0; c < TableCols; c++) sum += need[c];

            if (sum <= 0f) return;

            if (sum > innerW)
            {
                // 文本整体偏宽：等比压缩，并裁切，避免串到相邻列
                float k = innerW / sum;
                for (int c = 0; c < TableCols; c++) need[c] *= k;
            }
            else
            {
                // 有富余：按比例摊到每列，表格仍然铺满整宽
                float extra = innerW - sum;
                for (int c = 0; c < TableCols; c++) need[c] += extra * need[c] / sum;
            }

            float x = 0f;
            for (int c = 0; c < TableCols; c++)
            {
                LayoutCell(head, "qdTh" + c, x, need[c]);
                for (int r = 0; r < TableRows; r++)
                    LayoutCell(content, "qdTd" + r + "_" + c, x, need[c]);
                x += need[c];
            }
        }

        static void LayoutCell(Transform parent, string name, float x, float width)
        {
            Transform t = DashboardBindUtil.FindChildRecursive(parent, name);
            if (t == null) return;

            RectTransform rt = t as RectTransform;
            if (rt != null)
            {
                Vector2 p = rt.anchoredPosition;
                rt.anchoredPosition = new Vector2(x, p.y);
                rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
            }

            Text txt = t.GetComponent<Text>();
            if (txt != null)
            {
                txt.horizontalOverflow = HorizontalWrapMode.Wrap;
                txt.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }

        /// <summary>记录柱图可用高度（以烘焙出来的最高柱为满高），后续按比例缩放。</summary>
        void CacheBarCeiling()
        {
            barCeiling = 0f;
            for (int i = 0; i < TrendBars; i++)
            {
                Transform bar = DashboardBindUtil.FindChildRecursive(canvas, "qdRtBar" + i);
                RectTransform rt = bar as RectTransform;
                if (rt != null) barCeiling = Mathf.Max(barCeiling, rt.sizeDelta.y);
            }
            if (barCeiling < 10f) barCeiling = 96f;
        }
    }
}
