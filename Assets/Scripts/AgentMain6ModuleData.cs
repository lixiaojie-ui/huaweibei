using UnityEngine;

/// <summary>
/// main6 右侧经营摘要使用的四个模块（计划调度 / 设备管理 / 质量检测 / 安环能耗）
/// 数据，取自 Canvas main1 ~ main5 的现有大屏口径。
/// 运行时和编辑器刷新共用这一份，保证运行前后一致。
/// </summary>
public static class AgentMain6ModuleData
{
    public const string HeaderSubtitle =
        "HUAWEI CLOUD AGENTARTS · 计划调度 / 设备管理 / 质量检测 / 安环能耗";

    public const string WelcomeBody =
        "我可以结合计划调度、设备管理、质量检测、安环能耗大屏的数据回答问题，并生成日报、周报。";

    public const string ReportTag = "大屏汇总";
    public const string ReportSub = "数据来源 · main1 ~ main5 大屏";
    public const string CardFooter = "数据来源 · main1 ~ main5";

    public static readonly string[] Headers = { "模块", "核心指标", "关键数据", "状态" };

    public static readonly string[,] Rows =
    {
        { "计划调度", "达成 93.5%", "计划 205t/日", "正常" },
        { "设备管理", "OEE 86.2%", "故障 3 台", "关注" },
        { "质量检测", "合格 98.6%", "抽检 79 批", "正常" },
        { "安环能耗", "用电 18.7万", "运行 28/31", "正常" },
        { "综合运行", "报警 3 项", "缺口 30t", "关注" }
    };

    public static readonly bool[] Good = { true, false, true, true, false };

    public static readonly string[] DailyLines =
    {
        "计划调度 综合达成 93.5%，日计划 205 吨",
        "设备管理 OEE 86.2%，3 台故障处理中",
        "质量检测 一次合格率 98.6%，抽检 79 批",
        "安环能耗 本月用电 18.7 万 kWh，TSP 0.62"
    };

    public static readonly string[] WeeklyLines =
    {
        "计划 本周负荷率 97.1%，10-30 缺口 30 吨",
        "设备 健康度 91.6%，高风险设备 3 台",
        "质量 累计 128 批，合格 126 批，复检 2 批",
        "安环 除尘效率 99.2%，厂界噪声 56 dB"
    };

    public static readonly Color[] DotColors =
    {
        AgentMain6UI.Accent,
        AgentMain6UI.Amber,
        AgentMain6UI.Green,
        new Color(0.69f, 0.55f, 1f, 1f),
        AgentMain6UI.Accent2
    };

    /// <summary>把快捷问题里旧口径（仓储/泛设备）替换成四大模块口径。</summary>
    public static string NormalizeQuestion(string question)
    {
        if (string.IsNullOrEmpty(question)) return question;

        if (question.Contains("仓储")) return "安环能耗情况怎么样？";
        if (question == "设备有哪些异常？") return "设备管理有哪些异常？";
        if (question == "生成今日设备巡检建议") return "生成今日经营日报";
        return question;
    }
}
