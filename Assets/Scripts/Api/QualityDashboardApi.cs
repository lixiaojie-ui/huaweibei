using System;
using System.IO;
using System.Net;
using System.Text;
using UnityEngine;

namespace Daima
{
    // ------------------------------------------------------------------ DTO
    // 字段名与 GET /api/quality/dashboard 的 JSON 完全一致。

    [Serializable]
    public class QualityDashboardRoot
    {
        public QualityOverview overview;
        public QualityRadarItem[] radar;
        public QualityTrendPoint[] trend;
        public QualityRecord[] records;
        public QualityMatrixRow[] matrix;
        public QualityMatrixSummary matrix_summary;
        public QualitySection[] sections;
    }

    [Serializable]
    public class QualityOverview
    {
        public string stat_date;
        public float composite_score;
        public string grade;
        public float batches;
        public float passed_batches;
        public float failed_batches;
        public float pass_rate;
        public float moisture_pct;
        public float uniformity_cv;
        public float packaging_damage_rate;
        public float items_checked;
        public float abnormal_items;
        public float complaints;
        public float quality_index;
        public string stability;
        public float particle_fluctuation;
        public float deviation;
    }

    [Serializable]
    public class QualityRadarItem
    {
        public string stat_date;
        public string item;
        public float measured;
        public string unit;
        public float score;
    }

    [Serializable]
    public class QualityTrendPoint
    {
        public string stat_date;
        public float batches;
        public float first_pass_rate;
    }

    [Serializable]
    public class QualityRecord
    {
        public string stat_date;
        public string record_time;
        public string batch_no;
        public string section_id;
        public string section_name;
        public string device_name;
        public string item_name;
        public string measured_text;
        public string judgment;
    }

    [Serializable]
    public class QualityMatrixRow
    {
        public string section_id;
        public string section_name;
        public QualityMatrixCell[] items;
    }

    [Serializable]
    public class QualityMatrixCell
    {
        public string item;
        public float pass_rate;
    }

    [Serializable]
    public class QualityMatrixSummary
    {
        public float average;
        public float below_97_cells;
        public float week_delta;
    }

    [Serializable]
    public class QualitySection
    {
        public string stat_date;
        public string section_id;
        public string section_name;
        public float sort_order;
        public float batches;
        public float passed_batches;
        public float pass_rate;
    }

    // ------------------------------------------------------------------ 客户端

    public static class QualityDashboardApi
    {
        public const string Url = "http://10.176.98.147:8765/api/quality/dashboard";

        public static string LastError { get; private set; }

        static string CachePath
        {
            get
            {
                return Path.GetFullPath(Path.Combine(Application.dataPath,
                    "../Library/quality_dashboard_cache.json"));
            }
        }

        /// <summary>
        /// 取最近一次后台线程拉到的数据（第一次只读本地缓存，不联网）。
        /// 数据还没准备好时返回 null，调用方下一轮再取即可，主线程不会被阻塞。
        /// </summary>
        public static QualityDashboardRoot Load()
        {
            LastError = null;

            string json = ApiBackgroundFetch.Get(Url, CachePath, 10f);
            if (string.IsNullOrEmpty(json))
            {
                string error = ApiBackgroundFetch.GetError(Url);
                LastError = string.IsNullOrEmpty(error)
                    ? "接口与本地缓存均不可用"
                    : "接口请求失败：" + error;
                return null;
            }

            try
            {
                return JsonUtility.FromJson<QualityDashboardRoot>(json);
            }
            catch (Exception e)
            {
                LastError = "JSON 解析失败：" + e.Message;
                return null;
            }
        }
    }
}
