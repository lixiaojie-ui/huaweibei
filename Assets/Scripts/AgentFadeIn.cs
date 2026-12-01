using UnityEngine;

/// <summary>消息气泡的淡入效果（运行时生成的气泡用）。</summary>
public sealed class AgentFadeIn : MonoBehaviour
{
    public float duration = 0.22f;

    CanvasGroup group;
    float elapsed;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
    }

    void Update()
    {
        if (group == null)
        {
            Destroy(this);
            return;
        }

        elapsed += Time.unscaledDeltaTime;
        group.alpha = duration <= 0.001f ? 1f : Mathf.Clamp01(elapsed / duration);

        if (elapsed >= duration) Destroy(this);
    }
}
