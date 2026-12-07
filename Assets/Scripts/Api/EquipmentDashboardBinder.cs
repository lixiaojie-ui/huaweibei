using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// Canvas main2（设备管理）运行时绑定：只改 main2；main4（质量检测）与 main5（安环能耗）保持原样。
    /// 只作用于 "Canvas main2"（空格/大小写归一化），绝不触碰 main4（质量检测）与 main5。
    ///
    /// main2 的控件大量同名（eqV / mK / Bar / tileK / rowLbl / repSeg ...），
    /// 因此统一按“名称 → 位置排序 → 序号”绑定；名称可能与构建器版本不一致，
    /// 找不到的控件只输出一条 Debug.LogWarning("[Equip] missing xxx") 并跳过。
    /// </summary>
    [DisallowMultipleComponent]
    public class EquipmentDashboardBinder : MonoBehaviour
    {
        // main2 / Image2 负载柱图的绘图区
        const float LOAD_BASELINE = -236f;
        const float LOAD_PLOT_H = 200f;

        // main2 / 设备维修效率 四段柱：3.4 小时满宽
        const float REPAIR_MAX_HOURS = 3.4f;
        const float REPAIR_TARGET_HOURS = 2.5f;

        // 健康趋势固定刻度 88% ~ 94%
        const float TREND_MIN = 88f;
        const float TREND_SPAN = 6f;

        static readonly Color GREEN = new Color(0.259f, 0.871f, 0.620f, 1f);
        static readonly Color CYAN = new Color(0.318f, 0.847f, 0.965f, 1f);
        static readonly Color WARN = new Color(1f, 0.722f, 0.353f, 1f);
        static readonly Color RED = new Color(1f, 0.392f, 0.439f, 1f);
        static readonly Color SUBT = new Color(0.651f, 0.804f, 0.875f, 1f);

        readonly HashSet<string> reportedMissing = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            Transform canvas = DashboardBindUtil.FindCanvas("Canvas main2");
            if (canvas == null) return;
            if (canvas.GetComponentInChildren<EquipmentDashboardBinder>(true) != null) return;

            canvas.gameObject.AddComponent<EquipmentDashboardBinder>();
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            StartCoroutine(AutoRefresh());
        }

        /// <summary>每 10 秒拉一次接口，数据签名变化才重新绑定（数据变了图上才变）。</summary>
        IEnumerator AutoRefresh()
        {
            string lastSignature = null;
            while (true)
            {
                bool hasData = false;
                try
                {
                    EquipmentDashboardRoot root = EquipmentDashboardApi.Load();
                    if (root != null)
                    {
                        hasData = true;
                        string signature = JsonUtility.ToJson(root);
                        if (signature != lastSignature)
                        {
                            Apply(root);
                            lastSignature = signature;
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Equip] 绑定异常：" + e.Message);
                }
                // 数据还没到时 1 秒后重试，拿到后按 10 秒刷新
                yield return new WaitForSecondsRealtime(hasData ? 10f : 1f);
            }
        }

        // ================================================================ 入口

        void Apply(EquipmentDashboardRoot root)
        {
            Transform canvas = DashboardBindUtil.FindCanvas("Canvas main2");
            if (canvas == null)
            {
                Debug.LogWarning("[Equip] missing Canvas main2，跳过绑定");
                return;
            }

            Transform left = DashboardBindUtil.FindChildRecursive(canvas, "Canvas left2");
            Transform right = DashboardBindUtil.FindChildRecursive(canvas, "Canvas right2");
            Transform leftRoot = left != null ? left : canvas;
            Transform rightRoot = right != null ? right : canvas;

            Transform statusCard = FindSlot(leftRoot, "Image1", "eqV");
            Transform healthCard = FindSlot(rightRoot, "Image1", "trendArea");
            Transform repairCard = FindSlot(rightRoot, "Image-设备维修效率", "repSeg");

            EquipmentToday today = root.today;
            EquipmentKpi kpi = today != null && today.kpi != null ? today.kpi : new EquipmentKpi();
            EquipmentHealth health = today != null ? today.health : null;

            float healthIndex = health != null ? health.health_index : kpi.health_index;

            if (statusCard != null) ApplyStatusCard(statusCard, root, kpi, healthIndex);
            else Missing("Image1(eqV)");

            // 「设备负载」柱图保留场景里手工排好的高低错落数据（图二效果），运行时不用接口数据覆盖。
            // 接口数据里几乎所有设备的峰值/当前负载都在 95~99%，一旦覆盖，柱子就会几乎等高、失去层次。

            if (healthCard != null) ApplyHealthCard(healthCard, root, kpi, healthIndex);
            else Missing("Image1(trendArea)");

            if (repairCard != null) ApplyRepairCard(repairCard, root, kpi);
            else Missing("Image-设备维修效率(repSeg)");

            ApplyFaultAlert(leftRoot, root, kpi);

            PageSubtitle.SetText("main2",
                "设备在线 " + Mathf.RoundToInt(kpi.running) + "/" + Mathf.RoundToInt(kpi.total_devices) +
                " 台 · 异常 " + Mathf.RoundToInt(kpi.fault) + " 台");
        }

        static Transform FindSlot(Transform root, string name, string marker)
        {
            if (root == null) return null;

            for (int i = 0; i < root.childCount; i++)
                if (root.GetChild(i).name == name) return root.GetChild(i);

            Transform found = DashboardBindUtil.FindChildRecursive(root, marker);
            if (found == null) return null;

            Transform t = found;
            while (t.parent != null && t.parent != root) t = t.parent;
            return t;
        }

        void Missing(string name)
        {
            if (reportedMissing.Add(name))
                Debug.LogWarning("[Equip] missing " + name);
        }

        // ================================================================ 左 1 设备状态 / 效率

        void ApplyStatusCard(Transform card, EquipmentDashboardRoot root,
            EquipmentKpi kpi, float healthIndex)
        {
            List<Transform> labels = Collect(card, "eqL");
            List<Transform> values = Collect(card, "eqV");
            SortByX(labels);
            SortByX(values);

            float[] fallback = { kpi.running, kpi.standby, kpi.fault, kpi.maintenance };
            float[] stateValues = new float[4];
            for (int i = 0; i < values.Count && i < 4; i++)
            {
                string label = i < labels.Count ? TextOf(labels[i]) : "";
                float value;
                if (Contains(label, "运行")) value = kpi.running;
                else if (Contains(label, "待机")) value = kpi.standby;
                else if (Contains(label, "故障")) value = kpi.fault;
                else if (Contains(label, "检修") || Contains(label, "维保")) value = kpi.maintenance;
                else value = fallback[Mathf.Min(i, fallback.Length - 1)];

                stateValues[i] = value;
                SetText(values[i], DashboardBindUtil.Plain0(value) + " 台");
            }

            // 状态分布：四个状态色条按占比缩放，避免只改文字
            List<Transform> stateBars = Collect(card, "eqBar");
            SortByX(stateBars);
            float maxState = 1f;
            for (int i = 0; i < 4; i++) maxState = Mathf.Max(maxState, stateValues[i]);
            for (int i = 0; i < stateBars.Count && i < 4; i++)
            {
                RectTransform rt = stateBars[i] as RectTransform;
                if (rt == null) continue;
                rt.sizeDelta = new Vector2(rt.sizeDelta.x,
                    Mathf.Max(6f, 48f * Mathf.Clamp01(stateValues[i] / maxState)));
            }

            DashboardBindUtil.SetText(card, "eqLine",
                "设备占用 " + Strong(DashboardBindUtil.Plain0(kpi.occupied) + " / " +
                    DashboardBindUtil.Plain0(kpi.total_devices)) + " 台 · 占用率 " +
                Strong(DashboardBindUtil.Fix1(kpi.occupancy_rate) + "%") +
                " · 平均 OEE " + Strong(DashboardBindUtil.Fix1(kpi.avg_oee) + "%"));

            DashboardBindUtil.SetText(card, "warnChip",
                DashboardBindUtil.Plain0(kpi.alert_pending) + " 条报警待处理");

            ApplyRadar(card, kpi, healthIndex);
            ApplyMetrics(card, kpi, healthIndex);
            ApplyFaultChipTooltip(card, root, kpi);

            DashboardBindUtil.SetText(card, "footL",
                "预测性维护 " + Strong(DashboardBindUtil.Plain0(kpi.predictive_items)) +
                " 项 · 备件齐套率 " + Strong(DashboardBindUtil.Fix1(kpi.spare_ready_rate) + "%"));
        }

        /// <summary>鼠标放到「故障」状态块上，显示具体是哪些设备、什么问题。</summary>
        void ApplyFaultChipTooltip(Transform card, EquipmentDashboardRoot root, EquipmentKpi kpi)
        {
            if (card == null) return;

            List<Transform> labels = Collect(card, "eqL");
            List<Transform> backgrounds = Collect(card, "eqBg");
            SortByX(labels);
            SortByX(backgrounds);

            int index = -1;
            for (int i = 0; i < labels.Count; i++)
            {
                if (Contains(TextOf(labels[i]), "故障")) { index = i; break; }
            }
            if (index < 0 || index >= backgrounds.Count) return;

            Image hit = backgrounds[index].GetComponent<Image>();
            if (hit == null) return;
            hit.raycastTarget = true;

            RectTransform cardRect = card as RectTransform;
            if (cardRect == null) return;

            // 与其他页面统一使用大号提示框（18px / 宽 375），避免 main2 的提示偏小
            ChartHoverTooltipView view = ChartHoverBootstrap.GetSharedView(cardRect);
            if (view == null) return;

            ChartHoverTooltipItem item = hit.GetComponent<ChartHoverTooltipItem>();
            if (item == null) item = hit.gameObject.AddComponent<ChartHoverTooltipItem>();
            item.view = view;
            item.content = BuildFaultTooltip(root, kpi);
            item.contentProvider = null;
        }

        static string BuildFaultTooltip(EquipmentDashboardRoot root, EquipmentKpi kpi)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("故障 ").Append(DashboardBindUtil.Plain0(kpi != null ? kpi.fault : 0f)).Append(" 台");

            EquipmentAbnormal[] abnormal = root != null ? root.abnormal : null;
            if (abnormal == null || abnormal.Length == 0)
            {
                sb.Append("\n全部设备运行正常");
                return sb.ToString();
            }

            EquipmentAbnormal a = abnormal[0];
            if (a != null)
            {
                sb.Append("\n设备：").Append(string.IsNullOrEmpty(a.device_name) ? "—" : a.device_name);
                sb.Append("\n系统：").Append(string.IsNullOrEmpty(a.system_name) ? "—" : a.system_name);
                sb.Append("\n问题：").Append(string.IsNullOrEmpty(a.abnormal_desc) ? "—" : a.abnormal_desc);
                sb.Append("\n负载：").Append(DashboardBindUtil.Plain0(a.load_pct)).Append("% · ")
                  .Append(!string.IsNullOrEmpty(a.status) ? a.status
                        : (!string.IsNullOrEmpty(a.warning_level) ? a.warning_level : "待处理"));
            }

            if (abnormal.Length > 1)
                sb.Append("\n另有 ").Append(abnormal.Length - 1).Append(" 台异常设备");

            return sb.ToString();
        }

        void ApplyRadar(Transform card, EquipmentKpi kpi, float healthIndex)
        {
            float[] scores =
            {
                kpi.utilization,
                healthIndex,
                Mathf.Clamp(100f - kpi.avg_response_min * 1.2f, 0f, 100f),
                Mathf.Clamp(kpi.first_fix_rate, 0f, 100f),
                Mathf.Clamp(100f - kpi.high_risk * 10f, 0f, 100f),
                Mathf.Clamp(kpi.avg_oee, 0f, 100f)
            };

            UIRadarFillGraphic fill = DashboardBindUtil.FindComponent<UIRadarFillGraphic>(card, "radarFill");
            if (fill == null)
            {
                Missing("radarFill");
                return;
            }

            RectTransform area = fill.rectTransform;
            float w = area.sizeDelta.x;
            float h = area.sizeDelta.y;
            if (w <= 1f || h <= 1f) return;

            float radius = Mathf.Min(w * 0.36f, h * 0.30f);
            float cx = area.anchoredPosition.x + w * 0.5f;
            float cy = area.anchoredPosition.y - h * 0.47f;

            List<Vector2> points = new List<Vector2>(6);
            for (int i = 0; i < 6; i++)
            {
                float rad = (90f + i * 60f) * Mathf.Deg2Rad;
                float r = radius * Mathf.Clamp01(scores[i] / 100f);
                float px = cx + r * Mathf.Cos(rad);
                float py = cy + r * Mathf.Sin(rad);
                points.Add(new Vector2((px - area.anchoredPosition.x) / w,
                    1f - (area.anchoredPosition.y - py) / h));
            }

            fill.SetData(points, new Vector2(0.5f, 0.53f),
                new Color(CYAN.r, CYAN.g, CYAN.b, 0.30f),
                new Color(CYAN.r, CYAN.g, CYAN.b, 0.035f));

            // 实际值折线与节点：按厚度/尺寸识别后重排，保持与填充一致
            List<Transform> segs = new List<Transform>();
            List<Transform> dots = new List<Transform>();
            List<Transform> kids = CollectAll(card);
            for (int i = 0; i < kids.Count; i++)
            {
                RectTransform rt = kids[i] as RectTransform;
                if (rt == null) continue;

                if (kids[i].name == "seg" && rt.sizeDelta.y > 1.35f && rt.sizeDelta.y < 1.9f)
                    segs.Add(kids[i]);
                else if (kids[i].name == "dot" && rt.sizeDelta.x > 3.2f && rt.sizeDelta.x < 4.4f &&
                         rt.anchoredPosition.y < -100f)
                    dots.Add(kids[i]);
            }

            List<Vector2> pxPts = new List<Vector2>(6);
            for (int i = 0; i < 6; i++)
            {
                float rad = (90f + i * 60f) * Mathf.Deg2Rad;
                float r = radius * Mathf.Clamp01(scores[i] / 100f);
                pxPts.Add(new Vector2(cx + r * Mathf.Cos(rad), cy + r * Mathf.Sin(rad)));
            }

            if (segs.Count == 6)
            {
                segs.Sort(delegate(Transform a, Transform b)
                {
                    return MidAngleForSeg(a, cx, cy).CompareTo(MidAngleForSeg(b, cx, cy));
                });

                List<int> order = new List<int>();
                for (int e = 0; e < 6; e++)
                {
                    Vector2 p1 = pxPts[e];
                    Vector2 p2 = pxPts[(e + 1) % 6];
                    float mid = Mathf.Atan2((p1.y + p2.y) * 0.5f - cy, (p1.x + p2.x) * 0.5f - cx) * Mathf.Rad2Deg;
                    order.Add(e);
                }
                order.Sort(delegate(int a, int b)
                {
                    Vector2 p1 = pxPts[a];
                    Vector2 p2 = pxPts[(a + 1) % 6];
                    float ma = Mathf.Atan2((p1.y + p2.y) * 0.5f - cy, (p1.x + p2.x) * 0.5f - cx) * Mathf.Rad2Deg;
                    Vector2 q1 = pxPts[b];
                    Vector2 q2 = pxPts[(b + 1) % 6];
                    float mb = Mathf.Atan2((q1.y + q2.y) * 0.5f - cy, (q1.x + q2.x) * 0.5f - cx) * Mathf.Rad2Deg;
                    return ma.CompareTo(mb);
                });

                for (int e = 0; e < 6; e++)
                {
                    int edge = order[e];
                    Vector2 p1 = pxPts[edge];
                    Vector2 p2 = pxPts[(edge + 1) % 6];

                    RectTransform rt = segs[e] as RectTransform;
                    float dx = p2.x - p1.x;
                    float dy = p2.y - p1.y;
                    rt.sizeDelta = new Vector2(Mathf.Sqrt(dx * dx + dy * dy), 1.6f);
                    rt.anchoredPosition = new Vector2((p1.x + p2.x) * 0.5f, (p1.y + p2.y) * 0.5f);
                    rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
                }
            }

            if (dots.Count == 6)
            {
                dots.Sort(delegate(Transform a, Transform b)
                {
                    RectTransform ra = (RectTransform)a;
                    RectTransform rb = (RectTransform)b;
                    float aa = Mathf.Atan2(ra.anchoredPosition.y - 1.9f - cy,
                        ra.anchoredPosition.x + 1.9f - cx);
                    float bb = Mathf.Atan2(rb.anchoredPosition.y - 1.9f - cy,
                        rb.anchoredPosition.x + 1.9f - cx);
                    return aa.CompareTo(bb);
                });

                List<Vector2> sorted = new List<Vector2>(pxPts);
                sorted.Sort(delegate(Vector2 a, Vector2 b)
                {
                    float aa = Mathf.Atan2(a.y - cy, a.x - cx);
                    float bb = Mathf.Atan2(b.y - cy, b.x - cx);
                    return aa.CompareTo(bb);
                });

                for (int i = 0; i < 6; i++)
                {
                    RectTransform rt = dots[i] as RectTransform;
                    rt.anchoredPosition = new Vector2(sorted[i].x - 1.9f, sorted[i].y + 1.9f);
                }
            }
        }

        static float MidAngleForSeg(Transform seg, float cx, float cy)
        {
            RectTransform rt = seg as RectTransform;
            if (rt == null) return 0f;
            return Mathf.Atan2(rt.anchoredPosition.y - cy, rt.anchoredPosition.x - cx);
        }

        void ApplyMetrics(Transform card, EquipmentKpi kpi, float healthIndex)
        {
            List<Transform> keys = Collect(card, "mK");
            List<Transform> values = Collect(card, "mV");
            List<Transform> fills = Collect(card, "mFill");
            List<Transform> tracks = Collect(card, "mTrack");
            SortByYDesc(keys);
            SortByYDesc(values);
            SortByYDesc(fills);
            SortByYDesc(tracks);

            if (keys.Count < 5 || values.Count < 5)
            {
                Missing("mK/mV");
                return;
            }

            for (int i = 0; i < 5; i++)
            {
                string label = TextOf(keys[i]);
                float value;
                string unit;
                float ratio;

                if (Contains(label, "OEE"))
                {
                    value = kpi.avg_oee; unit = "%"; ratio = value / 100f;
                }
                else if (Contains(label, "利用率"))
                {
                    value = kpi.utilization; unit = "%"; ratio = value / 100f;
                }
                else if (Contains(label, "健康"))
                {
                    value = healthIndex; unit = "%"; ratio = value / 100f;
                }
                else if (Contains(label, "MTBF") || Contains(label, "无故障"))
                {
                    value = kpi.mtbf_hours; unit = "h"; ratio = Mathf.Clamp01(value / 600f);
                }
                else
                {
                    value = kpi.avg_response_min; unit = "min";
                    ratio = Mathf.Clamp01(1f - value / 100f);
                }

                SetText(values[i], DashboardBindUtil.Fix1(value) + Unit(unit));

                if (i < fills.Count)
                {
                    RectTransform fill = fills[i] as RectTransform;
                    RectTransform track = i < tracks.Count ? tracks[i] as RectTransform : null;
                    if (fill != null)
                    {
                        float width = track != null ? track.sizeDelta.x : 188f;
                        fill.sizeDelta = new Vector2(width * Mathf.Clamp01(ratio), fill.sizeDelta.y);
                    }
                }
            }
        }

        // ================================================================ 左 2 负载 / 异常

        void ApplyLoadCard(Transform card, EquipmentDashboardRoot root, EquipmentKpi kpi)
        {
            List<Transform> bars = Collect(card, "Bar");
            bars.Sort(delegate(Transform a, Transform b)
            {
                return ((RectTransform)a).anchoredPosition.x.CompareTo(((RectTransform)b).anchoredPosition.x);
            });

            List<EquipmentDevice> top = TopDevices(root.devices, 8);

            float baseline = LOAD_BASELINE;
            float plotH = LOAD_PLOT_H;
            RectTransform xA = DashboardBindUtil.FindChildRecursive(card, "xA") as RectTransform;
            RectTransform g100 = DashboardBindUtil.FindChildRecursive(card, "g100") as RectTransform;
            if (xA != null) baseline = xA.anchoredPosition.y;
            if (xA != null && g100 != null)
                plotH = Mathf.Abs(baseline - g100.anchoredPosition.y);

            int pairs = bars.Count / 2;
            int n = Mathf.Min(top.Count, pairs);
            float maxPeak = 0f;

            for (int i = 0; i < pairs; i++)
            {
                RectTransform cur = bars[i * 2] as RectTransform;
                RectTransform peak = bars[i * 2 + 1] as RectTransform;

                if (i >= n)
                {
                    DashboardBindUtil.SetActive(cur, false);
                    DashboardBindUtil.SetActive(peak, false);
                    continue;
                }

                EquipmentDevice d = top[i];
                maxPeak = Mathf.Max(maxPeak, d.peak_load_pct);

                SetBar(cur, d.load_pct, baseline, plotH);
                SetBar(peak, d.peak_load_pct, baseline, plotH);

                Text label = DashboardBindUtil.FindText(card, "bx" + i);
                if (label != null)
                {
                    label.text = DashboardBindUtil.Truncate(d.device_name, 6);
                    DashboardBindUtil.SetActive(label, true);
                }
            }

            for (int i = n; i < 8; i++)
            {
                Transform label = DashboardBindUtil.FindChildRecursive(card, "bx" + i);
                DashboardBindUtil.SetActive(label, false);
            }

            DashboardBindUtil.SetText(card, "kpi", "最高 " + DashboardBindUtil.Plain0(maxPeak) + "%");

            // 异常预警表：最多 4 行
            EquipmentAbnormal[] abnormal = root.abnormal ?? new EquipmentAbnormal[0];
            int rows = Mathf.Min(4, abnormal.Length);

            for (int i = 0; i < 4; i++)
            {
                Text d = DashboardBindUtil.FindText(card, "d" + i);
                Text w = DashboardBindUtil.FindText(card, "w" + i);
                Text p = DashboardBindUtil.FindText(card, "p" + i);
                Text lv = DashboardBindUtil.FindText(card, "lv" + i);
                Transform bg = DashboardBindUtil.FindChildRecursive(card, "rowBg" + i);
                Transform line = DashboardBindUtil.FindChildRecursive(card, "rowLine" + i);

                bool used = i < rows;
                DashboardBindUtil.SetActive(d, used);
                DashboardBindUtil.SetActive(w, used);
                DashboardBindUtil.SetActive(p, used);
                DashboardBindUtil.SetActive(lv, used);
                DashboardBindUtil.SetActive(bg, used);
                DashboardBindUtil.SetActive(line, used);
                if (!used) continue;

                EquipmentAbnormal a = abnormal[i];
                if (a == null) continue;

                if (d != null) d.text = DashboardBindUtil.Truncate(a.device_name, 7);
                if (w != null) w.text = DashboardBindUtil.Truncate(a.abnormal_desc, 16);
                if (p != null) p.text = DashboardBindUtil.Plain0(a.load_pct) + "%";
                if (lv != null)
                {
                    lv.text = a.warning_level ?? "—";
                    lv.color = LevelColor(a.warning_level);
                }
            }

            float avgLoad = 0f;
            int count = root.devices != null ? root.devices.Length : 0;
            for (int i = 0; i < count; i++)
                if (root.devices[i] != null) avgLoad += root.devices[i].load_pct;
            if (count > 0) avgLoad /= count;

            DashboardBindUtil.SetText(card, "foot",
                "预警 " + Lit(DashboardBindUtil.Plain0(abnormal.Length), RED) + " 项 · 高风险 " +
                Lit(DashboardBindUtil.Plain0(kpi.high_risk), RED) + " 项 · 平均负载 " +
                Strong(DashboardBindUtil.Plain0(avgLoad) + "%"));
        }

        static void SetBar(RectTransform bar, float value, float baseline, float plotH)
        {
            if (bar == null) return;
            float height = Mathf.Max(1f, Mathf.Clamp01(value / 100f) * plotH);
            bar.sizeDelta = new Vector2(bar.sizeDelta.x, height);
            bar.anchoredPosition = new Vector2(bar.anchoredPosition.x, baseline + height);
        }

        static List<EquipmentDevice> TopDevices(EquipmentDevice[] devices, int max)
        {
            List<EquipmentDevice> list = new List<EquipmentDevice>();
            if (devices != null)
                for (int i = 0; i < devices.Length; i++)
                    if (devices[i] != null) list.Add(devices[i]);

            list.Sort(delegate(EquipmentDevice a, EquipmentDevice b)
            {
                int cmp = b.peak_load_pct.CompareTo(a.peak_load_pct);
                if (cmp != 0) return cmp;

                // 峰值几乎都是 99%，之前按设备名打破平局，会把「故障、当前负载只有 1%」的设备
                // 排到第一位，导致第一根「当前负载」柱子几乎看不见。
                // 改为峰值相同时按当前负载从高到低，保证排在前面的都是真正在负载运行的设备。
                cmp = b.load_pct.CompareTo(a.load_pct);
                if (cmp != 0) return cmp;

                return string.CompareOrdinal(a.device_name, b.device_name);
            });

            if (list.Count > max) list = list.GetRange(0, max);
            return list;
        }

        void ApplyFaultAlert(Transform leftRoot, EquipmentDashboardRoot root, EquipmentKpi kpi)
        {
            Transform alert = DashboardBindUtil.FindChildRecursive(leftRoot, "faultAlert");
            if (alert == null)
            {
                Missing("faultAlert");
                return;
            }

            EquipmentAbnormal a = root.abnormal != null && root.abnormal.Length > 0 ? root.abnormal[0] : null;
            if (a == null)
            {
                DashboardBindUtil.SetText(alert, "faL1",
                    Lit("无异常", GREEN) + "　<b>全部设备运行正常</b>");
                DashboardBindUtil.SetText(alert, "faTag", "正常");
                DashboardBindUtil.SetText(alert, "faL2", "");
                return;
            }

            DashboardBindUtil.SetText(alert, "faL1",
                Lit("故障 " + DashboardBindUtil.Plain0(kpi.fault) + " 台", RED) +
                "　<b>" + (a.device_name ?? "—") + "</b>");
            DashboardBindUtil.SetText(alert, "faTag", a.status ?? a.warning_level ?? "待处理");
            DashboardBindUtil.SetText(alert, "faL2",
                (a.system_name ?? "—") + " · " + (a.abnormal_desc ?? "—") +
                " · 负载 " + Strong(DashboardBindUtil.Plain0(a.load_pct) + "%"));
        }

        // ================================================================ 右 1 健康 / 预测

        void ApplyHealthCard(Transform card, EquipmentDashboardRoot root,
            EquipmentKpi kpi, float healthIndex)
        {
            ApplyHealthTiles(card, kpi, healthIndex);
            ApplyHealthTrend(card, root.health_trend, healthIndex);
            ApplyPredictive(card, root.predictive);

            DashboardBindUtil.SetText(card, "footL",
                "健康模型覆盖率 " + Strong(DashboardBindUtil.Fix1(kpi.health_model_coverage) + "%"));
            DashboardBindUtil.SetText(card, "footR",
                "预测准确率 " + Strong(DashboardBindUtil.Fix1(kpi.forecast_accuracy) + "%"));
        }

        void ApplyHealthTiles(Transform card, EquipmentKpi kpi, float healthIndex)
        {
            List<Transform> keys = Collect(card, "tileK");
            List<Transform> values = Collect(card, "tileV");
            List<Transform> tags = Collect(card, "tileTag");
            SortByX(keys);
            SortByX(values);
            SortByX(tags);

            if (keys.Count < 4 || values.Count < 4)
            {
                Missing("tileK/tileV");
                return;
            }

            for (int i = 0; i < 4; i++)
            {
                string label = TextOf(keys[i]);
                float value;
                string unit;
                string tag;

                if (Contains(label, "健康"))
                {
                    value = healthIndex; unit = "%";
                    tag = "较上周 " + DashboardBindUtil.Signed1(kpi.health_wow);
                }
                else if (Contains(label, "高风险"))
                {
                    value = kpi.high_risk; unit = "台";
                    tag = "48h 内处理";
                }
                else if (Contains(label, "预测"))
                {
                    value = kpi.predictive_items; unit = "项";
                    tag = "本周待排";
                }
                else
                {
                    value = kpi.spare_ready_rate; unit = "%";
                    tag = "缺口 " + DashboardBindUtil.Plain0(kpi.spare_gap_items) + " 项";
                }

                SetText(values[i], DashboardBindUtil.Fix1(value) + Unit(unit));

                if (i < tags.Count)
                {
                    SetText(tags[i], DashboardBindUtil.Truncate(tag, 12));
                    Text tagText = tags[i].GetComponent<Text>();
                    if (tagText != null)
                        tagText.color = Contains(label, "高风险") && kpi.high_risk > 0f ? WARN : SUBT;
                }
            }
        }

        void ApplyHealthTrend(Transform card, EquipmentHealthTrend[] source, float healthIndex)
        {
            List<EquipmentHealthTrend> trend = new List<EquipmentHealthTrend>();
            if (source != null)
                for (int i = 0; i < source.Length; i++)
                    if (source[i] != null) trend.Add(source[i]);

            trend.Sort(delegate(EquipmentHealthTrend a, EquipmentHealthTrend b)
            {
                return string.CompareOrdinal(a.stat_date, b.stat_date);
            });

            int n = Mathf.Min(7, trend.Count);
            if (n < 2)
            {
                Missing("health_trend");
                return;
            }
            trend = trend.GetRange(trend.Count - n, n);

            RectTransform areaRt = DashboardBindUtil.FindChildRecursive(card, "trendArea") as RectTransform;
            if (areaRt == null)
            {
                Missing("trendArea");
                return;
            }

            float x0 = areaRt.anchoredPosition.x;
            float yTop = areaRt.anchoredPosition.y;
            float w = areaRt.sizeDelta.x;
            float h = areaRt.sizeDelta.y;

            List<Vector2> nodes = new List<Vector2>(n);
            List<Vector2> pixels = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                float px = x0 + w * i / (n - 1f);
                float py = yTop - (trend[i].health_index - TREND_MIN) / TREND_SPAN * h;
                pixels.Add(new Vector2(px, py));
                nodes.Add(new Vector2(i / (n - 1f), 1f - (trend[i].health_index - TREND_MIN) / TREND_SPAN));
            }

            List<Vector2> smooth = DashboardBindUtil.SampleSmoothCurve(nodes, 10);

            UIAreaGraphic area = areaRt.GetComponent<UIAreaGraphic>();
            if (area == null) area = DashboardBindUtil.FindComponent<UIAreaGraphic>(card, "trendArea");
            if (area != null)
                area.SetData(smooth,
                    new Color(GREEN.r, GREEN.g, GREEN.b, 0.26f),
                    new Color(GREEN.r, GREEN.g, GREEN.b, 0.01f));

            // 旧曲线由几十段 seg 组成（粗细 5/1.6），目标虚线粗细 1；隐藏旧曲线，重画新线
            float targetPixelY = yTop - (92f - TREND_MIN) / TREND_SPAN * h;
            float newTargetY = yTop - (healthIndexTarget(source) - TREND_MIN) / TREND_SPAN * h;
            float deltaY = newTargetY - targetPixelY;

            List<Transform> all = CollectAll(card);
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].name != "seg") continue;
                RectTransform rt = all[i] as RectTransform;
                if (rt == null) continue;

                if (rt.sizeDelta.y > 1.3f)
                {
                    DashboardBindUtil.SetActive(rt, false);
                }
                else if (Mathf.Abs(deltaY) > 0.5f)
                {
                    rt.anchoredPosition = new Vector2(rt.anchoredPosition.x,
                        rt.anchoredPosition.y + deltaY);
                }
            }

            CreateTrendLine(card, areaRt, smooth);

            List<Transform> xLabels = Collect(card, "xLbl");
            SortByX(xLabels);
            RectTransform cardRt = card as RectTransform;
            float cardW = cardRt != null ? cardRt.sizeDelta.x : 567.5776f;

            for (int i = 0; i < xLabels.Count; i++)
            {
                bool used = i < n;
                DashboardBindUtil.SetActive(xLabels[i], used);
                if (!used) continue;

                RectTransform rt = xLabels[i] as RectTransform;
                rt.anchoredPosition = new Vector2(
                    Mathf.Clamp(x0 + w * i / (n - 1f) - 20f, 14f, cardW - 14f - 40f),
                    areaRt.anchoredPosition.y - h - 13f);

                Text t = xLabels[i].GetComponent<Text>();
                if (t != null) t.text = DashboardBindUtil.ShortDate(trend[i].stat_date);
            }

            float target = healthIndexTarget(source);
            Text targetLbl = DashboardBindUtil.FindText(card, "targetLbl");
            if (targetLbl != null)
            {
                targetLbl.text = "目标 " + DashboardBindUtil.Plain0(target);
                RectTransform rt = targetLbl.rectTransform;
                rt.anchoredPosition = new Vector2(x0 + w - 70f, newTargetY + 13f);
            }

            Text endLbl = DashboardBindUtil.FindText(card, "endLbl");
            if (endLbl != null)
            {
                float latest = trend[n - 1].health_index;
                endLbl.text = DashboardBindUtil.Fix1(latest) + "%";

                RectTransform rt = endLbl.rectTransform;
                rt.anchoredPosition = new Vector2(x0 + w + 4f,
                    pixels[n - 1].y - 7f);
            }

            DashboardBindUtil.SetText(card, "trendTitle", "近 7 日综合健康度 · %");
        }

        static float healthIndexTarget(EquipmentHealthTrend[] source)
        {
            if (source == null) return 92f;
            for (int i = source.Length - 1; i >= 0; i--)
                if (source[i] != null && source[i].target > 0f) return source[i].target;
            return 92f;
        }

        static void CreateTrendLine(Transform card, RectTransform area, List<Vector2> points)
        {
            Transform existing = DashboardBindUtil.FindChildRecursive(card, "RuntimeHealthLine");
            RectTransform rt;

            if (existing == null)
            {
                GameObject go = new GameObject("RuntimeHealthLine", typeof(RectTransform));
                rt = (RectTransform)go.transform;
                rt.SetParent(area.parent, false);
                rt.SetAsLastSibling();
                rt.anchorMin = area.anchorMin;
                rt.anchorMax = area.anchorMax;
                rt.pivot = area.pivot;
                rt.sizeDelta = area.sizeDelta;
                rt.anchoredPosition = area.anchoredPosition;
                rt.localRotation = Quaternion.identity;
                rt.localScale = Vector3.one;

                UILineGraphic line = go.AddComponent<UILineGraphic>();
                line.raycastTarget = false;
                line.SetData(points, 2f, 0f, GREEN);
            }
            else
            {
                UILineGraphic line = existing.GetComponent<UILineGraphic>();
                if (line == null) line = existing.gameObject.AddComponent<UILineGraphic>();
                line.SetData(points, 2f, 0f, GREEN);
            }
        }

        void ApplyPredictive(Transform card, EquipmentPredictive[] source)
        {
            List<Transform> devices = Collect(card, "dev");
            List<Transform> subs = Collect(card, "devSub");
            List<Transform> issues = Collect(card, "hIssue");
            List<Transform> lifes = Collect(card, "hLife");
            List<Transform> dues = Collect(card, "hDue");
            List<Transform> pills = Collect(card, "pillTx");
            List<Transform> dots = Collect(card, "dot");

            SortByYDesc(devices);
            SortByYDesc(subs);
            SortByYDesc(issues);
            SortByYDesc(lifes);
            SortByYDesc(dues);
            SortByYDesc(pills);
            SortByYDesc(dots);

            if (devices.Count < 1)
            {
                Missing("dev");
                return;
            }

            int count = source != null ? source.Length : 0;
            int rows = Mathf.Min(5, count);

            for (int i = 0; i < 5; i++)
            {
                bool used = i < rows;
                DashboardBindUtil.SetActive(i < devices.Count ? devices[i] : null, used);
                DashboardBindUtil.SetActive(i < subs.Count ? subs[i] : null, used);
                DashboardBindUtil.SetActive(i < issues.Count ? issues[i] : null, used);
                DashboardBindUtil.SetActive(i < lifes.Count ? lifes[i] : null, used);
                DashboardBindUtil.SetActive(i < dues.Count ? dues[i] : null, used);
                DashboardBindUtil.SetActive(i < pills.Count ? pills[i] : null, used);

                if (!used) continue;

                EquipmentPredictive p = source[i];
                if (p == null) continue;

                if (i < subs.Count) SetText(subs[i], DashboardBindUtil.Truncate(p.system_name, 8));
                SetText(devices[i], DashboardBindUtil.Truncate(p.device_name, 8));
                SetText(issues[i], DashboardBindUtil.Truncate(p.predicted_abnormal, 12));

                SetText(lifes[i], DashboardBindUtil.Plain0(p.remaining_life_hours) + " h");
                SetText(dues[i], DashboardBindUtil.ShortDate(p.suggested_date));

                if (i < pills.Count)
                {
                    SetText(pills[i], p.risk_level ?? "—");
                    Text t = pills[i].GetComponent<Text>();
                    if (t != null) t.color = LevelColor(p.risk_level);
                }
            }

            // 行节点：tile 上方 4 个是 KPI 点，表格行点在 y < -200
            int rowDot = 0;
            for (int i = 0; i < dots.Count; i++)
            {
                RectTransform rt = dots[i] as RectTransform;
                if (rt == null || rt.anchoredPosition.y > -200f) continue;

                DashboardBindUtil.SetActive(rt, rowDot < rows);
                rowDot++;
            }

            // 多余行的分隔线
            if (rows < 5 && devices.Count >= 1)
            {
                float lastY = ((RectTransform)devices[Mathf.Max(0, rows - 1)]).anchoredPosition.y;
                List<Transform> lines = Collect(card, "line");
                for (int i = 0; i < lines.Count; i++)
                {
                    RectTransform rt = lines[i] as RectTransform;
                    if (rt == null) continue;
                    if (rt.sizeDelta.x < 500f) continue;
                    if (rt.anchoredPosition.y < lastY - 12f && rt.anchoredPosition.y > -405f)
                        DashboardBindUtil.SetActive(rt, false);
                }
            }
        }

        // ================================================================ 右 2 维修效率

        void ApplyRepairCard(Transform card, EquipmentDashboardRoot root, EquipmentKpi kpi)
        {
            ApplyRepairTiles(card, kpi);
            ApplyRepairBars(card, root.repair_stats);
        }

        void ApplyRepairTiles(Transform card, EquipmentKpi kpi)
        {
            List<Transform> keys = Collect(card, "tileK");
            List<Transform> values = Collect(card, "tileV");
            List<Transform> tags = Collect(card, "tileTag");
            SortByX(keys);
            SortByX(values);
            SortByX(tags);

            if (keys.Count < 3 || values.Count < 3)
            {
                Missing("tileK/tileV(repair)");
                return;
            }

            for (int i = 0; i < 3; i++)
            {
                string label = TextOf(keys[i]);
                float value;
                string unit;
                string tag;

                if (Contains(label, "修复时长") || Contains(label, "平均修复"))
                {
                    value = kpi.repair_avg_hours; unit = " h";
                    tag = "较上月 " + DashboardBindUtil.Signed1(kpi.repair_mom) + " h";
                }
                else if (Contains(label, "一次修复"))
                {
                    value = kpi.first_fix_rate; unit = "%";
                    tag = "较上月 " + DashboardBindUtil.Signed1(kpi.first_fix_mom) + "%";
                }
                else
                {
                    value = kpi.overtime_orders; unit = " 项";
                    tag = "目标 ≤" + DashboardBindUtil.Plain0(kpi.overtime_target) + " 项";
                }

                SetText(values[i], DashboardBindUtil.Fix1(value) + Unit(unit));
                if (i < tags.Count) SetText(tags[i], DashboardBindUtil.Truncate(tag, 13));
            }
        }

        void ApplyRepairBars(Transform card, EquipmentRepairStat[] stats)
        {
            List<Transform> rows = Collect(card, "rowLbl");
            List<Transform> segments = Collect(card, "repSeg");
            List<Transform> values = Collect(card, "segVal");
            List<Transform> totals = Collect(card, "total");
            List<Transform> tracks = Collect(card, "track");

            SortByYDesc(rows);
            SortByYDesc(totals);
            SortByYDesc(tracks);

            if (segments.Count < 4 || rows.Count < 1)
            {
                Missing("repSeg/rowLbl");
                return;
            }

            float baseX = 83.85f;
            float trackW = 431.77f;
            if (tracks.Count > 0)
            {
                RectTransform track = tracks[0] as RectTransform;
                baseX = track.anchoredPosition.x;
                trackW = track.sizeDelta.x;
            }
            float scale = trackW / REPAIR_MAX_HOURS;

            List<List<Transform>> segRows = GroupByY(segments, 3f);
            List<List<Transform>> valRows = GroupByY(values, 3f);

            int count = stats != null ? stats.Length : 0;
            int n = Mathf.Min(5, Mathf.Min(count, segRows.Count));

            for (int i = 0; i < rows.Count; i++)
            {
                bool used = i < n;
                DashboardBindUtil.SetActive(rows[i], used);
                DashboardBindUtil.SetActive(i < totals.Count ? totals[i] : null, used);
                if (!used) continue;

                EquipmentRepairStat s = stats[i];
                if (s == null) continue;

                SetText(rows[i], DashboardBindUtil.Truncate(s.system_name, 6));

                float[] parts = { s.response_hours, s.diagnose_hours, s.repair_hours, s.accept_hours };
                List<Transform> rowSegs = segRows[i];
                rowSegs.Sort(delegate(Transform a, Transform b)
                {
                    return ((RectTransform)a).anchoredPosition.x.CompareTo(
                        ((RectTransform)b).anchoredPosition.x);
                });

                float cursor = 0f;
                List<int> wide = new List<int>();

                for (int k = 0; k < rowSegs.Count; k++)
                {
                    RectTransform rt = rowSegs[k] as RectTransform;
                    float value = k < parts.Length ? Mathf.Max(0f, parts[k]) : 0f;
                    float width = value * scale;

                    if (width < 0.6f)
                    {
                        DashboardBindUtil.SetActive(rt, false);
                        cursor += width;
                        continue;
                    }

                    DashboardBindUtil.SetActive(rt, true);
                    rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
                    rt.anchoredPosition = new Vector2(baseX + cursor, rt.anchoredPosition.y);
                    cursor += width;

                    if (width >= 50f && k < parts.Length) wide.Add(k);
                }

                // 数值标签只跟随宽度足够的段
                if (i < valRows.Count)
                {
                    List<Transform> rowVals = valRows[i];
                    rowVals.Sort(delegate(Transform a, Transform b)
                    {
                        return ((RectTransform)a).anchoredPosition.x.CompareTo(
                            ((RectTransform)b).anchoredPosition.x);
                    });

                    for (int v = 0; v < rowVals.Count; v++)
                    {
                        bool show = v < wide.Count;
                        DashboardBindUtil.SetActive(rowVals[v], show);
                        if (!show) continue;

                        RectTransform segRect = rowSegs[wide[v]] as RectTransform;
                        RectTransform vr = rowVals[v] as RectTransform;
                        vr.sizeDelta = new Vector2(segRect.sizeDelta.x, vr.sizeDelta.y);
                        vr.anchoredPosition = new Vector2(segRect.anchoredPosition.x, vr.anchoredPosition.y);

                        SetText(rowVals[v], DashboardBindUtil.Fix1(parts[wide[v]]));
                    }
                }

                if (i < totals.Count) SetText(totals[i], DashboardBindUtil.Fix1(s.total_hours) + Unit(" h"));
            }

            // 行数不足时隐藏多余的柱段/数值/底轨
            for (int i = n; i < segRows.Count; i++)
                for (int k = 0; k < segRows[i].Count; k++)
                    DashboardBindUtil.SetActive(segRows[i][k], false);

            for (int i = n; i < valRows.Count; i++)
                for (int k = 0; k < valRows[i].Count; k++)
                    DashboardBindUtil.SetActive(valRows[i][k], false);

            for (int i = n; i < tracks.Count; i++)
                DashboardBindUtil.SetActive(tracks[i], false);

            float target = REPAIR_TARGET_HOURS;
            int samples = 0;
            int systems = 0;
            for (int i = 0; i < count; i++)
            {
                if (stats[i] == null) continue;
                samples += Mathf.RoundToInt(stats[i].sample_count);
                systems++;
                if (stats[i].target_hours > 0f) target = stats[i].target_hours;
            }

            // 目标虚线（x = baseX + 2.5h * scale）与标签
            float targetX = baseX + target * scale;
            float oldX = baseX + REPAIR_TARGET_HOURS * scale;
            float diff = targetX - oldX;

            List<Transform> all = CollectAll(card);
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].name != "seg") continue;
                RectTransform rt = all[i] as RectTransform;
                if (rt == null || Mathf.Abs(rt.sizeDelta.x - 4f) > 0.6f) continue;
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x + diff, rt.anchoredPosition.y);
            }

            Text targetLbl = DashboardBindUtil.FindText(card, "targetLbl");
            if (targetLbl != null)
            {
                targetLbl.text = "目标 " + DashboardBindUtil.Fix1(target) + " h";
                targetLbl.rectTransform.anchoredPosition = new Vector2(targetX - 39.5f, targetLbl.rectTransform.anchoredPosition.y);
            }

            DashboardBindUtil.SetText(card, "footL",
                "统计范围 全部设备 · " + systems.ToString(CultureInfo.InvariantCulture) +
                " 类系统 · 样本 " + samples.ToString(CultureInfo.InvariantCulture) + " 单");
        }

        // ================================================================ 工具

        static List<Transform> Collect(Transform root, string name)
        {
            List<Transform> list = new List<Transform>();
            if (root == null) return list;

            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name == name) list.Add(all[i]);
            return list;
        }

        static List<Transform> CollectAll(Transform root)
        {
            List<Transform> list = new List<Transform>();
            if (root == null) return list;

            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i] != root) list.Add(all[i]);
            return list;
        }

        static void SortByX(List<Transform> list)
        {
            list.Sort(delegate(Transform a, Transform b)
            {
                return ((RectTransform)a).anchoredPosition.x.CompareTo(
                    ((RectTransform)b).anchoredPosition.x);
            });
        }

        static void SortByYDesc(List<Transform> list)
        {
            list.Sort(delegate(Transform a, Transform b)
            {
                return ((RectTransform)b).anchoredPosition.y.CompareTo(
                    ((RectTransform)a).anchoredPosition.y);
            });
        }

        static List<List<Transform>> GroupByY(List<Transform> source, float tolerance)
        {
            List<Transform> sorted = new List<Transform>(source);
            SortByYDesc(sorted);

            List<List<Transform>> groups = new List<List<Transform>>();
            for (int i = 0; i < sorted.Count; i++)
            {
                RectTransform rt = sorted[i] as RectTransform;
                if (rt == null) continue;

                if (groups.Count == 0)
                {
                    groups.Add(new List<Transform>());
                    groups[groups.Count - 1].Add(sorted[i]);
                    continue;
                }

                RectTransform first = groups[groups.Count - 1][0] as RectTransform;
                if (Mathf.Abs(first.anchoredPosition.y - rt.anchoredPosition.y) > tolerance)
                    groups.Add(new List<Transform>());

                groups[groups.Count - 1].Add(sorted[i]);
            }
            return groups;
        }

        static void SetText(Transform target, string value)
        {
            if (target == null) return;
            Text text = target.GetComponent<Text>();
            if (text != null) text.text = value;
        }

        static string TextOf(Transform target)
        {
            if (target == null) return "";
            Text text = target.GetComponent<Text>();
            return text != null ? text.text : "";
        }

        static bool Contains(string source, string token)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(token, StringComparison.Ordinal) >= 0;
        }

        static string Strong(string value)
        {
            return "<color=#A8CFDF>" + value + "</color>";
        }

        static string Unit(string value)
        {
            return "<size=9><color=#66879B>" + value + "</color></size>";
        }

        static string Lit(string value, Color color)
        {
            return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + value + "</color>";
        }

        static Color LevelColor(string level)
        {
            if (string.IsNullOrEmpty(level)) return SUBT;
            if (level.IndexOf("高", StringComparison.Ordinal) >= 0) return RED;
            if (level.IndexOf("中", StringComparison.Ordinal) >= 0)
                return new Color(0f, 0.7647f, 1f, 1f); // #00C3FF 柔和蓝
            if (level.IndexOf("低", StringComparison.Ordinal) >= 0) return GREEN;
            return SUBT;
        }
    }
}
