using System;
using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// 华为云 AgentArts 智能体运行时 -> Unity 客户端（统一智能体）。
/// 放进 Assets/Scripts，挂到场景物体上，填 Invoke Url 和 Api Key 即可。
/// 页面交互由 AgentMain6Panel 负责；本脚本只负责发请求和解析回答。
/// </summary>
[DisallowMultipleComponent]
public class AgentArtsChat : MonoBehaviour
{
    [Header("1. 运行时接口（.../runtimes/{运行时名称}/invocations，整条复制）")]
    public string invokeUrl = "";

    [Header("2. API Key（只填 Key 本身，不要带 Bearer，代码会自动加）")]
    public string apiKey = "";

    [Header("3. 其他（一般不用改）")]
    public string userId = "unity-editor-001";
    [Tooltip("秒。智能体思考时间长，建议 90~120")]
    public int timeoutSeconds = 120;
    [Tooltip("测试窗口位置。同时挂多个智能体时，把它们错开，避免窗口重叠")]
    public Vector2 guiPosition = new Vector2(10, 10);

    [Header("4. 统一入口用（可选）")]
    [Tooltip("模块名，例如 计划调度。统一入口会显示这个名字")]
    public string displayName = "";
    [Tooltip("关掉后不显示测试窗口，只作为统一入口的下游被调用")]
    public bool showTestWindow = true;

    // 同一次对话复用同一个 SessionId，Agent 侧才会关联上下文；点“新会话”会重置
    private string sessionId;
    private string input = "";
    private readonly StringBuilder log = new StringBuilder();
    private Vector2 scroll;
    private bool sending;

    public string Url { get { return (invokeUrl ?? string.Empty).Trim(); } }
    public string Key { get { return (apiKey ?? string.Empty).Trim(); } }

    /// <summary>接口地址和 Key 是否都已填写。</summary>
    public bool HasConfig
    {
        get { return Url.Length > 0 && Key.Length > 0; }
    }

    // 请求体字段名：华为云低代码智能体要的是 query（不是 message）
    [Serializable]
    private class Payload
    {
        public string query;
    }

    void Awake()
    {
        NewSession();
    }

    public void NewSession()
    {
        sessionId = Guid.NewGuid().ToString("N");
        log.Clear();
        log.AppendLine("[新会话] 已重置上下文");
    }

    /// <summary>发送一句话。ok 返回整理后的纯文本回答，fail 返回错误详情。</summary>
    public void Send(string text, Action<string> ok, Action<string> fail)
    {
        if (!HasConfig)
        {
            if (fail != null)
                fail("尚未配置 AgentArts 接口：请选中场景里的 AgentClient，填写 Invoke Url 和 Api Key 后重试。");
            return;
        }

        string query = text == null ? string.Empty : text.Trim();
        if (query.Length == 0)
        {
            if (fail != null) fail("消息内容为空。");
            return;
        }

        StartCoroutine(CoSend(query, ok, fail));
    }

    /// <summary>SSE 只收到 task_start / task_end、没有正文时的提示。</summary>
    public const string EmptyAnswerMessage =
        "本次智能体没有返回正文（只收到 task_start / task_end）。\n" +
        "常见原因：该问题不在当前 AgentArts 工作流的业务范围内，或运行时临时没有产出回答。\n" +
        "可以换个问法后重试。";

    private IEnumerator CoSend(string text, Action<string> ok, Action<string> fail)
    {
        const int maxAttempts = 3;

        string body = JsonUtility.ToJson(new Payload { query = text });
        byte[] raw = Encoding.UTF8.GetBytes(body);

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            string answer = null;
            string error = null;
            string networkError = null;

            using (var req = new UnityWebRequest(Url, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(raw);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Accept", "text/event-stream");
                req.SetRequestHeader("Authorization", "Bearer " + Key);
                req.SetRequestHeader("X-Hw-Agentarts-Session-Id", sessionId);
                req.SetRequestHeader("X-Hw-Agentgateway-User-Id", userId);
                req.timeout = Mathf.Max(5, timeoutSeconds);

                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    string detail = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;
                    networkError = "[" + req.responseCode + "] " + req.error;
                    if (!string.IsNullOrEmpty(detail)) networkError += "\n" + detail;
                }
                else
                {
                    ParseResponse(req.downloadHandler != null ? req.downloadHandler.text : string.Empty,
                                  out answer, out error);
                }
            }

            if (!string.IsNullOrEmpty(networkError))
            {
                if (fail != null) fail(networkError);
                yield break;
            }

            bool emptyAnswer = string.IsNullOrEmpty(answer) &&
                               (error == EmptyAnswerMessage || error == "响应为空");

            if (emptyAnswer && attempt < maxAttempts)
            {
                yield return new WaitForSecondsRealtime(1.2f);
                continue;
            }

            if (!string.IsNullOrEmpty(error))
            {
                if (fail != null) fail(error);
            }
            else
            {
                if (ok != null) ok(answer);
            }
            yield break;
        }
    }

    /// <summary>
    /// 把 SSE 流（data: {...} 多行）拼成一段纯文本；如果返回的不是 SSE 就原样透出。
    /// 兼容两种分片结构：
    ///   {"event":"message","data":{"content":"..."}}
    ///   {"content":"..."}
    /// </summary>
    private static void ParseResponse(string raw, out string answer, out string error)
    {
        answer = null;
        error = null;

        if (string.IsNullOrEmpty(raw))
        {
            error = "响应为空";
            return;
        }

        // 不是流式，直接当普通 JSON / 文本返回
        if (raw.IndexOf("data:", StringComparison.Ordinal) < 0)
        {
            string ev = JsonString(raw, "event");
            if (ev == "error" || raw.Contains("\"error_code\""))
            {
                error = DescribeError(raw);
                return;
            }

            string text = ExtractText(raw);
            answer = string.IsNullOrEmpty(text) ? raw : text;
            return;
        }

        var sb = new StringBuilder();
        string last = null;

        foreach (string line in raw.Split('\n'))
        {
            string t = line.Trim();
            if (!t.StartsWith("data:", StringComparison.Ordinal)) continue;

            string json = t.Substring(5).Trim();
            if (json.Length == 0) continue;

            string ev = JsonString(json, "event");
            if (ev == "error" || json.Contains("\"error_code\""))
            {
                error = DescribeError(json);
                return;
            }
            if (ev == "done" || ev == "end" || ev == "task_end") break;

            // 正常分片：优先 content，其次 message，再兼容 AgentArts 的 data.text。
            // 注意 reasoning_content 是模型的思考过程，不能拼进回答。
            string piece = JsonString(json, "content");
            if (string.IsNullOrEmpty(piece)) piece = JsonString(json, "message");
            if (string.IsNullOrEmpty(piece)) piece = JsonString(json, "text");
            if (string.IsNullOrEmpty(piece)) continue;

            // 有些实现每个分片都发累计全文，这里去掉完全重复的分片；
            // 如果新分片是在旧全文基础上继续追加的完整快照，则直接替换。
            if (piece == last) continue;

            string accumulated = sb.Length > 0 ? sb.ToString() : null;
            if (accumulated != null && piece.Length > accumulated.Length &&
                piece.StartsWith(accumulated, StringComparison.Ordinal))
            {
                sb.Clear();
                sb.Append(piece);
                last = piece;
                continue;
            }

            sb.Append(piece);
            last = piece;
        }

        if (sb.Length == 0)
        {
            string snippet = raw.Length > 2000 ? raw.Substring(0, 2000) : raw;
            Debug.LogWarning("[AgentArtsChat] SSE 流里没有解析到回答正文，原始响应片段：\n" + snippet);
            error = EmptyAnswerMessage;
            return;
        }

        answer = sb.ToString();
    }

    /// <summary>容错取值：依次尝试常见字段，都取不到就返回 null。</summary>
    public static string ExtractText(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;

        string[] keys = { "output", "reply", "answer", "content", "text", "result" };
        for (int k = 0; k < keys.Length; k++)
        {
            MatchCollection matches = Regex.Matches(
                json,
                "\"" + Regex.Escape(keys[k]) + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"",
                RegexOptions.Singleline);

            for (int i = 0; i < matches.Count; i++)
            {
                string value = Unescape(matches[i].Groups[1].Value);
                if (!string.IsNullOrEmpty(value)) return value;
            }
        }

        return null;
    }

    /// <summary>取 JSON 里某个键的字符串值；值为 null、数字或不存在的都返回 null。</summary>
    private static string JsonString(string json, string key)
    {
        Match m = Regex.Match(json,
            "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"",
            RegexOptions.Singleline);
        if (!m.Success) return null;
        return Unescape(m.Groups[1].Value);
    }

    /// <summary>从错误 JSON 里取出 code 和 message，拼成一句人能看懂的提示。</summary>
    private static string DescribeError(string json)
    {
        string msg = JsonString(json, "message");
        if (string.IsNullOrEmpty(msg)) msg = JsonString(json, "error_msg");
        if (string.IsNullOrEmpty(msg)) msg = JsonString(json, "error");
        if (string.IsNullOrEmpty(msg)) return "AgentArts 返回错误：\n" + json;

        Match c = Regex.Match(json, "\"code\"\\s*:\\s*(\\d+)");
        string code = c.Success ? c.Groups[1].Value : null;

        return "AgentArts 返回错误" + (code != null ? "（code " + code + "）" : "") + "：\n" + msg;
    }

    private static string Unescape(string value)
    {
        if (value == null) return null;
        try { return Regex.Unescape(value); }
        catch { return value; }
    }

    // ---------------- 下面是最小测试界面，正式项目里可以删掉，直接用 Send() ----------------

    void OnGUI()
    {
        if (!showTestWindow) return;

        GUILayout.BeginArea(new Rect(guiPosition.x, guiPosition.y, 520, 420), GUI.skin.box);
        scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(330));
        GUILayout.Label(log.ToString());
        GUILayout.EndScrollView();

        GUILayout.BeginHorizontal();
        GUI.enabled = !sending;
        input = GUILayout.TextField(input, GUILayout.Height(24));
        if (GUILayout.Button("发送", GUILayout.Width(60), GUILayout.Height(24)) && input.Trim().Length > 0)
        {
            Ask(input.Trim());
        }
        if (GUILayout.Button("新会话", GUILayout.Width(70), GUILayout.Height(24)))
        {
            NewSession();
        }
        GUI.enabled = true;
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    /// <summary>由本组件的测试界面或 AgentMain6Panel 调用：发送问题。</summary>
    public void Ask(string text)
    {
        sending = true;
        log.AppendLine("我：" + text);
        input = "";

        Send(text,
            ok =>
            {
                log.AppendLine("智能体：" + ok);
                sending = false;
            },
            err =>
            {
                log.AppendLine("出错：" + err);
                sending = false;
            });
    }
}
