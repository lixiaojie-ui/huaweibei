using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>HTML 图表 tooltip 的 uGUI 复刻：深色圆角框、标题、左右对齐的行。</summary>
    [AddComponentMenu("Main5/Tooltip")]
    public class Main5Tooltip : MonoBehaviour
    {
        public RectTransform root;
        public RectTransform canvasRect;
        public UIRoundRect background;
        public Text title;
        public Text[] rowLabels = new Text[0];
        public Text[] rowValues = new Text[0];
        public float uiScale = 1f;
        public int titleFontSize = 22;
        public int rowFontSize = 17;

        const float PadX = 7f;
        const float PadY = 5f;
        const float TitleHeight = 16f;
        const float TitleGap = 4f;
        const float RowHeight = 19f;
        const float Gap = 18f;
        const float BoxWidth = 226f;
        const float BoxHeight = 100f;
        const int FontSize = 16;   // 对应设计稿字号 12（FontScale 1.35 后约 16px）

        public void Show(string titleText, string[] labels, string[] values, string[] valueColors, Vector2 screenPosition)
        {
            if (root == null) return;

            root.gameObject.SetActive(true);
            root.SetAsLastSibling();

            int fs = rowFontSize > 0 ? rowFontSize : FontSize;

            if (title != null)
            {
                title.text = titleText;
                title.fontSize = titleFontSize > 0 ? titleFontSize : fs;
                title.gameObject.SetActive(!string.IsNullOrEmpty(titleText));
            }

            int count = Mathf.Min(labels != null ? labels.Length : 0, rowLabels.Length);
            for (int i = 0; i < rowLabels.Length; i++)
            {
                if (rowLabels[i] != null) rowLabels[i].fontSize = fs;
                if (rowValues[i] != null) rowValues[i].fontSize = fs;
            }

            float padX = PadX * uiScale;
            float padY = PadY * uiScale;
            float titleH = Mathf.Max(TitleHeight * uiScale, fs * 1.45f);
            float titleGap = TitleGap * uiScale;
            float rowH = Mathf.Max(RowHeight * uiScale, fs * 1.55f);
            float gap = Gap * uiScale;
            float width = BoxWidth * uiScale;

            for (int i = 0; i < rowLabels.Length; i++)
            {
                bool on = i < count;
                if (rowLabels[i] != null) rowLabels[i].gameObject.SetActive(on);
                if (rowValues[i] != null) rowValues[i].gameObject.SetActive(on);
                if (!on) continue;

                rowLabels[i].text = labels[i];
                rowValues[i].text = values[i];

                Color c = ParseColor(valueColors != null && i < valueColors.Length ? valueColors[i] : "#eaf6ff");
                rowValues[i].color = c;
            }

            bool hasTitle = title != null && title.gameObject.activeSelf;
            float height = padY * 2f + (hasTitle ? titleH + titleGap : 0f) + count * rowH;

            root.sizeDelta = new Vector2(width, height);
            if (background != null)
            {
                background.rectTransform.sizeDelta = new Vector2(width, height);
                background.Refresh();
            }

            if (title != null)
            {
                SetRect(title.rectTransform, padX, padY, width - padX * 2f, titleH);
            }

            for (int i = 0; i < count; i++)
            {
                float top = padY + (title != null && title.gameObject.activeSelf ? titleH + titleGap : 0f) + i * rowH;
                float valueWidth = rowValues[i].preferredWidth;
                float labelWidth = Mathf.Max(0f, width - padX * 2f - gap - valueWidth);

                SetRect(rowLabels[i].rectTransform, padX, top, labelWidth, rowH);
                SetRect(rowValues[i].rectTransform, width - padX - valueWidth, top, valueWidth, rowH);
            }

            Vector2 local;
            if (canvasRect == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPosition, null, out local))
            {
                return;
            }

            Vector2 half = canvasRect.rect.size * 0.5f;
            Vector2 pos = local + new Vector2(30f * uiScale, -40f * uiScale);
            pos.x = Mathf.Clamp(pos.x, -half.x + 2f, half.x - width - 2f);
            pos.y = Mathf.Clamp(pos.y, -half.y + height + 2f, half.y - 2f);
            root.anchoredPosition = pos;
        }

        public void Hide()
        {
            if (root != null) root.gameObject.SetActive(false);
        }

        static void SetRect(RectTransform rt, float x, float top, float w, float h)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, -top);
        }

        static Color ParseColor(string hex)
        {
            Color c;
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out c)) return c;
            return Color.white;
        }
    }
}
