using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Daima
{
    /// <summary>
    /// 设备监控（不是独立页面）：点击「监控」后只淡出左右面板，
    /// 背景建筑保持原样，监控按钮直接盖在建筑上；点按钮在画面中央显示画面。
    /// 所有对象都是场景对象，可在编辑器里直接改位置、文字和视频。
    /// </summary>
    public class MonitorPanelController : MonoBehaviour
    {
        [Header("要淡出的左右面板")]
        public CanvasGroup leftPanel;
        public CanvasGroup rightPanel;

        [Header("其他要一起淡出的元素（Image 123 等）")]
        public CanvasGroup[] extraPanels;

        [Header("监控入口按钮（进入监控后隐藏）")]
        public GameObject monitorButton;

        [Header("监控层")]
        public CanvasGroup overlayGroup;
        public RectTransform gridRoot;
        public GameObject viewerRoot;
        public Text viewerTitle;
        public RawImage videoScreen;
        public VideoPlayer videoPlayer;
        public Text hintText;

        [Header("每个监控对应的截图（顺序：综合办公楼、一号车间、二号车间、成品仓库）")]
        public Texture2D[] cameraImages;

        static readonly string[] CameraNames =
        {
            "综合办公楼", "一号车间", "二号车间", "成品仓库"
        };

        public float fadeDuration = 0.3f;

        /// <summary>
        /// 监控按钮相对整屏的锚点（0~1，左下角为 0,0），对应背景建筑。
        /// 打开监控时按此表定位，保证与楼栋对齐。
        /// </summary>
        public static readonly Vector2[] CameraAnchors =
        {
            new Vector2(0.175f, 0.590f),   // 综合办公楼
            new Vector2(0.390f, 0.565f),   // 一号车间
            new Vector2(0.510f, 0.440f),   // 二号车间
            new Vector2(0.822f, 0.525f)    // 成品仓库
        };

        /// <summary>监控模式打开时冻结背景相机，按钮才能一直贴在建筑上。</summary>
        public static bool PanelOpen { get; private set; }

        Coroutine routine;

        void Awake()
        {
            if (overlayGroup == null) overlayGroup = GetComponent<CanvasGroup>();
            if (videoScreen != null)
            {
                // 之前 RawImage 的颜色被设成黑色，会把截图也染成全黑
                videoScreen.color = Color.white;
                if (videoPlayer != null && videoPlayer.targetTexture != null)
                    videoScreen.texture = videoPlayer.targetTexture;
            }

            if (monitorButton == null)
            {
                GameObject found = GameObject.Find("BtnMonitor");
                if (found != null) monitorButton = found;
            }

            ApplyCameraLayout();
            TilePanelSwitcher.PageChanged += OnPageChanged;
        }

        void ApplyCameraLayout()
        {
            if (gridRoot == null) return;
            for (int i = 0; i < CameraAnchors.Length; i++)
            {
                Transform cam = gridRoot.Find("Cam" + (i + 1));
                if (cam == null) continue;
                RectTransform rt = cam as RectTransform;
                if (rt == null) continue;

                rt.anchorMin = CameraAnchors[i];
                rt.anchorMax = CameraAnchors[i];
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
            }
        }

        void OnDestroy()
        {
            TilePanelSwitcher.PageChanged -= OnPageChanged;
        }

        void OnPageChanged(int index)
        {
            if (!PanelOpen) return;

            // 再次点「设备管理」：面板聚拢回来；切到别的页面则直接复位
            if (index == 2) ClosePanel();
            else CloseImmediate();
        }

        public void OpenPanel()
        {
            if (routine != null) StopCoroutine(routine);
            PanelOpen = true;

            if (monitorButton != null) monitorButton.SetActive(false);

            gameObject.SetActive(true);
            ShowGrid();
            routine = StartCoroutine(OpenRoutine());
        }

        IEnumerator OpenRoutine()
        {
            yield return FadePanels(1f, 0f, true);
            yield return FadeOverlay(0f, 1f);
        }

        public void ClosePanel()
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(CloseRoutine());
        }

        IEnumerator CloseRoutine()
        {
            float from = overlayGroup != null ? overlayGroup.alpha : 1f;
            yield return FadeOverlay(from, 0f);

            // 注意：先恢复面板再隐藏监控层。之前先 SetActive(false) 会立刻终止本协程，
            // 导致面板 alpha 停在 0，页面看起来一片空白。
            ShowPanels(true);
            if (overlayGroup != null)
            {
                overlayGroup.blocksRaycasts = false;
                overlayGroup.interactable = false;
            }

            yield return FadePanels(0f, 1f, false);

            gameObject.SetActive(false);
            if (monitorButton != null) monitorButton.SetActive(true);
            PanelOpen = false;
            routine = null;
        }

        void CloseImmediate()
        {
            if (routine != null)
            {
                StopCoroutine(routine);
                routine = null;
            }

            gameObject.SetActive(false);
            if (monitorButton != null) monitorButton.SetActive(true);
            ShowPanels(true);
            SetAllAlpha(1f);
            PanelOpen = false;
        }

        public void ShowGrid()
        {
            if (gridRoot != null) gridRoot.gameObject.SetActive(true);
            if (viewerRoot != null) viewerRoot.gameObject.SetActive(false);
        }

        public void ShowCamera(string cameraName)
        {
            if (gridRoot != null) gridRoot.gameObject.SetActive(false);
            if (viewerRoot != null) viewerRoot.gameObject.SetActive(true);
            if (viewerTitle != null) viewerTitle.text = cameraName;

            int index = FindCameraIndex(cameraName);
            Texture2D image = cameraImages != null && index >= 0 && index < cameraImages.Length
                ? cameraImages[index]
                : null;

            bool hasClip = videoPlayer != null && videoPlayer.clip != null;

            if (hasClip)
            {
                if (videoPlayer != null) videoPlayer.Play();
                if (videoScreen != null)
                {
                    videoScreen.texture = videoPlayer != null ? videoPlayer.targetTexture : null;
                    videoScreen.uvRect = new Rect(0f, 0f, 1f, 1f);
                }
                if (hintText != null) hintText.gameObject.SetActive(false);
                return;
            }

            if (image != null)
            {
                if (videoPlayer != null && videoPlayer.isPlaying) videoPlayer.Stop();
                if (videoScreen != null)
                {
                    videoScreen.texture = image;
                    FillScreen(image);
                }
                if (hintText != null) hintText.gameObject.SetActive(false);
                return;
            }

            if (hintText != null) hintText.gameObject.SetActive(true);
            if (videoScreen != null)
            {
                videoScreen.texture = videoPlayer != null ? videoPlayer.targetTexture : null;
                videoScreen.uvRect = new Rect(0f, 0f, 1f, 1f);
                StretchScreen();
            }
        }

        static int FindCameraIndex(string cameraName)
        {
            if (string.IsNullOrEmpty(cameraName)) return -1;
            for (int i = 0; i < CameraNames.Length; i++)
                if (CameraNames[i] == cameraName) return i;
            return -1;
        }

        void StretchScreen()
        {
            if (videoScreen == null) return;
            RectTransform rt = videoScreen.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>图片铺满整个监控框，按比例裁切，不拉伸。</summary>
        void FillScreen(Texture2D image)
        {
            if (videoScreen == null || image == null) return;

            StretchScreen();

            RectTransform parent = videoScreen.rectTransform.parent as RectTransform;
            float rectAspect = 1040f / 620f;
            if (parent != null && parent.rect.height > 1f)
                rectAspect = parent.rect.width / parent.rect.height;

            float imageAspect = image.height > 0 ? image.width / (float)image.height : rectAspect;

            Rect uv = new Rect(0f, 0f, 1f, 1f);
            if (imageAspect > rectAspect)
            {
                // 图片更宽：裁掉左右
                float w = rectAspect / imageAspect;
                uv = new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            else
            {
                // 图片更高：裁掉上下
                float h = imageAspect / rectAspect;
                uv = new Rect(0f, (1f - h) * 0.5f, 1f, h);
            }

            videoScreen.uvRect = uv;
        }

        void ShowPanels(bool visible)
        {
            if (leftPanel != null) leftPanel.gameObject.SetActive(visible);
            if (rightPanel != null) rightPanel.gameObject.SetActive(visible);

            if (extraPanels == null) return;
            for (int i = 0; i < extraPanels.Length; i++)
                if (extraPanels[i] != null) extraPanels[i].gameObject.SetActive(visible);
        }

        IEnumerator FadePanels(float from, float to, bool deactivate)
        {
            SetAllAlpha(from);

            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                SetAllAlpha(Mathf.Lerp(from, to, t / fadeDuration));
                yield return null;
            }

            SetAllAlpha(to);

            if (deactivate) ShowPanels(false);
        }

        void SetAllAlpha(float alpha)
        {
            SetAlpha(leftPanel, alpha);
            SetAlpha(rightPanel, alpha);

            if (extraPanels == null) return;
            for (int i = 0; i < extraPanels.Length; i++)
                SetAlpha(extraPanels[i], alpha);
        }

        IEnumerator FadeOverlay(float from, float to)
        {
            if (overlayGroup == null) yield break;

            overlayGroup.blocksRaycasts = true;
            overlayGroup.interactable = true;
            overlayGroup.alpha = from;

            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                overlayGroup.alpha = Mathf.Lerp(from, to, t / fadeDuration);
                yield return null;
            }
            overlayGroup.alpha = to;
        }

        static void SetAlpha(CanvasGroup group, float alpha)
        {
            if (group != null) group.alpha = alpha;
        }
    }
}
