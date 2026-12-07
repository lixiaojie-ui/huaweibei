using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 右侧三个图表的悬停数据提示框。
    /// 不依赖场景里已有（已损坏）的 Tooltip 组件，运行时自己创建一个浮层。
    /// </summary>
    public class ChartHoverTooltipView : MonoBehaviour
    {
        RectTransform panel;
        Text label;
        Canvas canvas;
        RectTransform canvasRect;

        [Header("可调（订单表格等大尺寸提示用）")]
        public int fontSize = 12;
        public float panelWidth = 250f;
        public float lineHeight = 18f;

        public void Build(Canvas targetCanvas)
        {
            canvas = targetCanvas;
            canvasRect = targetCanvas.transform as RectTransform;

            panel = (RectTransform)transform;
            panel.anchorMin = new Vector2(0.5f, 0.5f);
            panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0f, 1f);
            panel.sizeDelta = new Vector2(panelWidth, 116f);
            gameObject.layer = targetCanvas.gameObject.layer;

            var background = gameObject.AddComponent<Image>();
            background.color = new Color(0.050f, 0.140f, 0.240f, 0.96f);
            background.raycastTarget = false;

            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.layer = gameObject.layer;
            textGo.transform.SetParent(transform, false);

            var textRect = (RectTransform)textGo.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(10f, 8f);
            textRect.offsetMax = new Vector2(-10f, -8f);

            label = textGo.AddComponent<Text>();
            label.font = LoadFont();
            label.fontSize = fontSize;
            label.color = new Color(0.905f, 0.950f, 0.980f);
            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.lineSpacing = 1.1f;

            gameObject.SetActive(false);
        }

        public void Show(string content, Vector2 screenPosition)
        {
            if (panel == null || label == null) return;

            label.text = content;

            int lines = 1;
            for (int i = 0; i < content.Length; i++)
                if (content[i] == '\n') lines++;

            panel.sizeDelta = new Vector2(panelWidth, 26f + lines * lineHeight);
            gameObject.SetActive(true);
            panel.SetAsLastSibling();

            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;

            Vector2 local;
            if (canvasRect == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPosition, camera, out local))
                return;

            Vector2 size = panel.sizeDelta;
            Rect area = canvasRect.rect;
            Vector2 position = local + new Vector2(16f, -16f);

            position.x = Mathf.Clamp(position.x, area.xMin + 4f, area.xMax - size.x - 4f);
            position.y = Mathf.Clamp(position.y, area.yMin + size.y + 4f, area.yMax - 4f);

            panel.localPosition = position;
        }

        public void Hide()
        {
            if (panel != null) gameObject.SetActive(false);
        }

        static Font LoadFont()
        {
            Font result = null;

            try { result = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch { }
            if (result == null)
            {
                try { result = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
                catch { }
            }
            if (result == null)
                result = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei", "SimHei", "SimSun", "Arial" }, 16);

            return result;
        }
    }

    /// <summary>
    /// 运行时给 Image3 / Image4 / Image5 的数据元素挂上悬停数据。
    /// </summary>
    public static class ChartHoverBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Build()
        {
            Transform loadChart = FindChart("订单负荷与产能匹配", "Image3");
            Transform routeChart = FindChart("各工序配方执行进度", "Image4");
            Transform stockChart = FindChart("物料库存趋势", "Image5");
            Transform agvChart = FindChart("AGV实时调度", "Image2");

            // 左侧「生产计划排程」设备阵列
            Transform equipChart = FindDeep("Image-生产计划排程", null);
            if (equipChart == null)
                equipChart = FindDeep("Image-生产计划排程甘特图", null);

            EnsureProbe();

            // 每个图表用自己所属 Canvas 的提示框，避免挂了别的（已隐藏）Canvas 导致提示框看不见
            ChartHoverTooltipView agvView = CreateView(agvChart);
            // 设备阵列提示框字号放大 50%
            ChartHoverTooltipView equipView = CreateView(equipChart);

            Transform rightChart = loadChart != null ? loadChart :
                (routeChart != null ? routeChart : stockChart);
            ChartHoverTooltipView rightView = CreateView(rightChart);

            if (agvView != null && agvChart != null)
                BuildAgvChart(agvChart, agvView);

            if (equipView != null && equipChart != null)
                BuildEquipChart(equipChart, equipView);

            if (rightView != null)
            {
                if (loadChart != null) BuildLoadChart(loadChart, rightView);
                if (routeChart != null) BuildRouteChart(routeChart, rightView);
                if (stockChart != null) BuildStockChart(stockChart, rightView);
            }
        }

        static ChartHoverProbe probe;
        static Canvas tooltipCanvas;

        /// <summary>
        /// 提示框统一挂在一个置顶的 Overlay Canvas 上，
        /// 避免挂到页面里的嵌套 Canvas 后被卡片或 3D 背景盖住。
        /// </summary>
        static Canvas GetTooltipCanvas(Transform chart)
        {
            if (tooltipCanvas != null) return tooltipCanvas;

            Canvas srcCanvas = chart.GetComponentInParent<Canvas>();
            if (srcCanvas == null) return null;

            var go = new GameObject("__ChartTooltipCanvas", typeof(RectTransform));
            Object.DontDestroyOnLoad(go);

            tooltipCanvas = go.AddComponent<Canvas>();
            tooltipCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            tooltipCanvas.overrideSorting = true;
            tooltipCanvas.sortingOrder = 500;

            CanvasScaler srcScaler = srcCanvas.GetComponent<CanvasScaler>();
            if (srcScaler == null) srcScaler = srcCanvas.GetComponentInParent<CanvasScaler>();

            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            if (srcScaler != null)
            {
                scaler.uiScaleMode = srcScaler.uiScaleMode;
                scaler.referenceResolution = srcScaler.referenceResolution;
                scaler.screenMatchMode = srcScaler.screenMatchMode;
                scaler.matchWidthOrHeight = srcScaler.matchWidthOrHeight;
            }
            else
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }

            return tooltipCanvas;
        }

        static void EnsureProbe()
        {
            if (probe != null) return;

            var go = new GameObject("__ChartHoverProbe");
            Object.DontDestroyOnLoad(go);
            probe = go.AddComponent<ChartHoverProbe>();
        }

        static ChartHoverTooltipView sharedView;

        /// <summary>供其他运行时绑定器复用的统一大号提示框（18px / 宽 375 / 行高 27）。</summary>
        public static ChartHoverTooltipView GetSharedView(Transform anchor)
        {
            if (sharedView == null) sharedView = CreateView(anchor);
            return sharedView;
        }

        static ChartHoverTooltipView CreateView(Transform chart, float scale = 1f)
        {
            if (chart == null) return null;

            Canvas canvas = GetTooltipCanvas(chart);
            if (canvas == null) return null;

            var go = new GameObject("__ChartHoverTooltip", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);

            var view = go.AddComponent<ChartHoverTooltipView>();
            view.fontSize = Mathf.RoundToInt(18f * scale);
            view.panelWidth = 375f * scale;
            view.lineHeight = 27f * scale;
            view.Build(canvas);
            return view;
        }

        // ------------------------------------------------------------------ Image2

        static void BuildAgvChart(Transform root, ChartHoverTooltipView view)
        {
            List<Image> dots = CollectImages(root, "AgvDot");
            dots.Sort((a, b) => a.rectTransform.anchoredPosition.x.CompareTo(b.rectTransform.anchoredPosition.x));

            List<Text> labels = CollectTexts(root, "AgvLabel");
            labels.Sort((a, b) => a.rectTransform.anchoredPosition.x.CompareTo(b.rectTransform.anchoredPosition.x));

            for (int i = 0; i < dots.Count; i++)
            {
                string name = i < labels.Count && labels[i] != null
                    ? labels[i].text.Trim()
                    : "AGV-" + (i + 1).ToString("00");

                string content = AgvContent(name);
                AddHover(dots[i], view, content);
                if (i < labels.Count) AddHover(labels[i], view, content);
            }

            List<Image> nodeFills = CollectImages(root, "NodeFill");
            nodeFills.Sort((a, b) => a.rectTransform.anchoredPosition.x.CompareTo(b.rectTransform.anchoredPosition.x));

            List<Text> nodeTexts = CollectTexts(root, "NodeText");
            nodeTexts.Sort((a, b) => a.rectTransform.anchoredPosition.x.CompareTo(b.rectTransform.anchoredPosition.x));

            for (int i = 0; i < nodeFills.Count; i++)
            {
                string name = i < nodeTexts.Count && nodeTexts[i] != null
                    ? nodeTexts[i].text.Trim()
                    : "节点 " + (i + 1);

                AddHover(nodeFills[i], view, NodeContent(name));
            }
        }

        static string AgvContent(string name)
        {
            switch (name)
            {
                case "AGV-05":
                    return "AGV-05\n状态 配送中\n任务 原料库 → 线边仓\n载重 42%\n电量 81%\n预计 2 分钟到达";
                case "AGV-02":
                    return "AGV-02\n状态 配送中\n任务 线边仓 → 装配线\n载重 68%\n电量 76%\n预计 3 分钟到达";
                case "AGV-07":
                    return "AGV-07\n状态 低电量返航\n任务 返回充电区\n载重 0%\n电量 12%\n预计 1 分钟到达";
                case "AGV-04":
                    return "AGV-04\n状态 充电中\n任务 充电区补能\n电量 34%\n充电功率 3.2 kW\n预计 25 分钟充满";
                default:
                    return name + "\n状态 待命\n载重 0%\n电量 100%";
            }
        }

        static string NodeContent(string name)
        {
            switch (name)
            {
                case "原料库":
                    return "原料库\n状态 正常\n库存 1,242\n今日入库 36 单\n在库 AGV 2 台";
                case "线边仓":
                    return "线边仓\n状态 繁忙\n库存 698\n今日配送 42 单\n在库 AGV 2 台";
                case "装配线":
                    return "装配线\n状态 运行中\n在线工单 24\n产能利用率 87%\n在岗 AGV 1 台";
                case "成品区":
                    return "成品区\n状态 正常\n库存 518\n今日出库 28 单\n在岗 AGV 1 台";
                case "充电区":
                    return "充电区\n状态 空闲\n充电中 1 台\n可用充电位 3\n平均充电 22 分钟";
                default:
                    return name + "\n状态 正常\n设备运行中";
            }
        }

        // ------------------------------------------------------------------ Image3

        // ------------------------------------------------------------------ 生产计划排程

        /// <summary>设备阵列：每个设备块悬停显示工段、状态、当前订单等信息。</summary>
        static void BuildEquipChart(Transform root, ChartHoverTooltipView view)
        {
            var blocks = new List<Graphic>();
            Graphic[] all = root.GetComponentsInChildren<Graphic>(true);

            for (int i = 0; i < all.Length; i++)
            {
                Graphic g = all[i];
                if (g == null) continue;
                if (!g.gameObject.name.StartsWith("Eq")) continue;
                blocks.Add(g);
            }

            for (int i = 0; i < blocks.Count; i++)
            {
                string code = "设备";
                Transform codeNode = blocks[i].transform.Find("Code");
                if (codeNode != null)
                {
                    Text txt = codeNode.GetComponent<Text>();
                    if (txt != null) code = txt.text.Trim();
                }

                AddHover(blocks[i], view, EquipContent(code));
            }
        }

        static string EquipContent(string code)
        {
            string type = "设备";
            string section = "生产现场";

            if (code.StartsWith("T")) { type = "投料机"; section = "原料与前处理"; }
            else if (code.StartsWith("F")) { type = "发酵罐"; section = "一混配料与发酵"; }
            else if (code.StartsWith("H")) { type = "混合机"; section = "二混配料与混合"; }
            else if (code.StartsWith("D")) { type = "烘干机"; section = "烘干包装与码垛"; }
            else if (code.StartsWith("P")) { type = "包装机"; section = "烘干包装与码垛"; }
            else if (code.StartsWith("S")) { type = "码垛机"; section = "烘干包装与码垛"; }
            else if (code.StartsWith("A")) { type = "空压机"; section = "动力控制与环保"; }
            else if (code.StartsWith("E")) { type = "配电柜"; section = "动力控制与环保"; }
            else if (code.StartsWith("W")) { type = "环保设备"; section = "动力控制与环保"; }

            string title = code + " " + type;

            switch (code)
            {
                case "T4":
                    return title + "\n工段 " + section +
                        "\n状态 待机\n待机原因 等料\n已待机 0.6 小时\n下一批次 11:30";

                case "F5":
                    return title + "\n工段 " + section +
                        "\n状态 检修\n故障 搅拌轴承异响\n已停机 1.5 小时\n影响产量 4 t";

                case "S1":
                    return title + "\n工段 " + section +
                        "\n状态 待机\n待机原因 前端无成品\n已待机 0.3 小时";
            }

            int idx = 1;
            if (code.Length > 1) int.TryParse(code.Substring(1), out idx);
            if (idx < 1) idx = 1;

            return title + "\n工段 " + section +
                "\n状态 运行中\n当前订单 SO-11" + (10 + idx) +
                "\n连续运行 3." + (idx % 5) + " 小时\n今日产量 " + (8 + idx) + " t";
        }

        static void BuildLoadChart(Transform root, ChartHoverTooltipView view)
        {
            List<Image> bars = CollectImages(root, "Bar");
            bars.Sort((a, b) => a.rectTransform.anchoredPosition.x.CompareTo(b.rectTransform.anchoredPosition.x));

            List<Text> dates = CollectTexts(root, "XLabel");
            dates.Sort((a, b) => a.rectTransform.anchoredPosition.x.CompareTo(b.rectTransform.anchoredPosition.x));

            Text peakText = FindText(root, "Peak");
            Text capacityText = FindText(root, "CapacityLabel");

            int capacity = capacityText != null ? ParseInt(capacityText.text) : 205;
            int peakTons = peakText != null ? ParseInt(peakText.text) : 235;

            float maxHeight = 1f;
            for (int i = 0; i < bars.Count; i++)
                maxHeight = Mathf.Max(maxHeight, bars[i].rectTransform.rect.height);

            float tonsPerPixel = peakTons / maxHeight;

            for (int i = 0; i < bars.Count; i++)
            {
                int plan = Mathf.RoundToInt(bars[i].rectTransform.rect.height * tonsPerPixel);
                int rate = capacity > 0 ? Mathf.RoundToInt(plan * 100f / capacity) : 0;
                string date = i < dates.Count && dates[i] != null ? dates[i].text : "第 " + (i + 1) + " 天";
                string status = rate >= 100 ? "超负荷" : rate >= 90 ? "接近饱和" : rate >= 70 ? "正常" : "产能充足";

                string content = date + "\n计划产量 " + plan + " t\n有效产能 " + capacity +
                                 " t\n负荷率 " + rate + "%\n状态 " + status;
                AddHover(bars[i], view, content);
            }
        }

        // ------------------------------------------------------------------ Image4

        static void BuildRouteChart(Transform root, ChartHoverTooltipView view)
        {
            List<Image> tracks = CollectImages(root, "Track");
            tracks.Sort((a, b) => b.rectTransform.anchoredPosition.y.CompareTo(a.rectTransform.anchoredPosition.y));

            List<Text> routes = CollectTexts(root, "Route");
            routes.Sort((a, b) => b.rectTransform.anchoredPosition.y.CompareTo(a.rectTransform.anchoredPosition.y));

            List<Text> plans = CollectTexts(root, "Plan");
            plans.Sort((a, b) => b.rectTransform.anchoredPosition.y.CompareTo(a.rectTransform.anchoredPosition.y));

            List<Text> percents = CollectTexts(root, "Percent");
            percents.Sort((a, b) => b.rectTransform.anchoredPosition.y.CompareTo(a.rectTransform.anchoredPosition.y));

            for (int i = 0; i < tracks.Count; i++)
            {
                // 悬停时按当前文字实时计算，接口刷新后提示框内容同步更新
                AddHover(tracks[i], view, RouteProvider(routes, plans, percents, i));
            }
        }

        static System.Func<string> RouteProvider(List<Text> routes, List<Text> plans,
                                                 List<Text> percents, int index)
        {
            return () =>
            {
                string process = index < routes.Count && routes[index] != null
                    ? routes[index].text : "工序 " + (index + 1);
                float rate = index < percents.Count && percents[index] != null
                    ? ParseFloat(percents[index].text) : 0f;

                int planned = 0, completed = 0;
                if (index < plans.Count && plans[index] != null)
                    ParseBatchPair(plans[index].text, out planned, out completed);
                if (completed <= 0 && rate > 0f)
                    completed = Mathf.RoundToInt(planned * rate / 100f);

                string status = rate >= 100f ? "已完成" : rate >= 80f ? "正常推进" : rate >= 60f ? "偏慢" : "滞后";

                return process + "\n计划批次 " + planned + " 批\n完成批次 " + completed +
                       " 批\n执行进度 " + rate.ToString("0.0", CultureInfo.InvariantCulture) +
                       "%\n状态 " + status;
            };
        }

        static void ParseBatchPair(string text, out int planned, out int completed)
        {
            planned = 0;
            completed = 0;
            if (string.IsNullOrEmpty(text)) return;

            int split = text.IndexOf("完成", System.StringComparison.Ordinal);
            if (split < 0)
            {
                planned = ParseInt(text);
                return;
            }

            planned = ParseInt(text.Substring(0, split));
            completed = ParseInt(text.Substring(split));
        }

        // ------------------------------------------------------------------ Image5

        static void BuildStockChart(Transform root, ChartHoverTooltipView view)
        {
            // 可见的圆环是 RingArc（包括 RingArc1(1) 这类复制件），悬停挂在圆环上
            List<Image> arcs = CollectImagesPrefix(root, "RingArc");
            arcs.Sort((a, b) => CenterX(a.rectTransform).CompareTo(CenterX(b.rectTransform)));

            List<Text> values = CollectTexts(root, "RingValue");
            values.Sort((a, b) => CenterX(a.rectTransform).CompareTo(CenterX(b.rectTransform)));

            List<Text> labels = CollectTexts(root, "RingLabel");
            labels.Sort((a, b) => CenterX(a.rectTransform).CompareTo(CenterX(b.rectTransform)));

            int total = 0;
            for (int i = 0; i < values.Count; i++)
                if (values[i] != null) total += ParseInt(values[i].text);

            // 没有 RingArc 时退回 RingTrack，保证旧布局也能用
            if (arcs.Count == 0)
            {
                List<Image> tracks = CollectImagesPrefix(root, "RingTrack");
                for (int i = 0; i < tracks.Count; i++)
                {
                    int vi = i < values.Count ? i : -1;
                    AddHover(tracks[i], view, StockContent(labels, values, vi, total));
                }
                return;
            }

            for (int i = 0; i < arcs.Count; i++)
            {
                int vi = NearestIndex(values, CenterX(arcs[i].rectTransform));
                // 悬停时按当前文字实时计算，接口刷新数值后提示框不会停留在旧数据
                AddHover(arcs[i], view, StockProvider(labels, values, vi));
            }
        }

        static System.Func<string> StockProvider(List<Text> labels, List<Text> values, int index)
        {
            return () =>
            {
                int total = 0;
                for (int i = 0; i < values.Count; i++)
                    if (values[i] != null) total += ParseInt(values[i].text);

                return StockContent(labels, values, index, total);
            };
        }

        static string StockContent(List<Text> labels, List<Text> values, int index, int total)
        {
            string label = index >= 0 && index < labels.Count && labels[index] != null
                ? labels[index].text : "库存";
            int value = index >= 0 && index < values.Count && values[index] != null
                ? ParseInt(values[index].text) : 0;
            float share = total > 0 ? value * 100f / total : 0f;

            return label + "\n库存 " + value +
                   "\n占总库存 " + share.ToString("0.0", CultureInfo.InvariantCulture) +
                   "%\n当前总库存 " + total;
        }

        // ------------------------------------------------------------------ 工具方法

        static void AddHover(Graphic target, ChartHoverTooltipView view, string content)
        {
            SetHover(target, view, content, null);
        }

        static void AddHover(Graphic target, ChartHoverTooltipView view, System.Func<string> provider)
        {
            SetHover(target, view, null, provider);
        }

        static void SetHover(Graphic target, ChartHoverTooltipView view, string content,
                             System.Func<string> provider)
        {
            if (target == null) return;

            target.raycastTarget = true;
            ChartHoverTooltipItem item = target.GetComponent<ChartHoverTooltipItem>();
            if (item == null) item = target.gameObject.AddComponent<ChartHoverTooltipItem>();

            item.view = view;
            item.content = content;
            item.contentProvider = provider;
        }

        static List<Image> CollectImages(Transform root, string name)
        {
            var result = new List<Image>();
            Image[] images = root.GetComponentsInChildren<Image>(true);

            foreach (Image image in images)
            {
                if (image != null && image.gameObject.name == name)
                    result.Add(image);
            }
            return result;
        }

        static List<Image> CollectImagesPrefix(Transform root, string prefix)
        {
            var result = new List<Image>();
            Image[] images = root.GetComponentsInChildren<Image>(true);

            foreach (Image image in images)
            {
                if (image != null && image.gameObject.name.StartsWith(prefix))
                    result.Add(image);
            }
            return result;
        }

        static float CenterX(RectTransform rect)
        {
            return rect.anchoredPosition.x + rect.rect.center.x;
        }

        static int NearestIndex(List<Text> texts, float centerX)
        {
            int best = -1;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < texts.Count; i++)
            {
                if (texts[i] == null) continue;

                float distance = Mathf.Abs(CenterX(texts[i].rectTransform) - centerX);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            return best;
        }

        static List<Text> CollectTexts(Transform root, string name)
        {
            var result = new List<Text>();
            Text[] texts = root.GetComponentsInChildren<Text>(true);

            foreach (Text text in texts)
            {
                if (text != null && text.gameObject.name == name)
                    result.Add(text);
            }
            return result;
        }

        static Text FindText(Transform root, string name)
        {
            Text[] texts = root.GetComponentsInChildren<Text>(true);
            foreach (Text text in texts)
            {
                if (text != null && text.gameObject.name == name) return text;
            }
            return null;
        }

        static int ParseInt(string value)
        {
            if (string.IsNullOrEmpty(value)) return 0;

            string digits = "";
            for (int i = 0; i < value.Length; i++)
            {
                if (char.IsDigit(value[i])) digits += value[i];
            }

            int result;
            return int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out result)
                ? result : 0;
        }

        static float ParseFloat(string value)
        {
            if (string.IsNullOrEmpty(value)) return 0f;

            string digits = "";
            bool dotFound = false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsDigit(c)) digits += c;
                else if (c == '.' && !dotFound) { digits += '.'; dotFound = true; }
            }

            float result;
            return float.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
                ? result : 0f;
        }

        static Transform FindChart(string title, string panelName)
        {
            Transform chart = FindDeep(title, null);
            if (chart != null) return chart;

            // 卡片被重命名（如「Image-各工序配方执行进度」）或生成根带「__Table_」前缀时，
            // 名字已不等于标题，这里按标题后缀再匹配一次
            Transform[] all = Object.FindObjectsOfType<Transform>(true);
            foreach (Transform t in all)
            {
                if (!t.name.EndsWith(title, System.StringComparison.Ordinal)) continue;
                if (t.name.StartsWith("Image-") || t.name.StartsWith("__Table_")) return t;
            }

            return FindDeep(panelName, "Canvas right");
        }

        static Transform FindDeep(string name, string ancestor)
        {
            Transform[] all = Object.FindObjectsOfType<Transform>(true);
            foreach (Transform t in all)
            {
                if (t.name != name) continue;
                if (ancestor == null) return t;

                Transform parent = t.parent;
                while (parent != null)
                {
                    if (parent.name == ancestor) return t;
                    parent = parent.parent;
                }
            }
            return null;
        }
    }
}
