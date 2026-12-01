using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 页签联动：点击 TileButton3 时隐藏背景图 Image 123 / Image 123 (1)，
    /// 点击其它页签（TileButton1/2/4/5、Button robot）时恢复显示。
    /// 这两张图挂在根 Canvas 下，不随 Canvas mainN 的显隐自动切换，所以单独处理。
    /// </summary>
    public static class TileButtonImageToggle
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            // 底板位置的整理已改到编辑器脚本 WingInstaller 中完成（写入场景，运行前后都可见）
            var targets = new List<GameObject>();
            Transform[] transforms = Object.FindObjectsOfType<Transform>(true);

            foreach (Transform t in transforms)
            {
                if (t != null && IsTargetName(t.name)) targets.Add(t.gameObject);
            }

            if (targets.Count == 0)
            {
                Debug.LogWarning("[TileButtonImageToggle] 没有找到 Image 123 / Image 123 (1)。");
                return;
            }

            Button[] buttons = Object.FindObjectsOfType<Button>(true);
            foreach (Button button in buttons)
            {
                if (button == null) continue;

                string buttonName = button.gameObject.name;
                if (buttonName == "TileButton3")
                    button.onClick.AddListener(() => SetVisible(targets, false));
                else if (buttonName.StartsWith("TileButton") || buttonName == "Button robot")
                    button.onClick.AddListener(() => SetVisible(targets, true));
            }
        }

        static bool IsTargetName(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return false;

            string normalized = objectName.Replace(" ", "").Replace("（", "(").Replace("）", ")");
            return normalized == "Image123"
                || normalized == "Image123(1)"
                || normalized == "Image123(2)";
        }

        /// <summary>
        /// 把根 Canvas 下的 Image 123 / Image 123 (1) 挂进 Canvas main1 的左右面板，
        /// 作为第一页左右面板的底图（放在面板内容最底层），这样它们就跟着第一页一起显隐。
        /// </summary>
        static void AttachBackdropToFirstPage()
        {
            Transform page = FindByName("Canvas main1");
            if (page == null) return;

            Transform leftPanel = FindPanel(page, "Canvas left1");
            Transform rightPanel = FindPanel(page, "Canvas right1");

            // 第一页自己的底板可能叫 Image 123 / Image 123 (1) / Image 123 (2)，
            // 直接按横向位置分左右：最左的进左面板，最右的进右面板。
            var wings = new List<Transform>();
            Transform[] children = page.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform t = children[i];
                if (t == null || t == page) continue;
                if (IsTargetName(t.name)) wings.Add(t);
            }

            Transform left = null;
            Transform right = null;
            if (wings.Count > 0)
            {
                wings.Sort((a, b) => a.position.x.CompareTo(b.position.x));
                left = AttachWing(wings[0], leftPanel);
                if (wings.Count > 1) right = AttachWing(wings[wings.Count - 1], rightPanel);
            }

            // 第一页自己没有底板时，用挂在根 Canvas 上的那些
            if (left == null) left = AttachRootLevel("Image 123", leftPanel);
            if (right == null) right = AttachRootLevel("Image 123 (1)", rightPanel);

            // 其它页面缺底板时，也从第一页复制一对（已有就跳过，避免叠两层）
            string[] otherPages = { "Canvas main2", "Canvas main3", "Canvas main4", "Canvas main5" };
            for (int i = 0; i < otherPages.Length; i++)
            {
                Transform other = FindByName(otherPages[i]);
                if (other == null || HasWings(other)) continue;

                string index = other.name.Replace("Canvas main", "");
                Transform otherLeft = FindPanel(other, "Canvas left" + index);
                Transform otherRight = FindPanel(other, "Canvas right" + index);

                AttachCopyTo(left, otherLeft != null ? otherLeft : other);
                AttachCopyTo(right, otherRight != null ? otherRight : other);
            }
        }

        static bool HasWings(Transform page)
        {
            Transform[] all = page.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && IsTargetName(all[i].name)) return true;
            }
            return false;
        }

        static Transform AttachWing(Transform wing, Transform panel)
        {
            if (wing == null || panel == null) return null;

            wing.SetParent(panel, true);
            Stretch(wing);
            wing.SetAsFirstSibling();
            wing.gameObject.SetActive(true);
            Debug.Log("[TileButtonImageToggle] " + wing.name + " 已作为底图挂到 " + panel.name);
            return wing;
        }

        /// <summary>底板铺满所在面板，避免换父节点后锚点坐标错位跑到屏幕外。</summary>
        static void Stretch(Transform t)
        {
            RectTransform rt = t as RectTransform;
            if (rt == null) return;

            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static Transform FindByName(string objectName)
        {
            Transform[] all = Object.FindObjectsOfType<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == objectName) return all[i];
            }
            return null;
        }

        /// <summary>找根 Canvas 下（不属于任何 Canvas mainN）的底板并挂到指定面板。</summary>
        static Transform AttachRootLevel(string objectName, Transform panel)
        {
            if (panel == null) return null;

            Transform[] all = Object.FindObjectsOfType<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform target = all[i];
                if (target == null || target.name != objectName) continue;
                if (IsInsidePage(target)) continue;

                target.SetParent(panel, true);
                target.SetAsFirstSibling();
                target.gameObject.SetActive(true);
                Debug.Log("[TileButtonImageToggle] 根节点 " + objectName + " 已移到 " + panel.name);
                return target;
            }
            return null;
        }

        static bool IsInsidePage(Transform t)
        {
            Transform cur = t.parent;
            while (cur != null)
            {
                if (cur.name.StartsWith("Canvas main")) return true;
                cur = cur.parent;
            }
            return false;
        }

        static Transform FindPanel(Transform page, string panelName)
        {
            Transform[] all = page.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == panelName) return all[i];
            }
            Debug.LogWarning("[TileButtonImageToggle] 找不到面板 " + panelName);
            return null;
        }

        static void AttachCopyTo(Transform source, Transform panel)
        {
            if (source == null || panel == null) return;

            GameObject copy = Object.Instantiate(source.gameObject, panel, true);
            copy.name = source.name;
            Stretch(copy.transform);
            copy.transform.SetAsFirstSibling();
            copy.SetActive(true);
        }

        static void SetVisible(List<GameObject> targets, bool visible)
        {
            foreach (GameObject target in targets)
            {
                if (target != null) target.SetActive(visible);
            }
            Debug.Log("[TileButtonImageToggle] Image 123 显示：" + visible);
        }
    }
}
