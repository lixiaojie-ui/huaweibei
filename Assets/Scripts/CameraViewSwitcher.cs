using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 视角切换：默认用 Main Camera 看场景；
    /// 点击径向菜单里的 TileButton3 时切换到另一台 Camera，
    /// 点击其它页签按钮（TileButton1/2/4/5、Button robot）时切回 Main Camera。
    /// 两台相机都挂了 MouseCameraController，切换后同样可以用鼠标旋转。
    /// </summary>
    public static class CameraViewSwitcher
    {
        // 运行刚开始时两台相机的视角。鼠标转动/设备视角飞行后，
        // 点页签按钮要回到这里，而不是保留用户调过的角度。
        static Vector3 mainHomePosition;
        static Quaternion mainHomeRotation;
        static Vector3 altHomePosition;
        static Quaternion altHomeRotation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            Camera main = Camera.main;
            if (main == null)
            {
                Debug.LogWarning("[CameraViewSwitcher] 场景里没有找到 Main Camera，视角切换未启用。");
                return;
            }

            Camera alt = FindAltCamera(main);
            if (alt == null)
            {
                Debug.LogWarning("[CameraViewSwitcher] 场景里没有找到第二台 Camera，点击 TileButton3 不会切换视角。");
                return;
            }

            mainHomePosition = main.transform.position;
            mainHomeRotation = main.transform.rotation;
            altHomePosition = alt.transform.position;
            altHomeRotation = alt.transform.rotation;

            SetActive(main, alt, false);

            Button[] buttons = Object.FindObjectsOfType<Button>(true);
            foreach (Button button in buttons)
            {
                if (button == null) continue;

                string buttonName = button.gameObject.name;
                if (buttonName == "TileButton3")
                    button.onClick.AddListener(() => ResetAndActivate(main, alt, true));
                else if (buttonName.StartsWith("TileButton") || buttonName == "Button robot")
                    button.onClick.AddListener(() => ResetAndActivate(main, alt, false));
            }
        }

        /// <summary>
        /// 点 Canvas main1~main6 的页签：先停掉设备视角飞行，
        /// 把两台相机都放回运行开始时的视角，再启用该页面对应的相机。
        /// </summary>
        static void ResetAndActivate(Camera main, Camera alt, bool useAlt)
        {
            StopFlight(main);
            StopFlight(alt);

            ResetCamera(main, mainHomePosition, mainHomeRotation);
            ResetCamera(alt, altHomePosition, altHomeRotation);

            SetActive(main, alt, useAlt);
        }

        static void StopFlight(Camera cam)
        {
            if (cam == null) return;

            CameraSwitchToPoint flight = cam.GetComponent<CameraSwitchToPoint>();
            if (flight != null) flight.StopAllCoroutines();
        }

        static void ResetCamera(Camera cam, Vector3 position, Quaternion rotation)
        {
            if (cam == null) return;

            cam.transform.SetPositionAndRotation(position, rotation);

            MouseCameraController mouse = cam.GetComponent<MouseCameraController>();
            if (mouse != null)
            {
                // 设备视角飞行时鼠标控制会被关掉，这里恢复，并用初始视角重建轨道状态。
                mouse.enabled = true;
                mouse.SyncToCurrentView();
            }
        }

        static Camera FindAltCamera(Camera main)
        {
            Camera[] cameras = Object.FindObjectsOfType<Camera>(true);

            foreach (Camera cam in cameras)
                if (cam != null && cam != main && cam.gameObject.name == "Camera")
                    return cam;

            foreach (Camera cam in cameras)
                if (cam != null && cam != main)
                    return cam;

            return null;
        }

        static void SetActive(Camera main, Camera alt, bool useAlt)
        {
            main.enabled = !useAlt;
            alt.enabled = useAlt;
            Debug.Log("[CameraViewSwitcher] 当前视角：" + (useAlt ? alt.gameObject.name : main.gameObject.name));
        }
    }
}
