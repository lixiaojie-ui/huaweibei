using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// Canvas right5 能源卡片上的异常感叹号：
    /// 设备有异常时"!"持续跳动（外圈保持静止），鼠标悬停显示该工段下所有异常设备的
    /// 设备名、发生时间、故障现象和处理建议。运行时自动挂载，不改动场景文件。
    /// </summary>
    [AddComponentMenu("Main5/Right5 Alarm Pulse")]
    public class Right5AlarmPulse : MonoBehaviour
    {
        const string TargetCanvas = "Canvas right5";
        const float ScanInterval = 0.5f;
        const float HopHz = 0.85f;
        const float BounceScale = 0.06f;
        const float BounceOffset = 3f;
        const float HitPadding = 8f;
        const float TipWidth = 460f;
        const float TipPad = 16f;

        class Fault
        {
            public string device;
            public string time;
            public string symptom;
            public string advice;

            public Fault(string device, string time, string symptom, string advice)
            {
                this.device = device;
                this.time = time;
                this.symptom = symptom;
                this.advice = advice;
            }
        }

        class AlarmItem
        {
            public RectTransform mark;
            public Vector2 markHome;
            public float phase;
            public string section;
            public Text source;
        }

        static readonly Dictionary<string, Fault[]> FaultBook = new Dictionary<string, Fault[]>
        {
            {
                "原料与前处理", new[]
                {
                    new Fault("投料机 T4", "14:32", "输送带跑偏 3.5 mm（阈值 2 mm）", "停机校正托辊，检查张紧装置后低速试运行"),
                    new Fault("除铁器 D2", "13:58", "磁力衰减至 62%（阈值 80%）", "清理磁芯异物，安排更换磁块")
                }
            },
            {
                "一混配料与发酵", new[]
                {
                    new Fault("发酵罐 F5", "14:12", "搅拌轴承温度 82℃（阈值 75℃）", "补充润滑脂，检查冷却水流量是否正常"),
                    new Fault("配料秤 B2", "13:40", "计量偏差 +1.8%（允许 ±1%）", "重新标定称重传感器，复秤验证")
                }
            },
            {
                "二混配料与混合", new[]
                {
                    new Fault("混合机 H3", "14:20", "主轴振动 4.8 mm/s（阈值 4.0）", "紧固地脚螺栓，复测振动值"),
                    new Fault("液体添加泵 P6", "14:05", "流量 0.6 m³/h（额定 1.2）", "检查管路堵塞与泵体密封")
                }
            },
            {
                "烘干包装与码垛", new[]
                {
                    new Fault("烘干机 D1", "14:26", "出料水分 14.8%（目标 12.5%）", "提高热风温度，适当降低进料速度"),
                    new Fault("码垛机 S1", "14:10", "连续抓取失败 2 次", "校准视觉定位，清理吸盘")
                }
            },
            {
                "动力控制与环保", new[]
                {
                    new Fault("空压机 A1", "14:18", "排气压力 0.62 MPa（阈值 0.70）", "检查进气过滤器与管路泄漏点"),
                    new Fault("除尘风机 W1", "14:02", "粉尘排放 12 mg/m³（阈值 10）", "更换滤袋，检查脉冲阀动作")
                }
            }
        };

        static Right5AlarmPulse instance;

        readonly List<AlarmItem> items = new List<AlarmItem>();
        Canvas canvas;
        Canvas rootCanvas;
        RectTransform tip;
        Text tipText;
        Font tipFont;
        AlarmItem hovered;
        float nextScan;
        int scannedCanvasId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (instance != null) return;

            GameObject host = new GameObject("Right5AlarmPulse");
            instance = host.AddComponent<Right5AlarmPulse>();
        }

        void Update()
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + ScanInterval;
                Scan();
            }

            Animate();
            UpdateHover();
        }

        void Scan()
        {
            if (canvas == null)
            {
                Canvas[] all = Resources.FindObjectsOfTypeAll<Canvas>();
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].name == TargetCanvas)
                    {
                        canvas = all[i];
                        break;
                    }
                }
            }

            if (canvas == null) return;
            if (scannedCanvasId == canvas.GetInstanceID()) return;

            scannedCanvasId = canvas.GetInstanceID();
            rootCanvas = canvas.rootCanvas != null ? canvas.rootCanvas : canvas;

            RectTransform[] rects = canvas.GetComponentsInChildren<RectTransform>(true);
            for (int i = 0; i < rects.Length; i++)
            {
                RectTransform rt = rects[i];
                if (rt == null || rt.name != "altIconT") continue;

                AlarmItem item = new AlarmItem();
                item.mark = rt;
                item.markHome = rt.anchoredPosition;
                item.phase = items.Count * 0.18f;
                item.source = rt.GetComponent<Text>();
                item.section = ReadText(rt.parent, "badge");
                if (string.IsNullOrEmpty(item.section)) item.section = ReadText(rt.parent, "title");
                if (string.IsNullOrEmpty(item.section)) item.section = "设备异常";

                items.Add(item);
            }
        }

        static string ReadText(Transform root, string childName)
        {
            if (root == null) return null;

            Transform child = root.Find(childName);
            if (child == null) return null;

            Text text = child.GetComponent<Text>();
            if (text == null) text = child.GetComponentInChildren<Text>(true);
            return text != null ? text.text.Trim() : null;
        }

        void Animate()
        {
            float t = Time.unscaledTime;

            for (int i = 0; i < items.Count; i++)
            {
                AlarmItem item = items[i];
                if (item.mark == null) continue;

                if (!item.mark.gameObject.activeInHierarchy)
                {
                    item.mark.localScale = Vector3.one;
                    item.mark.anchoredPosition = item.markHome;
                    continue;
                }

                // 单周期正弦：0→1→0 平滑起落，没有硬砸地的顿挫感
                float p = Mathf.Repeat(t * HopHz + item.phase, 1f);
                float hop = Mathf.Sin(p * Mathf.PI);
                float scale = 1f + BounceScale * hop;

                // 只让感叹号本身跳动，外圈底板保持不动
                item.mark.localScale = new Vector3(scale, scale, 1f);
                item.mark.anchoredPosition = item.markHome + new Vector2(0f, BounceOffset * hop);
            }
        }

        void UpdateHover()
        {
            Vector2 pointer = Input.mousePosition;
            AlarmItem hit = null;

            for (int i = 0; i < items.Count; i++)
            {
                AlarmItem item = items[i];
                if (item.mark == null || !item.mark.gameObject.activeInHierarchy) continue;
                if (Contains(item.mark, pointer))
                {
                    hit = item;
                    break;
                }
            }

            if (hit == hovered)
            {
                if (hit != null) Show(hit, pointer);
                return;
            }

            hovered = hit;

            if (hit == null)
            {
                HideTip();
                return;
            }

            Show(hit, pointer);
        }

        void Show(AlarmItem item, Vector2 pointer)
        {
            EnsureTip(item.source);
            if (tip == null) return;

            tip.gameObject.SetActive(true);
            tip.SetAsLastSibling();

            Fault[] faults = ResolveFaults(item.section);

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("<size=22><b>").Append(item.section).Append("</b></size>");
            sb.Append("  <size=16><color=#FFB347>").Append(faults.Length).Append(" 台设备异常</color></size>\n");

            string[] marks = { "①", "②", "③", "④", "⑤", "⑥" };

            for (int i = 0; i < faults.Length; i++)
            {
                Fault f = faults[i];
                string mark = i < marks.Length ? marks[i] : "·";

                sb.Append("\n<size=18><color=#EAF6FF>").Append(mark).Append(' ').Append(f.device)
                  .Append("</color>   <color=#8FB6D3>").Append(f.time).Append("</color></size>\n");
                sb.Append("<size=17><color=#FFD37A>").Append(f.symptom).Append("</color></size>\n");
                sb.Append("<size=17><color=#7FD3FF>建议：").Append(f.advice).Append("</color></size>");
            }

            tipText.text = sb.ToString();
            tipText.rectTransform.sizeDelta = new Vector2(TipWidth - TipPad * 2f, 0f);

            float height = tipText.preferredHeight + TipPad * 2f;
            tip.sizeDelta = new Vector2(TipWidth, height);

            PositionTip(pointer, height);
        }

        Fault[] ResolveFaults(string section)
        {
            if (!string.IsNullOrEmpty(section))
            {
                foreach (KeyValuePair<string, Fault[]> pair in FaultBook)
                {
                    if (section.Contains(pair.Key) || pair.Key.Contains(section)) return pair.Value;
                }
            }

            return new[]
            {
                new Fault((string.IsNullOrEmpty(section) ? "设备" : section) + " 1#设备", "14:32",
                    "运行参数超出设定阈值", "检查设备运行状态，复核工艺参数后复位")
            };
        }

        void EnsureTip(Text source)
        {
            if (tip != null) return;
            if (rootCanvas == null) return;

            if (tipFont == null)
            {
                tipFont = source != null ? source.font : null;
                if (tipFont == null) tipFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            GameObject go = new GameObject("Right5AlarmTip", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(rootCanvas.transform, false);

            tip = (RectTransform)go.transform;
            tip.anchorMin = new Vector2(0.5f, 0.5f);
            tip.anchorMax = new Vector2(0.5f, 0.5f);
            tip.pivot = new Vector2(0f, 1f);
            tip.sizeDelta = new Vector2(TipWidth, 200f);

            Image bg = go.GetComponent<Image>();
            bg.color = new Color32(4, 20, 34, 238);
            bg.raycastTarget = false;

            GameObject bar = new GameObject("accent", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(tip, false);
            RectTransform barRect = (RectTransform)bar.transform;
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(0f, 1f);
            barRect.pivot = new Vector2(0f, 0.5f);
            barRect.sizeDelta = new Vector2(3f, 0f);
            barRect.anchoredPosition = Vector2.zero;
            Image barImage = bar.GetComponent<Image>();
            barImage.color = new Color32(255, 154, 60, 255);
            barImage.raycastTarget = false;

            GameObject textGo = new GameObject("text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(tip, false);

            RectTransform textRect = (RectTransform)textGo.transform;
            textRect.anchorMin = new Vector2(0f, 1f);
            textRect.anchorMax = new Vector2(0f, 1f);
            textRect.pivot = new Vector2(0f, 1f);
            textRect.anchoredPosition = new Vector2(TipPad, -TipPad);

            tipText = textGo.GetComponent<Text>();
            tipText.font = tipFont;
            tipText.fontSize = 18;
            tipText.supportRichText = true;
            tipText.lineSpacing = 1.15f;
            tipText.alignment = TextAnchor.UpperLeft;
            tipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            tipText.verticalOverflow = VerticalWrapMode.Overflow;
            tipText.color = Color.white;
            tipText.raycastTarget = false;
        }

        void PositionTip(Vector2 pointer, float height)
        {
            if (tip == null || rootCanvas == null) return;

            RectTransform rootRect = (RectTransform)rootCanvas.transform;
            Camera cam = rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;

            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, pointer, cam, out local)) return;

            float halfW = rootRect.rect.width * 0.5f;
            float halfH = rootRect.rect.height * 0.5f;

            float x = local.x + 26f;
            float y = local.y - 30f;

            if (x + TipWidth > halfW - 12f) x = local.x - 26f - TipWidth;
            x = Mathf.Clamp(x, -halfW + 12f, halfW - TipWidth - 12f);
            y = Mathf.Clamp(y, -halfH + height + 12f, halfH - 12f);

            tip.anchoredPosition = new Vector2(x, y);
        }

        void HideTip()
        {
            if (tip != null) tip.gameObject.SetActive(false);
        }

        bool Contains(RectTransform rt, Vector2 screenPoint)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy) return false;

            Camera cam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;

            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPoint, cam, out local)) return false;

            Rect rect = rt.rect;
            rect.xMin -= HitPadding;
            rect.xMax += HitPadding;
            rect.yMin -= HitPadding;
            rect.yMax += HitPadding;

            return rect.Contains(local);
        }
    }
}
