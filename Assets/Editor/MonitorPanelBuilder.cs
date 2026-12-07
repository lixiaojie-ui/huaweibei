using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Daima
{
    /// <summary>
    /// 生成「设备监控」（场景对象，非独立页面）：
    /// Canvas main2 → Canvas left2 → Image1 右上角「监控」按钮；
    /// 点击后只淡出左右面板，背景建筑保留，监控按钮直接贴在建筑上；
    /// 点某个按钮在画面中央显示画面。
    /// 可用菜单 Tools → 华为杯 → 生成设备监控页面 重新生成。
    /// </summary>
    public static class MonitorPanelBuilder
    {
        const string BuiltKey = "Huaweibei.MonitorPanel.Built.v10";
        const string ButtonStyleKey = "Huaweibei.MonitorButton.FrameStyle.v4";
        const string RootName = "MonitorOverlay";
        const string LegacyRootName = "Canvas MonitorPanel";
        const string ButtonName = "BtnMonitor";

        static readonly string[] Cameras =
        {
            "综合办公楼", "一号车间", "二号车间", "成品仓库"
        };

        // 监控按钮在画面中的位置（0~1，左下角为 0,0），对应背景建筑
        static readonly Vector2[] CamerasPos =
        {
            new Vector2(0.175f, 0.590f),   // 综合办公楼
            new Vector2(0.390f, 0.565f),   // 一号车间
            new Vector2(0.510f, 0.440f),   // 二号车间
            new Vector2(0.822f, 0.525f)    // 成品仓库
        };

        static readonly Color PanelColor = new Color32(4, 18, 30, 250);
        static readonly Color ButtonColor = new Color32(10, 40, 58, 235);
        static readonly Color Accent = new Color32(47, 196, 255, 255);
        static readonly Color TextColor = new Color32(222, 240, 255, 255);
        static readonly Color SubTextColor = new Color32(140, 180, 200, 255);

        // 监控热点：青蓝色玻璃底（不是黑块），比上一版更实、更清楚
        static readonly Color HotspotFill = new Color32(14, 66, 90, 205);
        static readonly Color HotspotFill2 = new Color32(8, 36, 52, 190);
        static readonly Color HotspotBorder = new Color32(47, 196, 255, 235);
        static readonly Color HotspotTick = new Color32(165, 240, 255, 240);
        static readonly Color HotspotArrow = new Color32(90, 220, 255, 235);

        [InitializeOnLoadMethod]
        static void AutoBuildOnce()
        {
            // 退出 Play 后 Unity 不一定重载程序集，靠状态回调补一次
            EditorApplication.playModeStateChanged += delegate(PlayModeStateChange state)
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    EditorApplication.delayCall += TryBuild;
                    EditorApplication.delayCall += TryUpgradeButtonStyle;
                }
            };
            EditorApplication.delayCall += TryBuild;
            EditorApplication.delayCall += TryUpgradeButtonStyle;
        }

        static void TryBuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(BuiltKey, false)) return;

            EditorPrefs.SetBool(BuiltKey, true);
            RemoveOld();
            Build();
        }

        // 只升级已有 BtnMonitor 的外观（蓝框 + 中间透明），不重建 MonitorOverlay，不碰 Cam 位置
        static void TryUpgradeButtonStyle()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(ButtonStyleKey, false)) return;

            EditorPrefs.SetBool(ButtonStyleKey, true);
            UpgradeExistingButtonStyle();
        }

        static void UpgradeExistingButtonStyle()
        {
            GameObject go = GameObject.Find(ButtonName);
            if (go == null) go = FindInActiveScene(ButtonName);
            if (go == null)
            {
                Debug.Log("[MonitorPanel] 场景里没有 BtnMonitor，跳过样式升级（重新生成时会自动应用蓝框样式）。");
                return;
            }

            Button button = go.GetComponent<Button>();
            ApplyMonitorFrameStyle(button);
            EditorSceneManager.MarkSceneDirty(go.scene);
            Debug.Log("[MonitorPanel] BtnMonitor 已更新为蓝框透明样式，按 Ctrl+S 保存场景。");
        }

        // GameObject.Find 找不到未激活物体；递归遍历当前场景（含未激活）
        static GameObject FindInActiveScene(string name)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid()) return null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform found = FindRecursive(root.transform, name);
                if (found != null) return found.gameObject;
            }
            return null;
        }

        static Transform FindRecursive(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform f = FindRecursive(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        /// <summary>
        /// 把按钮外观改成与 main5 right5/button1 一致：中间完全透明 + 蓝色圆角描边框。
        /// 用 UIRoundRect 取代 Image+Outline，并把 Button.targetGraphic 指向它。
        /// </summary>
        static void ApplyMonitorFrameStyle(Button button)
        {
            if (button == null) return;
            GameObject go = button.gameObject;

            Image oldImage = go.GetComponent<Image>();
            if (oldImage != null) Object.DestroyImmediate(oldImage);

            Outline oldOutline = go.GetComponent<Outline>();
            if (oldOutline != null) Object.DestroyImmediate(oldOutline);

            UIRoundRect frame = go.GetComponent<UIRoundRect>();
            if (frame == null) frame = go.AddComponent<UIRoundRect>();
            frame.color = new Color(0f, 0f, 0f, 0f);              // 中间完全透明
            frame.borderColor = new Color32(47, 196, 255, 200);   // 蓝色描边
            frame.borderWidth = 1f;
            frame.radius = 6f;
            frame.segments = 6;
            frame.raycastTarget = true;
            button.targetGraphic = frame;
        }

        static void RemoveOld()
        {
            // GameObject.Find 找不到未激活物体，会在场景里留下重复的监控层；
            // 这里递归清理所有重名对象（含未激活），保证只保留一份。
            DestroyAllNamed(RootName);
            DestroyAllNamed(LegacyRootName);
            DestroyAllNamed(ButtonName);
        }

        static void DestroyAllNamed(string name)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid()) return;

            var hits = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
                CollectNamed(root.transform, name, hits);

            for (int i = 0; i < hits.Count; i++)
                if (hits[i] != null) Object.DestroyImmediate(hits[i]);
        }

        static void CollectNamed(Transform root, string name, List<GameObject> hits)
        {
            if (root == null) return;
            if (root.name == name) hits.Add(root.gameObject);

            for (int i = 0; i < root.childCount; i++)
                CollectNamed(root.GetChild(i), name, hits);
        }

        [MenuItem("Tools/华为杯/生成设备监控页面")]
        static void BuildFromMenu()
        {
            RemoveOld();
            Build();
        }

        static void Build()
        {
            Transform main2 = DashboardBindUtil.FindCanvas("Canvas main2");
            if (main2 == null)
            {
                Debug.LogError("[MonitorPanel] 找不到 Canvas main2");
                return;
            }

            Transform left2 = DashboardBindUtil.FindChildRecursive(main2, "Canvas left2");
            Transform image1 = left2 != null ? DashboardBindUtil.FindChildRecursive(left2, "Image1") : null;
            if (image1 == null)
            {
                Debug.LogError("[MonitorPanel] 找不到 Canvas left2/Image1");
                return;
            }

            Transform right2 = DashboardBindUtil.FindChildRecursive(main2, "Canvas right2");
            CanvasGroup leftGroup = EnsureGroup(left2);
            CanvasGroup rightGroup = EnsureGroup(right2);

            // Canvas main2 下另外两块也要一起淡出（底部/角落的装饰图）
            var extras = new List<CanvasGroup>();
            CanvasGroup extraA = EnsureGroup(main2.Find("Image 123 (1)"));
            CanvasGroup extraB = EnsureGroup(main2.Find("Image 123"));
            if (extraA != null) extras.Add(extraA);
            if (extraB != null) extras.Add(extraB);

            // 监控模式下隐藏顶部滚动警报表
            Transform ticker = DashboardBindUtil.FindChildRecursive(main2, "AlarmTicker");
            CanvasGroup tickerGroup = EnsureGroup(ticker);
            if (tickerGroup != null) extras.Add(tickerGroup);

            Font font = LoadFont();
            if (font == null)
            {
                Debug.LogError("[MonitorPanel] 找不到可用字体");
                return;
            }

            GameObject root = CreateRoot(main2);
            MonitorPanelController controller = root.AddComponent<MonitorPanelController>();
            controller.leftPanel = leftGroup;
            controller.rightPanel = rightGroup;
            controller.extraPanels = extras.ToArray();
            controller.overlayGroup = root.GetComponent<CanvasGroup>();
            controller.cameraImages = LoadCameraImages();

            BuildCameraGrid(root.transform, font, controller);
            BuildViewer(root.transform, font, controller);
            // 全局标题由运行时 FactoryTitle 提供，这里不再重复生成。
            // 关闭监控按钮已取消：点底部「设备管理」即可返回原页面。

            Button monitorButton = BuildMonitorButton(image1, font);
            UnityEventTools.AddPersistentListener(monitorButton.onClick, controller.OpenPanel);

            root.SetActive(false);
            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            Debug.Log("[MonitorPanel] 设备监控已生成（不是独立页面），按 Ctrl+S 保存场景；视频位置见 MonitorVideoScreen。");
        }

        static CanvasGroup EnsureGroup(Transform target)
        {
            if (target == null) return null;
            CanvasGroup group = target.GetComponent<CanvasGroup>();
            if (group == null) group = target.gameObject.AddComponent<CanvasGroup>();
            return group;
        }

        static GameObject CreateRoot(Transform main2)
        {
            // 直接挂在 Canvas main2 下：不新建 Canvas、不加遮罩，就是原页面上的热点层
            GameObject root = new GameObject(RootName, typeof(RectTransform));
            root.layer = 5;
            root.transform.SetParent(main2, false);
            Stretch(root.GetComponent<RectTransform>());

            CanvasGroup group = root.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = true;
            group.interactable = true;

            return root;
        }

        static Button BuildMonitorButton(Transform image1, Font font)
        {
            Button button = MakeButton(image1, ButtonName, "监控", new Vector2(88f, 28f), font, 16);

            RectTransform rt = (RectTransform)button.transform;
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-12f, -10f);
            rt.sizeDelta = new Vector2(88f, 28f);
            rt.SetAsLastSibling();
            ApplyMonitorFrameStyle(button);
            return button;
        }

        static void BuildCameraGrid(Transform root, Font font, MonitorPanelController controller)
        {
            // 全屏容器，按钮按归一化坐标贴在背景建筑上
            GameObject grid = NewUI("CameraGrid", root);
            RectTransform gridRt = grid.GetComponent<RectTransform>();
            Stretch(gridRt);

            controller.gridRoot = gridRt;

            for (int i = 0; i < Cameras.Length; i++)
            {
                Button button = MakeHotspot(grid.transform, i, Cameras[i], font);

                RectTransform rt = (RectTransform)button.transform;
                Vector2 spot = CamerasPos[i];
                rt.anchorMin = spot;
                rt.anchorMax = spot;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(150f, 42f);

                string cameraName = Cameras[i];
                UnityEventTools.AddStringPersistentListener(button.onClick, controller.ShowCamera, cameraName);
            }
        }

        static void BuildViewer(Transform root, Font font, MonitorPanelController controller)
        {
            GameObject viewer = NewUI("CameraViewer", root);
            RectTransform viewerRt = viewer.GetComponent<RectTransform>();
            viewerRt.anchorMin = new Vector2(0.5f, 0.5f);
            viewerRt.anchorMax = new Vector2(0.5f, 0.5f);
            viewerRt.pivot = new Vector2(0.5f, 0.5f);
            viewerRt.sizeDelta = new Vector2(1040f, 620f);
            viewerRt.anchoredPosition = new Vector2(0f, -20f);

            AddImage(viewer, new Color32(3, 12, 20, 245));
            Outline outline = viewer.AddComponent<Outline>();
            outline.effectColor = new Color32(47, 196, 255, 90);
            outline.effectDistance = new Vector2(1f, -1f);

            GameObject screen = NewUI("MonitorVideoScreen", viewer.transform);
            RectTransform screenRt = screen.GetComponent<RectTransform>();
            screenRt.anchorMin = Vector2.zero;
            screenRt.anchorMax = Vector2.one;
            screenRt.pivot = new Vector2(0.5f, 0.5f);
            screenRt.offsetMin = Vector2.zero;
            screenRt.offsetMax = Vector2.zero;

            RawImage raw = screen.AddComponent<RawImage>();
            raw.color = Color.white;
            raw.raycastTarget = false;

            Text hint = AddText(screen.transform, "Hint",
                "视频待接入\n把视频素材赋给本物体上的 Video Player → Video Clip",
                20, new Color32(150, 190, 210, 255), TextAnchor.MiddleCenter);
            Stretch(hint.rectTransform);

            Text title = AddText(viewer.transform, "ViewerTitle", "", 28, TextColor, TextAnchor.UpperLeft);
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(0f, 1f);
            titleRt.pivot = new Vector2(0f, 1f);
            titleRt.anchoredPosition = new Vector2(24f, -16f);
            titleRt.sizeDelta = new Vector2(700f, 36f);

            Outline titleOutline = title.gameObject.AddComponent<Outline>();
            titleOutline.effectColor = new Color(0f, 0.03f, 0.06f, 0.85f);
            titleOutline.effectDistance = new Vector2(1f, -1f);

            // 右上角关闭（叉）：返回监控列表
            Button closeViewer = MakeButton(viewer.transform, "BtnViewerClose", "×",
                new Vector2(44f, 44f), font, 26);
            RectTransform closeRt = (RectTransform)closeViewer.transform;
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-14f, -14f);
            closeRt.sizeDelta = new Vector2(44f, 44f);

            Image closeImage = closeViewer.GetComponent<Image>();
            if (closeImage != null) closeImage.color = new Color32(4, 18, 30, 210);
            Outline closeOutline = closeViewer.GetComponent<Outline>();
            if (closeOutline != null) closeOutline.effectColor = new Color32(47, 196, 255, 160);
            Text closeText = closeViewer.GetComponentInChildren<Text>();
            if (closeText != null)
            {
                closeText.fontSize = 26;
                closeText.fontStyle = FontStyle.Bold;
                closeText.color = new Color32(235, 250, 255, 255);
            }
            UnityEventTools.AddPersistentListener(closeViewer.onClick, controller.ShowGrid);

            VideoPlayer player = screen.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = true;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.waitForFirstFrame = true;

            RenderTexture rt = LoadOrCreateRenderTexture();
            if (rt != null)
            {
                player.targetTexture = rt;
                raw.texture = rt;
            }

            controller.viewerRoot = viewer;
            controller.viewerTitle = title;
            controller.videoScreen = raw;
            controller.videoPlayer = player;
            controller.hintText = hint;

            viewer.SetActive(false);
        }

        static void BuildCloseButton(Transform root, Font font, MonitorPanelController controller)
        {
            Button close = MakeButton(root, "BtnCloseMonitor", "关闭监控",
                new Vector2(110f, 32f), font, 15);
            RectTransform rt = (RectTransform)close.transform;
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-26f, -22f);

            UnityEventTools.AddPersistentListener(close.onClick, controller.ClosePanel);
        }

        /// <summary>综合办公楼/一号车间/二号车间/成品仓库 对应 images3 的 1~4.jpg。</summary>
        static Texture2D[] LoadCameraImages()
        {
            string[] paths =
            {
                "Assets/RES/images3/1.jpg",
                "Assets/RES/images3/2.jpg",
                "Assets/RES/images3/3.jpg",
                "Assets/RES/images3/4.jpg"
            };

            var images = new Texture2D[paths.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                images[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(paths[i]);

                if (images[i] == null)
                {
                    Object[] all = AssetDatabase.LoadAllAssetsAtPath(paths[i]);
                    for (int k = 0; k < all.Length; k++)
                    {
                        if (all[k] is Texture2D)
                        {
                            images[i] = (Texture2D)all[k];
                            break;
                        }
                    }
                }

                if (images[i] == null)
                    Debug.LogWarning("[MonitorPanel] 监控截图加载失败：" + paths[i]);
            }

            return images;
        }

        static RenderTexture LoadOrCreateRenderTexture()
        {
            const string folder = "Assets/Monitor";
            const string path = folder + "/RT_Monitor.renderTexture";

            RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
            if (rt != null) return rt;

            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets", "Monitor");

            rt = new RenderTexture(1920, 1080, 0);
            rt.name = "RT_Monitor";
            AssetDatabase.CreateAsset(rt, path);
            AssetDatabase.SaveAssets();
            return rt;
        }

        /// <summary>监控模式顶部标题：饲料智慧工厂数字孪生。</summary>
        static void BuildTitle(Transform root, Font font)
        {
            GameObject titleRoot = NewUI("MonitorTitle", root);
            RectTransform rt = titleRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            // 放在顶部 HUD 下方，避免被顶栏盖住
            rt.anchoredPosition = new Vector2(0f, -110f);
            rt.sizeDelta = new Vector2(1000f, 112f);

            // 淡淡的玻璃底板，保证标题压在天空上也清楚
            GameObject plateGo = NewUI("TitlePlate", titleRoot.transform);
            RectTransform plateRt = plateGo.GetComponent<RectTransform>();
            plateRt.anchorMin = new Vector2(0.5f, 1f);
            plateRt.anchorMax = new Vector2(0.5f, 1f);
            plateRt.pivot = new Vector2(0.5f, 1f);
            plateRt.anchoredPosition = Vector2.zero;
            plateRt.sizeDelta = new Vector2(740f, 96f);

            UIRoundRect plate = plateGo.AddComponent<UIRoundRect>();
            plate.color = new Color32(6, 26, 42, 150);
            plate.color2 = new Color32(4, 16, 28, 105);
            plate.gradient = true;
            plate.verticalGradient = true;
            plate.radius = 14f;
            plate.borderWidth = 1f;
            plate.borderColor = new Color32(47, 196, 255, 85);
            plate.raycastTarget = false;

            Text title = AddText(titleRoot.transform, "Title", "饲料智慧工厂数字孪生", 42,
                new Color32(234, 249, 255, 255), TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;

            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = new Vector2(0.5f, 1f);
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -8f);
            titleRt.sizeDelta = new Vector2(920f, 56f);

            Outline outline = title.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.01f, 0.06f, 0.10f, 0.88f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            Shadow glow = title.gameObject.AddComponent<Shadow>();
            glow.effectColor = new Color(0.10f, 0.75f, 1f, 0.38f);
            glow.effectDistance = new Vector2(0f, -2.5f);

            Text sub = AddText(titleRoot.transform, "Subtitle",
                "FEED SMART FACTORY · DIGITAL TWIN", 13,
                new Color32(100, 218, 255, 235), TextAnchor.MiddleCenter);

            RectTransform subRt = sub.rectTransform;
            subRt.anchorMin = new Vector2(0.5f, 1f);
            subRt.anchorMax = new Vector2(0.5f, 1f);
            subRt.pivot = new Vector2(0.5f, 1f);
            subRt.anchoredPosition = new Vector2(0f, -62f);
            subRt.sizeDelta = new Vector2(920f, 20f);

            GameObject accentGo = NewUI("Accent", titleRoot.transform);
            RectTransform accentRt = accentGo.GetComponent<RectTransform>();
            accentRt.anchorMin = new Vector2(0.5f, 1f);
            accentRt.anchorMax = new Vector2(0.5f, 1f);
            accentRt.pivot = new Vector2(0.5f, 1f);
            accentRt.anchoredPosition = new Vector2(0f, -96f);
            accentRt.sizeDelta = new Vector2(280f, 2f);

            UIRoundRect accent = accentGo.AddComponent<UIRoundRect>();
            accent.color = new Color32(47, 196, 255, 220);
            accent.color2 = new Color32(47, 196, 255, 0);
            accent.gradient = true;
            accent.verticalGradient = false;
            accent.radius = 1f;
            accent.raycastTarget = false;
        }

        /// <summary>监控热点：淡青玻璃框 + 四角刻度 + 向下引导箭头 + 流动光点。</summary>
        static Button MakeHotspot(Transform parent, int index, string label, Font font)
        {
            GameObject go = NewUI("Cam" + (index + 1), parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(150f, 42f);

            UIRoundRect frame = go.AddComponent<UIRoundRect>();
            frame.color = HotspotFill;
            frame.color2 = HotspotFill2;
            frame.gradient = true;
            frame.verticalGradient = false;
            frame.radius = 6f;
            frame.segments = 8;
            frame.borderWidth = 1.5f;
            frame.borderColor = HotspotBorder;
            frame.raycastTarget = true;

            Button button = go.AddComponent<Button>();
            button.targetGraphic = frame;
            button.transition = Selectable.Transition.ColorTint;

            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.75f, 0.97f, 1f);
            colors.pressedColor = new Color(0.58f, 0.88f, 1f);
            colors.selectedColor = Color.white;
            button.colors = colors;

            // 左侧信号点
            GameObject dotGo = NewUI("SignalDot", go.transform);
            RectTransform dotRt = dotGo.GetComponent<RectTransform>();
            dotRt.anchorMin = new Vector2(0f, 0.5f);
            dotRt.anchorMax = new Vector2(0f, 0.5f);
            dotRt.pivot = new Vector2(0.5f, 0.5f);
            dotRt.anchoredPosition = new Vector2(14f, 0f);
            dotRt.sizeDelta = new Vector2(6f, 6f);
            UIRoundRect signal = dotGo.AddComponent<UIRoundRect>();
            signal.color = new Color32(90, 225, 255, 240);
            signal.radius = 99f;
            signal.segments = 8;
            signal.raycastTarget = false;

            Text text = AddText(go.transform, "Text", label, 18, TextColor, TextAnchor.MiddleLeft);
            RectTransform textRt = text.rectTransform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(26f, 0f);
            textRt.offsetMax = new Vector2(-10f, 0f);
            text.fontStyle = FontStyle.Bold;

            Shadow shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0.05f, 0.08f, 0.85f);
            shadow.effectDistance = new Vector2(1.2f, -1.2f);

            // 四角科技刻度（左上 + 右下）
            AddBar(go.transform, "TickTLH", new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(16f, 1.5f), HotspotTick);
            AddBar(go.transform, "TickTLV", new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(1.5f, 16f), HotspotTick);
            AddBar(go.transform, "TickBRH", new Vector2(1f, 0f), new Vector2(1f, 0f),
                Vector2.zero, new Vector2(16f, 1.5f), HotspotTick);
            AddBar(go.transform, "TickBRV", new Vector2(1f, 0f), new Vector2(1f, 0f),
                Vector2.zero, new Vector2(1.5f, 16f), HotspotTick);

            // 向下指向建筑的引导箭头
            GameObject leader = NewUI("Leader", go.transform);
            RectTransform leaderRt = leader.GetComponent<RectTransform>();
            leaderRt.anchorMin = new Vector2(0.5f, 0f);
            leaderRt.anchorMax = new Vector2(0.5f, 0f);
            leaderRt.pivot = new Vector2(0.5f, 1f);
            leaderRt.anchoredPosition = new Vector2(0f, -1f);
            leaderRt.sizeDelta = new Vector2(20f, 38f);

            AddBar(leader.transform, "Line", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(2f, 30f), HotspotArrow);
            AddBar(leader.transform, "ArrowL", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(-3.5f, -30f), new Vector2(2f, 9f), HotspotArrow, 42f);
            AddBar(leader.transform, "ArrowR", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(3.5f, -30f), new Vector2(2f, 9f), HotspotArrow, -42f);

            // 沿引导线向下流动的光点
            GameObject pulse = NewUI("PulseDot", leader.transform);
            RectTransform pulseRt = pulse.GetComponent<RectTransform>();
            pulseRt.anchorMin = new Vector2(0.5f, 1f);
            pulseRt.anchorMax = new Vector2(0.5f, 1f);
            pulseRt.pivot = new Vector2(0.5f, 0.5f);
            pulseRt.anchoredPosition = Vector2.zero;
            pulseRt.sizeDelta = new Vector2(8f, 8f);

            UIRoundRect pulseBg = pulse.AddComponent<UIRoundRect>();
            pulseBg.color = new Color32(120, 235, 255, 255);
            pulseBg.radius = 99f;
            pulseBg.segments = 8;
            pulseBg.raycastTarget = false;

            GameObject halo = NewUI("Halo", pulse.transform);
            RectTransform haloRt = halo.GetComponent<RectTransform>();
            haloRt.anchorMin = new Vector2(0.5f, 0.5f);
            haloRt.anchorMax = new Vector2(0.5f, 0.5f);
            haloRt.pivot = new Vector2(0.5f, 0.5f);
            haloRt.anchoredPosition = Vector2.zero;
            haloRt.sizeDelta = new Vector2(18f, 18f);
            UIRoundRect haloBg = halo.AddComponent<UIRoundRect>();
            haloBg.color = new Color32(47, 196, 255, 35);
            haloBg.radius = 99f;
            haloBg.segments = 8;
            haloBg.raycastTarget = false;

            CanvasGroup pulseGroup = pulse.AddComponent<CanvasGroup>();
            pulseGroup.alpha = 0f;

            MonitorHotspotPulse anim = go.AddComponent<MonitorHotspotPulse>();
            anim.leader = leaderRt;
            anim.pulseDot = pulseRt;
            anim.pulseDotGroup = pulseGroup;
            anim.travel = 30f;
            anim.phase = index * 0.37f;

            return button;
        }

        static Image AddBar(Transform parent, string name, Vector2 anchor, Vector2 pivot,
                            Vector2 position, Vector2 size, Color color, float angle = 0f)
        {
            GameObject go = NewUI(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            if (Mathf.Abs(angle) > 0.01f) rt.localRotation = Quaternion.Euler(0f, 0f, angle);

            Image image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static Button MakeButton(Transform parent, string name, string label,
                                 Vector2 size, Font font, int fontSize)
        {
            GameObject go = NewUI(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;

            Image image = go.AddComponent<Image>();
            image.color = ButtonColor;

            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = new Color32(47, 196, 255, 110);
            outline.effectDistance = new Vector2(1f, -1f);

            Button button = go.AddComponent<Button>();
            button.targetGraphic = image;

            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.72f, 0.94f, 1f);
            colors.pressedColor = new Color(0.55f, 0.85f, 1f);
            colors.selectedColor = Color.white;
            button.colors = colors;

            Text text = AddText(go.transform, "Text", label, fontSize, TextColor, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);

            return button;
        }

        static Text AddText(Transform parent, string name, string content, int fontSize,
                            Color color, TextAnchor anchor)
        {
            GameObject go = NewUI(name, parent);
            Text text = go.AddComponent<Text>();
            text.font = LoadFont();
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        static GameObject NewUI(string name, Transform parent)
        {
            // 必须显式带 CanvasRenderer：UIRoundRect 在编辑器 AddComponent 时
            // 不会自动补 CanvasRenderer，缺了会导致描边不显示、GraphicRaycaster
            // 报错，整屏按钮都点不动。
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return go;
        }

        static Image AddImage(GameObject go, Color color)
        {
            Image image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static Font cachedFont;

        static Font LoadFont()
        {
            if (cachedFont != null) return cachedFont;
            cachedFont = DashboardTablesController.LoadBuiltinFont();
            if (cachedFont == null) cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return cachedFont;
        }
    }
}
