#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildSecondCell
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

        var old = GameObject.Find("第二码垛单元");
        if (old != null) Object.DestroyImmediate(old);

        var robot1 = GameObject.Find("机器人 1");
        var ctrl1 = GameObject.Find("码垛控制器");
        var path1 = GameObject.Find("AGV路径");
        var agv1 = GameObject.Find("AGV小车 (1)");
        var rack1 = GameObject.Find("码垛导轨_A1");
        var rack1b = GameObject.Find("码垛导轨_A1 (1)");
        var s30 = GameObject.Find("码垛 (30)");
        var s27 = GameObject.Find("码垛 (27)");
        if (robot1 == null || ctrl1 == null || path1 == null || agv1 == null || rack1 == null || rack1b == null || s30 == null || s27 == null)
        {
            Debug.LogError("[Build2] 缺少基础对象");
            return;
        }

        Vector3 delta = new Vector3(-126.14f - robot1.transform.position.x, 0f, -37.34f - robot1.transform.position.z);
        Debug.Log("[Build2] delta=" + delta.ToString("F3"));

        var root = new GameObject("第二码垛单元").transform;
        root.position = Vector3.zero;
        root.rotation = Quaternion.identity;
        root.localScale = Vector3.one;

        // 机械臂（含滚轮线/码垛）
        var robot2 = Object.Instantiate(robot1);
        robot2.name = "机器人 2";
        robot2.transform.SetParent(root, true);
        robot2.transform.position += delta;
        foreach (var t in robot2.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "滚轮线") t.name = "滚轮线 2";
            else if (t.name == "码垛") t.name = "码垛 2";
        }

        // 两条码垛导轨
        var rack2 = Object.Instantiate(rack1);
        rack2.name = "码垛导轨_A1 2";
        rack2.transform.SetParent(root, true);
        rack2.transform.position += delta;
        var rack2b = Object.Instantiate(rack1b);
        rack2b.name = "码垛导轨_A1 (1) 2";
        rack2b.transform.SetParent(root, true);
        rack2b.transform.position += delta;

        // AGV 路径（名字保持 AGV路径，靠 cellRoot 限定）
        var path2 = Object.Instantiate(path1);
        path2.name = "AGV路径";
        path2.transform.SetParent(root, true);
        path2.transform.position += delta;

        // 4 台 AGV
        for (int i = 1; i <= 4; i++)
        {
            var car = GameObject.Find("AGV小车 (" + i + ")");
            if (car == null) continue;
            var c2 = Object.Instantiate(car);
            c2.name = car.name;
            c2.transform.SetParent(root, true);
            c2.transform.position += delta;
        }

        // 控制器
        var ctrl2 = Object.Instantiate(ctrl1);
        ctrl2.name = "码垛控制器 2";
        ctrl2.transform.SetParent(root, true);
        ctrl2.transform.position += delta;
        var rp2 = ctrl2.GetComponent<RobotPalletizer>();
        rp2.robotRootName = "机器人 2";
        rp2.cellRoot = root;
        rp2.agvGroupRoot = root;
        rp2.worldOffset = delta;
        rp2.conveyorName = "滚轮线 2";
        rp2.palletGroupName = "码垛 2";
        rp2.rackNames = new string[] { "码垛导轨_A1 2", "码垛导轨_A1 (1) 2" };
        rp2.spareRackNames = new string[] { "码垛 (1)", "码垛 (3)" };
        rp2.hideAtRuntime = new string[] { "码垛 (30)", "码垛 (27)" };
        rp2.agvRouteRoot = path2.transform;
        rp2.agvDropSlots = new Vector3[]
        {
            new Vector3(s30.transform.position.x, 0f, s30.transform.position.z),
            new Vector3(s27.transform.position.x, 0f, s27.transform.position.z),
        };
        EditorUtility.SetDirty(rp2);

        // 第一套：限定自己的 AGV 车群和路径，避免和新的混用
        var rp1 = ctrl1.GetComponent<RobotPalletizer>();
        rp1.agvGroupRoot = agv1.transform.parent;
        rp1.agvRouteRoot = path1.transform;
        rp1.cellRoot = null;
        rp1.worldOffset = Vector3.zero;
        EditorUtility.SetDirty(rp1);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("[Build2] done: robot2=" + robot2.transform.position.ToString("F3") +
                  " ctrl2=" + ctrl2.transform.position.ToString("F3") +
                  " dropSlots=" + rp2.agvDropSlots.Length +
                  " cellRootChildren=" + root.childCount);
    }
}
#endif
