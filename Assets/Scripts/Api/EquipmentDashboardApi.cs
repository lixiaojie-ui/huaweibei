using System;
using System.IO;
using System.Net;
using System.Text;
using UnityEngine;

namespace Daima
{
    // ------------------------------------------------------------------ DTO
    // 字段名与 GET /api/equipment/dashboard 的 JSON 完全一致。
    // 所有数值统一用 float 接收，避免接口偶尔输出 31.0 之类的写法导致反序列化失败。

    [Serializable]
    public class EquipmentDashboardRoot
    {
        public string generated_at;
        public EquipmentToday today;
        public EquipmentDevice[] devices;
        public EquipmentAbnormal[] abnormal;
        public EquipmentPredictive[] predictive;
        public EquipmentRepairStat[] repair_stats;
        public EquipmentMaintenance[] maintenance_recent;
        public EquipmentHealthRank[] health_ranking;
        public EquipmentAlert[] alerts;
        public EquipmentKpiTrend[] kpi_trend;
        public EquipmentHealthTrend[] health_trend;
    }

    [Serializable]
    public class EquipmentToday
    {
        public string date;
        public EquipmentKpi kpi;
        public EquipmentHealth health;
    }

    [Serializable]
    public class EquipmentHealth
    {
        public string stat_date;
        public float health_index;
        public float target;
    }

    [Serializable]
    public class EquipmentKpi
    {
        public string stat_date;
        public float total_devices;
        public float running;
        public float standby;
        public float fault;
        public float maintenance;
        public float occupied;
        public float occupancy_rate;
        public float avg_oee;
        public float oee;
        public float utilization;
        public float health_index;
        public float health_wow;
        public float mtbf_hours;
        public float avg_response_min;
        public float high_risk;
        public float warning_orders;
        public float predictive_items;
        public float spare_ready_rate;
        public float spare_gap_items;
        public float repair_avg_hours;
        public float repair_mom;
        public float first_fix_rate;
        public float first_fix_mom;
        public float overtime_orders;
        public float overtime_target;
        public float health_model_coverage;
        public float avoid_downtime_hours;
        public float forecast_accuracy;
        public float alert_pending;
    }

    [Serializable]
    public class EquipmentDevice
    {
        public string device_id;
        public string device_name;
        public string device_spec;
        public string system_name;
        public string workshop;
        public string model;
        public string criticality;
        public string owner;
        public string status;
        public float load_pct;
        public float peak_load_pct;
        public float health_score;
        public float oee;
        public float mtbf_hours;
        public float avg_response_min;
        public string next_maintenance_date;
    }

    [Serializable]
    public class EquipmentAbnormal
    {
        public string stat_date;
        public string device_id;
        public string device_name;
        public string system_name;
        public string abnormal_desc;
        public float load_pct;
        public string warning_level;
        public string status;
    }

    [Serializable]
    public class EquipmentPredictive
    {
        public string pm_no;
        public string stat_date;
        public string device_id;
        public string device_name;
        public string device_spec;
        public string system_name;
        public string predicted_abnormal;
        public float remaining_life_hours;
        public string suggested_date;
        public string risk_level;
        public string status;
    }

    [Serializable]
    public class EquipmentRepairStat
    {
        public string stat_date;
        public string system_name;
        public float response_hours;
        public float diagnose_hours;
        public float repair_hours;
        public float accept_hours;
        public float total_hours;
        public float sample_count;
        public float target_hours;
    }

    [Serializable]
    public class EquipmentMaintenance
    {
        public string workorder_no;
        public string device_id;
        public string device_name;
        public string system_name;
        public string fault_desc;
        public string reported_at;
        public float total_hours;
        public float first_fix;
        public float overtime;
        public float spare_cost_wan;
        public string technician;
        public string status;
    }

    [Serializable]
    public class EquipmentHealthRank
    {
        public string device_id;
        public string device_name;
        public string system_name;
        public float health_score;
        public float oee;
        public string status;
        public string criticality;
    }

    [Serializable]
    public class EquipmentAlert
    {
        public string alert_no;
        public string alert_time;
        public string device_id;
        public string device_name;
        public string alert_type;
        public string severity;
        public string message;
        public string dispatch_status;
        public string status;
    }

    [Serializable]
    public class EquipmentKpiTrend
    {
        public string stat_date;
        public float occupancy_rate;
        public float avg_oee;
        public float health_index;
        public float mtbf_hours;
        public float avg_response_min;
        public float repair_avg_hours;
        public float first_fix_rate;
        public float overtime_orders;
    }

    [Serializable]
    public class EquipmentHealthTrend
    {
        public string stat_date;
        public float health_index;
        public float target;
    }

    /// <summary>
    /// 设备管理大屏接口客户端：成功时把原始 JSON 缓存到 Library，
    /// 请求失败自动回退缓存，再失败返回 null 并输出一条警告。
    /// </summary>
    public static class EquipmentDashboardApi
    {
        public static string Url = "http://10.176.98.147:8765/api/equipment/dashboard";

        public static string LastError { get; private set; }
        public static EquipmentDashboardRoot LastData { get; private set; }

        static string lastLoggedError;

        static void LogOnce(string message)
        {
            if (message == lastLoggedError) return;
            lastLoggedError = message;
            Debug.LogWarning(message);
        }

        static string CachePath
        {
            get
            {
                return Path.GetFullPath(Path.Combine(Application.dataPath,
                    "../Library/equipment_dashboard_cache.json"));
            }
        }

        public static EquipmentDashboardRoot Load()
        {
            LastError = null;

            string json = Fetch();
            if (string.IsNullOrEmpty(json)) json = ReadCache();

            if (string.IsNullOrEmpty(json))
            {
                if (string.IsNullOrEmpty(LastError)) LastError = "接口与本地缓存均不可用";
                LogOnce("[EquipmentDashboard] " + LastError);
                LastData = null;
                return null;
            }

            try
            {
                EquipmentDashboardRoot root = JsonUtility.FromJson<EquipmentDashboardRoot>(json);
                if (root == null) throw new Exception("JSON 解析结果为空");

                lastLoggedError = null;
                LastData = root;
                return root;
            }
            catch (Exception e)
            {
                LastError = "JSON 解析失败：" + e.Message;
                LogOnce("[EquipmentDashboard] " + LastError);
                LastData = null;
                return null;
            }
        }

        static string Fetch()
        {
            // 网络请求在后台线程进行，这里只取最近一次结果，主线程不会再被卡住
            string json = ApiBackgroundFetch.Get(Url, CachePath, 10f);
            if (string.IsNullOrEmpty(json))
            {
                string error = ApiBackgroundFetch.GetError(Url);
                if (!string.IsNullOrEmpty(error)) LastError = "接口请求失败：" + error;
            }
            return json;
        }

        static void WriteCache(string json)
        {
            try
            {
                string dir = Path.GetDirectoryName(CachePath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(CachePath, json, new UTF8Encoding(false));
            }
            catch
            {
                // 缓存失败不影响主流程
            }
        }

        static string ReadCache()
        {
            try
            {
                if (File.Exists(CachePath))
                {
                    LastError = "接口不可用，已使用本地缓存：" + LastError;
                    return File.ReadAllText(CachePath, Encoding.UTF8);
                }
            }
            catch
            {
            }
            return null;
        }
    }
}
