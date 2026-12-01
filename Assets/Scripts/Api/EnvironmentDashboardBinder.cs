using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    // 安环能耗大屏运行时绑定（仅运行时使用，不改场景）。
    /// <summary>
    /// Canvas main5（安环能耗）运行时数据绑定：
    /// 拉取 /api/environment/dashboard，把统计块、柱图、构成、环比、数据表、
    /// 七日能耗折线、左侧安环态势与环保设施全部改成接口数据。
    ///
    /// 柱高/填充条尺寸会同步写回 Main5Dashboard.finalSize，
    /// 避免入场动画和切页动画把新尺寸还原成场景里的旧值。
    /// </summary>
    [DisallowMultipleComponent]
    public class EnvironmentDashboardBinder : MonoBehaviour
    {
        const float MAIN_PB = 196f;
        const float MAIN_PLOT_H = 162f;
        const float MIX_W = 519.95f;
        const float CHANGE_PLOT_W = 342f;
        const float BULLET_TRACK_W = 423.75f;
        const float ENERGY_MIN = 17000f;
        const float ENERGY_MAX = 20000f;
        const float ENERGY_W = 468f;
        const float ENERGY_H = 126f;

        static readonly Color GREEN = new Color(0.435f, 0.890f, 0.608f, 1f);
        static readonly Color RED = new Color(1f, 0.42f, 0.494f, 1f);
        static readonly Color WARN = new Color(1f, 0.694f, 0.231f, 1f);
        static readonly Color ENERGY_LINE = new Color(0.435f, 0.827f, 1f, 1f);

        sealed class BarItem
        {
            public string name;
            public float now;
            public float prev;

            public float Pct
            {
                get { return prev > 0f ? (now - prev) / prev * 100f : 0f; }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            Transform canvas = DashboardBindUtil.FindCanvas("Canvas main5");
            if (canvas == null) return;
            if (canvas.GetComponentInChildren<EnvironmentDashboardBinder>(true) != null) return;

            canvas.gameObject.AddComponent<EnvironmentDashboardBinder>();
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
                    EnvironmentDashboardRoot root = EnvironmentDashboardApi.Load();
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
                    Debug.LogWarning("[EnvironmentDashboard] 绑定失败：" + e.Message);
                }
                // 数据还没到时 1 秒后重试，拿到后按 10 秒刷新
                yield return new WaitForSecondsRealtime(hasData ? 10f : 1f);
            }
        }

        // ================================================================ 入口

        void Apply(EnvironmentDashboardRoot root)
        {
            Transform canvas = DashboardBindUtil.FindCanvas("Canvas main5");
            if (canvas == null)
            {
                Debug.LogWarning("[EnvironmentDashboard] 找不到 Canvas main5，跳过绑定。");
                return;
            }

            Main5Dashboard dash = canvas.GetComponentInChildren<Main5Dashboard>(true);

            Transform left = DashboardBindUtil.FindChildRecursive(canvas, "Canvas left5");
            Transform leftRoot = left != null ? left : canvas;

            Transform card1 = FindCard(leftRoot, "mTileK");
            Transform card2 = FindCard(leftRoot, "mEnergyMask");
            Transform card3 = FindCard(leftRoot, "mFacName");

            List<EnvironmentSection> sections = SortedSections(root);

            ApplyChrome(canvas, root, sections);
            ApplySafety(card1, root, dash);
            ApplyEnergy(card2, root, dash);
            ApplyFacilities(card3, root);
            ApplyPages(canvas, dash, root, sections);

            int alerts = root.alerts != null ? root.alerts.Length : 0;
            SetSubtitle(canvas,
                alerts > 0 ? "环保告警 " + alerts + " 项" : "环保达标 · 无告警");
        }

        static void SetSubtitle(Transform page, string content)
        {
            Transform t = DashboardBindUtil.FindChildRecursive(page, "__PageSubtitle");
            if (t == null) return;

            UnityEngine.UI.Text text = t.GetComponent<UnityEngine.UI.Text>();
            if (text != null) text.text = content;
        }

        static Transform FindCard(Transform root, string marker)
        {
            Transform found = DashboardBindUtil.FindChildRecursive(root, marker);
            if (found == null) return null;

            Transform t = found;
            while (t.parent != null && t.parent != root) t = t.parent;
            return t;
        }

        // ================================================================ 顶栏 / 页脚

        static void ApplyChrome(Transform canvas, EnvironmentDashboardRoot root,
            List<EnvironmentSection> sections)
        {
            float deviceTotal = 0f;
            for (int i = 0; i < sections.Count; i++)
            {
                deviceTotal += sections[i].device_total;
            }

            DashboardBindUtil.SetText(canvas, "mHeadLeft",
                DashboardBindUtil.Plain0(deviceTotal) + " 台设备 · " +
                sections.Count.ToString(CultureInfo.InvariantCulture) + " 大工段");

            DashboardBindUtil.SetText(canvas, "mHeadRight", "数据更新 " + PrettyTime(root.generated_at));

            EnvironmentEnergyTrend[] trend = root.energy_trend;
            if (trend != null && trend.Length > 0)
            {
                DashboardBindUtil.SetText(canvas, "mFooterR",
                    "统计周期 " + DateOnly(trend[0].stat_date) + " 至 " +
                    DateOnly(trend[trend.Length - 1].stat_date));
            }
        }

        // ================================================================ 左 01 安环态势

        static void ApplySafety(Transform card, EnvironmentDashboardRoot root, Main5Dashboard dash)
        {
            if (card == null) return;

            EnvironmentEnv env = root.env != null ? root.env : new EnvironmentEnv();
            EnvironmentPlant plant = root.plant != null ? root.plant : new EnvironmentPlant();

            List<Transform> keys = DashboardBindUtil.CollectNamed(card, "mTileK");
            List<Transform> values = DashboardBindUtil.CollectNamed(card, "mTileV");
            List<Transform> units = DashboardBindUtil.CollectNamed(card, "mTileVU");
            List<Transform> states = DashboardBindUtil.CollectNamed(card, "mTileOk");

            DashboardBindUtil.SortByScreenPosition(keys);
            DashboardBindUtil.SortByScreenPosition(values);
            DashboardBindUtil.SortByScreenPosition(units);
            DashboardBindUtil.SortByScreenPosition(states);

            for (int i = 0; i < keys.Count; i++)
            {
                Text key = keys[i].GetComponent<Text>();
                if (key == null) continue;

                string label = key.text ?? "";
                string value = null;
                string unit = null;
                string state = null;
                bool warn = false;

                if (Contains(label, "粉尘"))
                {
                    value = DashboardBindUtil.Fix2(env.dust_tsp);
                    unit = "mg/m³";
                    warn = env.dust_index > 80f;
                    state = warn ? "预警" : "达标";
                }
                else if (Contains(label, "噪声") || Contains(label, "噪音"))
                {
                    value = DashboardBindUtil.Fix1(env.noise_db);
                    unit = "dB(A)";
                    warn = env.noise_index > 80f;
                    state = warn ? "预警" : "达标";
                }
                else if (Contains(label, "臭气"))
                {
                    value = DashboardBindUtil.Fix1(env.odor_value);
                    unit = "无量纲";
                    warn = env.odor_index > 80f;
                    state = warn ? "预警" : "达标";
                }
                else if (Contains(label, "隐患"))
                {
                    value = DashboardBindUtil.Plain0(env.safety_incidents);
                    unit = "项";
                    warn = env.safety_incidents > 0f;
                    state = warn ? "预警" : "正常";
                }

                if (value == null) continue;

                if (i < values.Count)
                {
                    Text v = values[i].GetComponent<Text>();
                    if (v != null) v.text = value;
                }
                if (i < units.Count)
                {
                    Text u = units[i].GetComponent<Text>();
                    if (u != null) u.text = unit;
                    if (i < values.Count) DashboardBindUtil.AlignUnit(values[i].GetComponent<Text>(), u);
                }
                if (i < states.Count)
                {
                    Text s = states[i].GetComponent<Text>();
                    if (s != null)
                    {
                        s.text = state;
                        s.color = warn ? WARN : GREEN;
                    }
                }
            }

            // 三条占标率填充条：粉尘 / 噪声 / 臭气
            float[] indexes = { env.dust_index, env.noise_index, env.odor_index };
            List<Transform> bulletValues = DashboardBindUtil.CollectNamed(card, "mBulletV");
            DashboardBindUtil.SortByScreenPosition(bulletValues);

            for (int i = 0; i < 3; i++)
            {
                float pct = Mathf.Clamp01(indexes[i] / 100f);
                UIRoundRect fill = DashboardBindUtil.FindComponent<UIRoundRect>(card, "mBulletFill" + i);
                if (fill != null)
                {
                    Vector2 size = new Vector2(BULLET_TRACK_W * pct, fill.rectTransform.sizeDelta.y);
                    if (dash != null) dash.SyncLayoutSize(fill.rectTransform, size);
                    else fill.rectTransform.sizeDelta = size;

                    fill.color2 = indexes[i] > 80f ? WARN : new Color(0.435f, 0.827f, 1f, 1f);
                    fill.Refresh();
                }

                if (i < bulletValues.Count)
                {
                    Text v = bulletValues[i].GetComponent<Text>();
                    if (v != null)
                    {
                        v.text = DashboardBindUtil.Pct0(indexes[i]);
                        v.color = indexes[i] > 80f ? WARN : new Color(0.902f, 0.965f, 1f, 1f);
                    }
                }
            }

            DashboardBindUtil.SetText(card, "mFoot1",
                "本月用水 <color=#E6F6FF>" + DashboardBindUtil.Fix1(plant.month_water_ton) + "</color> t");
            DashboardBindUtil.SetText(card, "mFoot2",
                "废水 <color=#E6F6FF>" + DashboardBindUtil.Fix1(env.external_discharge_ton) + "</color> 外排");
            DashboardBindUtil.SetText(card, "mFoot3",
                "固废合规处置 <color=#E6F6FF>" + DashboardBindUtil.Fix1(env.solid_waste_compliance) + "%</color>");
        }

        // ================================================================ 左 02 能耗趋势

        static void ApplyEnergy(Transform card, EnvironmentDashboardRoot root, Main5Dashboard dash)
        {
            if (card == null) return;

            List<EnvironmentEnergyTrend> list = new List<EnvironmentEnergyTrend>();
            if (root.energy_trend != null)
                for (int i = 0; i < root.energy_trend.Length; i++)
                    if (root.energy_trend[i] != null) list.Add(root.energy_trend[i]);

            list.Sort(delegate(EnvironmentEnergyTrend a, EnvironmentEnergyTrend b)
            {
                return string.CompareOrdinal(a.stat_date, b.stat_date);
            });

            int n = Mathf.Min(7, list.Count);
            if (n < 2) return;
            list = list.GetRange(list.Count - n, n);

            List<Vector2> nodes = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                float y01 = Mathf.Clamp01((list[i].electricity_kwh - ENERGY_MIN) / (ENERGY_MAX - ENERGY_MIN));
                nodes.Add(new Vector2(i / (float)(n - 1), y01));
            }

            List<Vector2> curve = DashboardBindUtil.SampleSmoothCurve(nodes, 20);

            Main5AreaGraphic area = DashboardBindUtil.FindComponent<Main5AreaGraphic>(card, "mEnergyArea");
            if (area != null)
                area.SetData(curve,
                    new Color(0.435f, 0.827f, 1f, 0.30f),
                    new Color(0.435f, 0.827f, 1f, 0.02f));

            UILineGraphic line = DashboardBindUtil.FindComponent<UILineGraphic>(card, "mEnergyLine");
            if (line != null) line.SetData(curve, 2f, 0f, ENERGY_LINE);

            for (int i = 0; i < 7; i++)
            {
                Transform dot = DashboardBindUtil.FindChildRecursive(card, "mEnergyDot" + i);
                RectTransform rt = dot as RectTransform;
                if (rt == null) continue;

                if (i >= n)
                {
                    DashboardBindUtil.SetActive(rt, false);
                    continue;
                }

                rt.anchoredPosition = new Vector2(nodes[i].x * ENERGY_W, -(1f - nodes[i].y) * ENERGY_H);
            }

            List<Transform> xLabels = DashboardBindUtil.CollectNamed(card, "mEnergyX");
            DashboardBindUtil.SortByScreenPosition(xLabels);
            for (int i = 0; i < xLabels.Count && i < n; i++)
            {
                Text t = xLabels[i].GetComponent<Text>();
                if (t != null) t.text = DashboardBindUtil.ShortDate(list[i].stat_date);
            }
            for (int i = n; i < xLabels.Count; i++)
                DashboardBindUtil.SetActive(xLabels[i], false);

            Text mark = DashboardBindUtil.FindText(card, "mEnergyMark");
            if (mark != null)
            {
                float lastY = nodes[n - 1].y;
                mark.text = DashboardBindUtil.Int0(list[n - 1].electricity_kwh);

                Vector2 pos = mark.rectTransform.anchoredPosition;
                float pointTop = 26.5f + (1f - lastY) * ENERGY_H;
                pos.y = -Mathf.Max(0f, pointTop - 25f);
                mark.rectTransform.anchoredPosition = pos;
            }

            if (dash != null)
            {
                string[] days = new string[n];
                float[] values = new float[n];
                for (int i = 0; i < n; i++)
                {
                    days[i] = DashboardBindUtil.ShortDate(list[i].stat_date);
                    values[i] = list[i].electricity_kwh;
                }

                Main5EnergyData data = new Main5EnergyData();
                data.days = days;
                data.values = values;
                dash.energy = data;
            }

            EnvironmentPlant plant = root.plant != null ? root.plant : new EnvironmentPlant();
            float mom = plant.mom != null ? plant.mom.electricity : 0f;

            DashboardBindUtil.SetText(card, "mFoot1",
                "本月累计 <color=#E6F6FF>" + DashboardBindUtil.Int0(plant.month_electricity_kwh) + "</color> kWh");
            DashboardBindUtil.SetText(card, "mFoot2",
                "环比 <color=#E6F6FF>" + DashboardBindUtil.Signed1(mom) + "%</color>");
            DashboardBindUtil.SetText(card, "mFoot3",
                "本月能耗 <color=#E6F6FF>" + DashboardBindUtil.Fix1(plant.month_energy_tce) + "</color> tce");
        }

        // ================================================================ 左 03 环保设施

        static void ApplyFacilities(Transform card, EnvironmentDashboardRoot root)
        {
            if (card == null || root.facilities == null) return;

            List<Transform> names = DashboardBindUtil.CollectNamed(card, "mFacName");
            List<Transform> tags = DashboardBindUtil.CollectNamed(card, "mFacTagTx");
            List<Transform> metas = DashboardBindUtil.CollectNamed(card, "mFacMeta");
            List<Transform> dots = DashboardBindUtil.CollectNamed(card, "mFacDot");

            DashboardBindUtil.SortByScreenPosition(names);
            DashboardBindUtil.SortByScreenPosition(tags);
            DashboardBindUtil.SortByScreenPosition(metas);
            DashboardBindUtil.SortByScreenPosition(dots);

            int n = Mathf.Min(root.facilities.Length, names.Count);
            int running = 0;
            int alarms = 0;

            for (int i = 0; i < root.facilities.Length; i++)
            {
                EnvironmentFacility f = root.facilities[i];
                if (f == null) continue;
                if (f.running > 0.5f) running++;
                alarms += Mathf.RoundToInt(f.alarm_count);
            }

            for (int i = 0; i < n; i++)
            {
                EnvironmentFacility f = root.facilities[i];
                if (f == null) continue;
                bool run = f.running > 0.5f;

                if (i < names.Count)
                {
                    Text t = names[i].GetComponent<Text>();
                    if (t != null) t.text = DashboardBindUtil.Truncate(f.facility_name, 22);
                }
                if (i < tags.Count)
                {
                    Text t = tags[i].GetComponent<Text>();
                    if (t != null)
                    {
                        t.text = run ? "运行" : "停机";
                        t.color = run ? GREEN : RED;
                    }
                }
                if (i < metas.Count)
                {
                    Text t = metas[i].GetComponent<Text>();
                    if (t != null) t.text = "告警 " + DashboardBindUtil.Plain0(f.alarm_count);
                }
                if (i < dots.Count)
                {
                    UIRoundRect dot = dots[i].GetComponent<UIRoundRect>();
                    if (dot != null)
                    {
                        dot.color = run ? GREEN : RED;
                        dot.Refresh();
                    }
                }
            }

            DashboardBindUtil.SetText(card, "mNote",
                root.facilities.Length.ToString(CultureInfo.InvariantCulture) + " 套在线 · " +
                running.ToString(CultureInfo.InvariantCulture) + " 套运行");

            EnvironmentEnv env = root.env != null ? root.env : new EnvironmentEnv();
            DashboardBindUtil.SetText(card, "mFoot1",
                "设施运行率 <color=#E6F6FF>" + DashboardBindUtil.Fix1(env.facility_running_rate) + "%</color>");
            DashboardBindUtil.SetText(card, "mFoot2",
                "本月告警 <color=#E6F6FF>" + DashboardBindUtil.Plain0(env.facility_month_alarm) + "</color> 次");
            if (alarms > 0)
            {
                DashboardBindUtil.SetText(card, "mFoot2",
                    "本月告警 <color=#E6F6FF>" + alarms.ToString(CultureInfo.InvariantCulture) + "</color> 次");
            }
        }

        // ================================================================ 右侧 6 个页面

        static void ApplyPages(Transform canvas, Main5Dashboard dash,
            EnvironmentDashboardRoot root, List<EnvironmentSection> sections)
        {
            Transform[] pages = ResolvePages(canvas, dash);
            if (pages.Length == 0)
            {
                Debug.LogWarning("[EnvironmentDashboard] 未找到 main5 页面节点，图表未更新。");
                // 页节点找不到时，图表本身仍可悬停：用全厂数据绑定一次
                BindAllHovers(canvas, root, sections, new Transform[0], new List<BarItem>[0]);
                return;
            }

            if (dash != null && (dash.pageData == null || dash.pageData.Length < pages.Length))
                dash.pageData = new Main5PageData[pages.Length];

            List<BarItem>[] pageItems = new List<BarItem>[pages.Length];

            for (int p = 0; p < pages.Length; p++)
            {
                Transform page = pages[p];
                if (page == null) continue;

                EnvironmentSection section = p >= 1 && p - 1 < sections.Count ? sections[p - 1] : null;
                if (p >= 1 && section == null) continue;

                List<BarItem> items = BuildItems(root, section, p);
                pageItems[p] = items;

                ApplyStats(page, root, section, p);
                ApplyFault(page, root, section, p);
                ApplyMainChart(page, items, dash);
                ApplyMix(page, items);
                ApplyChange(page, items);
                ApplyTable(page, items, p);

                if (dash != null) dash.pageData[p] = ToPageData(items);
            }

            BindAllHovers(canvas, root, sections, pages, pageItems);
        }

        /// <summary>给右面板卡片的 bc/bp/sh/mcFill 挂真实数据的整卡悬停层。</summary>
        /// <summary>扫描整个 Canvas right5，给每张卡片的 bc/bp/sh/mcFill 挂上真实数据的整卡悬停层。</summary>
        static ChartTooltip hoverTooltip;

        static void BindAllHovers(Transform canvas, EnvironmentDashboardRoot root,
            List<EnvironmentSection> sections, Transform[] pages, List<BarItem>[] pageItems)
        {
            Transform right = DashboardBindUtil.FindChildRecursive(canvas, "Canvas right5");
            if (right == null) return;

            Font font = DashboardTablesController.LoadBuiltinFont();

            // 提示框只建一次：在根 Canvas 下全量扫描非常耗时，每次刷新都扫会卡顿
            if (hoverTooltip == null)
            {
                Canvas selfCanvas = canvas.GetComponent<Canvas>();
                Canvas rootCanvas = selfCanvas != null ? selfCanvas.rootCanvas : null;
                RectTransform host = rootCanvas != null ? rootCanvas.transform as RectTransform : right as RectTransform;

                hoverTooltip = DashboardChartFactory.EnsureTooltip(host, font);
                if (hoverTooltip == null) return;

                Canvas overlay = hoverTooltip.GetComponent<Canvas>();
                if (overlay == null) overlay = hoverTooltip.gameObject.AddComponent<Canvas>();
                overlay.overrideSorting = true;
                overlay.sortingOrder = 32760;
                hoverTooltip.transform.SetAsLastSibling();
            }

            ChartTooltip tooltip = hoverTooltip;

            Dictionary<Transform, DataHoverZone> zones = new Dictionary<Transform, DataHoverZone>();
            int bound = 0;

            List<BarItem> fallbackItems = pageItems.Length > 0 ? pageItems[0] : BuildItems(root, null, 0);
            if (fallbackItems == null || fallbackItems.Count == 0) return;

            Transform[] all = right.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform el = all[i];
                if (el == null) continue;
                if (!System.Text.RegularExpressions.Regex.IsMatch(el.name, @"^(bc|bp|sh|mcFill)\d+$")) continue;

                int pageIndex = PageIndexOf(el, pages);
                List<BarItem> items = pageIndex >= 0 && pageItems.Length > 0 && pageItems[pageIndex] != null
                    ? pageItems[pageIndex] : fallbackItems;
                if (items == null || items.Count == 0) continue;

                EnvironmentSection section = pageIndex >= 1 && pageIndex - 1 < sections.Count ? sections[pageIndex - 1] : null;
                string content = ContentFor(el.name, items, section, root);
                if (string.IsNullOrEmpty(content)) continue;

                // 命中层只覆盖图表卡片，避免整页透明层拦截按钮点击
                Transform hostPage = CardOf(el);
                if (hostPage == null) hostPage = pageIndex >= 0 ? pages[pageIndex] : right;
                if (hostPage == null) continue;

                DataHoverZone zone;
                if (!zones.TryGetValue(hostPage, out zone))
                {
                    zone = DataHoverZone.Bind(hostPage, tooltip);
                    if (zone == null) continue;
                    zones[hostPage] = zone;
                }

                zone.elements.Add(el as RectTransform);
                zone.contents.Add(content);
                bound++;
            }

            Debug.Log("[EnvironmentDashboard] 悬停层绑定元素 " + bound + " 个，页面 " + zones.Count + " 层");
        }

        static int PageIndexOf(Transform el, Transform[] pages)
        {
            Transform t = el;
            for (int depth = 0; depth < 10 && t != null; depth++)
            {
                for (int p = 0; p < pages.Length; p++)
                    if (pages[p] == t) return p;
                t = t.parent;
            }
            return -1;
        }

        static string ContentFor(string name, List<BarItem> items, EnvironmentSection section, EnvironmentDashboardRoot root)
        {
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(name, @"^(bc|bp|sh|mcFill)(\d+)$");
            if (!m.Success) return null;

            string kind = m.Groups[1].Value;
            int index = int.Parse(m.Groups[2].Value);

            if (kind == "mcFill")
            {
                EnvironmentPlant plant = root != null ? root.plant : null;
                float total = 0f;
                for (int i = 0; i < items.Count; i++) total += Mathf.Max(0f, items[i].now);

                float electricity = section != null ? section.month_electricity_kwh : (plant != null ? plant.month_electricity_kwh : total);
                float eLast = section != null ? section.last_month_electricity_kwh : (plant != null ? plant.last_month_electricity_kwh : 0f);
                float water = section != null ? section.month_water_ton : (plant != null ? plant.month_water_ton : 0f);
                float wLast = section != null ? section.last_month_water_ton : (plant != null ? plant.last_month_water_ton : 0f);
                float gas = section != null ? section.month_gas_m3 : (plant != null ? plant.month_gas_m3 : 0f);
                float gLast = section != null ? section.last_month_gas_m3 : (plant != null ? plant.last_month_gas_m3 : 0f);

                if (index == 0) return "用电\n本月 " + K(electricity) + " kWh\n环比 " + Mom(electricity, eLast);
                if (index == 1) return "用水\n本月 " + DashboardBindUtil.Fix1(water) + " t\n环比 " + Mom(water, wLast);
                if (index == 2) return "用气\n本月 " + K(gas) + " m³\n环比 " + Mom(gas, gLast);
                return "综合能耗\n本月用电 " + K(electricity) + " kWh";
            }

            if (index >= items.Count) return null;

            BarItem item = items[index];
            float sum = 0f;
            for (int i = 0; i < items.Count; i++) sum += Mathf.Max(0f, items[i].now);
            string share = sum > 0.01f ? (Mathf.Max(0f, item.now) / sum * 100f).ToString("0.0") + "%" : "—";

            if (kind == "bc" || kind == "bp")
            {
                return item.name + "\n" +
                       "本月 " + K(item.now) + " kWh\n" +
                       "上月 " + K(item.prev) + " kWh\n" +
                       "环比 " + Mom(item.now, item.prev);
            }

            return item.name + "\n占比 " + share + "\n本月 " + K(item.now) + " kWh";
        }

        static Transform CardOf(Transform el)
        {
            Transform t = el;
            for (int i = 0; i < 8 && t != null; i++)
            {
                if (t.name.StartsWith("Image") || t.name.StartsWith("Card")) return t;
                t = t.parent;
            }
            return null;
        }

        static string K(float value)
        {
            if (Mathf.Abs(value) >= 1000f) return (value / 1000f).ToString("0.0") + "k";
            return value.ToString("0");
        }

        static string Mom(float now, float prev)
        {
            if (Mathf.Abs(prev) < 0.01f) return "—";
            return ((now - prev) / prev * 100f).ToString("+0.0;-0.0") + "%";
        }

        static Transform[] ResolvePages(Transform canvas, Main5Dashboard dash)
        {
            if (dash != null && dash.pageRoots != null && dash.pageRoots.Length > 0)
            {
                Transform[] bound = new Transform[dash.pageRoots.Length];
                bool any = false;
                for (int i = 0; i < dash.pageRoots.Length; i++)
                {
                    if (dash.pageRoots[i] == null) continue;
                    bound[i] = dash.pageRoots[i].transform;
                    any = true;
                }
                if (any) return bound;
            }

            Transform right = DashboardBindUtil.FindChildRecursive(canvas, "Canvas right5");
            Transform root = right != null ? right : canvas;

            List<Transform> pages = new List<Transform>();
            for (int i = 1; i <= 10; i++)
            {
                Transform t = DashboardBindUtil.FindChildRecursive(root, "Image" + i);
                if (t == null) continue;
                if (DashboardBindUtil.FindChildRecursive(t, "mStatK0") == null) continue;
                pages.Add(t);
            }
            return pages.ToArray();
        }

        static List<BarItem> BuildItems(EnvironmentDashboardRoot root,
            EnvironmentSection section, int pageIndex)
        {
            List<BarItem> items = new List<BarItem>();

            if (pageIndex == 0)
            {
                if (root.sections == null) return items;
                for (int i = 0; i < root.sections.Length; i++)
                {
                    EnvironmentSection s = root.sections[i];
                    if (s == null) continue;
                    BarItem item = new BarItem();
                    item.name = s.section_name ?? "";
                    item.now = s.month_electricity_kwh;
                    item.prev = s.last_month_electricity_kwh;
                    items.Add(item);
                }
                return items;
            }

            if (section != null && root.device_energy != null)
            {
                for (int i = 0; i < root.device_energy.Length; i++)
                {
                    EnvironmentDeviceEnergy d = root.device_energy[i];
                    if (d == null) continue;
                    if (d.section_id != section.section_id &&
                        d.section_name != section.section_name) continue;

                    BarItem item = new BarItem();
                    item.name = d.device_group ?? "";
                    item.now = d.kwh;
                    item.prev = d.last_month_kwh;
                    items.Add(item);
                }
            }

            if (items.Count == 0 && section != null)
            {
                BarItem item = new BarItem();
                item.name = section.section_name ?? "";
                item.now = section.month_electricity_kwh;
                item.prev = section.last_month_electricity_kwh;
                items.Add(item);
            }

            return items;
        }

        // ---------------------------------------------------------------- 六项统计

        static void ApplyStats(Transform page, EnvironmentDashboardRoot root,
            EnvironmentSection section, int pageIndex)
        {
            EnvironmentEnv env = root.env != null ? root.env : new EnvironmentEnv();
            EnvironmentPlant plant = root.plant != null ? root.plant : new EnvironmentPlant();

            float deviceTotal = 0f;
            float runningTotal = 0f;
            if (root.sections != null)
                for (int i = 0; i < root.sections.Length; i++)
                {
                    if (root.sections[i] == null) continue;
                    deviceTotal += root.sections[i].device_total;
                    runningTotal += root.sections[i].running_devices;
                }

            for (int i = 0; i < 6; i++)
            {
                Text key = DashboardBindUtil.FindText(page, "mStatK" + i);
                if (key == null) continue;
                string label = key.text ?? "";

                bool has = false;
                float value = 0f;
                string unit = "";

                if (Contains(label, "设备总数"))
                {
                    value = section != null ? section.device_total : deviceTotal;
                    unit = "台";
                    has = true;
                }
                else if (Contains(label, "运行"))
                {
                    value = section != null ? section.running_devices : runningTotal;
                    unit = "台";
                    has = true;
                }
                else if (Contains(label, "用水"))
                {
                    value = section != null ? section.month_water_ton : plant.month_water_ton;
                    unit = "t";
                    has = true;
                }
                else if (Contains(label, "用电") || Contains(label, "电耗"))
                {
                    value = section != null ? section.month_electricity_kwh : plant.month_electricity_kwh;
                    unit = "kWh";
                    has = true;
                }
                else if (Contains(label, "天然气") || Contains(label, "燃气"))
                {
                    value = section != null ? section.month_gas_m3 : plant.month_gas_m3;
                    unit = "m³";
                    has = true;
                }
                else if (Contains(label, "粉尘"))
                {
                    value = section != null ? section.dust_tsp : env.dust_tsp;
                    unit = "mg/m³";
                    has = true;
                }
                else if (Contains(label, "噪声") || Contains(label, "噪音"))
                {
                    value = section != null ? section.noise_db : env.noise_db;
                    unit = "dB(A)";
                    has = true;
                }
                else if (Contains(label, "臭气"))
                {
                    value = env.odor_value;
                    unit = "无量纲";
                    has = true;
                }
                else if (Contains(label, "隐患"))
                {
                    value = env.safety_incidents;
                    unit = "项";
                    has = true;
                }

                // 总览页的统计块固定对应六项核心指标，标签对不上时按位置兜底
                if (!has && pageIndex == 0)
                {
                    switch (i)
                    {
                        case 0: value = deviceTotal; unit = "台"; has = true; break;
                        case 1: value = runningTotal; unit = "台"; has = true; break;
                        case 2: value = plant.month_electricity_kwh; unit = "kWh"; has = true; break;
                        case 3: value = plant.month_gas_m3; unit = "m³"; has = true; break;
                        case 4: value = env.dust_tsp; unit = "mg/m³"; has = true; break;
                        case 5: value = env.noise_db; unit = "dB(A)"; has = true; break;
                    }
                }

                if (!has) continue;

                Text valueText = DashboardBindUtil.FindText(page, "mStatV" + i);
                if (valueText == null) continue;
                valueText.text = FormatValue(value, unit);

                Text unitText = DashboardBindUtil.FindText(page, "mStatV" + i + "U");
                if (unitText != null)
                {
                    unitText.text = unit;
                    DashboardBindUtil.AlignUnit(valueText, unitText);
                }
            }
        }

        static string FormatValue(float value, string unit)
        {
            if (unit == "mg/m³") return DashboardBindUtil.Fix2(value);
            if (unit == "dB(A)") return DashboardBindUtil.Fix1(value);
            if (unit == "kWh" || unit == "m³") return DashboardBindUtil.Int0(value);
            if (unit == "t") return DashboardBindUtil.Fix1(value);
            if (unit == "台" || unit == "项" || unit == "次" || unit == "套")
                return DashboardBindUtil.Plain0(value);
            return DashboardBindUtil.Fix1(value);
        }

        // ---------------------------------------------------------------- 故障条 / 告警

        static void ApplyFault(Transform page, EnvironmentDashboardRoot root,
            EnvironmentSection section, int pageIndex)
        {
            EnvironmentAlert best = null;
            if (root.alerts != null)
            {
                for (int i = 0; i < root.alerts.Length; i++)
                {
                    EnvironmentAlert a = root.alerts[i];
                    if (a == null) continue;

                    if (section != null &&
                        a.section_id != section.section_id &&
                        a.section_name != section.section_name) continue;

                    best = a;   // 接口按时间倒序，取第一条匹配的
                    break;
                }

                if (best == null && root.alerts.Length > 0) best = root.alerts[0];
            }

            DashboardBindUtil.SetText(page, "mFaultTagText",
                pageIndex == 0 ? "全厂故障报警" : "工段报警");

            if (best == null)
            {
                DashboardBindUtil.SetText(page, "mFaultDevice", "暂无异常");
                DashboardBindUtil.SetText(page, "mFaultStatusText", "正常");
                DashboardBindUtil.SetText(page, "mFaultTime", "");
                DashboardBindUtil.SetText(page, "mFaultDesc", "当前无未处理告警，设备运行正常");
            }
            else
            {
                DashboardBindUtil.SetText(page, "mFaultDevice", best.device_name ?? "—");
                DashboardBindUtil.SetText(page, "mFaultStatusText", best.status ?? "未处理");
                DashboardBindUtil.SetText(page, "mFaultTime", best.alert_time ?? "");
                DashboardBindUtil.SetText(page, "mFaultDesc",
                    DashboardBindUtil.Truncate((best.title ?? "") + " · " + (best.description ?? ""), 42));
            }

            // 若页面里另有 4 条告警列表（mAlerts0..3），一并填充
            if (root.alerts != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    Text t = DashboardBindUtil.FindText(page, "mAlerts" + i);
                    if (t == null) continue;
                    if (i < root.alerts.Length && root.alerts[i] != null)
                    {
                        EnvironmentAlert a = root.alerts[i];
                        t.text = (a.title ?? "") + " · " + (a.description ?? "") + " · " + (a.alert_time ?? "");
                    }
                    else
                    {
                        t.text = "暂无告警";
                    }
                }
            }
        }

        // ---------------------------------------------------------------- 主柱图

        static void ApplyMainChart(Transform page, List<BarItem> items, Main5Dashboard dash)
        {
            int capacity = 0;
            for (int i = 0; i < 12; i++)
                if (DashboardBindUtil.FindChildRecursive(page, "mBarNow" + i) != null) capacity = i + 1;

            int n = Mathf.Min(items.Count, capacity);
            if (capacity == 0) return;

            float maxValue = 1f;
            for (int i = 0; i < n; i++)
            {
                maxValue = Mathf.Max(maxValue, items[i].now);
                maxValue = Mathf.Max(maxValue, items[i].prev);
            }

            List<Transform> ticks = DashboardBindUtil.CollectNamed(page, "mMainTick");
            List<Transform> splits = DashboardBindUtil.CollectNamed(page, "mMainSplit");
            SortByLocalY(ticks);
            SortByLocalY(splits);

            float xMax;
            float step;
            int intervals = ComputeAxis(maxValue, ticks.Count, out xMax, out step);

            for (int k = 0; k < ticks.Count; k++)
            {
                bool used = k <= intervals;
                DashboardBindUtil.SetActive(ticks[k], used);
                if (!used) continue;

                float v = step * k;
                float yTop = MAIN_PB - v / xMax * MAIN_PLOT_H;

                RectTransform rt = ticks[k] as RectTransform;
                if (rt != null) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -yTop + 8f);

                Text t = ticks[k].GetComponent<Text>();
                if (t != null)
                    t.text = v < 0.5f
                        ? "0"
                        : (v >= 1000f
                            ? (v / 1000f).ToString("0.#", CultureInfo.InvariantCulture) + "k"
                            : Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture));
            }

            for (int k = 0; k < splits.Count; k++)
            {
                bool used = k <= intervals;
                DashboardBindUtil.SetActive(splits[k], used);
                if (!used) continue;

                float v = step * k;
                float yTop = MAIN_PB - v / xMax * MAIN_PLOT_H;

                RectTransform rt = splits[k] as RectTransform;
                if (rt != null) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -yTop);
            }

            List<Text> categories = CollectCategoryLabels(page);

            for (int i = 0; i < capacity; i++)
            {
                RectTransform nowRt = DashboardBindUtil.FindChildRecursive(page, "mBarNow" + i) as RectTransform;
                RectTransform prevRt = DashboardBindUtil.FindChildRecursive(page, "mBarPrev" + i) as RectTransform;
                Text label = DashboardBindUtil.FindText(page, "mBarLabel" + i);
                Text cat = i < categories.Count ? categories[i] : null;

                bool used = i < n;
                DashboardBindUtil.SetActive(nowRt, used);
                DashboardBindUtil.SetActive(prevRt, used);
                DashboardBindUtil.SetActive(label, used);
                DashboardBindUtil.SetActive(cat, used);
                if (!used) continue;

                BarItem item = items[i];
                float nowH = Mathf.Max(1f, item.now / xMax * MAIN_PLOT_H);
                float prevH = Mathf.Max(1f, item.prev / xMax * MAIN_PLOT_H);

                SetBarHeight(nowRt, nowH, dash);
                SetBarHeight(prevRt, prevH, dash);

                if (label != null)
                {
                    label.text = DashboardBindUtil.BarValue(item.now);
                    Vector2 pos = label.rectTransform.anchoredPosition;
                    pos.y = -(MAIN_PB - nowH - 20f);
                    label.rectTransform.anchoredPosition = pos;
                }

                if (cat != null) cat.text = DashboardBindUtil.Truncate(item.name, 6);
            }
        }

        /// <summary>主柱图的横轴分类标签在预制体里同名（mMainCat），按屏幕 x 排序后逐根对应。</summary>
        static List<Text> CollectCategoryLabels(Transform page)
        {
            List<Text> list = new List<Text>();
            List<Transform> transforms = DashboardBindUtil.CollectNamed(page, "mMainCat");
            if (transforms.Count == 0) return list;

            transforms.Sort(delegate(Transform a, Transform b)
            {
                return a.position.x.CompareTo(b.position.x);
            });

            for (int i = 0; i < transforms.Count; i++)
            {
                Text t = transforms[i].GetComponent<Text>();
                if (t != null) list.Add(t);
            }
            return list;
        }

        static void SetBarHeight(RectTransform bar, float height, Main5Dashboard dash)
        {
            if (bar == null) return;
            Vector2 size = new Vector2(bar.sizeDelta.x, height);
            if (dash != null) dash.SyncLayoutSize(bar, size);
            else bar.sizeDelta = size;
        }

        static int ComputeAxis(float maxValue, int tickCount, out float xMax, out float step)
        {
            int intervals = Mathf.Max(1, tickCount - 1);
            float target = Mathf.Max(1f, maxValue * 1.05f);

            float raw = Mathf.Max(target / 5f, 0.0001f);
            float mag = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(raw)));
            float norm = raw / mag;
            float nice = norm <= 1f ? 1f : norm <= 2f ? 2f : norm <= 5f ? 5f : 10f;
            step = nice * mag;

            int want = Mathf.Max(1, Mathf.CeilToInt(target / step));
            if (tickCount < 2 || want > intervals)
            {
                xMax = target;
                step = xMax / intervals;
                return intervals;
            }

            xMax = step * want;
            return want;
        }

        static void SortByLocalY(List<Transform> list)
        {
            if (list == null) return;
            list.Sort(delegate(Transform a, Transform b)
            {
                RectTransform ra = a as RectTransform;
                RectTransform rb = b as RectTransform;
                float ya = ra != null ? ra.anchoredPosition.y : 0f;
                float yb = rb != null ? rb.anchoredPosition.y : 0f;
                return ya.CompareTo(yb);
            });
        }

        // ---------------------------------------------------------------- 电耗构成

        static void ApplyMix(Transform page, List<BarItem> items)
        {
            float total = 0f;
            for (int i = 0; i < items.Count; i++) total += items[i].now;

            float cursor = 0f;
            int segCapacity = 0;
            for (int i = 0; i < 12; i++)
                if (DashboardBindUtil.FindComponent<UIRoundRect>(page, "mMixSeg" + i) != null) segCapacity = i + 1;

            int legendCapacity = 0;
            for (int i = 0; i < 12; i++)
                if (DashboardBindUtil.FindText(page, "mMixLegendK" + i) != null) legendCapacity = i + 1;

            for (int i = 0; i < segCapacity; i++)
            {
                UIRoundRect seg = DashboardBindUtil.FindComponent<UIRoundRect>(page, "mMixSeg" + i);
                if (seg == null) continue;

                bool used = i < items.Count && total > 0f;
                float frac = used ? items[i].now / total : 0f;
                float width = frac * MIX_W;

                if (!used || width <= 0.6f)
                {
                    DashboardBindUtil.SetActive(seg, false);
                }
                else
                {
                    DashboardBindUtil.SetActive(seg, true);
                    seg.rectTransform.sizeDelta = new Vector2(width, seg.rectTransform.sizeDelta.y);
                    seg.rectTransform.anchoredPosition =
                        new Vector2(cursor, seg.rectTransform.anchoredPosition.y);
                    seg.Refresh();
                }
                cursor += width;
            }

            for (int i = 0; i < legendCapacity; i++)
            {
                Text key = DashboardBindUtil.FindText(page, "mMixLegendK" + i);
                Text value = DashboardBindUtil.FindText(page, "mMixLegendV" + i);

                bool used = i < items.Count && total > 0f;
                DashboardBindUtil.SetActive(key, used);
                DashboardBindUtil.SetActive(value, used);
                if (!used) continue;

                float pct = items[i].now / total * 100f;
                key.text = DashboardBindUtil.Truncate(items[i].name, 7);

                if (value != null)
                {
                    value.text = DashboardBindUtil.Pct1(pct);

                    Vector2 pos = value.rectTransform.anchoredPosition;
                    pos.x = key.rectTransform.anchoredPosition.x + key.preferredWidth + 3f;
                    value.rectTransform.anchoredPosition = pos;
                }
            }

            DashboardBindUtil.SetText(page, "mMixTotal",
                DashboardBindUtil.Int0(total) + " kWh");
        }

        // ---------------------------------------------------------------- 环比增幅

        static void ApplyChange(Transform page, List<BarItem> items)
        {
            List<BarItem> sorted = new List<BarItem>(items);
            sorted.Sort(delegate(BarItem a, BarItem b) { return b.Pct.CompareTo(a.Pct); });

            float maxAbs = 0f;
            for (int i = 0; i < sorted.Count; i++) maxAbs = Mathf.Max(maxAbs, Mathf.Abs(sorted[i].Pct));
            float axisMax = Mathf.Max(5.5f, maxAbs * 1.15f);

            int capacity = 0;
            for (int i = 0; i < 12; i++)
                if (DashboardBindUtil.FindText(page, "mChangeCat" + i) != null) capacity = i + 1;

            for (int i = 0; i < capacity; i++)
            {
                Text cat = DashboardBindUtil.FindText(page, "mChangeCat" + i);
                UIRoundRect fill = DashboardBindUtil.FindComponent<UIRoundRect>(page, "mChangeFill" + i);
                Text label = DashboardBindUtil.FindText(page, "mChangeLabel" + i);
                RectTransform track = DashboardBindUtil.FindChildRecursive(page, "mChangeTrack" + i) as RectTransform;

                bool used = i < sorted.Count;
                DashboardBindUtil.SetActive(cat, used);
                DashboardBindUtil.SetActive(fill, used);
                DashboardBindUtil.SetActive(label, used);
                DashboardBindUtil.SetActive(track, used);
                if (!used) continue;

                BarItem item = sorted[i];
                float pct = item.Pct;

                if (cat != null) cat.text = DashboardBindUtil.Truncate(item.name, 8);

                if (fill != null)
                {
                    float width = Mathf.Max(4f, Mathf.Clamp01(pct / axisMax) * CHANGE_PLOT_W);
                    fill.rectTransform.sizeDelta = new Vector2(width, fill.rectTransform.sizeDelta.y);
                    fill.Refresh();
                }

                if (label != null)
                {
                    label.text = DashboardBindUtil.Signed1(pct) + "%";
                    label.color = pct >= 0f
                        ? new Color(0.290f, 0.871f, 0.502f, 1f)
                        : new Color(1f, 0.541f, 0.604f, 1f);
                }
            }

            float totalNow = 0f;
            float totalPrev = 0f;
            for (int i = 0; i < items.Count; i++)
            {
                totalNow += items[i].now;
                totalPrev += items[i].prev;
            }
            float overall = totalPrev > 0f ? (totalNow - totalPrev) / totalPrev * 100f : 0f;

            DashboardBindUtil.SetText(page, "mChangeNote",
                "按增幅排序 · 整体 " + DashboardBindUtil.Signed1(overall) + "%");

            float newX = 124f + Mathf.Clamp01(overall / axisMax) * CHANGE_PLOT_W;

            List<Transform> avgParts = DashboardBindUtil.CollectPrefixed(page, "mChangeAvg");
            if (avgParts.Count > 0)
            {
                float oldX = float.MaxValue;
                for (int i = 0; i < avgParts.Count; i++)
                {
                    RectTransform rt = avgParts[i] as RectTransform;
                    if (rt != null) oldX = Mathf.Min(oldX, rt.anchoredPosition.x);
                }

                if (oldX < float.MaxValue)
                {
                    float delta = newX - oldX;
                    for (int i = 0; i < avgParts.Count; i++)
                    {
                        RectTransform rt = avgParts[i] as RectTransform;
                        if (rt == null) continue;
                        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x + delta, rt.anchoredPosition.y);
                    }
                }
            }
        }

        // ---------------------------------------------------------------- 数据表

        static void ApplyTable(Transform page, List<BarItem> items, int pageIndex)
        {
            int capacity = 0;
            for (int i = 0; i < 20; i++)
                if (DashboardBindUtil.FindText(page, "mTableName" + i) != null) capacity = i + 1;

            int n = Mathf.Min(items.Count, capacity);

            for (int i = 0; i < capacity; i++)
            {
                Text name = DashboardBindUtil.FindText(page, "mTableName" + i);
                Text now = DashboardBindUtil.FindText(page, "mTableNow" + i);
                Text prev = DashboardBindUtil.FindText(page, "mTablePrev" + i);
                Text pct = DashboardBindUtil.FindText(page, "mTablePct" + i);
                RectTransform line = DashboardBindUtil.FindChildRecursive(page, "mTableRowLine" + i) as RectTransform;

                bool used = i < n;
                DashboardBindUtil.SetActive(name, used);
                DashboardBindUtil.SetActive(now, used);
                DashboardBindUtil.SetActive(prev, used);
                DashboardBindUtil.SetActive(pct, used);
                DashboardBindUtil.SetActive(line, used);
                if (!used) continue;

                BarItem item = items[i];
                if (name != null) name.text = DashboardBindUtil.Truncate(item.name, 10);
                if (now != null) now.text = DashboardBindUtil.Int0(item.now);
                if (prev != null) prev.text = DashboardBindUtil.Int0(item.prev);
                if (pct != null)
                {
                    pct.text = DashboardBindUtil.Signed1(item.Pct) + "%";
                    pct.color = item.Pct >= 0f
                        ? new Color(1f, 0.812f, 0.525f, 1f)
                        : new Color(0.435f, 0.890f, 0.608f, 1f);
                }
            }

            float totalNow = 0f;
            float totalPrev = 0f;
            for (int i = 0; i < n; i++)
            {
                totalNow += items[i].now;
                totalPrev += items[i].prev;
            }
            float totalPct = totalPrev > 0f ? (totalNow - totalPrev) / totalPrev * 100f : 0f;

            DashboardBindUtil.SetText(page, "mTableFootNow", DashboardBindUtil.Int0(totalNow));
            DashboardBindUtil.SetText(page, "mTableFootPrev", DashboardBindUtil.Int0(totalPrev));
            DashboardBindUtil.SetText(page, "mTableFootPct", DashboardBindUtil.Signed1(totalPct) + "%");

            DashboardBindUtil.SetText(page, "mTableTitle",
                pageIndex == 0 ? "分工段电耗明细" : "分设备电耗明细");
        }

        static Main5PageData ToPageData(List<BarItem> items)
        {
            Main5PageData data = new Main5PageData();
            data.devices = new Main5DeviceInfo[items.Count];

            for (int i = 0; i < items.Count; i++)
            {
                Main5DeviceInfo info = new Main5DeviceInfo();
                info.name = items[i].name;
                info.now = items[i].now;
                info.prev = items[i].prev;
                data.devices[i] = info;
            }
            return data;
        }

        // ================================================================ 工具

        static List<EnvironmentSection> SortedSections(EnvironmentDashboardRoot root)
        {
            List<EnvironmentSection> list = new List<EnvironmentSection>();
            if (root.sections == null) return list;

            for (int i = 0; i < root.sections.Length; i++)
                if (root.sections[i] != null) list.Add(root.sections[i]);

            list.Sort(delegate(EnvironmentSection a, EnvironmentSection b)
            {
                int cmp = a.sort_order.CompareTo(b.sort_order);
                if (cmp != 0) return cmp;
                return string.CompareOrdinal(a.section_name, b.section_name);
            });
            return list;
        }

        static bool Contains(string source, string token)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(token, StringComparison.Ordinal) >= 0;
        }

        static string PrettyTime(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = raw.Replace('T', ' ').Trim();
            return s.Length >= 16 ? s.Substring(0, 16) : s;
        }

        static string DateOnly(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            return raw.Length >= 10 ? raw.Substring(0, 10) : raw;
        }
    }
}
