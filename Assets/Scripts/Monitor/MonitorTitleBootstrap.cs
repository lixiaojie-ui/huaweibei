using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 全局标题「饲料智慧工厂数字孪生」。
    /// 运行时建一个独立的高层 Canvas，不随页面切换隐藏，所有页面都能看到；
    /// 不挂 GraphicRaycaster，纯展示，不会挡任何点击。
    /// </summary>
    public static class MonitorTitleBootstrap
    {
        const string CanvasName = "[FactoryTitle]";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (Object.FindObjectOfType<Canvas>() != null && GameObject.Find(CanvasName) != null) return;
            if (GameObject.Find(CanvasName) != null) return;

            Font font = LoadFont();
            if (font == null) return;

            GameObject parentCanvas = GameObject.Find("Canvas");
            GameObject canvasGo = new GameObject(CanvasName,
                typeof(RectTransform), typeof(Canvas));

            if (parentCanvas != null)
            {
                // 和其他 UI 一样放进 Canvas 节点下，用 overrideSorting 保持在页面之上
                canvasGo.transform.SetParent(parentCanvas.transform, false);
                RectTransform rt = canvasGo.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;

                Canvas nested = canvasGo.GetComponent<Canvas>();
                nested.overrideSorting = true;
                nested.sortingOrder = 250;
            }
            else
            {
                Object.DontDestroyOnLoad(canvasGo);

                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 250;

                CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 1f;
            }

            BuildTitle(canvasGo.transform, font);
        }

        static void BuildTitle(Transform canvas, Font font)
        {
            GameObject root = NewUI("TitleRoot", canvas);
            RectTransform rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.pivot = new Vector2(0.5f, 0.5f);
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // 只要字：放在顶部 HUD 条带正中，不加底板/副标题/装饰线
            Text title = NewText(root.transform, "Title", "饲料智慧工厂数字孪生", 30,
                new Color32(223, 243, 255, 255), TextAnchor.MiddleCenter, font);
            title.fontStyle = FontStyle.Bold;

            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = new Vector2(0.5f, 1f);
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -16f);
            titleRt.sizeDelta = new Vector2(960f, 48f);

            Shadow shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0.04f, 0.08f, 0.55f);
            shadow.effectDistance = new Vector2(1f, -1f);
        }

        static GameObject NewUI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return go;
        }

        static Text NewText(Transform parent, string name, string content, int size,
                            Color color, TextAnchor anchor, Font font)
        {
            GameObject go = NewUI(name, parent);
            Text text = go.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        static Font LoadFont()
        {
            Font font = DashboardTablesController.LoadBuiltinFont();
            if (font == null)
            {
                try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                catch { }
            }
            return font;
        }
    }
}
