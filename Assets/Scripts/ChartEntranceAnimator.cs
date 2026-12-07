using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 图表出场动画：
    /// - 柱状图柱子从底部生长
    /// - 进度条从左往右展开
    /// - 圆环从 0 充能
    /// 由 TilePanelSwitcher 在初始页面和切页时调用，只对传入页面下的元素播放。
    /// </summary>
    public class ChartEntranceAnimator : MonoBehaviour
    {
        // 切页动画统一由 TilePanelSwitcher 在切页时调用 PlayPage 触发。
        // 之前这里还会自动挂一个 PageAnimationWatcher，页面激活时又播一次，
        // 每次切页要收集两遍整页元素、动画互相打断，切页明显更卡，已停用。
        // static void InstallWatcher() { ... }
        [Header("单根柱子/进度条的动画时长")]
        public float growDuration = 1.0f;

        [Header("每个元素之间的间隔")]
        public float stagger = 0.09f;

        [Header("开始前的延迟")]
        public float startDelay = 0.1f;

        [Header("圆环动画时长")]
        public float ringDuration = 1f;

        [Header("圆环之间的间隔")]
        public float ringStagger = 0.12f;

        [Header("横向条的生长时长/间隔（安环能耗页）")]
        public float flatBarDuration = 0.5f;
        public float flatBarStagger = 0.04f;

        [Header("热力格弹出时长/间隔（安环能耗页）")]
        public float cellDuration = 0.3f;
        public float cellStagger = 0.008f;

        [Header("折线逐段绘制间隔（安环能耗页）")]
        public float segmentStagger = 0.008f;

        [Header("Canvas left2 图表入场加速倍数（1 = 不变）")]
        public float left2Speed = 2.2f;

        bool IsLeft2(RectTransform rt)
        {
            if (rt == null) return false;
            for (Transform t = rt; t != null; t = t.parent)
                if (t.name == "Canvas left2") return true;
            return false;
        }

        float SpeedOf(RectTransform rt)
        {
            return IsLeft2(rt) && left2Speed > 0.01f ? left2Speed : 1f;
        }

        // 第一次播放时记录原始尺寸/位置/透明度，之后切页回来仍然使用同一套原始值
        readonly Dictionary<RectTransform, Vector2> barSize = new Dictionary<RectTransform, Vector2>();
        readonly Dictionary<RectTransform, Vector2> barPosition = new Dictionary<RectTransform, Vector2>();
        readonly Dictionary<RectTransform, float> barAlpha = new Dictionary<RectTransform, float>();
        readonly Dictionary<RectTransform, Vector2> fillSize = new Dictionary<RectTransform, Vector2>();
        readonly Dictionary<RectTransform, float> fillAlpha = new Dictionary<RectTransform, float>();
        readonly Dictionary<Image, float> ringFill = new Dictionary<Image, float>();
        readonly Dictionary<Image, float> ringAlpha = new Dictionary<Image, float>();
        readonly Dictionary<Image, float> trackAlpha = new Dictionary<Image, float>();

        // 安环能耗页（Canvas main5）专用元素
        readonly Dictionary<RectTransform, Vector2> flatSize = new Dictionary<RectTransform, Vector2>();
        readonly Dictionary<RectTransform, Vector2> flatPos = new Dictionary<RectTransform, Vector2>();
        readonly Dictionary<RectTransform, float> flatAlpha = new Dictionary<RectTransform, float>();
        readonly Dictionary<RectTransform, Vector3> cellScale = new Dictionary<RectTransform, Vector3>();
        readonly Dictionary<RectTransform, float> cellAlpha = new Dictionary<RectTransform, float>();
        readonly Dictionary<RectTransform, float> segAlpha = new Dictionary<RectTransform, float>();

        /// <summary>播放指定页面（Canvas mainN）的入场动画。</summary>
        public static void PlayPage(GameObject page)
        {
            if (page == null) return;

            ChartEntranceAnimator host = Object.FindObjectOfType<ChartEntranceAnimator>();
            if (host == null)
            {
                var go = new GameObject("__ChartEntranceAnimator");
                host = go.AddComponent<ChartEntranceAnimator>();
            }

            host.Play(page.transform);
        }

        void Play(Transform page)
        {
            StopAllCoroutines();
            StartCoroutine(PlayRoutine(page));
        }

        /// <summary>动画节拍：每 2 帧刷新一次，整页 Canvas 重建次数减半，肉眼几乎无差别。</summary>
        static IEnumerator AnimFrame()
        {
            int frames = (Time.frameCount & 1) == 1 ? 2 : 1;
            while (frames-- > 0) { yield return null; }
        }

        /// <summary>延后一帧再开始：main1 右侧图表是运行时生成的，等它们构建完成后再收集元素。</summary>
        IEnumerator PlayRoutine(Transform page)
        {
            yield return null;

            int pageIndex = PageIndexOf(page != null ? page.name : null);

            // main2 的柱子（Bar / bar）统一交给下面的 GrowFlatBars 同时生长。
            // 这里若再跑 GrowBars（精确匹配 "Bar"），两个协程会同时驱动同一批柱子：
            // GrowBars 先把它们压成 0 高并置透明，GrowFlatBars 注册到的就是 0 尺寸，
            // 整段动画把柱子一直压在 0 高，最先开始的「第一根柱子」表现最明显——
            // 不动、不显示，直到动画末段才突然弹出。
            if (pageIndex != 2) StartCoroutine(GrowBars(page));
            StartCoroutine(SlideFills(page));
            StartCoroutine(GrowRings(page));

            // 数据大屏（main2）：环形仪表充能、条形生长、热力格/散点弹出、折线逐段绘制
            if (pageIndex == 2)
            {
                StartCoroutine(ChargeEnergyRings(page));
                // 注意：第一根柱子叫 Bar（大写），必须和其余 bar 放在同一个协程里，并且同时生长
                StartCoroutine(GrowFlatBars(page, new[] { "bar", "fn", "rw", "sc", "kpiBar", "span", "Bar" }, true));
                StartCoroutine(PopElements(page, "cell", true, 0f));
                StartCoroutine(DrawSegments(page));

                // 综合达成率走势面积图 + 设备维修效率分段：图形淡入（文字不动）
                StartCoroutine(FadePrefixes(page, new[] { "trendArea", "seg", "repSeg" }, 0f));
            }

            // 主界面（main1）：右侧「产能缺口」堆叠柱逐节生长、产能基准线绘制、数值标签淡入
            if (pageIndex == 1)
            {
                StartCoroutine(GrowFlatBars(page, new[] { "BarSeg" }));
                StartCoroutine(DrawSegments(page, "CapacityLine"));
                StartCoroutine(FadePrefixes(page, new[] { "BarValue", "GapValue", "GapTotal", "GapCap", "CapacityLabel" }, 0.35f));
                StartCoroutine(EquipSweep(page));
            }

            // 质量检测（main4）：只做图表图形，文字和表格不做动画
            if (pageIndex == 4)
            {
                // 质量总览环形：一边旋转一边充能
                StartCoroutine(SpinRings(page, 0f));
                // 实时批次柱：从下往上生长
                StartCoroutine(GrowScale(page, new[] { "qdRtBar" }, false));
                // 雷达图整体弹出；雷达点和雷达面(qdRadarDot/qdRadarActual)保持不动
                StartCoroutine(PopElements(page, "qdRadarPlot", true, 0.05f));
                StartCoroutine(FadePrefixes(page, new[]
                {
                    "qdTrLine", "qdRadarGrid", "qdMxCell"
                }, 0f));
            }
            // 安环能耗（main5）：柱状、占比/环比/设施条、趋势面积图按图形生长
            if (pageIndex == 5)
            {
                StartCoroutine(GrowScale(page, new[] { "mBarNow", "mBarPrev" }, false));
                StartCoroutine(GrowScale(page, new[] { "mMixSeg", "mChangeFill", "mBulletFill" }, true));
                StartCoroutine(GrowScale(page, new[] { "mEnergyArea", "mEnergyLine" }, false));

                // 右面板 6 张卡：bc/bp 柱子从下到上，sh 逐个出现，mcFill 从左到右
                StartCoroutine(GrowVertical(page, new[] { "bc", "bp" }));
                StartCoroutine(FadePrefixes(page, new[] { "sh" }, 0.1f));
                StartCoroutine(GrowScale(page, new[] { "mcFill" }, true));
            }
        }

        /// <summary>
        /// 主界面设备阵列：色块按横向位置从左到右依次淡入，形成扫描式进场。
        /// 只处理色块填充与描边，文字保持静态不参与动画。
        /// </summary>
        IEnumerator EquipSweep(Transform root)
        {
            if (root == null) yield break;

            // 只对设备方块做淡入，文字、图例方块、状态点都不参与动画
            string[] prefixes = { "Eq" };
            var targets = new List<Graphic>();
            Graphic[] all = root.GetComponentsInChildren<Graphic>(true);

            for (int i = 0; i < all.Length; i++)
            {
                Graphic g = all[i];
                if (g == null) continue;

                string n = g.gameObject.name;
                for (int k = 0; k < prefixes.Length; k++)
                {
                    if (n.StartsWith(prefixes[k])) { targets.Add(g); break; }
                }
            }
            if (targets.Count == 0) yield break;

            int count = targets.Count;
            Color[] fill = new Color[count];
            Color[] border = new Color[count];
            bool[] hasBorder = new bool[count];
            float[] xs = new float[count];
            float minX = float.MaxValue;
            float maxX = float.MinValue;

            for (int i = 0; i < count; i++)
            {
                Graphic g = targets[i];
                fill[i] = g.color;

                UIRoundRect rr = g as UIRoundRect;
                if (rr != null && rr.borderWidth > 0f)
                {
                    border[i] = rr.borderColor;
                    hasBorder[i] = true;
                }

                xs[i] = g.rectTransform.anchoredPosition.x;
                minX = Mathf.Min(minX, xs[i]);
                maxX = Mathf.Max(maxX, xs[i]);
            }

            const float window = 0.55f;
            const float duration = 0.34f;

            for (int i = 0; i < count; i++) PaintEquip(i, 0f);

            yield return new WaitForSeconds(startDelay);

            float total = window + duration;
            float elapsed = 0f;

            while (elapsed < total)
            {
                elapsed += Time.deltaTime;

                for (int i = 0; i < count; i++)
                {
                    float delay = (maxX - minX) > 0.01f
                        ? Mathf.InverseLerp(minX, maxX, xs[i]) * window
                        : 0f;
                    PaintEquip(i, EaseOutCubic(Mathf.Clamp01((elapsed - delay) / duration)));
                }

                yield return AnimFrame();
            }

            for (int i = 0; i < count; i++) PaintEquip(i, 1f);

            // 按进度设置填充与描边的透明度，文字颜色不受影响
            void PaintEquip(int i, float e)
            {
                Graphic g = targets[i];
                if (g == null) return;

                Color c = fill[i];
                g.color = new Color(c.r, c.g, c.b, c.a * e);

                if (!hasBorder[i]) return;

                UIRoundRect rr = g as UIRoundRect;
                if (rr == null) return;

                Color b = border[i];
                rr.borderColor = new Color(b.r, b.g, b.b, b.a * e);
                rr.SetVerticesDirty();
            }
        }

        /// <summary>用缩放做图形入场（不改尺寸/位置，结束一定回到 1，不影响布局）。</summary>
        IEnumerator GrowScale(Transform root, string[] prefixes, bool horizontal)
        {
            List<RectTransform> candidates = CollectPrefixGraphics(root, prefixes);
            var list = new List<RectTransform>();
            for (int i = 0; i < candidates.Count; i++)
            {
                // 文字不参与缩放，避免把字拉变形
                if (candidates[i] != null && candidates[i].GetComponent<Text>() == null) list.Add(candidates[i]);
            }
            if (list.Count == 0) yield break;

            yield return new WaitForSeconds(startDelay);

            float total = 0.5f;
            float elapsed = 0f;
            while (elapsed < total)
            {
                elapsed += Time.deltaTime;
                float e = EaseOutCubic(Mathf.Clamp01(elapsed / total));
                for (int i = 0; i < list.Count; i++)
                {
                    RectTransform rt = list[i];
                    if (rt == null) continue;
                    rt.localScale = horizontal
                        ? new Vector3(Mathf.Max(0.01f, e), 1f, 1f)
                        : new Vector3(1f, Mathf.Max(0.01f, e), 1f);
                }
                yield return AnimFrame();
            }

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null) list[i].localScale = Vector3.one;
            }
        }
        /// <summary>质量总览环形：从 -180° 旋转到 0°，同时填充量从 0 充到原值。</summary>
        IEnumerator SpinRings(Transform root, float extraDelay)
        {
            var list = new List<RectTransform>();
            RectTransform[] all = root.GetComponentsInChildren<RectTransform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                if (all[i].name == "qdRingValue" || all[i].name == "qdRingTrack") list.Add(all[i]);
            }
            if (list.Count == 0) yield break;

            int n = list.Count;
            Image[] images = new Image[n];
            float[] fills = new float[n];
            Vector3[] rotations = new Vector3[n];

            for (int i = 0; i < n; i++)
            {
                if (list[i] == null) continue;
                images[i] = list[i].GetComponent<Image>();
                if (images[i] == null) continue;

                // 场景里的环不是 Filled 时，强制改成径向填充，才能做出「从 0 逐渐画满一圈」
                if (images[i].type != Image.Type.Filled && images[i].sprite != null)
                {
                    images[i].type = Image.Type.Filled;
                    images[i].fillMethod = Image.FillMethod.Radial360;
                    images[i].fillClockwise = true;

                    if (images[i].name == "qdRingTrack") images[i].fillOrigin = (int)Image.Origin360.Top;
                }

                fills[i] = images[i].fillAmount;
                rotations[i] = list[i].localEulerAngles;
            }

            yield return new WaitForSeconds(startDelay + extraDelay);

            float total = 0.9f;
            float elapsed = 0f;
            while (elapsed < total)
            {
                elapsed += Time.deltaTime;
                float e = EaseOutCubic(Mathf.Clamp01(elapsed / total));

                for (int i = 0; i < n; i++)
                {
                    RectTransform rt = list[i];
                    if (rt == null) continue;

                    // 站在原地，从 0 逐渐画满一圈
                    Image img = images[i];
                    if (img != null) img.fillAmount = fills[i] * e;
                }
                yield return AnimFrame();
            }

            for (int i = 0; i < n; i++)
            {
                if (list[i] == null) continue;
                list[i].localEulerAngles = rotations[i];
                if (images[i] != null) images[i].fillAmount = fills[i];
            }
        }

        /// <summary>竖向柱子从底部长高（按 pivot 计算底边，任何轴心都不会跑位）。</summary>
        IEnumerator GrowVertical(Transform root, string[] prefixes)
        {
            List<RectTransform> candidates = CollectPrefixGraphics(root, prefixes);
            var list = new List<RectTransform>();
            for (int i = 0; i < candidates.Count; i++)
            {
                RectTransform rt = candidates[i];
                if (rt == null || rt.GetComponent<Text>() != null) continue;
                list.Add(rt);
            }
            if (list.Count == 0) yield break;

            int n = list.Count;
            Vector2[] size = new Vector2[n];
            Vector2[] position = new Vector2[n];
            float[] pivotY = new float[n];

            for (int i = 0; i < n; i++)
            {
                size[i] = list[i].sizeDelta;
                position[i] = list[i].anchoredPosition;
                pivotY[i] = list[i].pivot.y;
            }

            yield return new WaitForSeconds(startDelay);

            float total = 0.55f;
            float elapsed = 0f;
            while (elapsed < total)
            {
                elapsed += Time.deltaTime;
                float e = EaseOutCubic(Mathf.Clamp01(elapsed / total));

                for (int i = 0; i < n; i++)
                {
                    RectTransform rt = list[i];
                    if (rt == null) continue;

                    float height = size[i].y * e;
                    float bottom = position[i].y - pivotY[i] * size[i].y;
                    rt.sizeDelta = new Vector2(size[i].x, height);
                    rt.anchoredPosition = new Vector2(position[i].x, bottom + pivotY[i] * height);
                }
                yield return AnimFrame();
            }

            for (int i = 0; i < n; i++)
            {
                if (list[i] == null) continue;
                list[i].sizeDelta = size[i];
                list[i].anchoredPosition = position[i];
            }
        }

        static int PageIndexOf(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return -1;

            string s = objectName.Replace(" ", string.Empty);
            if (!s.StartsWith("Canvasmain")) return -1;

            int index = -1;
            return int.TryParse(s.Substring("Canvasmain".Length), out index) ? index : -1;
        }

        /// <summary>柱子从底部向上生长（轴心在左上角，所以同步调整 Y 位置保持底边不动）。</summary>
        IEnumerator GrowBars(Transform root)
        {
            return GrowBars(root, "Bar");
        }

        IEnumerator GrowBars(Transform root, string prefix)
        {
            List<RectTransform> bars = Collect(root, prefix);
            bars.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));
            if (bars.Count == 0) yield break;

            int n = bars.Count;
            Vector2[] size = new Vector2[n];
            Vector2[] origin = new Vector2[n];
            float[] alpha = new float[n];

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = bars[i];
                if (rt == null) continue;

                Image image = rt.GetComponent<Image>();

                if (!barSize.ContainsKey(rt))
                {
                    barSize[rt] = rt.sizeDelta;
                    barPosition[rt] = rt.anchoredPosition;
                    barAlpha[rt] = image != null ? image.color.a : 1f;
                }

                size[i] = barSize[rt];
                origin[i] = barPosition[rt];
                alpha[i] = barAlpha[rt];

                rt.sizeDelta = new Vector2(size[i].x, 0f);
                rt.anchoredPosition = new Vector2(origin[i].x, origin[i].y - size[i].y);
                SetAlpha(image, 0f);
            }

            yield return new WaitForSeconds(startDelay);

            float[] dur = new float[n];
            float[] delay = new float[n];
            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                float s = SpeedOf(bars[i]);
                dur[i] = growDuration / s;
                delay[i] = stagger * i / s;
                total = Mathf.Max(total, delay[i] + dur[i]);
            }

            float elapsed = 0f;
            while (elapsed < total)
            {
                elapsed += Time.deltaTime;

                for (int i = 0; i < n; i++)
                {
                    RectTransform rt = bars[i];
                    if (rt == null) continue;

                    float t = Mathf.Clamp01((elapsed - delay[i]) / dur[i]);
                    float e = EaseOutCubic(t);

                    rt.sizeDelta = new Vector2(size[i].x, size[i].y * e);
                    rt.anchoredPosition = new Vector2(origin[i].x, origin[i].y - size[i].y * (1f - e));
                    SetAlpha(rt.GetComponent<Image>(), alpha[i] * e);
                }

                yield return AnimFrame();
            }

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = bars[i];
                if (rt == null) continue;

                rt.sizeDelta = size[i];
                rt.anchoredPosition = origin[i];
                SetAlpha(rt.GetComponent<Image>(), alpha[i]);
            }
        }

        /// <summary>进度条从左往右展开（左端固定，宽度从 0 长到原宽度）。</summary>
        IEnumerator SlideFills(Transform root)
        {
            List<RectTransform> fills = Collect(root, "Fill");
            fills.Sort((a, b) => b.anchoredPosition.y.CompareTo(a.anchoredPosition.y));
            if (fills.Count == 0) yield break;

            int n = fills.Count;
            Vector2[] size = new Vector2[n];
            float[] alpha = new float[n];

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = fills[i];
                if (rt == null) continue;

                Image image = rt.GetComponent<Image>();

                if (!fillSize.ContainsKey(rt))
                {
                    fillSize[rt] = rt.sizeDelta;
                    fillAlpha[rt] = image != null ? image.color.a : 1f;
                }

                size[i] = fillSize[rt];
                alpha[i] = fillAlpha[rt];

                rt.sizeDelta = new Vector2(0f, size[i].y);
                SetAlpha(image, 0f);
            }

            yield return new WaitForSeconds(startDelay);

            float[] dur = new float[n];
            float[] delay = new float[n];
            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                float s = SpeedOf(fills[i]);
                dur[i] = growDuration / s;
                delay[i] = stagger * i / s;
                total = Mathf.Max(total, delay[i] + dur[i]);
            }

            float elapsed = 0f;
            while (elapsed < total)
            {
                elapsed += Time.deltaTime;

                for (int i = 0; i < n; i++)
                {
                    RectTransform rt = fills[i];
                    if (rt == null) continue;

                    float t = Mathf.Clamp01((elapsed - delay[i]) / dur[i]);
                    float e = EaseOutCubic(t);

                    rt.sizeDelta = new Vector2(size[i].x * e, size[i].y);
                    SetAlpha(rt.GetComponent<Image>(), alpha[i] * e);
                }

                yield return AnimFrame();
            }

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = fills[i];
                if (rt == null) continue;

                rt.sizeDelta = size[i];
                SetAlpha(rt.GetComponent<Image>(), alpha[i]);
            }
        }

        /// <summary>
        /// 圆环依次从 0 充能到目标百分比，同时淡入。
        /// 按名字前缀匹配，RingArc1(1) 这类复制件会和原环一起动；按中心位置分组，同一圆环的复制件同步。
        /// </summary>
        IEnumerator GrowRings(Transform root)
        {
            List<RectTransform> arcs = CollectPrefix(root, "RingArc");
            List<RectTransform> tracks = CollectPrefix(root, "RingTrack");
            if (arcs.Count == 0) yield break;

            arcs.Sort((a, b) => CenterX(a).CompareTo(CenterX(b)));

            int n = arcs.Count;
            float[] target = new float[n];
            float[] alpha = new float[n];
            int[] group = new int[n];
            int groupCount = -1;
            float lastCenter = float.MinValue;

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = arcs[i];
                if (rt == null) continue;

                Image arc = rt.GetComponent<Image>();
                if (arc == null) continue;

                float center = CenterX(rt);
                if (i == 0 || Mathf.Abs(center - lastCenter) > 0.5f)
                {
                    groupCount++;
                    lastCenter = center;
                }
                group[i] = groupCount;

                if (!ringFill.ContainsKey(arc))
                {
                    ringFill[arc] = arc.fillAmount;
                    ringAlpha[arc] = arc.color.a;
                }

                target[i] = ringFill[arc];
                alpha[i] = ringAlpha[arc];
                arc.fillAmount = 0f;
                SetAlpha(arc, 0f);
            }

            float[] tracksAlpha = new float[tracks.Count];
            for (int i = 0; i < tracks.Count; i++)
            {
                RectTransform rt = tracks[i];
                if (rt == null) continue;

                Image track = rt.GetComponent<Image>();
                if (track == null) continue;

                if (!trackAlpha.ContainsKey(track))
                    trackAlpha[track] = track.color.a;

                tracksAlpha[i] = trackAlpha[track];
                SetAlpha(track, 0f);
            }

            yield return new WaitForSeconds(startDelay);

            float[] dur = new float[n];
            float[] delay = new float[n];
            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                float s = SpeedOf(arcs[i]);
                dur[i] = ringDuration / s;
                delay[i] = ringStagger * group[i] / s;
                total = Mathf.Max(total, delay[i] + dur[i]);
            }
            for (int i = 0; i < tracks.Count; i++)
                total = Mathf.Max(total, ringDuration / SpeedOf(tracks[i]));

            float elapsed = 0f;

            while (elapsed < total)
            {
                elapsed += Time.deltaTime;

                for (int i = 0; i < n; i++)
                {
                    RectTransform rt = arcs[i];
                    if (rt == null) continue;

                    Image arc = rt.GetComponent<Image>();
                    if (arc == null) continue;

                    float t = Mathf.Clamp01((elapsed - delay[i]) / dur[i]);
                    float e = EaseOutCubic(t);

                    arc.fillAmount = target[i] * e;
                    SetAlpha(arc, alpha[i] * e);
                }

                for (int i = 0; i < tracks.Count; i++)
                {
                    RectTransform rt = tracks[i];
                    if (rt == null) continue;

                    Image track = rt.GetComponent<Image>();
                    if (track != null)
                    {
                        float td = ringDuration / SpeedOf(rt);
                        SetAlpha(track, tracksAlpha[i] * EaseOutCubic(Mathf.Clamp01(elapsed / td)));
                    }
                }

                yield return AnimFrame();
            }

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = arcs[i];
                if (rt == null) continue;

                Image arc = rt.GetComponent<Image>();
                if (arc != null)
                {
                    arc.fillAmount = target[i];
                    SetAlpha(arc, alpha[i]);
                }
            }

            for (int i = 0; i < tracks.Count; i++)
            {
                RectTransform rt = tracks[i];
                if (rt == null) continue;

                Image track = rt.GetComponent<Image>();
                if (track != null) SetAlpha(track, tracksAlpha[i]);
            }
        }

        /// <summary>环形仪表从 0 充能（gFg 为 Filled/Radial360），底环 gBg 同步淡入。</summary>
        IEnumerator ChargeEnergyRings(Transform root)
        {
            List<RectTransform> arcs = CollectPrefix(root, "ring");
            arcs.AddRange(Collect(root, "gFg"));
            List<RectTransform> tracks = Collect(root, "gBg");

            arcs.RemoveAll(rt => !IsFilledArc(rt != null ? rt.GetComponent<Image>() : null));
            if (arcs.Count == 0 && tracks.Count == 0) yield break;

            arcs.Sort((a, b) => CenterX(a).CompareTo(CenterX(b)));

            float[] target = new float[arcs.Count];
            float[] alpha = new float[arcs.Count];

            for (int i = 0; i < arcs.Count; i++)
            {
                RectTransform rt = arcs[i];
                if (rt == null) continue;

                Image arc = rt.GetComponent<Image>();
                if (arc == null) continue;

                if (!ringFill.ContainsKey(arc))
                {
                    ringFill[arc] = arc.fillAmount;
                    ringAlpha[arc] = arc.color.a;
                }

                target[i] = ringFill[arc];
                alpha[i] = ringAlpha[arc];
                arc.fillAmount = 0f;
                SetAlpha(arc, 0f);
            }

            float[] tracksAlpha = new float[tracks.Count];
            for (int i = 0; i < tracks.Count; i++)
            {
                RectTransform rt = tracks[i];
                if (rt == null) continue;

                Image track = rt.GetComponent<Image>();
                if (track == null) continue;

                if (!trackAlpha.ContainsKey(track))
                    trackAlpha[track] = track.color.a;

                tracksAlpha[i] = trackAlpha[track];
                SetAlpha(track, 0f);
            }

            yield return new WaitForSeconds(startDelay);

            float[] dur = new float[arcs.Count];
            float[] delay = new float[arcs.Count];
            float total = 0f;
            for (int i = 0; i < arcs.Count; i++)
            {
                float s = SpeedOf(arcs[i]);
                dur[i] = ringDuration / s;
                delay[i] = ringStagger * i / s;
                total = Mathf.Max(total, delay[i] + dur[i]);
            }
            for (int i = 0; i < tracks.Count; i++)
                total = Mathf.Max(total, ringDuration / SpeedOf(tracks[i]));

            float elapsed = 0f;

            while (elapsed < total)
            {
                elapsed += Time.deltaTime;

                for (int i = 0; i < arcs.Count; i++)
                {
                    RectTransform rt = arcs[i];
                    if (rt == null) continue;

                    Image arc = rt.GetComponent<Image>();
                    if (arc == null) continue;

                    float t = Mathf.Clamp01((elapsed - delay[i]) / dur[i]);
                    float e = EaseOutCubic(t);

                    arc.fillAmount = target[i] * e;
                    SetAlpha(arc, alpha[i] * e);
                }

                for (int i = 0; i < tracks.Count; i++)
                {
                    RectTransform rt = tracks[i];
                    if (rt == null) continue;

                    Image track = rt.GetComponent<Image>();
                    if (track != null)
                    {
                        float td = ringDuration / SpeedOf(rt);
                        SetAlpha(track, tracksAlpha[i] * EaseOutCubic(Mathf.Clamp01(elapsed / td)));
                    }
                }

                yield return AnimFrame();
            }

            for (int i = 0; i < arcs.Count; i++)
            {
                RectTransform rt = arcs[i];
                if (rt == null) continue;

                Image arc = rt.GetComponent<Image>();
                if (arc == null) continue;

                arc.fillAmount = target[i];
                SetAlpha(arc, alpha[i]);
            }

            for (int i = 0; i < tracks.Count; i++)
            {
                RectTransform rt = tracks[i];
                if (rt == null) continue;

                Image track = rt.GetComponent<Image>();
                if (track != null) SetAlpha(track, tracksAlpha[i]);
            }
        }

        /// <summary>条形（bar / fn / rw / sc / kpiBar）沿主轴生长，按从上到下、从左到右依次展开。</summary>
        IEnumerator GrowFlatBars(Transform root)
        {
            return GrowFlatBars(root, FlatBarPrefixes);
        }

        /// <summary>指定前缀的条形沿主轴生长（主界面堆叠柱用 "BarSeg"）。</summary>
        IEnumerator GrowFlatBars(Transform root, string[] prefixes)
        {
            return GrowFlatBars(root, prefixes, false);
        }

        /// <summary>simultaneous=true 时所有条形同一时刻一起长，不分先后。</summary>
        IEnumerator GrowFlatBars(Transform root, string[] prefixes, bool simultaneous)
        {
            var all = new List<RectTransform>();
            foreach (string prefix in prefixes)
                all.AddRange(CollectPrefix(root, prefix));

            if (all.Count == 0) yield break;

            SortByPosition(all);

            int n = all.Count;
            Vector2[] size = new Vector2[n];
            Vector2[] origin = new Vector2[n];
            float[] alpha = new float[n];

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = all[i];
                if (rt == null) continue;

                Image image = rt.GetComponent<Image>();
                if (image == null) continue;

                if (!flatSize.ContainsKey(rt))
                {
                    flatSize[rt] = rt.sizeDelta;
                    flatPos[rt] = rt.anchoredPosition;
                    flatAlpha[rt] = image.color.a;
                }

                size[i] = flatSize[rt];
                origin[i] = flatPos[rt];
                alpha[i] = flatAlpha[rt];

                rt.sizeDelta = IsVertical(size[i]) ? new Vector2(size[i].x, 0f) : new Vector2(0f, size[i].y);
                SetAlpha(image, 0f);
            }

            yield return new WaitForSeconds(startDelay);

            float stagger = simultaneous ? 0f : flatBarStagger;
            float[] dur = new float[n];
            float[] delay = new float[n];
            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                float s = SpeedOf(all[i]);
                dur[i] = flatBarDuration / s;
                delay[i] = stagger * i / s;
                total = Mathf.Max(total, delay[i] + dur[i]);
            }

            float elapsed = 0f;

            while (elapsed < total)
            {
                elapsed += Time.deltaTime;

                for (int i = 0; i < n; i++)
                {
                    RectTransform rt = all[i];
                    if (rt == null) continue;

                    float t = Mathf.Clamp01((elapsed - delay[i]) / dur[i]);
                    float e = EaseOutCubic(t);

                    if (IsVertical(size[i]))
                    {
                        rt.sizeDelta = new Vector2(size[i].x, size[i].y * e);
                        rt.anchoredPosition = new Vector2(origin[i].x, origin[i].y - rt.pivot.y * size[i].y * (1f - e));
                    }
                    else
                    {
                        rt.sizeDelta = new Vector2(size[i].x * e, size[i].y);
                        rt.anchoredPosition = new Vector2(origin[i].x - rt.pivot.x * size[i].x * (1f - e), origin[i].y);
                    }

                    SetAlpha(rt.GetComponent<Image>(), alpha[i] * e);
                }

                yield return AnimFrame();
            }

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = all[i];
                if (rt == null) continue;

                rt.sizeDelta = size[i];
                rt.anchoredPosition = origin[i];
                SetAlpha(rt.GetComponent<Image>(), alpha[i]);
            }
        }

        /// <summary>格子/散点逐个弹出（缩放 + 淡入）。rowMajor=true 按行优先，否则按 X 从左到右。</summary>
        IEnumerator PopElements(Transform root, string prefix, bool rowMajor, float extraDelay)
        {
            List<RectTransform> cells = CollectPrefix(root, prefix);
            if (cells.Count == 0) yield break;

            if (rowMajor) SortByPosition(cells);
            else cells.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));

            int n = cells.Count;
            Vector3[] scale = new Vector3[n];
            float[] alpha = new float[n];

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = cells[i];
                if (rt == null) continue;

                Image image = rt.GetComponent<Image>();

                if (!cellScale.ContainsKey(rt))
                {
                    cellScale[rt] = rt.localScale;
                    float a = image != null ? image.color.a : 1f;
                    cellAlpha[rt] = a > 0.05f ? a : 1f;
                }

                scale[i] = cellScale[rt];
                alpha[i] = cellAlpha[rt];

                rt.localScale = Vector3.zero;
                SetAlpha(image, 0f);
            }

            yield return new WaitForSeconds(startDelay + extraDelay);

            float total = cellDuration + cellStagger * Mathf.Max(0, n - 1);
            float elapsed = 0f;

            while (elapsed < total)
            {
                elapsed += Time.deltaTime;

                for (int i = 0; i < n; i++)
                {
                    RectTransform rt = cells[i];
                    if (rt == null) continue;

                    float t = Mathf.Clamp01((elapsed - cellStagger * i) / cellDuration);
                    float e = EaseOutCubic(t);

                    rt.localScale = new Vector3(scale[i].x * e, scale[i].y * e, scale[i].z);
                    SetAlpha(rt.GetComponent<Image>(), alpha[i] * e);
                }

                yield return AnimFrame();
            }

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = cells[i];
                if (rt == null) continue;

                rt.localScale = scale[i];
                SetAlpha(rt.GetComponent<Image>(), alpha[i]);
            }
        }

        /// <summary>折线的分段从左往右依次淡入，形成绘制效果。</summary>
        IEnumerator DrawSegments(Transform root, string prefix = "seg")
        {
            List<RectTransform> segs = CollectPrefix(root, prefix);
            if (segs.Count == 0) yield break;

            segs.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));

            int n = segs.Count;
            float[] alpha = new float[n];

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = segs[i];
                if (rt == null) continue;

                Image image = rt.GetComponent<Image>();

                if (!segAlpha.ContainsKey(rt))
                    segAlpha[rt] = image != null ? image.color.a : 1f;

                alpha[i] = segAlpha[rt];
                SetAlpha(image, 0f);
            }

            yield return new WaitForSeconds(startDelay);

            float total = 0.25f + segmentStagger * Mathf.Max(0, n - 1);
            float elapsed = 0f;

            while (elapsed < total)
            {
                elapsed += Time.deltaTime;

                for (int i = 0; i < n; i++)
                {
                    RectTransform rt = segs[i];
                    if (rt == null) continue;

                    float e = EaseOutCubic(Mathf.Clamp01((elapsed - segmentStagger * i) / 0.25f));
                    SetAlpha(rt.GetComponent<Image>(), alpha[i] * e);
                }

                yield return AnimFrame();
            }

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = segs[i];
                if (rt == null) continue;

                SetAlpha(rt.GetComponent<Image>(), alpha[i]);
            }
        }

        /// <summary>指定前缀的图片/文字依次淡入（只改透明度，不改缩放）。</summary>
        IEnumerator FadePrefixes(Transform root, string[] prefixes, float extraDelay)
        {
            List<RectTransform> list = CollectPrefixGraphics(root, prefixes);
            if (list.Count == 0) yield break;

            SortByPosition(list);

            int n = list.Count;
            float[] alpha = new float[n];

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = list[i];
                if (rt == null) continue;

                Graphic graphic = rt.GetComponent<Graphic>();
                if (graphic == null) continue;

                if (!segAlpha.ContainsKey(rt))
                {
                    // 记录原始透明度；若场景里本来就是 0（由数据脚本控制），按 1 处理，避免动画后还是看不见
                    float original = graphic.color.a;
                    segAlpha[rt] = original > 0.05f ? original : 1f;
                }

                alpha[i] = segAlpha[rt];
                SetGraphicAlpha(graphic, 0f);
            }

            yield return new WaitForSeconds(startDelay + extraDelay);

            float step = Mathf.Min(segmentStagger, 0.7f / Mathf.Max(1, n - 1));
            float total = 0.35f + step * Mathf.Max(0, n - 1);
            float elapsed = 0f;

            while (elapsed < total)
            {
                elapsed += Time.deltaTime;

                for (int i = 0; i < n; i++)
                {
                    RectTransform rt = list[i];
                    if (rt == null) continue;

                    float e = EaseOutCubic(Mathf.Clamp01((elapsed - step * i) / 0.35f));
                    SetGraphicAlpha(rt.GetComponent<Graphic>(), alpha[i] * e);
                }

                yield return AnimFrame();
            }

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = list[i];
                if (rt == null) continue;

                SetGraphicAlpha(rt.GetComponent<Graphic>(), alpha[i]);
            }
        }

        /// <summary>按“完整名字”淡入（不会误伤同前缀的文字，比如 qdRingValueTx）。</summary>
        IEnumerator FadeExactNames(Transform root, string[] names, float extraDelay)
        {
            var list = new List<RectTransform>();
            RectTransform[] all = root.GetComponentsInChildren<RectTransform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                for (int k = 0; k < names.Length; k++)
                {
                    if (all[i].name == names[k]) { list.Add(all[i]); break; }
                }
            }
            if (list.Count == 0) yield break;

            int n = list.Count;
            float[] alpha = new float[n];

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = list[i];
                Graphic graphic = rt != null ? rt.GetComponent<Graphic>() : null;
                if (graphic == null) continue;

                if (!segAlpha.ContainsKey(rt)) segAlpha[rt] = graphic.color.a;

                alpha[i] = segAlpha[rt];
                SetGraphicAlpha(graphic, 0f);
            }

            yield return new WaitForSeconds(startDelay + extraDelay);

            float total = 0.35f;
            float elapsed = 0f;
            while (elapsed < total)
            {
                elapsed += Time.deltaTime;
                for (int i = 0; i < n; i++)
                {
                    RectTransform rt = list[i];
                    Graphic graphic = rt != null ? rt.GetComponent<Graphic>() : null;
                    if (graphic == null) continue;

                    float e = EaseOutCubic(Mathf.Clamp01(elapsed / 0.35f));
                    SetGraphicAlpha(graphic, alpha[i] * e);
                }
                yield return AnimFrame();
            }

            for (int i = 0; i < n; i++)
            {
                RectTransform rt = list[i];
                Graphic graphic = rt != null ? rt.GetComponent<Graphic>() : null;
                if (graphic == null) continue;
                SetGraphicAlpha(graphic, alpha[i]);
            }
        }

        /// <summary>需要做生长动画的条形元素名前缀。</summary>
        static readonly string[] FlatBarPrefixes = { "bar", "fn", "rw", "sc", "kpiBar", "span" };

        static bool IsVertical(Vector2 size)
        {
            return size.y > size.x;
        }

        static bool IsFilledArc(Image image)
        {
            return image != null && image.type == Image.Type.Filled;
        }

        /// <summary>按显示顺序排序：先上后下，同一行先左后右。</summary>
        static void SortByPosition(List<RectTransform> list)
        {
            list.Sort((a, b) =>
            {
                if (a == null || b == null) return 0;

                float dy = a.anchoredPosition.y - b.anchoredPosition.y;
                if (Mathf.Abs(dy) > 0.5f) return dy > 0f ? -1 : 1;

                return a.anchoredPosition.x.CompareTo(b.anchoredPosition.x);
            });
        }

        static List<RectTransform> CollectPrefix(Transform root, string prefix)
        {
            var result = new List<RectTransform>();
            Image[] images = root.GetComponentsInChildren<Image>(true);

            foreach (Image image in images)
            {
                if (image != null && image.gameObject.name.StartsWith(prefix))
                    result.Add(image.rectTransform);
            }
            return result;
        }

        static List<RectTransform> CollectPrefixGraphics(Transform root, string[] prefixes)
        {
            var result = new List<RectTransform>();
            Graphic[] graphics = root.GetComponentsInChildren<Graphic>(true);

            foreach (Graphic graphic in graphics)
            {
                if (graphic == null) continue;

                string name = graphic.gameObject.name;
                foreach (string prefix in prefixes)
                {
                    if (name.StartsWith(prefix))
                    {
                        result.Add(graphic.rectTransform);
                        break;
                    }
                }
            }
            return result;
        }

        static float CenterX(RectTransform rect)
        {
            return rect.anchoredPosition.x + rect.rect.center.x;
        }

        static List<RectTransform> Collect(Transform root, string objectName)
        {
            var result = new List<RectTransform>();
            Image[] images = root.GetComponentsInChildren<Image>(true);

            foreach (Image image in images)
            {
                if (image != null && image.gameObject.name == objectName)
                    result.Add(image.rectTransform);
            }

            return result;
        }

        static void SetAlpha(Image image, float alpha)
        {
            if (image == null) return;

            Color c = image.color;
            c.a = alpha;
            image.color = c;
        }

        static void SetGraphicAlpha(Graphic graphic, float alpha)
        {
            if (graphic == null) return;

            Color c = graphic.color;
            c.a = alpha;
            graphic.color = c;
        }

        static float EaseOutCubic(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }
    }

    /// <summary>
    /// 监听页面 Canvas 的激活/关闭，一旦某页被显示就播放图表入场动画。
    /// 不依赖具体的导航脚本（场景里没有挂 TilePanelSwitcher，所以只能靠这里兜底）。
    /// </summary>
    public class PageAnimationWatcher : MonoBehaviour
    {
        static readonly string[] PageNames =
        {
            "Canvas main1", "Canvas main2", "Canvas main3",
            "Canvas main4", "Canvas main5", "Canvas main6"
        };

        Transform[] pages;
        bool[] lastActive;

        void Awake()
        {
            pages = new Transform[PageNames.Length];
            lastActive = new bool[PageNames.Length];

            Transform[] all = Object.FindObjectsOfType<Transform>(true);
            for (int i = 0; i < PageNames.Length; i++)
            {
                for (int k = 0; k < all.Length; k++)
                {
                    if (all[k] != null && all[k].name == PageNames[i]) { pages[i] = all[k]; break; }
                }
            }
        }

        void Update()
        {
            for (int i = 0; i < pages.Length; i++)
            {
                Transform page = pages[i];
                if (page == null) continue;

                bool active = page.gameObject.activeInHierarchy;
                if (active && !lastActive[i])
                {
                    ChartEntranceAnimator.PlayPage(page.gameObject);
                }
                lastActive[i] = active;
            }
        }
    }
}
