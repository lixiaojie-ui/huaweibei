using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Daima;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 轻量 Markdown 渲染：识别 GFM 表格（| a | b | + |---|:--:|），
/// 用 uGUI 生成带边框的真实表格；表格前后的文字仍用 Text 显示。
/// 不依赖任何第三方插件，免费、离线，Windows/编辑器通用。
/// </summary>
public static class MarkdownTableUI
{
    const int TextFontSize = 21;
    const int TableFontSize = 18;
    const float CellPadX = 9f;
    const float CellPadY = 5f;
    const float MinColWidth = 56f;
    const float MaxColWidth = 320f;
    const float BlockGap = 12f;

    static readonly Color HeaderFill = Rgba(20, 58, 82, 250);
    static readonly Color HeaderBorder = Rgba(58, 130, 166, 255);
    static readonly Color HeaderText = Rgb(0xCF, 0xEF, 0xFF);

    static readonly Color BodyFillA = Rgba(11, 29, 43, 245);
    static readonly Color BodyFillB = Rgba(14, 37, 54, 245);
    static readonly Color BodyBorder = Rgba(34, 82, 108, 230);
    static readonly Color BodyText = Rgb(0xE6, 0xF5, 0xFF);

    // ------------------------------------------------------------------ 对外接口

    /// <summary>文本里是否至少有一张 GFM 表格。</summary>
    public static bool ContainsTable(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;

        string[] lines = SplitLines(text);
        for (int i = 0; i + 1 < lines.Length; i++)
        {
            if (IsTableStart(lines, i)) return true;
        }
        return false;
    }

    /// <summary>
    /// 在 parent（消息气泡）里排版文字和表格。调用方给气泡留 18/14 的内边距，
    /// 返回内容需要的宽高（不含内边距）。
    /// </summary>
    public static void Build(RectTransform parent, Font font, string text, float maxInnerWidth,
                             out float contentWidth, out float contentHeight)
    {
        contentWidth = 0f;
        contentHeight = 0f;
        if (parent == null || string.IsNullOrEmpty(text)) return;

        float maxWidth = Mathf.Max(220f, maxInnerWidth);
        List<Block> blocks = ParseBlocks(text);
        if (blocks.Count == 0) return;

        Text measurer = CreateMeasurer(font);
        try
        {
            for (int i = 0; i < blocks.Count; i++)
            {
                Block block = blocks[i];
                if (block.table != null)
                {
                    LayoutTable(block.table, measurer, maxWidth);
                    // 表格的宽高存在 TableData 里，必须回填到 Block，否则后续文字会叠在表格上。
                    block.width = block.table.width;
                    block.height = block.table.height;
                }
                else
                {
                    LayoutText(block, measurer, maxWidth);
                }

                contentWidth = Mathf.Max(contentWidth, block.width);
                contentHeight += block.height;
                if (i > 0) contentHeight += BlockGap;
            }

            const float padX = 18f;
            const float padY = 14f;

            float y = 0f;
            for (int i = 0; i < blocks.Count; i++)
            {
                Block block = blocks[i];
                if (block.table != null)
                {
                    CreateTable(parent, font, block.table, padX, padY + y);
                }
                else
                {
                    Text label = NewText(parent, "MdText", block.text, TextFontSize, AgentMain6UI.TextMain,
                                         TextAnchor.UpperLeft, FontStyle.Normal, font);
                    label.lineSpacing = 1.3f;
                    SetTopLeft(label.rectTransform, padX, padY + y, block.width, block.height);
                }

                y += block.height + BlockGap;
            }
        }
        finally
        {
            if (measurer != null) UnityEngine.Object.Destroy(measurer.gameObject);
        }
    }

    /// <summary>把带表格的 Markdown 转成适合朗读的纯文本（表格行用逗号分句）。</summary>
    public static string ToSpeechText(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        StringBuilder sb = new StringBuilder();
        string[] lines = SplitLines(text);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (i + 1 < lines.Length && IsTableStart(lines, i))
            {
                string[] header = SplitRow(line);
                if (header.Length > 0)
                {
                    sb.Append(string.Join("，", header).Trim());
                    sb.Append('\n');
                }
                i++; // 跳过分隔行
                continue;
            }
            if (IsPipeRow(line) && (IsSeparatorRow(line) || NearTable(lines, i)))
            {
                string[] cells = SplitRow(line);
                if (IsSeparatorRow(line)) continue;
                sb.Append(string.Join("，", cells).Trim());
                sb.Append('\n');
                continue;
            }
            sb.Append(line);
            sb.Append('\n');
        }
        return sb.ToString();
    }

    static bool NearTable(string[] lines, int index)
    {
        for (int k = Mathf.Max(0, index - 6); k < Mathf.Min(lines.Length, index + 7); k++)
        {
            if (k + 1 < lines.Length && IsTableStart(lines, k)) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ 解析

    sealed class Block
    {
        public string text;
        public TableData table;
        public float width;
        public float height;
    }

    sealed class TableData
    {
        public string[] headers;
        public List<string[]> rows = new List<string[]>();
        public TextAnchor[] aligns;
        public float[] widths;
        public float[] rowHeights;
        public float width;
        public float height;
        public int Columns { get { return headers != null ? headers.Length : 0; } }
    }

    static List<Block> ParseBlocks(string text)
    {
        var blocks = new List<Block>();
        string[] lines = SplitLines(text);
        StringBuilder buffer = new StringBuilder();
        var bufferLines = new List<string>();

        for (int i = 0; i < lines.Length; i++)
        {
            if (i + 1 < lines.Length && IsTableStart(lines, i))
            {
                FlushTextBlock(blocks, buffer, bufferLines);
                TableData table = ParseTable(lines, ref i);
                if (table != null && table.Columns > 0)
                    blocks.Add(new Block { table = table });
                continue;
            }

            buffer.AppendLine(lines[i]);
            bufferLines.Add(lines[i]);
        }

        FlushTextBlock(blocks, buffer, bufferLines);
        return blocks;
    }

    static void FlushTextBlock(List<Block> blocks, StringBuilder buffer, List<string> lines)
    {
        if (buffer.Length == 0) return;

        string value = buffer.ToString().Trim('\n', '\r', ' ');
        buffer.Length = 0;
        lines.Clear();

        if (value.Length == 0) return;
        blocks.Add(new Block { text = CleanText(value) });
    }

    static TableData ParseTable(string[] lines, ref int index)
    {
        string[] headerCells = SplitRow(lines[index]);
        if (headerCells.Length == 0) return null;

        int cols = headerCells.Length;
        string[] separator = SplitRow(lines[index + 1]);
        if (separator.Length == 0) return null;

        var table = new TableData
        {
            headers = new string[cols],
            aligns = new TextAnchor[cols]
        };

        for (int c = 0; c < cols; c++)
        {
            table.headers[c] = CleanCell(headerCells[c]);
            string sep = c < separator.Length ? separator[c].Trim() : string.Empty;
            bool left = sep.StartsWith(":", StringComparison.Ordinal);
            bool right = sep.EndsWith(":", StringComparison.Ordinal);
            table.aligns[c] = left && right
                ? TextAnchor.MiddleCenter
                : right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        }

        int i = index + 2;
        while (i < lines.Length)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line) || !IsPipeRow(line) || IsSeparatorRow(line))
                break;

            string[] cells = SplitRow(line);
            if (cells.Length == 0) break;

            var row = new string[cols];
            for (int c = 0; c < cols; c++)
                row[c] = c < cells.Length ? CleanCell(cells[c]) : string.Empty;

            table.rows.Add(row);
            i++;
        }

        index = i - 1;
        return table;
    }

    static bool IsTableStart(string[] lines, int index)
    {
        if (index < 0 || index + 1 >= lines.Length) return false;

        string head = lines[index];
        string sep = lines[index + 1];
        if (string.IsNullOrWhiteSpace(head) || string.IsNullOrWhiteSpace(sep)) return false;
        if (!IsPipeRow(head) || !IsPipeRow(sep)) return false;
        if (!IsSeparatorRow(sep)) return false;

        return SplitRow(head).Length > 0;
    }

    static bool IsPipeRow(string line)
    {
        return !string.IsNullOrEmpty(line) &&
               (line.IndexOf('|') >= 0 || line.IndexOf('｜') >= 0);
    }

    static bool IsSeparatorRow(string line)
    {
        string[] cells = SplitRow(line);
        if (cells.Length == 0) return false;

        for (int i = 0; i < cells.Length; i++)
        {
            string cell = cells[i].Trim();
            if (cell.Length < 3) return false;

            int start = 0;
            int end = cell.Length;
            if (cell[0] == ':') start++;
            if (end > start && cell[end - 1] == ':') end--;
            if (end - start < 3) return false;

            for (int k = start; k < end; k++)
            {
                if (cell[k] != '-') return false;
            }
        }
        return true;
    }

    static string[] SplitRow(string line)
    {
        if (line == null) return new string[0];

        string value = line.Replace('｜', '|').Trim();
        if (value.Length == 0) return new string[0];

        if (value[0] == '|') value = value.Substring(1);
        if (value.Length > 0 && value[value.Length - 1] == '|')
            value = value.Substring(0, value.Length - 1);

        string[] raw = value.Split('|');
        var cells = new List<string>(raw.Length);
        for (int i = 0; i < raw.Length; i++)
            cells.Add(raw[i].Trim());

        return cells.ToArray();
    }

    static string[] SplitLines(string text)
    {
        return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
    }

    static string CleanCell(string cell)
    {
        if (string.IsNullOrEmpty(cell)) return string.Empty;
        return CleanText(cell).Replace("\n", " ").Trim();
    }

    static string CleanText(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        value = Regex.Replace(value, @"\[([^\]]*)\]\([^)]*\)", "$1");
        value = value.Replace("**", string.Empty).Replace("__", string.Empty);
        value = value.Replace("`", string.Empty);
        value = value.Replace("<br>", "\n").Replace("<br/>", "\n").Replace("<br />", "\n");
        return value;
    }

    // ------------------------------------------------------------------ 尺寸计算

    static Text CreateMeasurer(Font font)
    {
        GameObject go = new GameObject("MarkdownMeasure", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.hideFlags = HideFlags.HideAndDontSave;

        Text text = go.GetComponent<Text>();
        text.font = font;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.lineSpacing = 1.3f;
        return text;
    }

    static Vector2 Measure(Text measurer, string value, int size, FontStyle style, float maxWidth)
    {
        measurer.fontSize = size;
        measurer.fontStyle = style;

        float ppu = measurer.pixelsPerUnit > 0f ? measurer.pixelsPerUnit : 1f;
        TextGenerator generator = measurer.cachedTextGeneratorForLayout;

        float preferred = generator.GetPreferredWidth(
            value ?? string.Empty, measurer.GetGenerationSettings(Vector2.zero)) / ppu;
        float width = Mathf.Clamp(preferred, 24f, Mathf.Max(24f, maxWidth));

        float height = generator.GetPreferredHeight(
            value ?? string.Empty, measurer.GetGenerationSettings(new Vector2(width, 0f))) / ppu;
        if (height <= 0f) height = size * 1.5f;

        return new Vector2(width, height);
    }

    static void LayoutText(Block block, Text measurer, float maxWidth)
    {
        Vector2 size = Measure(measurer, block.text, TextFontSize, FontStyle.Normal, maxWidth);
        block.width = Mathf.Max(24f, size.x);
        block.height = Mathf.Max(20f, size.y);
    }

    static void LayoutTable(TableData table, Text measurer, float maxWidth)
    {
        int cols = table.Columns;
        if (cols <= 0) return;

        table.widths = new float[cols];
        float total = 0f;

        for (int c = 0; c < cols; c++)
        {
            float widest = 0f;

            Vector2 headerSize = Measure(measurer, table.headers[c], TableFontSize, FontStyle.Bold, MaxColWidth);
            widest = Mathf.Max(widest, headerSize.x);

            for (int r = 0; r < table.rows.Count; r++)
            {
                Vector2 cellSize = Measure(measurer, table.rows[r][c], TableFontSize, FontStyle.Normal, MaxColWidth);
                widest = Mathf.Max(widest, cellSize.x);
            }

            float width = Mathf.Clamp(widest + CellPadX * 2f, MinColWidth, MaxColWidth);
            table.widths[c] = width;
            total += width;
        }

        if (total > maxWidth)
        {
            float scale = maxWidth / total;
            total = 0f;
            for (int c = 0; c < cols; c++)
            {
                table.widths[c] = Mathf.Max(MinColWidth, table.widths[c] * scale);
                total += table.widths[c];
            }

            // 列太多、缩到最小还放不下时，均分可用宽度。
            if (total > maxWidth && cols > 0)
            {
                float even = Mathf.Max(20f, maxWidth / cols);
                for (int c = 0; c < cols; c++) table.widths[c] = even;
                total = even * cols;
            }
        }

        table.width = total;
        table.rowHeights = new float[table.rows.Count + 1];
        float height = 0f;

        for (int r = 0; r <= table.rows.Count; r++)
        {
            float rowHeight = 0f;
            for (int c = 0; c < cols; c++)
            {
                string cell = r == 0 ? table.headers[c] : table.rows[r - 1][c];
                FontStyle style = r == 0 ? FontStyle.Bold : FontStyle.Normal;
                float cellMax = Mathf.Max(20f, table.widths[c] - CellPadX * 2f);
                Vector2 size = Measure(measurer, cell, TableFontSize, style, cellMax);
                rowHeight = Mathf.Max(rowHeight, size.y + CellPadY * 2f);
            }

            rowHeight = Mathf.Max(rowHeight, r == 0 ? 36f : 32f);
            table.rowHeights[r] = rowHeight;
            height += rowHeight;
        }

        table.height = height;
    }

    // ------------------------------------------------------------------ 绘制

    static void CreateTable(RectTransform parent, Font font, TableData table, float left, float top)
    {
        GameObject root = NewGo("MdTable", parent);
        RectTransform rootRect = root.GetComponent<RectTransform>();
        SetTopLeft(rootRect, left, top, table.width, table.height);

        float y = 0f;
        for (int r = 0; r <= table.rows.Count; r++)
        {
            bool header = r == 0;
            float rowHeight = table.rowHeights[r];
            float x = 0f;

            for (int c = 0; c < table.Columns; c++)
            {
                Color fill = header ? HeaderFill : ((r % 2 == 0) ? BodyFillA : BodyFillB);
                Color border = header ? HeaderBorder : BodyBorder;

                GameObject cellGo = NewGo(header ? "Th" + c : "Td" + r + "_" + c, root.transform);
                UIRoundRect bg = cellGo.AddComponent<UIRoundRect>();
                bg.color = fill;
                bg.radius = 0f;
                bg.borderWidth = 1f;
                bg.borderColor = border;
                bg.raycastTarget = false;
                SetTopLeft(bg.rectTransform, x, y, table.widths[c], rowHeight);

                string value = header ? table.headers[c] : table.rows[r - 1][c];
                Text label = NewText(cellGo.transform, "Text", value, TableFontSize,
                                     header ? HeaderText : BodyText,
                                     header ? TextAnchor.MiddleCenter : table.aligns[c],
                                     header ? FontStyle.Bold : FontStyle.Normal, font);
                Stretch(label.rectTransform, CellPadX, CellPadY, CellPadX, CellPadY);
                label.lineSpacing = 1.1f;

                x += table.widths[c];
            }

            y += rowHeight;
        }
    }

    static GameObject NewGo(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.layer = parent != null ? parent.gameObject.layer : 5;
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }

    static Text NewText(Transform parent, string name, string value, int size, Color color,
                        TextAnchor alignment, FontStyle style, Font font)
    {
        GameObject go = NewGo(name, parent);
        Text text = go.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.fontStyle = style;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    static Color Rgb(int r, int g, int b)
    {
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }

    static Color Rgba(int r, int g, int b, int a)
    {
        return new Color(r / 255f, g / 255f, b / 255f, a / 255f);
    }
}
