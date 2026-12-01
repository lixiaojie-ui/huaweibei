using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Daima
{
    /// <summary>
    /// 看板接口后台拉取器：网络请求全部放到后台线程，主线程永远不等待网络。
    ///
    /// 之前的实现是在主线程同步发 HttpWebRequest、超时 8 秒：
    /// 服务器连不上时，启动、每次第一次切到某页、以及之后每 10 秒的定时刷新
    /// 都会把整个游戏卡住（最多 8 秒点不动），切页面时尤其明显。
    ///
    /// 现在：Get 立即返回最近一次成功拉到的 JSON（第一次只读本地缓存，不联网），
    /// 后台线程自己每 intervalSeconds 秒刷新一次并写缓存。
    /// </summary>
    public static class ApiBackgroundFetch
    {
        const int RequestTimeoutMs = 5000;
        const int SleepSliceMs = 100;

        sealed class Entry
        {
            public string url;
            public string cachePath;
            public float intervalSeconds;
            public volatile string json;
            public volatile string error;
        }

        static readonly object gate = new object();
        static readonly Dictionary<string, Entry> entries =
            new Dictionary<string, Entry>(StringComparer.Ordinal);
        static int generation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            // 重新进入播放模式时让上一轮残留的后台线程自然退出
            lock (gate)
            {
                generation++;
                entries.Clear();
            }
        }

        /// <summary>立即返回最近一次成功拉到的 JSON；第一次调用只读本地缓存，不联网等待。</summary>
        public static string Get(string url, string cachePath, float intervalSeconds = 10f)
        {
            if (string.IsNullOrEmpty(url)) return null;

            Entry entry;
            lock (gate)
            {
                if (!entries.TryGetValue(url, out entry))
                {
                    entry = new Entry
                    {
                        url = url,
                        cachePath = cachePath,
                        intervalSeconds = Math.Max(1f, intervalSeconds)
                    };

                    if (!string.IsNullOrEmpty(cachePath))
                    {
                        try
                        {
                            if (File.Exists(cachePath))
                                entry.json = File.ReadAllText(cachePath, Encoding.UTF8);
                        }
                        catch
                        {
                            // 缓存读取失败不影响主流程
                        }
                    }

                    entries[url] = entry;

                    Thread thread = new Thread(Worker);
                    thread.IsBackground = true;
                    thread.Name = "DashboardApiFetch";
                    thread.Start(entry);
                }
            }

            return entry.json;
        }

        /// <summary>最近一次后台请求失败的原因（成功时为空）。</summary>
        public static string GetError(string url)
        {
            lock (gate)
            {
                Entry entry;
                return entries.TryGetValue(url, out entry) ? entry.error : null;
            }
        }

        static void Worker(object state)
        {
            Entry entry = (Entry)state;
            int myGeneration = Volatile.Read(ref generation);

            while (Volatile.Read(ref generation) == myGeneration)
            {
                string json = null;
                string error = null;

                try
                {
                    HttpWebRequest request = (HttpWebRequest)WebRequest.Create(entry.url);
                    request.Method = "GET";
                    request.Timeout = RequestTimeoutMs;
                    request.ReadWriteTimeout = RequestTimeoutMs;
                    request.UserAgent = "UnityDashboard/1.0";
                    request.Proxy = null;
                    request.KeepAlive = false;
                    request.Accept = "application/json";

                    using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                    using (Stream stream = response.GetResponseStream())
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        json = reader.ReadToEnd();
                    }
                }
                catch (Exception e)
                {
                    error = e.Message;
                }

                if (!string.IsNullOrEmpty(json))
                {
                    entry.json = json;
                    entry.error = null;
                    WriteCache(entry.cachePath, json);
                }
                else if (!string.IsNullOrEmpty(error))
                {
                    entry.error = error;
                }

                int slices = (int)(entry.intervalSeconds * 1000f / SleepSliceMs);
                for (int i = 0; i < slices; i++)
                {
                    if (Volatile.Read(ref generation) != myGeneration) return;
                    Thread.Sleep(SleepSliceMs);
                }
            }
        }

        static void WriteCache(string path, string json)
        {
            if (string.IsNullOrEmpty(path)) return;

            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(path, json, new UTF8Encoding(false));
            }
            catch
            {
                // 缓存失败不影响主流程
            }
        }
    }
}
