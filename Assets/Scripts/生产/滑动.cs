using TMPro;
using UnityEngine;

public class ScrollText : MonoBehaviour
{
    public float speed = 60f;

    [Tooltip("滑动范围：把这张 UI 卡片（或卡片里的某个区域）拖进来。留空则用父物体")]
    public RectTransform area;

    [Tooltip("勾上后文字停在范围正中间，用来检查文字本身能否显示")]
    public bool debugCenter = false;

    private RectTransform rt;
    private float worldLeft, worldRight, worldLen, worldPivot, span, timer;

    void Start()
    {
        rt = (RectTransform)transform;
        if (area == null) area = rt.parent as RectTransform;

        Canvas.ForceUpdateCanvases();

        // 用世界坐标计算，文字放在哪一层都不影响
        float len = GetComponent<TMP_Text>().preferredWidth;
        float s = rt.lossyScale.x;
        worldLen = len * s;
        worldPivot = rt.rect.width * rt.pivot.x * s;

        worldLeft = area.TransformPoint(new Vector3(area.rect.xMin, 0f, 0f)).x;
        worldRight = area.TransformPoint(new Vector3(area.rect.xMax, 0f, 0f)).x;

        span = (worldRight - worldLeft) + worldLen;
        timer = 0f;

        if (debugCenter)
        {
            Vector3 wp = rt.position;
            wp.x = (worldLeft + worldRight) * 0.5f + (0.5f - rt.pivot.x) * rt.rect.width * s;
            rt.position = wp;
        }
    }

    void Update()
    {
        if (debugCenter || span <= 0.01f) return;

        timer += speed * Time.deltaTime;
        float edge = worldRight - Mathf.Repeat(timer, span);   // 文字左边缘
        Vector3 wp = rt.position;
        wp.x = edge + worldPivot;
        rt.position = wp;
    }
}
