using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 跑马灯：文字在指定区域内从右往左滑，滑出左边后在左侧消失，
/// 停留片刻再从右侧重新滑入，循环往复。
///
/// 用法：挂到单行文字对象（TextMeshPro / UGUI Text）上即可。
/// 裁剪范围默认自动找祖先里的 Image (5) 或已有的 Mask / RectMask2D，
/// 找不到就用父物体；运行时会给裁剪范围自动补一个 RectMask2D。
/// </summary>
[DisallowMultipleComponent]
public class MarqueeTextScroller : MonoBehaviour
{
    [Tooltip("裁剪范围。留空时自动查找 Image (5) / 父物体。")]
    [SerializeField] private RectTransform viewport;

    [Tooltip("滚动速度（屏幕像素/秒，会按画布缩放自动换算）")]
    [SerializeField] private float speed = 130f;

    [Tooltip("完全滑出左边后，停留多久再从右边滑进来（秒）")]
    [SerializeField] private float waitAfterExit = 0.5f;

    [Tooltip("从右边重新进入时，文字左边缘与裁剪框右边缘的间距")]
    [SerializeField] private float gap = 60f;

    private RectTransform textRect;
    private Graphic graphic;
    private float halfWidth;
    private float glyphOffset;
    private float localY;
    private float localZ;
    private float rangeLeft;
    private float rangeRight;
    private float waitTimer;
    private bool ready;

    private void Awake()
    {
        textRect = transform as RectTransform;
        graphic = GetComponent<Graphic>();
        if (textRect == null || graphic == null)
        {
            Debug.LogWarning("[MarqueeTextScroller] 需要挂在 TextMeshPro 或 UGUI Text 上：" + name);
            enabled = false;
            return;
        }

        EnsureRangeWrapper();
        if (viewport == null)
        {
            Debug.LogWarning("[MarqueeTextScroller] 找不到裁剪范围：" + name);
            enabled = false;
            return;
        }

        PrepareText();
        EnsureMask();
        UpdateRangeBounds();
        if (!textRect.IsChildOf(viewport))
            Debug.LogWarning("[MarqueeTextScroller] 文字不在裁剪范围内，滑出时不会被裁掉：" + name);

        Vector3 center = viewport.InverseTransformPoint(textRect.TransformPoint(textRect.rect.center));
        localY = center.y;
        localZ = center.z;

        ready = true;
        ResetToRight();
    }

    private void Update()
    {
        if (!ready) return;

        float dt = Time.unscaledDeltaTime;
        if (waitTimer > 0f)
        {
            waitTimer -= dt;
            return;
        }

        // 在裁剪范围的本地坐标里往左移动，这样画布缩放/旋转都不影响方向。
        float worldPerLocal = Mathf.Abs(viewport.lossyScale.x);
        if (worldPerLocal < 0.0001f) worldPerLocal = 1f;

        Vector3 center = viewport.InverseTransformPoint(textRect.TransformPoint(textRect.rect.center));
        center.x -= speed / worldPerLocal * dt;
        ApplyCenter(center);

        center = viewport.InverseTransformPoint(textRect.TransformPoint(textRect.rect.center));
        if (center.x + glyphOffset + halfWidth <= rangeLeft)
        {
            ResetToRight();
            waitTimer = waitAfterExit;
        }
    }

    /// <summary>重新量一次文字宽度（内容可能被运行时改过），然后停到裁剪框右侧外面。</summary>
    private void ResetToRight()
    {
        PrepareText();

        Vector3 center = viewport.InverseTransformPoint(textRect.TransformPoint(textRect.rect.center));
        center.x = rangeRight + gap + halfWidth - glyphOffset;
        center.y = localY;
        center.z = localZ;
        ApplyCenter(center);
    }

    /// <summary>把裁剪范围算实际可见的左右边界（含 RectMask2D 的 padding）。</summary>
    private void UpdateRangeBounds()
    {
        rangeLeft = viewport.rect.xMin;
        rangeRight = viewport.rect.xMax;

        RectMask2D rectMask = viewport.GetComponent<RectMask2D>();
        if (rectMask != null)
        {
            rangeLeft += rectMask.padding.x;
            rangeRight -= rectMask.padding.z;
        }
    }

    private void ApplyCenter(Vector3 centerInViewportLocal)
    {
        Vector3 targetWorld = viewport.TransformPoint(centerInViewportLocal);
        Vector3 currentWorld = textRect.TransformPoint(textRect.rect.center);
        textRect.position += targetWorld - currentWorld;
    }

    private void PrepareText()
    {
        float preferred = textRect.rect.width;
        float scale = viewport.lossyScale.x;
        if (Mathf.Approximately(scale, 0f)) scale = 1f;

        TMP_Text tmp = graphic as TMP_Text;
        if (tmp != null)
        {
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.ForceMeshUpdate();
            preferred = tmp.preferredWidth;
            textRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(preferred, 1f));
            tmp.ForceMeshUpdate();

            // TMP 的 RectTransform 里带很大的 margin，真正显示的字只占中间一小段。
            // 用 textBounds 量实际字形，滑动范围才对得上眼睛看到的文字。
            float ratio = textRect.lossyScale.x / scale;
            glyphOffset = tmp.textBounds.center.x * ratio;
            halfWidth = tmp.textBounds.extents.x * ratio;
            return;
        }

        Text text = graphic as Text;
        if (text != null)
        {
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            preferred = text.preferredWidth;
        }

        textRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(preferred, 1f));
        glyphOffset = 0f;
        halfWidth = textRect.rect.width * 0.5f * (textRect.lossyScale.x / scale);
    }

    /// <summary>
    /// 没有手动指定范围时，自动创建一个正好包住文字的裁剪容器，
    /// 这样文字就是在自己的范围里滑出/滑入。
    /// </summary>
    private void EnsureRangeWrapper()
    {
        if (viewport != null)
        {
            if (!textRect.IsChildOf(viewport)) textRect.SetParent(viewport, true);
            return;
        }

        Transform parent = textRect.parent;
        if (parent == null) return;

        GameObject wrapperGo = new GameObject(name + "范围", typeof(RectTransform));
        wrapperGo.layer = gameObject.layer;
        RectTransform wrapper = (RectTransform)wrapperGo.transform;
        wrapper.SetParent(parent, false);
        wrapper.anchorMin = wrapper.anchorMax = new Vector2(0.5f, 0.5f);
        wrapper.pivot = new Vector2(0.5f, 0.5f);
        wrapper.localRotation = textRect.localRotation;
        wrapper.localScale = Vector3.one;

        Vector3[] corners = new Vector3[4];
        textRect.GetWorldCorners(corners);
        Vector3 worldCenter = (corners[0] + corners[2]) * 0.5f;
        Vector3 worldSize = corners[2] - corners[0];
        Vector3 parentScale = parent.lossyScale;
        if (Mathf.Approximately(parentScale.x, 0f)) parentScale.x = 1f;
        if (Mathf.Approximately(parentScale.y, 0f)) parentScale.y = 1f;
        Vector3 localCenter = parent.InverseTransformPoint(worldCenter);

        wrapper.anchoredPosition = new Vector2(localCenter.x, localCenter.y);
        wrapper.sizeDelta = new Vector2(
            Mathf.Abs(worldSize.x / parentScale.x),
            Mathf.Abs(worldSize.y / parentScale.y));

        textRect.SetParent(wrapper, true);
        viewport = wrapper;
    }

    private void EnsureMask()
    {
        if (viewport.GetComponent<Mask>() != null) return;
        if (viewport.GetComponent<RectMask2D>() != null) return;
        viewport.gameObject.AddComponent<RectMask2D>();
    }
}
