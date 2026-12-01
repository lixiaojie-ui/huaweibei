using System;
using UnityEngine;

/// <summary>
/// Windows 语音听写封装（UnityEngine.Windows.Speech.DictationRecognizer）。
/// 只负责听写状态和文字回调，界面由 AgentMain6Panel 处理。
/// </summary>
[DisallowMultipleComponent]
public sealed class AgentVoiceInput : MonoBehaviour
{
    /// <summary>说话过程中的临时识别结果（会不断变化）。</summary>
    public event Action<string> Hypothesis;

    /// <summary>一句话说完后的最终识别结果。</summary>
    public event Action<string> FinalResult;

    /// <summary>识别出错（麦克风被禁用、系统语音组件缺失等）。</summary>
    public event Action<string> Failed;

    /// <summary>开始/结束聆听。</summary>
    public event Action<bool> ListeningChanged;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    UnityEngine.Windows.Speech.DictationRecognizer recognizer;
    bool listenersHooked;
    bool needsRecreate;
#endif

    public bool IsListening { get; private set; }

    public bool IsSupported
    {
        get
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                return UnityEngine.Windows.Speech.PhraseRecognitionSystem.isSupported;
            }
            catch
            {
                return false;
            }
#else
            return false;
#endif
        }
    }

    /// <summary>开始聆听。返回 false 时 error 里是给用户看的中文原因。</summary>
    public bool StartListening(out string error)
    {
        error = null;

        if (IsListening) return true;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (!IsSupported)
        {
            error = "当前系统没有可用的语音识别组件，请直接输入文字。";
            return false;
        }

        bool hasMicrophone = true;
        try
        {
            hasMicrophone = Microphone.devices != null && Microphone.devices.Length > 0;
        }
        catch { }

        if (!hasMicrophone)
        {
            error = "未检测到麦克风，请检查设备连接和录音权限。";
            return false;
        }

        EnsureRecognizer();
        if (recognizer == null)
        {
            error = "语音识别初始化失败，请直接输入文字。";
            return false;
        }

        try
        {
            recognizer.AutoSilenceTimeoutSeconds = 2.2f;
            recognizer.InitialSilenceTimeoutSeconds = 8f;
            recognizer.Start();
        }
        catch (Exception e)
        {
            error = "语音识别启动失败：" + e.Message;
            SafeDisposeRecognizer();
            return false;
        }

        IsListening = true;
        ListeningChanged?.Invoke(true);
        return true;
#else
        error = "当前平台不支持语音识别，请直接输入文字。";
        return false;
#endif
    }

    public void StopListening()
    {
        if (!IsListening) return;

        IsListening = false;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            if (recognizer != null) recognizer.Stop();
        }
        catch { }
#endif

        ListeningChanged?.Invoke(false);
    }

    void OnDestroy()
    {
        // 退出时不再抛 UI 回调，避免销毁顺序不确定导致访问已销毁的界面对象。
        IsListening = false;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            if (recognizer != null) recognizer.Stop();
        }
        catch { }

        SafeDisposeRecognizer();
#endif
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN

    void EnsureRecognizer()
    {
        if (needsRecreate)
        {
            needsRecreate = false;
            SafeDisposeRecognizer();
        }

        if (recognizer != null) return;

        try
        {
            recognizer = new UnityEngine.Windows.Speech.DictationRecognizer();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[AgentVoiceInput] 无法创建 DictationRecognizer：" + e.Message);
            recognizer = null;
            return;
        }

        if (!listenersHooked)
        {
            listenersHooked = true;
            recognizer.DictationHypothesis += OnHypothesis;
            recognizer.DictationResult += OnResult;
            recognizer.DictationComplete += OnComplete;
            recognizer.DictationError += OnError;
        }
    }

    void OnHypothesis(string text)
    {
        if (!IsListening || string.IsNullOrEmpty(text)) return;
        try { Hypothesis?.Invoke(text); } catch (Exception e) { Debug.LogWarning(e); }
    }

    void OnResult(string text, UnityEngine.Windows.Speech.ConfidenceLevel confidence)
    {
        if (!IsListening || string.IsNullOrEmpty(text)) return;
        try { FinalResult?.Invoke(text); } catch (Exception e) { Debug.LogWarning(e); }
    }

    void OnComplete(UnityEngine.Windows.Speech.DictationCompletionCause cause)
    {
        bool wasListening = IsListening;
        IsListening = false;

        if (wasListening)
        {
            try { ListeningChanged?.Invoke(false); } catch (Exception e) { Debug.LogWarning(e); }
        }

        // 麦克风被系统禁用等硬件原因时，给用户一个明确提示。
        if (cause == UnityEngine.Windows.Speech.DictationCompletionCause.MicrophoneUnavailable)
        {
            try { Failed?.Invoke("麦克风不可用，请检查 Windows 隐私设置里的麦克风权限。"); }
            catch (Exception e) { Debug.LogWarning(e); }
        }
        else if (cause == UnityEngine.Windows.Speech.DictationCompletionCause.AudioQualityFailure)
        {
            try { Failed?.Invoke("麦克风音质太差，请靠近麦克风后重试。"); }
            catch (Exception e) { Debug.LogWarning(e); }
        }
    }

    void OnError(string error, int hresult)
    {
        bool wasListening = IsListening;
        IsListening = false;

        if (wasListening)
        {
            try { ListeningChanged?.Invoke(false); } catch (Exception e) { Debug.LogWarning(e); }
        }

        string message = string.IsNullOrEmpty(error) ? "未知错误" : error;
        if (hresult != 0)
            message += "（0x" + hresult.ToString("X8") + "）";

        try { Failed?.Invoke(message); } catch (Exception e) { Debug.LogWarning(e); }

        // 出过错之后，下一条语音开始时重建识别器。
        // 不在事件回调里直接 Dispose，避免 Windows 语音组件在回调栈里被释放。
        needsRecreate = true;
    }

    void SafeDisposeRecognizer()
    {
        if (recognizer == null) return;

        try
        {
            if (listenersHooked)
            {
                recognizer.DictationHypothesis -= OnHypothesis;
                recognizer.DictationResult -= OnResult;
                recognizer.DictationComplete -= OnComplete;
                recognizer.DictationError -= OnError;
            }
            recognizer.Dispose();
        }
        catch { }

        recognizer = null;
        listenersHooked = false;
    }

#endif
}
