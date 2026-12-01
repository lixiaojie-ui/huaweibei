using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>鼠标悬停在文字按钮上时改变文字颜色。</summary>
public sealed class AgentHoverLabel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Text label;
    public Color normal = Color.white;
    public Color hover = Color.white;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (label != null) label.color = hover;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (label != null) label.color = normal;
    }

    void OnDisable()
    {
        if (label != null) label.color = normal;
    }
}
