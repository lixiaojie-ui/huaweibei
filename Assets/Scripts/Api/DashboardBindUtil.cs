using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    // 运行时绑定通用工具（无编辑器依赖，仅运行时使用；改动会触发重编译）。
    /// <summary>
    /// 大屏运行时绑定用的通用查找/格式化工具。
    /// 场景里存在未保存改动，控件名可能与构建器不完全一致，因此这里全部采用
    /// “精确名 → 前缀名 → 包含名”的容错查找，找不到就返回 null，绝不抛异常。
    /// </summary>
    public static class DashboardBindUtil
    {
        // ---------------------------------------------------------- 查找

        public static string NormalizeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;

            StringBuilder sb = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (char.IsWhiteSpace(c)) continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        /// <summary>按忽略空格的名称找场景 Canvas（兼容 "Canvas  main5" 这类双空格）。</summary>
        public static Transform FindCanvas(string canonicalName)
        {
            string target = NormalizeName(canonicalName);
            if (target.Length == 0) return null;

            Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null) continue;

                GameObject go = t.gameObject;
                if (go == null) continue;
                if (!go.scene.IsValid()) continue;          // 排除工程资源里的预制体
                if (go.hideFlags != HideFlags.None) continue;
                if (NormalizeName(t.name) != target) continue;
                return t;
            }
            return null;
        }

        public static Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent == null) return null;
            if (parent.name == name) return parent;

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindChildRecursive(parent.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        public static Transform FindChildContaining(Transform parent, string token)
        {
            if (parent == null || string.IsNullOrEmpty(token)) return null;
            if (parent.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0) return parent;

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindChildContaining(parent.GetChild(i), token);
                if (found != null) return found;
            }
            return null;
        }

        static bool NameMatches(string actual, string name)
        {
            if (string.IsNullOrEmpty(actual) || string.IsNullOrEmpty(name)) return false;
            if (actual == name) return true;
            if (!actual.StartsWith(name, StringComparison.Ordinal)) return false;
            if (actual.Length == name.Length) return true;

            char next = actual[name.Length];
            return next == 'U' || next == '_' || next == ' ';
        }

        public static Text FindText(Transform root, string name)
        {
            if (root == null || string.IsNullOrEmpty(name)) return null;

            Transform t = FindChildRecursive(root, name);
            if (t != null)
            {
                Text text = t.GetComponent<Text>();
                if (text != null) return text;
            }

            Text[] all = root.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && NameMatches(all[i].gameObject.name, name)) return all[i];

            return null;
        }

        public static T FindComponent<T>(Transform root, string name) where T : Component
        {
            if (root == null || string.IsNullOrEmpty(name)) return null;

            Transform t = FindChildRecursive(root, name);
            if (t != null)
            {
                T comp = t.GetComponent<T>();
                if (comp != null) return comp;
            }

            T[] all = root.GetComponentsInChildren<T>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && NameMatches(all[i].gameObject.name, name)) return all[i];

            return null;
        }

        public static List<Transform> CollectNamed(Transform root, string name)
        {
            var list = new List<Transform>();
            if (root == null) return list;

            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name == name) list.Add(all[i]);

            return list;
        }

        public static List<Transform> CollectPrefixed(Transform root, string prefix)
        {
            var list = new List<Transform>();
            if (root == null || string.IsNullOrEmpty(prefix)) return list;

            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name.StartsWith(prefix, StringComparison.Ordinal))
                    list.Add(all[i]);

            return list;
        }

        /// <summary>按屏幕位置从上到下、从左到右排序（同名控件在卡片里会重复出现）。</summary>
        public static void SortByScreenPosition(List<Transform> list)
        {
            if (list == null) return;
            list.Sort(delegate(Transform a, Transform b)
            {
                Vector3 pa = a.position;
                Vector3 pb = b.position;
                if (Mathf.Abs(pa.y - pb.y) > 0.5f) return pb.y.CompareTo(pa.y);
                return pa.x.CompareTo(pb.x);
            });
        }

        public static void SetActive(Transform t, bool active)
        {
            if (t == null) return;
            if (t.gameObject.activeSelf != active) t.gameObject.SetActive(active);
        }

        public static void SetActive(Component component, bool active)
        {
            if (component == null) return;
            SetActive(component.transform, active);
        }

        public static void SetActive(GameObject go, bool active)
        {
            if (go == null) return;
            if (go.activeSelf != active) go.SetActive(active);
        }

        // ---------------------------------------------------------- 写入

        public static bool SetText(Transform root, string name, string value)
        {
            Text text = FindText(root, name);
            if (text == null) return false;
            text.text = value;
            return true;
        }

        /// <summary>数值控件宽度变化后，把紧跟其后的单位文字重新贴到数字右侧。</summary>
        public static void AlignUnit(Text valueText, Text unitText)
        {
            if (valueText == null || unitText == null) return;

            float width = valueText.preferredWidth;
            if (width <= 0.01f || float.IsNaN(width)) return;

            Vector2 pos = unitText.rectTransform.anchoredPosition;
            pos.x = valueText.rectTransform.anchoredPosition.x + width + 3f;
            unitText.rectTransform.anchoredPosition = pos;
        }

        // ---------------------------------------------------------- 格式化

        public static string Int0(float value)
        {
            return Mathf.RoundToInt(value).ToString("N0", CultureInfo.InvariantCulture);
        }

        public static string Plain0(float value)
        {
            return Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);
        }

        public static string Fix1(float value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture);
        }

        public static string Fix2(float value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        public static string Signed1(float value)
        {
            return (value >= 0f ? "+" : "") + value.ToString("0.0", CultureInfo.InvariantCulture);
        }

        public static string Pct0(float value)
        {
            return Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture) + "%";
        }

        public static string Pct1(float value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>柱顶数值：≥1000 用 12.3k，否则取整。</summary>
        public static string BarValue(float value)
        {
            if (value >= 1000f)
                return (value / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + "k";
            return Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);
        }

        public static string ShortDate(string iso)
        {
            if (string.IsNullOrEmpty(iso)) return "";
            return iso.Length >= 10 ? iso.Substring(5, 5) : iso;
        }

        public static string Truncate(string value, int maxChars)
        {
            if (string.IsNullOrEmpty(value) || maxChars <= 0) return value ?? "";
            if (value.Length <= maxChars) return value;
            return value.Substring(0, maxChars) + "…";
        }

        // ---------------------------------------------------------- 曲线

        /// <summary>
        /// 与编辑器 SampleEnergyCurve 相同的端点控制点平滑采样（Catmull-Rom 近似），
        /// 用于运行时重绘能耗折线。
        /// </summary>
        public static List<Vector2> SampleSmoothCurve(IList<Vector2> source, int steps)
        {
            var result = new List<Vector2>();
            int n = source != null ? source.Count : 0;
            if (n < 2) return result;
            if (steps < 1) steps = 1;

            for (int i = 0; i < n - 1; i++)
            {
                Vector2 p0 = source[i];
                Vector2 p1 = source[i + 1];
                float dx = p1.x - p0.x;

                float c1x, c2x;
                if (i == 0 || i == n - 2) c1x = p0.x;
                else c1x = p0.x + dx * 0.345f;

                if (i == n - 2) c2x = p0.x + dx * 0.658f;
                else if (i == 0) c2x = p1.x - dx * 0.356f;
                else c2x = p1.x - dx * 0.345f;

                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    float mt = 1f - t;
                    float px = mt * mt * mt * p0.x + 3f * mt * mt * t * c1x +
                               3f * mt * t * t * c2x + t * t * t * p1.x;
                    float py = mt * mt * mt * p0.y + 3f * mt * mt * t * p0.y +
                               3f * mt * t * t * p1.y + t * t * t * p1.y;
                    result.Add(new Vector2(px, py));
                }
            }
            result.Add(source[n - 1]);
            return result;
        }
    }
}
