using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Windows 语音播报：调用系统自带的 PowerShell + System.Speech（无需额外插件）。
/// 系统里有中文语音（例如 Microsoft Huihui）时会自动用中文朗读。
/// </summary>
[DisallowMultipleComponent]
public sealed class AgentTtsPlayer : MonoBehaviour
{
    const string ScriptName = "agent_main6_tts.ps1";
    const string TextName = "agent_main6_tts.txt";

    static readonly string ScriptSource =
        "param([string]$TextFile)\r\n" +
        "$ErrorActionPreference = 'Stop'\r\n" +
        "Add-Type -AssemblyName System.Speech\r\n" +
        "$text = [System.IO.File]::ReadAllText($TextFile, [System.Text.Encoding]::UTF8)\r\n" +
        "if ([string]::IsNullOrWhiteSpace($text)) { exit 0 }\r\n" +
        "$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer\r\n" +
        "try {\r\n" +
        "  foreach ($v in $synth.GetInstalledVoices()) {\r\n" +
        "    if ($v.Enabled -and $v.VoiceInfo.Culture.Name -like 'zh*') { $synth.SelectVoice($v.VoiceInfo.Name); break }\r\n" +
        "  }\r\n" +
        "} catch { }\r\n" +
        "$synth.Rate = 0\r\n" +
        "$synth.Volume = 100\r\n" +
        "$synth.Speak($text)\r\n" +
        "$synth.Dispose()\r\n";

    Process process;
    string scriptPath;
    string textPath;
    bool finished;
    bool faulted;

    public string LastError { get; private set; }

    public bool IsSpeaking
    {
        get
        {
            if (process == null) return false;
            try { return !process.HasExited; }
            catch { return false; }
        }
    }

    public bool IsSupported
    {
        get
        {
            return Application.platform == RuntimePlatform.WindowsEditor ||
                   Application.platform == RuntimePlatform.WindowsPlayer;
        }
    }

    /// <summary>开始朗读；返回 false 时 LastError 里是原因。</summary>
    public bool Speak(string text)
    {
        LastError = null;
        finished = false;
        faulted = false;

        if (!IsSupported)
        {
            LastError = "当前系统不支持语音播报";
            return false;
        }

        text = text == null ? string.Empty : text.Trim();
        if (text.Length == 0) return false;

        Stop();

        if (!EnsureFiles())
        {
            LastError = "无法创建语音播报临时文件";
            return false;
        }

        try
        {
            File.WriteAllText(textPath, text, new UTF8Encoding(false));

            var info = new ProcessStartInfo
            {
                FileName = ResolvePowerShell(),
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" +
                            scriptPath + "\" \"" + textPath + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = Application.temporaryCachePath
            };

            process = Process.Start(info);
            if (process == null)
            {
                LastError = "无法启动语音播报进程";
                return false;
            }

            return true;
        }
        catch (Exception e)
        {
            LastError = e.Message;
            CleanupProcess();
            return false;
        }
    }

    public void Stop()
    {
        if (process == null) return;

        try
        {
            if (!process.HasExited) process.Kill();
        }
        catch { }

        CleanupProcess();

        // 主动停止不算故障，也不触发“播报结束”回调。
        finished = false;
        faulted = false;
    }

    /// <summary>播报进程结束后调用一次；返回 true 表示刚刚结束，faulted 表示异常退出。</summary>
    public bool ConsumeFinished(out bool wasFaulted)
    {
        wasFaulted = false;
        if (!finished) return false;

        finished = false;
        wasFaulted = faulted;
        faulted = false;
        return true;
    }

    void Update()
    {
        if (process == null) return;

        bool exited;
        try { exited = process.HasExited; }
        catch { exited = true; }

        if (!exited) return;

        int code = 0;
        try { code = process.ExitCode; } catch { }

        CleanupProcess();

        finished = true;
        faulted = code != 0;
        if (faulted && string.IsNullOrEmpty(LastError))
            LastError = "语音组件返回错误（退出码 " + code + "）";
    }

    void OnDisable()
    {
        Stop();
    }

    void OnDestroy()
    {
        Stop();
    }

    void CleanupProcess()
    {
        if (process == null) return;

        try { process.Dispose(); } catch { }
        process = null;
    }

    bool EnsureFiles()
    {
        if (scriptPath != null && textPath != null &&
            File.Exists(scriptPath)) return true;

        try
        {
            string dir = Application.temporaryCachePath;
            if (string.IsNullOrEmpty(dir)) dir = Path.GetTempPath();
            Directory.CreateDirectory(dir);

            scriptPath = Path.Combine(dir, ScriptName);
            textPath = Path.Combine(dir, TextName);

            File.WriteAllText(scriptPath, ScriptSource, new UTF8Encoding(true));
            return true;
        }
        catch (Exception e)
        {
            LastError = e.Message;
            scriptPath = null;
            textPath = null;
            return false;
        }
    }

    static string ResolvePowerShell()
    {
        string windir = Environment.GetEnvironmentVariable("SystemRoot");
        if (!string.IsNullOrEmpty(windir))
        {
            string full = Path.Combine(windir,
                "System32\\WindowsPowerShell\\v1.0\\powershell.exe");
            if (File.Exists(full)) return full;
        }

        return "powershell.exe";
    }
}
