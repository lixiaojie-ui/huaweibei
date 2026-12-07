using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;

/// <summary>
/// 语音听写（Vosk 离线中文模型 + Unity Microphone）。
/// 不再使用 UnityEngine.Windows.Speech.DictationRecognizer：
/// 该组件在 Windows 11 上经常「能启动、一直 Running、但永远没有结果」。
///
/// 用法：点麦克风开始 → 说话时实时把识别文字写进输入框 → 停顿约 2 秒自动结束并发送。
/// 模型放在 StreamingAssets/vosk-model-small-cn-0.22（免费、离线、无需联网）。
/// </summary>
[DisallowMultipleComponent]
public sealed class AgentVoiceInput : MonoBehaviour
{
    /// <summary>说话过程中的临时识别结果（会不断变化）。</summary>
    public event Action<string> Hypothesis;

    /// <summary>一句话说完后的最终识别结果。</summary>
    public event Action<string> FinalResult;

    /// <summary>识别出错（麦克风被禁用、模型缺失等）。</summary>
    public event Action<string> Failed;

    /// <summary>开始/结束聆听。</summary>
    public event Action<bool> ListeningChanged;

    public const string ModelFolderName = "vosk-model-small-cn-0.22";

    public bool IsListening { get; private set; }

    /// <summary>最近一次识别结果（手动停止后由界面读取）。</summary>
    public string LastResultText { get; private set; } = string.Empty;

    /// <summary>最近一次实时识别（用于界面回填）。</summary>
    public string LastPartial { get; private set; } = string.Empty;

    public bool IsSupported
    {
        get
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (IntPtr.Size != 8) return false;
            try { return Directory.Exists(ModelPath); }
            catch { return false; }
#else
            return false;
#endif
        }
    }

    static string ModelPath
    {
        get { return Path.Combine(Application.streamingAssetsPath, ModelFolderName); }
    }

    // ---------------- Vosk ----------------
    Vosk.Model model;
    Vosk.VoskRecognizer recognizer;
    Thread modelLoader;
    volatile bool modelReady;
    volatile bool modelFailed;
    volatile bool destroyed;
    string modelError;

    // ---------------- 录音 ----------------
    const int TargetSampleRate = 16000;
    const int MaxRecordSeconds = 120;
    const float NoSpeechTimeout = 9f;
    const float SilenceFinish = 2.4f;
    const float MaxListenSeconds = 60f;
    const float PartialInterval = 0.15f;

    AudioClip clip;
    string deviceName;
    int clipFrequency = TargetSampleRate;
    int lastSamplePos;
    double resamplePhase;

    float[] readBuffer = new float[4096];
    short[] pcmBuffer = new short[8192];
    byte[] pcmBytes = new byte[8192 * 2];

    readonly StringBuilder finishedText = new StringBuilder();
    float captureStartedAt;
    float lastVoiceAt;
    float lastPartialAt;
    bool heardSpeech;
    float noiseFloor = 0.004f;

    static readonly Regex CjkSpaces = new Regex(@"(?<=[一-鿿])\s+(?=[一-鿿])");

    // ===================================================================== 生命周期

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibraryEx(string fileName, IntPtr file, uint flags);

    const uint LoadWithAlteredSearchPath = 0x00000008;
#endif

    void Awake()
    {
        PreloadVoskNative();
        StartModelLoad();
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    /// <summary>
    /// 预加载 libvosk.dll，并让它从自己所在目录找 MinGW 运行库（libstdc++-6.dll 等），
    /// 避免个别机器上 P/Invoke 时依赖 DLL 找不到。加载失败不抛异常，后面会给出明确提示。
    /// </summary>
    void PreloadVoskNative()
    {
        try
        {
            string dll = Path.Combine(Application.dataPath, "Plugins/x86_64/libvosk.dll");
            if (File.Exists(dll)) LoadLibraryEx(dll, IntPtr.Zero, LoadWithAlteredSearchPath);
        }
        catch { }
    }
#endif

    void Update()
    {
        if (!IsListening) return;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (modelFailed)
        {
            FailWith("语音模型加载失败：" + (string.IsNullOrEmpty(modelError) ? "未知原因" : modelError));
            return;
        }

        if (clip == null)
        {
            if (!modelReady) return;

            string error;
            if (!BeginCapture(out error))
            {
                FailWith(error);
            }
            return;
        }

        PumpAudio();
        PumpPartial();

        float now = Time.unscaledTime;
        float elapsed = now - captureStartedAt;

        if (heardSpeech && now - lastVoiceAt >= SilenceFinish)
        {
            FinishAutomatically();
        }
        else if (!heardSpeech && elapsed >= NoSpeechTimeout)
        {
            StopWithNoSpeech();
        }
        else if (elapsed >= MaxListenSeconds)
        {
            FinishAutomatically();
        }
#endif
    }

    void OnDestroy()
    {
        // 退出时不再抛 UI 回调，只清理资源。
        destroyed = true;
        IsListening = false;
        StopCapture();

        if (recognizer != null)
        {
            try { recognizer.Dispose(); } catch { }
            recognizer = null;
        }

        if (model != null)
        {
            try { model.Dispose(); } catch { }
            model = null;
        }
    }

    // ===================================================================== 对外接口

    public bool StartListening(out string error)
    {
        error = null;
        if (IsListening) return true;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (!IsSupported)
        {
            error = "语音模型缺失：请确认 StreamingAssets/" + ModelFolderName + " 文件夹存在。";
            return false;
        }

        if (modelFailed)
        {
            error = "语音模型加载失败：" + (string.IsNullOrEmpty(modelError) ? "未知原因" : modelError);
            return false;
        }

        if (model == null)
        {
            // 模型还在后台加载：先把「聆听中」亮起来，Update 里加载完自动开始录音。
            StartModelLoad();
            IsListening = true;
            ListeningChanged?.Invoke(true);
            return true;
        }

        if (!BeginCapture(out error)) return false;

        IsListening = true;
        ListeningChanged?.Invoke(true);
        return true;
#else
        error = "当前平台不支持语音识别，请直接输入文字。";
        return false;
#endif
    }

    /// <summary>清空当前这一轮的识别缓存（用户在聆听中手动删改输入框时调用）。</summary>
    public void ResetTranscript()
    {
        finishedText.Length = 0;
        LastPartial = string.Empty;
        LastResultText = string.Empty;

        if (recognizer != null)
        {
            try { recognizer.Reset(); }
            catch { }
        }
    }

    /// <summary>手动停止。最终识别文字通过 LastResultText 返回。</summary>
    public void StopListening()
    {
        if (!IsListening) return;

        string final = FinalizeRecognition();
        LastResultText = final;
        IsListening = false;
        StopCapture();

        ListeningChanged?.Invoke(false);
    }

    // ===================================================================== 模型

    void StartModelLoad()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (model != null || modelReady || modelFailed) return;
        if (modelLoader != null && modelLoader.IsAlive) return;
        if (!Directory.Exists(ModelPath)) return;

        string path = ModelPath;
        modelLoader = new Thread(() => LoadModelOnThread(path));
        modelLoader.IsBackground = true;
        modelLoader.Name = "VoskModelLoader";
        modelLoader.Start();
#endif
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    void LoadModelOnThread(string path)
    {
        try
        {
            global::Vosk.Vosk.SetLogLevel(-1);
            global::Vosk.Model loaded = new global::Vosk.Model(path);

            if (destroyed)
            {
                loaded.Dispose();
                return;
            }

            model = loaded;
            modelReady = true;
        }
        catch (Exception e)
        {
            modelError = e.Message;
            modelFailed = true;
        }
    }
#endif

    // ===================================================================== 录音与识别

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN

    bool BeginCapture(out string error)
    {
        error = null;

        try
        {
            string[] devices = Microphone.devices;
            if (devices == null || devices.Length == 0)
            {
                error = "未检测到麦克风，请检查设备连接和录音权限。";
                return false;
            }

            string device = PickMicrophone(devices);
            AudioClip newClip = Microphone.Start(device, false, MaxRecordSeconds, TargetSampleRate);
            if (newClip == null)
                newClip = Microphone.Start(device, false, MaxRecordSeconds, 44100);
            if (newClip == null)
                newClip = Microphone.Start(device, false, MaxRecordSeconds, 48000);

            if (newClip == null)
            {
                error = "麦克风启动失败，请检查 Windows 麦克风隐私设置。";
                return false;
            }

            if (recognizer == null)
                recognizer = new global::Vosk.VoskRecognizer(model, TargetSampleRate);
            else
                recognizer.Reset();

            clip = newClip;
            deviceName = device;
            clipFrequency = clip.frequency > 0 ? clip.frequency : TargetSampleRate;

            finishedText.Length = 0;
            LastResultText = string.Empty;
            LastPartial = string.Empty;
            lastSamplePos = 0;
            resamplePhase = 0d;
            noiseFloor = 0.004f;
            heardSpeech = false;
            captureStartedAt = Time.unscaledTime;
            lastVoiceAt = captureStartedAt;
            lastPartialAt = 0f;
            return true;
        }
        catch (Exception e)
        {
            error = "语音识别初始化失败：" + e.Message;
            return false;
        }
    }

    void PumpAudio()
    {
        if (clip == null || recognizer == null || string.IsNullOrEmpty(deviceName)) return;

        int pos = Microphone.GetPosition(deviceName);
        if (pos < 0) return;

        int count = pos - lastSamplePos;
        if (count < 0)
        {
            lastSamplePos = 0;
            count = pos;
        }
        if (count <= 0) return;

        int offset = lastSamplePos;
        int remaining = count;

        while (remaining > 0 && IsListening)
        {
            int n = Mathf.Min(remaining, readBuffer.Length);
            if (!clip.GetData(readBuffer, offset)) break;

            FeedChunk(readBuffer, n);
            offset += n;
            remaining -= n;
        }

        lastSamplePos = pos;
    }

    void FeedChunk(float[] src, int count)
    {
        float sum = 0f;
        for (int i = 0; i < count; i++)
        {
            float v = src[i];
            sum += v * v;
        }

        float rms = Mathf.Sqrt(sum / Mathf.Max(1, count));

        // 自适应底噪：安静时慢慢贴近环境噪声，避免风扇声被当成说话。
        if (rms < noiseFloor * 1.8f)
            noiseFloor = Mathf.Lerp(noiseFloor, rms, 0.08f);
        noiseFloor = Mathf.Clamp(noiseFloor, 0.0005f, 0.05f);

        float threshold = Mathf.Max(0.010f, noiseFloor * 3.0f);
        if (rms > threshold)
        {
            heardSpeech = true;
            lastVoiceAt = Time.unscaledTime;
        }

        int produced = ResampleTo16k(src, count, pcmBuffer);
        if (produced <= 0) return;

        Buffer.BlockCopy(pcmBuffer, 0, pcmBytes, 0, produced * 2);

        bool endpoint = recognizer.AcceptWaveform(pcmBytes, produced * 2);
        if (endpoint)
        {
            string segment = ExtractText(recognizer.Result(), false);
            if (!string.IsNullOrEmpty(segment))
            {
                if (finishedText.Length > 0) finishedText.Append(' ');
                finishedText.Append(segment);
            }
        }
    }

    void PumpPartial()
    {
        if (recognizer == null) return;

        float now = Time.unscaledTime;
        if (now - lastPartialAt < PartialInterval) return;
        lastPartialAt = now;

        string partial = ExtractText(recognizer.PartialResult(), true);
        string combined = CombineText(finishedText.ToString(), partial);

        if (combined == LastPartial) return;

        LastPartial = combined;

        if (combined.Length > 0)
        {
            heardSpeech = true;
            lastVoiceAt = now;
        }

        Hypothesis?.Invoke(combined);
    }

    int ResampleTo16k(float[] src, int count, short[] dst)
    {
        if (clipFrequency == TargetSampleRate)
        {
            int direct = Mathf.Min(count, dst.Length);
            for (int i = 0; i < direct; i++) dst[i] = ToPcm16(src[i]);
            return direct;
        }

        double ratio = clipFrequency / (double)TargetSampleRate;
        int produced = 0;
        double pos = resamplePhase;

        while (pos < count - 1 && produced < dst.Length)
        {
            int i0 = (int)pos;
            int i1 = i0 + 1;
            float frac = (float)(pos - i0);
            float value = src[i0] + (src[i1] - src[i0]) * frac;
            dst[produced++] = ToPcm16(value);
            pos += ratio;
        }

        resamplePhase = Math.Max(0d, pos - count);
        return produced;
    }

    static short ToPcm16(float value)
    {
        if (value > 1f) value = 1f;
        else if (value < -1f) value = -1f;
        return (short)(value * 32767f);
    }

    string FinalizeRecognition()
    {
        if (recognizer == null) return NormalizeText(LastPartial);

        try
        {
            string tail = ExtractText(recognizer.FinalResult(), false);
            if (!string.IsNullOrEmpty(tail))
            {
                if (finishedText.Length > 0) finishedText.Append(' ');
                finishedText.Append(tail);
            }
            recognizer.Reset();
        }
        catch { }

        string final = NormalizeText(finishedText.ToString());
        if (string.IsNullOrEmpty(final)) final = NormalizeText(LastPartial);
        return final;
    }

    void FinishAutomatically()
    {
        string final = FinalizeRecognition();
        LastResultText = final;
        IsListening = false;
        StopCapture();

        if (!string.IsNullOrEmpty(final))
        {
            // 只发 FinalResult：界面会自己把麦克风状态复位。
            // 不再额外发 ListeningChanged(false)，否则会被界面误判为「没有听到语音」。
            FinalResult?.Invoke(final);
        }
        else
        {
            ListeningChanged?.Invoke(false);
        }
    }

    void StopWithNoSpeech()
    {
        FinalizeRecognition();
        LastResultText = string.Empty;
        IsListening = false;
        StopCapture();
        ListeningChanged?.Invoke(false);
    }

    void FailWith(string message)
    {
        IsListening = false;
        StopCapture();
        Failed?.Invoke(message);
    }

    void StopCapture()
    {
        if (!string.IsNullOrEmpty(deviceName))
        {
            try
            {
                if (Microphone.IsRecording(deviceName)) Microphone.End(deviceName);
            }
            catch { }
        }

        clip = null;
        deviceName = null;
        lastSamplePos = 0;
        resamplePhase = 0d;
        heardSpeech = false;
    }

    static string PickMicrophone(string[] devices)
    {
        string[] virtualWords =
        {
            "nahimic", "virtual", "nvidia", "vb-audio", "voicemeeter", "lz"
        };

        for (int i = 0; i < devices.Length; i++)
        {
            string name = devices[i];
            if (string.IsNullOrEmpty(name)) continue;

            string lower = name.ToLowerInvariant();
            bool skip = false;
            for (int k = 0; k < virtualWords.Length; k++)
            {
                if (lower.Contains(virtualWords[k])) { skip = true; break; }
            }

            if (!skip) return name;
        }

        return devices[0];
    }

#endif

    // ===================================================================== 文本

    static string CombineText(string finished, string partial)
    {
        string head = NormalizeText(finished);
        string tail = NormalizeText(partial);

        if (head.Length == 0) return tail;
        if (tail.Length == 0) return head;
        return head + " " + tail;
    }

    static string NormalizeText(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        string value = text.Replace("\r", " ").Replace("\n", " ").Trim();
        value = CjkSpaces.Replace(value, string.Empty);
        return value;
    }

    [Serializable]
    sealed class VoskJson
    {
        public string text;
        public string partial;
    }

    static string ExtractText(string json, bool partial)
    {
        if (string.IsNullOrEmpty(json)) return string.Empty;

        try
        {
            VoskJson result = JsonUtility.FromJson<VoskJson>(json);
            if (result == null) return string.Empty;
            return NormalizeText(partial ? result.partial : result.text);
        }
        catch
        {
            return string.Empty;
        }
    }
}
