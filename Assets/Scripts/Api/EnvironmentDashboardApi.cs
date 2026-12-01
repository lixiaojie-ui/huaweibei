using System;
using System.IO;
using System.Net;
using System.Text;
using UnityEngine;

namespace Daima
{
    // ------------------------------------------------------------------ DTO
    // 字段名与 GET /api/environment/dashboard 的 JSON 完全一致。

    [Serializable]
    public class EnvironmentDashboardRoot
    {
        public string generated_at;
        public string date;
        public string section_id;
        public EnvironmentEnv env;
        public EnvironmentPlant plant;
        public EnvironmentMomBasis mom_basis;
        public EnvironmentSection[] sections;
        public EnvironmentShare[] share;
        public EnvironmentAlert[] alerts;
        public EnvironmentFacility[] facilities;
        public EnvironmentEnergyTrend[] energy_trend;
        public EnvironmentDeviceEnergy[] device_energy;
    }

    [Serializable]
    public class EnvironmentEnv
    {
        public string stat_date;
        public float dust_tsp;
        public float noise_db;
        public float odor_value;
        public float safety_incidents;
        public float greening_rate;
        public float road_hardening_rate;
        public float dust_index;
        public float noise_index;
        public float odor_index;
        public float water_used_ton;
        public float external_discharge_ton;
        public float overflow_count;
        public float solid_waste_compliance;
        public float facility_running_rate;
        public float facility_month_alarm;
    }

    [Serializable]
    public class EnvironmentMom
    {
        public float electricity;
        public float gas;
        public float water;
        public float total;
    }

    [Serializable]
    public class EnvironmentPlant
    {
        public string stat_date;
        public float electricity_kwh;
        public float gas_m3;
        public float water_ton;
        public float energy_tce;
        public string alert_device;
        public string alert_desc;
        public string alert_status;
        public string alert_time;
        public float alert_count;
        public float month_electricity_kwh;
        public float month_gas_m3;
        public float month_water_ton;
        public float month_energy_tce;
        public float last_month_electricity_kwh;
        public float last_month_gas_m3;
        public float last_month_water_ton;
        public EnvironmentMom mom;
    }

    [Serializable]
    public class EnvironmentMomBasis
    {
        public float production_days;
        public float last_month_production_days;
        public string note;
    }

    [Serializable]
    public class EnvironmentSection
    {
        public string stat_date;
        public string section_id;
        public string section_name;
        public float sort_order;
        public float device_total;
        public float running_devices;
        public float electricity_kwh;
        public float gas_m3;
        public float water_ton;
        public float dust_tsp;
        public float noise_db;
        public float month_electricity_kwh;
        public float month_gas_m3;
        public float month_water_ton;
        public float last_month_electricity_kwh;
        public float last_month_gas_m3;
        public float last_month_water_ton;
        public EnvironmentMom mom;
    }

    [Serializable]
    public class EnvironmentShare
    {
        public string section_id;
        public string section_name;
        public float electricity_kwh;
        public float share_pct;
    }

    [Serializable]
    public class EnvironmentAlert
    {
        public string stat_date;
        public string alert_no;
        public string section_id;
        public string section_name;
        public string title;
        public string device_name;
        public string description;
        public string alert_time;
        public float alert_count;
        public string status;
    }

    [Serializable]
    public class EnvironmentFacility
    {
        public string facility_id;
        public string facility_name;
        public string workshop;
        public string process_desc;
        public float running;
        public float alarm_count;
    }

    [Serializable]
    public class EnvironmentEnergyTrend
    {
        public string stat_date;
        public float electricity_kwh;
        public float gas_m3;
        public float water_ton;
    }

    [Serializable]
    public class EnvironmentDeviceEnergy
    {
        public string section_id;
        public string section_name;
        public string device_group;
        public float kwh;
        public float last_month_kwh;
    }

    /// <summary>
    /// 安环能耗大屏接口客户端：成功时缓存原始 JSON，失败回退缓存，
    /// 再失败返回 null 并输出一条警告。
    /// </summary>
    public static class EnvironmentDashboardApi
    {
        public static string Url = "http://10.176.98.147:8765/api/environment/dashboard";

        public static string LastError { get; private set; }
        public static EnvironmentDashboardRoot LastData { get; private set; }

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
                    "../Library/environment_dashboard_cache.json"));
            }
        }

        public static EnvironmentDashboardRoot Load()
        {
            LastError = null;

            string json = Fetch();
            if (string.IsNullOrEmpty(json)) json = ReadCache();

            if (string.IsNullOrEmpty(json))
            {
                if (string.IsNullOrEmpty(LastError)) LastError = "接口与本地缓存均不可用";
                LogOnce("[EnvironmentDashboard] " + LastError);
                LastData = null;
                return null;
            }

            try
            {
                EnvironmentDashboardRoot root = JsonUtility.FromJson<EnvironmentDashboardRoot>(json);
                if (root == null) throw new Exception("JSON 解析结果为空");

                lastLoggedError = null;
                LastData = root;
                return root;
            }
            catch (Exception e)
            {
                LastError = "JSON 解析失败：" + e.Message;
                LogOnce("[EnvironmentDashboard] " + LastError);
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
