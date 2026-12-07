using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 码垛机械臂运行时控制器（Unity 脚本驱动，不依赖 Animator）。
///
/// 动作模型（和真实码垛机一致）：
///   1. 底座滑轨沿 Z 前后走位，让目标进入臂展；
///   2. 底座绕竖直轴回转，把手臂平面转到目标方向；
///   3. 肩部俯仰控制取/放高度；
///   4. 腕部反向补偿，使夹爪始终竖直朝下。
///
/// 启动时自动标定各关节的旋转方向与比例，再对“传送带取料点 + 托盘每个槽位”解析求解出
/// 控制量并缓存；运行时在相邻姿态之间按关节角度线性插值，动作自然、夹爪不歪。
/// </summary>
[DisallowMultipleComponent]
public class RobotPalletizer : MonoBehaviour
{
    public const string CodeVersion = "20261203a";
    [Header("自动查找")]
    public string robotRootName = "机器人 1";

    [Header("多单元（第二套用；第一套保持默认）")]
    public Transform cellRoot;              // 本单元根节点；为空=全局查找（第一套）
    public Transform agvGroupRoot;          // 本单元 AGV 车辆所在根；为空=全局
    public Vector3 worldOffset;             // 本单元相对第一套的世界偏移（X/Z 用于环线、障碍、库位）
    public string conveyorName = "滚轮线";
    public string palletGroupName = "码垛";
    public string[] rackNames = new string[] { "码垛导轨_A1", "码垛导轨_A1 (1)" };
    public string[] spareRackNames = new string[0];   // 空料架原型名；为空则用 码垛 (6)/(7)

    [Header("AGV 搬运")]
    public bool enableAgv = true;
    public float agvSpeed = 1.10f;
    public float agvTurnSpeed = 120f;
    public Vector3 agvParkPos = new Vector3(-117.2f, 0f, -45.3f);
    [Header("AGV 绿色路线（地面直路中心线）")]
    public float laneEastX = -114.14f;    // 直路(1)：东侧南北车道
    public float laneWestX = -121.43f;    // 直路(4)：西侧南北车道
    public float laneTrunkZ = -44.08f;    // 直路(3)：南侧东西主干道
    public float laneJointX = -114.29f;   // 东侧路口（直角弯）
    public Vector3[] agvDropSlots = new Vector3[]
    {
        new Vector3(-114.55f, 0f, -45.76f),   // 对应场景 码垛 (38)
        new Vector3(-115.12f, 0f, -45.76f),   // 码垛 (39)
        new Vector3(-115.65f, 0f, -45.76f),   // 码垛 (73)
    };
    public string[] hideAtRuntime = new string[] { "码垛 (38)", "码垛 (39)", "码垛 (73)" };
    public float groundY = 93.19f;
    public float agvDriveHeight = 93.232f;   // AGV 行驶时车身原点高度（车底贴住绿色路面）

    [Header("速度")]
    public float jointSpeedDeg = 55f;      // 关节角速度（度/秒）
    public float slideSpeed = 0.55f;       // 滑轨线速度 m/s
    public float minBlendTime = 1.1f;
    public float maxBlendTime = 3.5f;

    [Header("动作")]
    public float approachHeight = 0.035f;   // 取/放前上方悬停高度
    public float liftHeight = 0.12f;       // 夹起后抬起高度
    public float grabHold = 0.25f;
    public float releaseHold = 0.2f;
    public float feedTime = 0.8f;          // 传送带前进一格时间
    public float endPause = 2.5f;          // 码满后停留
    public float stackOffsetX = 0.26f;    // 箱阵中心（肩部前伸距离）
    public float palletBaseOffsetX = 0.3227f; // 托盘中心（比箱阵再靠外，避开机器人导轨）     // 码垛工作面到肩部的水平距离（米）
    public bool logSolve = true;

    // ---------- 场景对象 ----------
    Transform robot, baseJoint, shoulder, elbow, wrist, gripper;
    Transform slideNode, conveyor, palletGroup, gripperBody, gripAnchor;
    Transform boomMesh;                    // 大臂网格（肘_2）
    float slideLimitMin = -1.5f, slideLimitMax = 1.5f;   // 底座滑轨允许的走位范围（世界 z 偏移）
    Transform rail;
    float slidePerUnit;                    // 滑轨每本地单位对应的世界距离
    float slideSignZ;                      // 本地 X 正向对应的世界 Z 符号
    float restSlideX;
    float laserMinZ, laserMaxZ;            // 世界滑轨行程

    // ---------- 标定结果 ----------
    Quaternion baseRest;
    Vector3 S0;                             // 立柱顶端（大臂轴心）
    float armLen;                           // 肩→腕长度
    float toolLen;                          // 腕→夹爪锚点长度
    float yawRest, pitchRest;
    float yawSignPerDeg, pitchSignPerDeg, wristSignPerDeg, inheritSignPerDeg;
    float jawYawSignPerDeg;                 // 腕部回转 1° 对应夹爪朝向变化
    Vector3 jawAxisLocal;                   // 夹板闭合方向（腕部局部坐标）
    float toolTiltRest;
    float boxHalfY = 0.02f;
    // 升降码垛台
    public float liftTopY = 93.7075f;      // 起始托盘顶面高度
    public float liftLayerStep = 0.0455f;  // 每层下降量
    int layerCount = 6, layerSize = 5;
    int boxCountPerRack = 30;
    Transform rackA, rackB;                // 码垛位上的导轨（直接在上面码垛）
    Transform spareA, spareB;              // 码满后补位的备用料架（码垛 (6)/(7)）
    Vector3 stationA, stationB;            // 两个码垛位（场景 码垛导轨_A1 的位置）
    float[] stationSurface = new float[2]; // 各工位槽位基准面（托盘顶面）
    float[] stationFoot = new float[2];    // 各工位参考料架的水平尺寸（备用料架按它适配）
    bool racksReady;
    Transform palletA, palletB;            // 料架上的托盘
    float liftTopStart;
    float gripperCentralBottom;             // 掌心最低点（世界 Y，初始姿态下）
    // 夹爪内部的两片夹板：抓取时向内闭合，贴合箱体侧面
    Transform clampA, clampB;
    Vector3 clampA0, clampB0;               // 初始局部位置
    Vector3 clampDirLocal;                  // A→B 的局部方向
    float clampTravelLocal;                 // 张开量（本地单位）
    float clampGripLocal;                   // 贴合位置（本地单位，正=两板外移）
    Vector3 clampDropLocal;                 // 夹取时夹板下移到箱子高度的位移（本地单位）
    float clampState, clampTarget;
    // 大臂/腕部相对“肘”节点的初始局部变换（用于手动合成绕立柱顶端的旋转）
    Vector3 boomLocal0Pos, wristLocal0Pos, pivotLocalInElbow;
    Quaternion boomLocal0Rot, wristLocal0Rot;
    Vector3 boomAxisLocal;

    // ---------- 箱子 ----------
    List<Transform> originals = new List<Transform>();
    List<Vector3> conveyorSlotLocal = new List<Vector3>();
    List<Quaternion> conveyorSlotRot = new List<Quaternion>();
    List<Transform> feed = new List<Transform>();
    Transform boxTemplate;
    bool feedBusy;

    struct Slot
    {
        public Vector3 localPos;
        public Quaternion localRot;
        public Vector3 worldPos;
        public Quaternion worldRot;
    }
    List<Slot> palletSlots = new List<Slot>();
    List<Transform> placed = new List<Transform>();

    Transform carried;
    Vector3 carriedOffset;

    // ---------- AGV ----------
    Transform[] agvPool;
    Vector3[] agvPark;
    float[] agvDeckTop;
    int agvCursor;
    bool agvBusy;
    float agvSpeedMul = 1f;   // 送料架时临时提速
    Transform authoredPalletA, authoredPalletB;
    float agvGroundY;

    // 固定角色：1=送空料架，2=运成品，3=备用（1/2 忙时顶上），4=待命
    Transform agvDeliver, agvHaul, agvBackup;
    bool[] agvCarBusy;

    // 两套单元共用同一条绿色环线：跨单元的车辆也要互相看得见、互相让，否则会穿模/叠在一起
    static readonly List<Transform> allAgvs = new List<Transform>();
    static readonly List<Transform> busyAgvs = new List<Transform>();
    // 车间范围（展示车间场景包围盒再向内收 0.5m）：AGV 任何情况下都不许开出车间
    const float hallMinX = -125.4f, hallMaxX = -111.3f, hallMinZ = -49.3f, hallMaxZ = -27.2f;

    // 循环演示：料架/托盘用模板不断克隆补充，库位循环复用
    Transform rackProto;
    Transform rackProtoParent;
    Vector3 rackProtoLocalPos, rackProtoLocalScale;
    Quaternion rackProtoLocalRot;
    int deliveriesInFlight;
    readonly List<List<Transform>> deliveredAt = new List<List<Transform>>();

    readonly List<Bounds> agvObstacles = new List<Bounds>();
    public Transform agvRouteRoot;   // 场景里的“AGV路径”，子物体按顺序作为主干道路径点
    readonly List<Vector3> agvRoutePoints = new List<Vector3>();
    int agvDropIndex;
    readonly List<Transform> boxesA = new List<Transform>();
    readonly List<Transform> boxesB = new List<Transform>();

    // ---------- 控制量姿态 ----------
    struct Pose
    {
        public float slideX;
        public float baseDeg;      // 底座回转
        public float boomDeg;      // 大臂俯仰
        public float wristDeg;     // 腕部俯仰（用于把夹爪找平）
        public float wristYawDeg;  // 腕部回转（夹爪绕竖直轴转向，箱子跟着转）
        public float leanDeg;      // 底座前倾（探身够远端槽位）
    }
    Pose restPose;
    Pose pickPose, pickAbovePose;
    Pose[] slotPoses, slotAbovePoses;
    Pose currentControl;                     // 当前实际施加的控制量

    bool blending;
    Pose blendFrom, blendTo;
    float blendT, blendDur;
    System.Action onBlendDone;

    // ---------- 状态机 ----------
    enum Phase { Idle, ToPickAbove, ToPick, Grab, Lift, ToSlotAbove, ToSlot, Release, Retract, EndPause }
    Phase phase = Phase.Idle;
    int slotIndex;
    float timer;
    Transform pickBox;
    bool ready;

    void Awake()
    {
        ready = Setup();
        if (!ready)
        {
            Debug.LogError("[RobotPalletizer] 初始化失败，请检查场景中的机器人层级。");
            enabled = false;
        }
    }

    void Start()
    {
        if (!ready) return;
        HideStaticStack();
        HideWarehouseStacks();
        BuildAgvObstacles();
        SpawnFeedInitial();
        ApplyPose(restPose);
        slotIndex = 0;
        timer = 0.6f;
        phase = Phase.Idle;
        // 空闲 AGV 沿绿色通道巡游（被任务占用时自动停，任务结束自动恢复）
        // 两套单元共用同一条环线：按场景里全部 AGV 的统一编号均匀分布，
        // 两套各自 Start 时算出来的分配一致，不会把车叠在同一个点上
        if (enableAgv && agvPool != null && agvPool.Length > 0)
        {
            var all = new List<Transform>();
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t != null && t.gameObject.scene.IsValid() && t.gameObject.activeInHierarchy && t.name.StartsWith("AGV小车"))
                    all.Add(t);
            all.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
            int total = Mathf.Max(1, all.Count);
            for (int i = 0; i < agvPool.Length; i++)
            {
                int gi = Mathf.Max(0, all.IndexOf(agvPool[i]));
                int wp0 = (gi * CruiseLoop.Length / total) % CruiseLoop.Length;
                Vector3 p0 = LoopPoint(wp0);
                Vector3 nxt = LoopPoint((wp0 + 1) % CruiseLoop.Length);
                Vector3 dir = new Vector3(nxt.x - p0.x, 0f, nxt.z - p0.z);
                if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
                agvPool[i].position = p0;
                agvPool[i].rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                StartCoroutine(CruiseCar(agvPool[i]));
            }
        }
    }

    // =========================================================
    // 初始化
    // =========================================================
    bool Setup()
    {
        Transform robotT = cellRoot != null ? FindDeep(cellRoot, robotRootName) : null;
        if (robotT == null)
        {
            var rootGO = GameObject.Find(robotRootName);
            robotT = rootGO != null ? rootGO.transform : null;
        }
        if (robotT == null) { Debug.LogError("[RobotPalletizer] 找不到 " + robotRootName); return false; }
        robot = robotT;

        baseJoint = FindDeep(robot, "底座");
        shoulder = FindDeep(robot, "肩");
        elbow = FindDeep(robot, "肘");
        wrist = FindDeep(robot, "腕");
        gripper = FindDeep(robot, "夹爪");
        // 走位作用在整块“底座滑轨”上：底座台面 + 机械臂一起沿场景里的“滑轨”移动，
        // 不能只动滑轨内部的那个点，否则底座台面留在原地、机械臂自己滑走。
        slideNode = FindDeep(robot, "底座滑轨");
        gripperBody = FindDeep(robot, "3d66_Point_31959162_016");
        rail = FindDeep(robot, "滑轨");
        if (gripperBody == null) gripperBody = gripper;

        conveyor = FindInCell(conveyorName);
        palletGroup = FindInCell(palletGroupName);
        if (conveyor == null || palletGroup == null) { Debug.LogError("[RobotPalletizer] 找不到 " + conveyorName + " 或 " + palletGroupName); return false; }
        if (baseJoint == null || shoulder == null || wrist == null || slideNode == null) { Debug.LogError("[RobotPalletizer] 找不到关节节点"); return false; }

        // FBX 里“肩”的轴心在立柱顶端，大臂网格却挂在它下面：直接转肩会让整根立柱倾倒、离开底座。
        // Unity 不允许重挂预制体子物体，所以改为运行时手动合成：
        // 把大臂网格和腕部绕“立柱顶端”的轴心旋转，立柱与底座完全不动。
        boomMesh = FindDeep(elbow, "肘_2");
        if (boomMesh == null) { Debug.LogError("[RobotPalletizer] 找不到大臂网格 肘_2"); return false; }

        // 夹爪抓取锚点：先放爪盘中心，等箱子尺寸确定后再下移到“掌心下沿 + 半个箱高”
        var rs = gripperBody.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Debug.LogError("[RobotPalletizer] 夹爪没有 Renderer"); return false; }
        Bounds gb = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) gb.Encapsulate(rs[i].bounds);
        Vector3 anchorWorld = gb.center + Vector3.down * 0.005f;
        var anchorGO = new GameObject("GripAnchor");
        anchorGO.transform.SetParent(gripperBody, true);
        anchorGO.transform.position = anchorWorld;
        anchorGO.transform.rotation = gripperBody.rotation;
        gripAnchor = anchorGO.transform;

        // 掌心（中央 footprint）最低点：箱子顶面贴着它，箱子就挂在指爪之间、不会穿进爪盘
        float centralBottom = gb.min.y;
        bool foundCentral = false;
        foreach (var r in rs)
        {
            var b = r.bounds;
            if (Mathf.Abs(b.center.x - gb.center.x) < 0.06f && Mathf.Abs(b.center.z - gb.center.z) < 0.06f)
            {
                if (!foundCentral || b.min.y < centralBottom) { centralBottom = b.min.y; foundCentral = true; }
            }
        }
        gripperCentralBottom = centralBottom;

        // 滑轨换算
        Vector3 p0 = slideNode.TransformPoint(slideNode.localPosition);
        Vector3 p1 = slideNode.TransformPoint(slideNode.localPosition + Vector3.right);
        Vector3 axis = p1 - p0;
        slidePerUnit = axis.magnitude;
        slideSignZ = Mathf.Sign(Vector3.Dot(axis.normalized, Vector3.forward));
        restSlideX = slideNode.localPosition.x;

        if (rail != null)
        {
            var rr = rail.GetComponentsInChildren<Renderer>();
            if (rr.Length > 0)
            {
                Bounds rb = rr[0].bounds;
                for (int i = 1; i < rr.Length; i++) rb.Encapsulate(rr[i].bounds);
                laserMinZ = rb.min.z + 0.12f;
                laserMaxZ = rb.max.z - 0.12f;

                // 走位限位：整块“底座滑轨”（含台面）不能走出轨道，按台面实际尺寸算
                var armPoint = FindDeep(robot, "3d66_Point_31959162_003");
                Bounds cb = new Bounds(slideNode.position, Vector3.zero);
                bool cbInit = false;
                foreach (Transform c in slideNode)
                {
                    if (c == armPoint) continue;
                    foreach (var r in c.GetComponentsInChildren<Renderer>())
                    {
                        if (!cbInit) { cb = r.bounds; cbInit = true; }
                        else cb.Encapsulate(r.bounds);
                    }
                }
                if (cbInit)
                {
                    slideLimitMin = rb.min.z + 0.005f - cb.min.z;
                    slideLimitMax = rb.max.z - 0.005f - cb.max.z;
                }
            }
        }

        CollectConveyorSlots();
        CollectPalletSlots();
        if (conveyorSlotLocal.Count == 0) { Debug.LogError("[RobotPalletizer] 滚轮线上没有箱子"); return false; }
        if (palletSlots.Count == 0) { Debug.LogError("[RobotPalletizer] 码垛上没有槽位"); return false; }

        // 锚点：水平对齐到腕部竖直轴（= 两片夹板正中心），高度在“掌心下沿 - 17mm - 半个箱高”
        // 放在腕轴上，腕部回转时锚点不会偏摆，夹爪和箱子始终对中
        Vector3 ap = wrist.position;
        ap.y = gripperCentralBottom + 0.024f - boxHalfY;
        gripAnchor.position = ap;

        // 夹爪内部两片夹板：记录初始位置与闭合行程（抓取时向内贴住箱体）
        clampA = FindDeep(gripperBody, "3d66_PolyMeshObject_31959162_087");
        clampB = FindDeep(gripperBody, "3d66_PolyMeshObject_31959162_144");
        if (clampA != null && clampB != null)
        {
            clampA0 = clampA.localPosition;
            clampB0 = clampB.localPosition;
            clampDirLocal = (clampB0 - clampA0).normalized;
            float bodyScale = Mathf.Max(1e-4f, gripperBody.lossyScale.x);
            float sepWorld = (clampB0 - clampA0).magnitude * bodyScale;
            Vector3 axisW = (clampB.position - clampA.position).normalized;
            Vector3 absAxis = new Vector3(Mathf.Abs(axisW.x), Mathf.Abs(axisW.y), Mathf.Abs(axisW.z));
            float extA = Vector3.Dot(clampA.GetComponent<Renderer>().bounds.size, absAxis);
            float extB = Vector3.Dot(clampB.GetComponent<Renderer>().bounds.size, absAxis);
            float innerRest = Mathf.Max(0.02f, sepWorld - (extA + extB) * 0.5f);
            float boxAlong = 0.171f;
            var mf = boxTemplate != null ? boxTemplate.GetComponent<MeshFilter>() : null;
            if (mf != null && mf.sharedMesh != null)
            {
                Vector3 ms = mf.sharedMesh.bounds.size * boxTemplate.lossyScale.x;
                boxAlong = Mathf.Max(ms.x, ms.y);   // 夹板现在夹长边
            }
            // 贴合位置：两片夹板内表面正好贴住箱子长边；外加 6mm 张开量
            clampGripLocal = ((boxAlong - innerRest) * 0.5f) / bodyScale;
            clampTravelLocal = 0.006f / bodyScale;
            clampDropLocal = Vector3.zero;   // 这组夹板已经覆盖箱子高度，不需要下移
            float dropWorld = 0f;
            if (logSolve)
                Debug.Log("[RobotPalletizer] 夹板：内距 " + innerRest.ToString("F3") + "m，箱长边 " + boxAlong.ToString("F3") +
                          "m，贴合外移 " + (clampGripLocal * bodyScale * 1000f).ToString("F1") + "mm，下移 " + (dropWorld * 1000f).ToString("F1") + "mm");
        }

        Calibrate();
        InitAgv();
        if (laserMaxZ <= laserMinZ)
        {
            laserMinZ = S0.z - 1.1f;
            laserMaxZ = S0.z + 1.1f;
        }
        PrecomputePoses();

        Debug.Log("[RobotPalletizer] 初始化完成：传送带槽位 " + conveyorSlotLocal.Count +
                  "，托盘槽位 " + palletSlots.Count + "，臂长 " + armLen.ToString("F3") +
                  "m，工具长 " + toolLen.ToString("F3") + "m，滑轨 Z " + laserMinZ.ToString("F2") + "~" + laserMaxZ.ToString("F2"));
        return true;
    }

    static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform c in root)
        {
            var r = FindDeep(c, name);
            if (r != null) return r;
        }
        return null;
    }

    /// <summary>优先在本单元机器人/单元根下按名字查找，找不到再退回全局（第一套兼容）。</summary>
    Transform FindInCell(string n)
    {
        if (robot != null) { var t = FindDeep(robot, n); if (t != null) return t; }
        if (cellRoot != null) { var t = FindDeep(cellRoot, n); if (t != null) return t; }
        var g = GameObject.Find(n);
        return g != null ? g.transform : null;
    }

    static bool IsRealBox(Transform t)
    {
        if (!t.name.StartsWith("Box_")) return false;
        var mf = t.GetComponent<MeshFilter>();
        return mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 100;
    }

    void CollectConveyorSlots()
    {
        var list = new List<Transform>();
        foreach (Transform c in conveyor) if (IsRealBox(c)) list.Add(c);
        list.Sort((a, b) => a.localPosition.x.CompareTo(b.localPosition.x));   // 前端 = 本地 x 最小
        foreach (var b in list)
        {
            originals.Add(b);
            conveyorSlotLocal.Add(b.localPosition);
            conveyorSlotRot.Add(b.localRotation);
        }
        if (originals.Count > 0) boxTemplate = originals[0];
    }

    // 托盘/层参数缓存（供自动调整码垛面时重新生成槽位）
    List<Bounds> slotPalletBounds = new List<Bounds>();
    Quaternion slotWorldRot, slotLocalRot;
    float slotSy, slotZStep, slotYStep;
    int slotPerLayer = 3, slotLayers = 5;

    void CollectPalletSlots()
    {
        // 排列方式照抄 机器人 1 / 码垛 这一组（Box_08 … Box_37 共 30 箱），
        // 原样铺到两个码垛位（码垛导轨_A1）上：6 层 × 5 箱。
        var spots = new List<Transform>();
        var rackSet = new HashSet<string>(rackNames ?? new string[0]);
        if (cellRoot != null)
        {
            foreach (var t in cellRoot.GetComponentsInChildren<Transform>(true))
                if (rackSet.Contains(t.name)) spots.Add(t);
        }
        else
        {
            foreach (var g in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (!g.scene.IsValid()) continue;
                if (rackSet.Contains(g.name)) spots.Add(g.transform);
            }
        }
        spots.Sort((a, b) => a.position.z.CompareTo(b.position.z));
        if (spots.Count < 1) { Debug.LogError("[RobotPalletizer] 找不到码垛导轨"); return; }
        rackA = spots[0];
        rackB = spots.Count > 1 ? spots[1] : null;
        stationA = rackA.position;
        stationB = rackB != null ? rackB.position : rackA.position;
        if (spareRackNames != null && spareRackNames.Length >= 2)
        {
            spareA = FindSceneObject(spareRackNames[0], "码垛 (53)");
            spareB = FindSceneObject(spareRackNames[1], "码垛 (53)");
        }
        else
        {
            spareA = FindSceneObject("码垛 (6)", "码垛 (53)");
            spareB = FindSceneObject("码垛 (7)", "码垛 (53)");
        }
        // 循环演示用的模板：备用料架（含导轨+托盘）留一套在库区当原型
        rackProto = spareA != null ? spareA : spareB;
        if (rackProto != null)
        {
            rackProtoParent = rackProto.parent;
            rackProtoLocalPos = rackProto.localPosition;
            rackProtoLocalRot = rackProto.localRotation;
            rackProtoLocalScale = rackProto.localScale;
        }

        Transform pal = null;
        foreach (Transform c in palletGroup) { if (c.name == "托盘") { pal = c; break; } }
        authoredPalletA = pal;

        var pattern = new List<Transform>();
        foreach (Transform c in palletGroup)
        {
            if (!IsRealBox(c)) continue;
            if (c.localPosition.x > 0.5f || c.localPosition.y > 0.7f) continue;   // 只要第一块托盘上的 30 箱
            pattern.Add(c);
        }
        if (pattern.Count < 10) { Debug.LogError("[RobotPalletizer] 机器人1/码垛 里箱子不足"); return; }
        boxHalfY = BoundsOf(pattern[0].gameObject).size.y * 0.5f;
        // 用 30 个箱子的实际中心作基准（托盘中心是偏的，直接用它会让整垛挂边）
        Vector3 pcSum = Vector3.zero;
        foreach (var b in pattern) pcSum += b.position;
        Vector3 pc = pcSum / Mathf.Max(1, pattern.Count);

        // 原模型整垛所坐的基准面（托盘顶面）。箱子轴心在顶面、不在几何中心，
        // 按“原箱轴心 − 基准面”的相对高度铺，箱底才正好落在托盘上。
        float authoredSurface = float.MaxValue;
        foreach (Transform c in palletGroup)
        {
            if (c == null || !c.name.StartsWith("托盘")) continue;
            Bounds pb = BoundsOf(c.gameObject);
            if (Mathf.Abs(pb.center.x - pc.x) > 0.18f) continue;
            if (Mathf.Abs(pb.center.z - pc.z) > 0.30f) continue;
            if (pb.size.y > 0.15f) continue;
            authoredSurface = Mathf.Min(authoredSurface, pb.max.y);
        }
        if (authoredSurface > 1e8f)
        {
            authoredSurface = float.MaxValue;
            foreach (var b in pattern) authoredSurface = Mathf.Min(authoredSurface, BoundsOf(b.gameObject).min.y);
        }

        pattern.Sort((a, b) => a.position.y.CompareTo(b.position.y));   // 从下层往上码
        var layers = new List<List<Transform>>();
        foreach (var b in pattern)
        {
            if (layers.Count == 0 || Mathf.Abs(layers[layers.Count - 1][0].position.y - b.position.y) > 0.006f)
                layers.Add(new List<Transform>());
            layers[layers.Count - 1].Add(b);
        }
        layerCount = layers.Count;
        layerSize = Mathf.Max(1, pattern.Count / Mathf.Max(1, layers.Count));
        boxCountPerRack = pattern.Count;

        foreach (var rack in new Transform[] { rackA, rackB })
        {
            if (rack == null) continue;
            Bounds rb = BoundsOf(rack.gameObject);
            Vector3 spot = rack == rackA ? stationA : stationB;
            int wi = rack == rackA ? 0 : 1;
            float surfaceY = rb.max.y;
            Transform stationPallet = null;
            // 工位上放了托盘就码在托盘顶面（托盘是 机器人1/码垛 下的独立物体，
            // 不在导轨的 bounds 里，按导轨顶面算会让第一层沉进托盘）。
            foreach (Transform c in palletGroup)
            {
                if (c == null || !c.name.StartsWith("托盘")) continue;
                Bounds pb = BoundsOf(c.gameObject);
                if (Mathf.Abs(pb.center.x - spot.x) > 0.18f) continue;
                if (Mathf.Abs(pb.center.z - spot.z) > 0.30f) continue;
                if (pb.size.y > 0.15f) continue;
                surfaceY = Mathf.Max(surfaceY, pb.max.y);
                if (stationPallet == null) stationPallet = c;
            }
            if (rack == rackA) palletA = stationPallet; else palletB = stationPallet;   // 托盘随整垛被 AGV 顶走
            stationSurface[wi] = surfaceY;                 // 该工位码垛槽位的基准高度
            stationFoot[wi] = Mathf.Max(rb.size.x, rb.size.z);   // 该工位料架的参考水平尺寸
            int L = 0;
            foreach (var layer in layers)
            {
                var layerSlots = new List<Slot>();
                foreach (var b in layer)
                {
                    float ox = b.position.x - pc.x, oz = b.position.z - pc.z;
                    Vector3 target = new Vector3(
                        spot.x + oz,                     // 阵型转 90°：与机器人1/码垛 一致的方向
                        b.position.y + (surfaceY - authoredSurface),   // 按原模型相对基准面（托盘顶）的高度铺
                        spot.z - ox);
                    Quaternion rot = Quaternion.Euler(0f, 90f, 0f) * b.rotation;
                    Vector3 lp = palletGroup.InverseTransformPoint(target);
                    Quaternion lr = Quaternion.Inverse(palletGroup.rotation) * rot;
                    layerSlots.Add(new Slot { localPos = lp, localRot = lr, worldPos = target, worldRot = rot });
                }
                // 按列分组：同一列（同 x）的箱子连续放，底座在一列内保持不动；
                // 列内按 z 蛇形走位，换列时才转一次底座。
                var byCol = new List<List<Slot>>();
                foreach (var s in layerSlots)
                {
                    int col = Mathf.RoundToInt(s.worldPos.x * 100f);
                    List<Slot> g = null;
                    for (int gi = 0; gi < byCol.Count; gi++)
                        if (Mathf.RoundToInt(byCol[gi][0].worldPos.x * 100f) == col) { g = byCol[gi]; break; }
                    if (g == null) { g = new List<Slot>(); byCol.Add(g); }
                    g.Add(s);
                }
                byCol.Sort((a, b) => a[0].worldPos.x.CompareTo(b[0].worldPos.x));   // 先近后远
                for (int gi = 0; gi < byCol.Count; gi++)
                {
                    var g = byCol[gi];
                    g.Sort((a, b) => a.worldPos.z.CompareTo(b.worldPos.z));
                    if ((L + gi) % 2 == 1) g.Reverse();
                    palletSlots.AddRange(g);
                }
                L++;
            }
        }
        if (logSolve)
            Debug.Log("[RobotPalletizer] 照 机器人1/码垛 排列：" + layers.Count + " 层 × " + layerSize + " 箱 × 2 盘 = " + palletSlots.Count + " 槽");
    }

    // =========================================================
    // AGV 搬运：料架由 AGV 顶起、送到成品库、空架送回
    // =========================================================
    void InitAgv()
    {
        if (!enableAgv) return;
        var list = new List<Transform>();
        var parks = new List<Vector3>();
        foreach (var g in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (!g.scene.IsValid() || !g.activeInHierarchy) continue;
            if (!g.name.StartsWith("AGV小车")) continue;
            if (agvGroupRoot != null && !g.transform.IsChildOf(agvGroupRoot)) continue;
            var rs = g.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) continue;
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            if (b.size.y > 0.14f) continue;          // 太高的 AGV 钻不进料架
            list.Add(g.transform);
            parks.Add(g.transform.position);
        }
        agvGroundY = agvDriveHeight;
        agvPool = list.ToArray();
        agvPark = parks.ToArray();
        // 登记到全局车辆表：另一套单元的车辆也能被看见（共用绿道）
        for (int i = 0; i < agvPool.Length; i++)
            if (agvPool[i] != null && !allAgvs.Contains(agvPool[i])) allAgvs.Add(agvPool[i]);
        agvDeckTop = new float[agvPool.Length];
        for (int i = 0; i < agvPool.Length; i++)
        {
            var rs = agvPool[i].GetComponentsInChildren<Renderer>(true);
            var b = rs[0].bounds;
            for (int k = 1; k < rs.Length; k++) b.Encapsulate(rs[k].bounds);
            // 存“车顶相对车身原点”的高度，不能存绝对高度：
            // AGV 停在不同高度的位置，开出去后统一在 groundY 行驶，用绝对高度会把料架抬飞
            agvDeckTop[i] = b.max.y - agvPool[i].position.y;
        }
        if (agvPool.Length == 0) { Debug.LogWarning("[RobotPalletizer] 没有可用的 AGV，AGV 阶段禁用"); enableAgv = false; return; }

        racksReady = true;
        while (deliveredAt.Count < agvDropSlots.Length) deliveredAt.Add(new List<Transform>());
        agvCarBusy = new bool[agvPool.Length];
        agvDeliver = FindAgvByName("AGV小车 (1)");
        agvHaul = FindAgvByName("AGV小车 (2)");
        agvBackup = FindAgvByName("AGV小车 (3)");
        if (agvDeliver == null) agvDeliver = agvPool[0];
        if (agvHaul == null && agvPool.Length > 1) agvHaul = agvPool[1];
        if (agvBackup == null && agvPool.Length > 2) agvBackup = agvPool[2];
        Debug.Log("[RobotPalletizer] AGV 角色：送料=" + agvDeliver.name +
                  "，运成品=" + agvHaul.name +
                  "，备用=" + (agvBackup == null ? "-" : agvBackup.name) +
                  "，其余待命；车顶 " + (agvPool[0].position.y + agvDeckTop[0]).ToString("F3"));
    }

    Transform FindAgvByName(string n)
    {
        for (int i = 0; i < agvPool.Length; i++) if (agvPool[i].name == n) return agvPool[i];
        return null;
    }

    int AgvIndexOf(Transform t)
    {
        for (int i = 0; i < agvPool.Length; i++) if (agvPool[i] == t) return i;
        return 0;
    }

    bool IsCarBusy(Transform t)
    {
        if (t == null) return false;
        busyAgvs.RemoveAll(x => x == null);
        return busyAgvs.Contains(t);
    }

    void SetCarBusy(Transform t, bool b)
    {
        if (t == null) return;
        if (b) { if (!busyAgvs.Contains(t)) busyAgvs.Add(t); }
        else busyAgvs.Remove(t);
    }

    /// <summary>优先用主机，主机忙则用备用；都忙返回 null（调用方等待）。</summary>
    Transform TryPickCar(Transform primary, Transform backup)
    {
        if (primary != null && !IsCarBusy(primary)) { SetCarBusy(primary, true); return primary; }
        if (backup != null && backup != primary && !IsCarBusy(backup)) { SetCarBusy(backup, true); return backup; }
        return null;
    }

    static Bounds BoundsOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static Transform FindSceneObject(string name, string parentName)
    {
        foreach (var g in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (!g.scene.IsValid()) continue;
            if (g.name != name) continue;
            if (g.transform.parent != null && g.transform.parent.name == parentName) return g.transform;
        }
        return null;
    }

    /// <summary>开局：两台 AGV 把备用料架（码垛 (6)/(7)）从库区送到两个码垛位。</summary>
    IEnumerator DeliverRacks()
    {
        yield return DeliverOne(rackA, stationA, 0);
        racksReady = true;               // 第一盘到位就开码，第二盘在后台继续送
        yield return DeliverOne(rackB, stationB, 1);
        Debug.Log("[RobotPalletizer] 备用料架已就位");
    }

    IEnumerator DeliverOne(Transform rack, Vector3 station, int which)
    {
        if (rack == null || agvPool == null || agvPool.Length == 0) yield break;
        Quaternion rackRot0 = rack.rotation;   // 送到的料架也要摆正
        Transform agvT = null;
        while (agvT == null)
        {
            agvT = TryPickCar(agvDeliver, agvBackup);   // 1 号送空料架，3 号备用
            if (agvT == null) yield return null;
        }
        int ai = AgvIndexOf(agvT);
        // 所有 AGV 统一速度，不再加速
        Vector3 spot = rack.position;
        float bot = BoundsOf(rack.gameObject).min.y;
        // 沿绿道环线同向走到料架附近，再短距离进位
        yield return DriveViaRoute(agvT, new Vector3(spot.x, agvGroundY, spot.z), 60f);
        float deck = agvT.position.y + agvDeckTop[ai];   // 到位后的车顶高度
        float gap = deck - bot;
        rack.SetParent(agvT, true);
        Vector3 p0 = rack.position;
        yield return MoveWorld(new List<Transform> { rack }, new Vector3[] { p0 }, Vector3.up * gap, 0.45f);

        // 沿绿道环线同向走到工位附近，再短距离进位
        yield return DriveViaRoute(agvT, new Vector3(station.x, agvGroundY, station.z), 60f);
        Vector3 p1 = rack.position;
        yield return MoveWorld(new List<Transform> { rack }, new Vector3[] { p1 }, Vector3.down * gap, 0.45f);
        rack.SetParent(palletGroup, true);
        rack.position = new Vector3(station.x, rack.position.y, station.z);
        rack.rotation = rackRot0;   // 摆正
        // 备用料架是全局库存，尺寸/高度可能和本工位不一致（第二套整体放大 1.15 倍），
        // 先按本工位参考导轨适配，再对齐导轨位置
        FitRackToStation(rack, which);
        // 让送来的导轨正好落在原工位导轨的位置（料架组里的导轨子物体有偏移）
        Transform railChild = null;
        foreach (Transform c in rack) if (c.name.StartsWith("码垛导轨")) { railChild = c; break; }
        if (railChild != null)
        {
            Vector3 d = new Vector3(station.x, 0f, station.z) - new Vector3(railChild.position.x, 0f, railChild.position.z);
            rack.position += d;
        }
        // 料架放下后从货架下方水平直线退出：不升降、不转向，避免把刚放下的料架带歪
        yield return ExitStraight(agvT, 0.75f, 1.5f);
        // 退完不要停在工位口，顺势开回环线
        yield return DriveTo(agvT, LoopPoint((NearestLoopIndex(agvT.position) + 1) % CruiseLoop.Length), 20f);
        // 任务结束就交回巡游，继续走绿道
        SetCarBusy(agvT, false);
    }

    /// <summary>
    /// 把 AGV 送来的备用料架适配到工位。备用料架是全局库存，可能和本工位不是同一尺寸
    /// （第二套单元整体放大 1.15 倍，送来的料架却还是第一套尺寸），直接放上工位会矮一截，
    /// 机器人按槽位放的箱子就整垛悬空。这里按工位参考导轨的水平尺寸缩放，并把托盘顶面
    /// 抬到该工位的槽位基准面，保证箱子落上去正好坐在托盘上。
    /// </summary>
    void FitRackToStation(Transform rack, int which)
    {
        if (rack == null || which < 0 || which > 1) return;
        Transform pal = null;
        foreach (Transform c in rack) if (c.name.StartsWith("托盘")) { pal = c; break; }
        // 工位自带的导轨没有内嵌托盘（托盘单独摆在 palletGroup 里），本来就对，不用适配
        if (pal == null) return;
        if (stationFoot[which] > 0.01f)
        {
            Bounds rb = BoundsOf(rack.gameObject);
            float foot = Mathf.Max(rb.size.x, rb.size.z);
            float k = foot > 0.01f ? stationFoot[which] / foot : 1f;
            k = Mathf.Clamp(k, 0.85f, 1.25f);
            if (Mathf.Abs(k - 1f) > 0.005f) rack.localScale = rack.localScale * k;
        }
        Bounds pb = BoundsOf(pal.gameObject);
        float dy = stationSurface[which] - pb.max.y;
        if (Mathf.Abs(dy) > 1e-4f) rack.position += Vector3.up * dy;
        if (logSolve)
            Debug.Log("[RobotPalletizer] 料架适配工位" + (which == 0 ? "A" : "B") +
                      "：托盘顶 " + pb.max.y.ToString("F3") + " -> " + stationSurface[which].ToString("F3") +
                      "（抬降 " + (dy * 1000f).ToString("F1") + "mm）");
    }

    /// <summary>送新料架到工位，送到后把它设为下一轮的工作料架。</summary>
    IEnumerator DeliverAndArm(Transform rack, Vector3 station, int which)
    {
        string side = which == 0 ? "A" : "B";
        bool occupied = RackAtStation(station);
        if (occupied) Debug.LogWarning("[RobotPalletizer] 送料警告：工位" + side + " 上还有料架，却又送来一套");
        Debug.Log("[RobotPalletizer] 送空料架开始 -> 工位" + side + "（原工位有料架=" + occupied + "）");
        yield return DeliverOne(rack, station, which);
        Transform pal = null;
        foreach (Transform c in rack) if (c.name.StartsWith("托盘")) { pal = c; break; }
        if (which == 0) { rackA = rack; palletA = pal; }
        else { rackB = rack; palletB = pal; }
        deliveriesInFlight--;
        Debug.Log("[RobotPalletizer] 送空料架完成 -> 工位" + side);
    }

    bool RackAtStation(Vector3 station)
    {
        if (palletGroup == null) return false;
        foreach (Transform c in palletGroup)
        {
            if (c == null || !c.name.StartsWith("码垛导轨")) continue;
            Vector3 d = c.position - new Vector3(station.x, c.position.y, station.z);
            d.y = 0f;
            if (d.magnitude < 0.45f) return true;
        }
        return false;
    }

    Transform MakePallet(Transform rack)
    {
        if (authoredPalletA == null || rack == null) return null;
        var p = Instantiate(authoredPalletA.gameObject, palletGroup).transform;
        p.name = "PalletOnRack";
        p.gameObject.SetActive(true);
        Bounds rb = BoundsOf(rack.gameObject);
        Bounds pb = p.GetComponent<Renderer>().bounds;
        p.position = new Vector3(rack.position.x, rb.max.y + (p.position.y - pb.min.y), rack.position.z);
        return p;
    }

    void RespawnPallets()
    {
        // 料架自带台面，箱子直接码在台面上，不再额外生成托盘
        palletA = null;
        palletB = null;
        if (rackA != null) rackA.gameObject.SetActive(true);
        if (rackB != null) rackB.gameObject.SetActive(true);
    }

    /// <summary>AGV 把料架（含托盘、箱子）顶起来送到成品库，留下箱子、把空架送回原位。</summary>
    IEnumerator AgvTrip(int which)
    {
        if (!enableAgv || agvPool == null || agvPool.Length == 0) yield break;
        Transform rack = which == 0 ? rackA : rackB;
        Transform pallet = which == 0 ? palletA : palletB;
        var boxes = which == 0 ? boxesA : boxesB;
        if (rack == null) yield break;

        agvBusy = true;
        Debug.Log("[RobotPalletizer] 运成品开始：工位" + (which == 0 ? "A" : "B") + "，料架 " + rack.name);
        Transform agvT = null;
        while (agvT == null)
        {
            agvT = TryPickCar(agvHaul, agvBackup);   // 2 号运成品，3 号备用
            if (agvT == null) yield return null;
        }
        int ai = AgvIndexOf(agvT);
        Quaternion rackRot0 = rack.rotation;   // 料架原来的朝向（放下时要摆正）

        var movers = new List<Transform> { rack };
        if (pallet != null) movers.Add(pallet);
        for (int i = 0; i < boxes.Count; i++) if (boxes[i] != null) movers.Add(boxes[i]);
        for (int i = 0; i < boxes.Count; i++) if (boxes[i] != null) placed.Remove(boxes[i]);

        Vector3 rackSpot = rack.position;
        float rackBottom = BoundsOf(rack.gameObject).min.y;

        // 沿绿道环线同向走到料架附近，再短距离进位
        yield return DriveViaRoute(agvT, new Vector3(rackSpot.x, agvGroundY, rackSpot.z), 60f);
        yield return new WaitForSeconds(0.15f);
        float deck = agvT.position.y + agvDeckTop[ai];      // 到位后的车顶高度（车在不同停车位高度不同）
        float liftGap = deck - rackBottom;                  // 车顶正好顶住料架，不留空隙

        for (int i = 0; i < movers.Count; i++) if (movers[i] != null) movers[i].SetParent(agvT, true);
        var from = new Vector3[movers.Count];
        for (int i = 0; i < movers.Count; i++) from[i] = movers[i].position;
        yield return MoveWorld(movers, from, Vector3.up * liftGap, 0.5f);

        int slotIdx = agvDropIndex % agvDropSlots.Length;
        Vector3 slot = agvDropSlots[slotIdx];
        agvDropIndex++;
        // 循环演示：库位复用，先把上一轮的成品清掉
        if (slotIdx < deliveredAt.Count)
        {
            foreach (var old in deliveredAt[slotIdx]) if (old != null) Destroy(old.gameObject);
            deliveredAt[slotIdx].Clear();
        }
        // 先开到库位正北侧的空地，在那里转身。
        // 不能贴着库位原地转：库位间距只有 0.57m、料架宽 0.41m，
        // 转身时料架的角会扫到旁边已经放好的成品垛，看起来像直接穿过去。
        Vector3 stage = new Vector3(slot.x, agvGroundY, slot.z + 0.9f);
        yield return DriveViaRoute(agvT, stage, 60f);
        // 车头朝南正对库位；转完身再直线进位，接近库位时不再旋转
        Quaternion slotRot = Quaternion.Euler(0f, 180f, 0f);
        float rt = 3f;
        while (rt > 0f && Quaternion.Angle(agvT.rotation, slotRot) > 0.8f)
        {
            agvT.rotation = Quaternion.RotateTowards(agvT.rotation, slotRot, agvTurnSpeed * Time.deltaTime);
            rt -= Time.deltaTime;
            yield return null;
        }
        agvT.rotation = slotRot;
        yield return new WaitForSeconds(0.2f);

        // AGV 原地转向时料架/托盘/整垛会跟着转；放下前把整组转回原来的朝向（放正）
        float yawFix = Mathf.DeltaAngle(rack.rotation.eulerAngles.y, rackRot0.eulerAngles.y);
        if (Mathf.Abs(yawFix) > 0.05f)
            for (int i = 0; i < movers.Count; i++)
                if (movers[i] != null) movers[i].RotateAround(agvT.position, Vector3.up, yawFix);
        yield return new WaitForSeconds(0.1f);

        // 直线开进库位
        yield return DriveTo(agvT, new Vector3(slot.x, agvGroundY, slot.z), 30f);
        yield return new WaitForSeconds(0.1f);

        float dropGap = Mathf.Max(0f, BoundsOf(rack.gameObject).min.y - groundY);
        yield return MoveWorld(movers, null, Vector3.down * dropGap, 0.45f);
        // 托盘跟着整垛一起走就不用再垫高；没有托盘时才让整垛直接落到料架上
        if (boxes.Count > 0 && pallet == null)
        {
            float rackTop = BoundsOf(rack.gameObject).max.y;
            float stackBottom = float.MaxValue;
            for (int i = 0; i < boxes.Count; i++)
                if (boxes[i] != null) stackBottom = Mathf.Min(stackBottom, BoundsOf(boxes[i].gameObject).min.y);
            if (stackBottom - rackTop > 0.004f)
                yield return MoveWorld(boxes, null, Vector3.down * (stackBottom - rackTop), 0.25f);
        }
        for (int i = 0; i < boxes.Count; i++)
            if (boxes[i] != null) boxes[i].SetParent(palletGroup, true);
        // 导轨、托盘、整垛都留在库区，空车返回（不能挂在车上带走）
        if (pallet != null) pallet.SetParent(palletGroup, true);
        if (rack != null) rack.SetParent(palletGroup, true);
        if (slotIdx < deliveredAt.Count && rack != null)
        {
            deliveredAt[slotIdx].Add(rack);
            if (pallet != null) deliveredAt[slotIdx].Add(pallet);
            for (int i = 0; i < boxes.Count; i++) if (boxes[i] != null) deliveredAt[slotIdx].Add(boxes[i]);
        }
        boxes.Clear();
        if (rackA == rack) { palletA = pallet; } else { palletB = pallet; }   // 托盘本就不存在，保持为空

        // 成品放下后从货架下方水平直线退出：不升降、不转向，避免把刚放下的整垛带歪
        yield return ExitStraight(agvT, 0.75f, 1.5f);
        // 退完不要停在货架口，顺势开回环线
        yield return DriveTo(agvT, LoopPoint((NearestLoopIndex(agvT.position) + 1) % CruiseLoop.Length), 20f);

        // 任务结束就交回巡游，继续走绿道（不再开去停车位）
        SetCarBusy(agvT, false);
        agvBusy = false;
        if (which == 0) { rackA = null; palletA = null; } else { rackB = null; palletB = null; }
        Debug.Log("[RobotPalletizer] AGV 完成一趟：整架已卸在库位");
        // 循环演示：用模板克隆一套新料架+托盘送到空出来的码垛位，备用料架用完也不用停
        Vector3 spot = which == 0 ? stationA : stationB;
        if (rackProto != null)
        {
            // 在原型相同的父节点下克隆，保证世界尺寸/朝向一致
            Transform next = Instantiate(rackProto.gameObject, rackProtoParent).transform;
            next.name = "RackLoop";
            next.localPosition = rackProtoLocalPos;
            next.localRotation = rackProtoLocalRot;
            next.localScale = rackProtoLocalScale;
            next.gameObject.SetActive(true);
            deliveriesInFlight++;
            StartCoroutine(DeliverAndArm(next, spot, which));
        }
        else
        {
            Transform spare = which == 0 ? spareA : spareB;
            if (spare != null) StartCoroutine(DeliverOne(spare, spot, which));
        }
    }

    IEnumerator MoveWorld(List<Transform> movers, Vector3[] from, Vector3 delta, float dur)
    {
        var startPos = new Vector3[movers.Count];
        for (int i = 0; i < movers.Count; i++) startPos[i] = from != null ? from[i] : movers[i].position;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.05f, dur);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            for (int i = 0; i < movers.Count; i++) if (movers[i] != null) movers[i].position = startPos[i] + delta * k;
            yield return null;
        }
    }

    /// <summary>
    /// 放下料架 / 成品后，从货架下方沿车尾方向水平直线退出。
    /// 退出过程中高度不变、姿态不变、不转向，避免把刚放下的料架或整垛带歪。
    /// </summary>
    IEnumerator ExitStraight(Transform agvT, float dist, float dur)
    {
        Vector3 back = -agvT.forward;
        back.y = 0f;
        if (back.sqrMagnitude < 1e-6f) yield break;
        back.Normalize();
        Vector3 from = agvT.position;
        Vector3 to = from + back * dist;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.05f, dur);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            agvT.position = ClampToHall(new Vector3(Mathf.Lerp(from.x, to.x, k), from.y, Mathf.Lerp(from.z, to.z, k)));
            yield return null;
        }
        agvT.position = ClampToHall(new Vector3(to.x, from.y, to.z));
    }

    /// <summary>收集 AGV 行驶区域里、会挡到车身的场景模型（够高、在地面附近）。</summary>
    void BuildAgvObstacles()
    {
        agvObstacles.Clear();
        float offX = worldOffset.x, offZ = worldOffset.z, offY = worldOffset.y;
        foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>())
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || !r.gameObject.scene.IsValid()) continue;
            var b = r.bounds;
            if (b.center.x < -127f + offX || b.center.x > -111f + offX || b.center.z < -49f + offZ || b.center.z > -29f + offZ) continue;
            if (b.size.y < 0.03f) continue;                 // 地面/车道贴图
            if (b.max.y < 93.34f + offY) continue;          // 太矮：平台、坡道、托盘
            if (b.min.y > 93.36f + offY) continue;          // 太高：架空结构
            Transform tr = r.transform;
            string nm = tr.gameObject.name;
            if (nm.StartsWith("AGV") || nm.StartsWith("码垛导轨") || nm.StartsWith("托盘") || nm.StartsWith("FeedBox")) continue;
            if (tr.IsChildOf(robot)) continue;              // 机器人本体不算
            bool underAgv = false;
            for (int i = 0; i < agvPool.Length; i++)
                if (agvPool[i] != null && tr.IsChildOf(agvPool[i])) { underAgv = true; break; }
            if (underAgv) continue;                         // AGV 自己的零件不算
            // 只把真正侵入行车线（两个方向都压进 >3cm）的模型算障碍；
            // 设备包围盒只是蹭到道边的不算，否则整条道会被假障碍堵死
            bool onLane = false;
            for (int i = 0; i < LaneRects.Length; i++)
            {
                Vector4 l = LaneRects[i];   // minX, minZ, maxX, maxZ
                float minX = l.x + offX, minZ = l.y + offZ, maxX = l.z + offX, maxZ = l.w + offZ;
                float ox = Mathf.Min(b.max.x, maxX) - Mathf.Max(b.min.x, minX);
                float oz = Mathf.Min(b.max.z, maxZ) - Mathf.Max(b.min.z, minZ);
                if (ox > 0.03f && oz > 0.03f) { onLane = true; break; }
            }
            if (!onLane) continue;
            agvObstacles.Add(b);
        }
        Debug.Log("[RobotPalletizer] AGV 障碍物 " + agvObstacles.Count + " 个");
    }

    bool AgvBlocked(Transform agvT, Vector3 p)
    {
        const float r = 0.12f;
        bool iAmBusy = IsCarBusy(agvT);
        Vector3 move = p - agvT.position; move.y = 0f;
        Vector3 moveDir = move.sqrMagnitude > 1e-6f ? move.normalized : agvT.forward;
        for (int i = 0; i < allAgvs.Count; i++)
        {
            var o = allAgvs[i];
            if (o == null || o == agvT) continue;
            bool oBusy = IsCarBusy(o);
            // 任务车和空闲车互相不判障：各走各的，谁也不等谁
            if (iAmBusy != oBusy) continue;
            // 两台空闲车并排靠边停着时不能互相判障：
            // 0.35m 的横向间距会落进 0.52m 的判障圆里，互相挡死谁也动不了。
            if (!iAmBusy && !oBusy)
            {
                Vector3 toO = o.position - agvT.position; toO.y = 0f;
                float along = Vector3.Dot(toO, moveDir);
                Vector3 perp = toO - moveDir * along;
                if (perp.magnitude > 0.20f) continue;
            }
            Vector3 q = o.position - p; q.y = 0f;
            if (q.sqrMagnitude < (r + 0.40f) * (r + 0.40f)) return true;   // 保持约半米跟车距离
        }
        for (int i = 0; i < agvObstacles.Count; i++)
        {
            var b = agvObstacles[i];
            if (p.x + r < b.min.x || p.x - r > b.max.x) continue;
            if (p.z + r < b.min.z || p.z - r > b.max.z) continue;
            return true;
        }
        return false;
    }

    /// <summary>收集场景里规划的 AGV 主干道路径点（“AGV路径”的子物体，按层级顺序）。</summary>
    void BuildRoutePoints()
    {
        agvRoutePoints.Clear();
        if (agvRouteRoot == null)
        {
            if (cellRoot != null) agvRouteRoot = FindDeep(cellRoot, "AGV路径");
            if (agvRouteRoot == null)
            {
                var go = GameObject.Find("AGV路径");
                if (go != null) agvRouteRoot = go.transform;
            }
        }
        if (agvRouteRoot != null)
            foreach (Transform c in agvRouteRoot)
                if (c.gameObject.activeInHierarchy) agvRoutePoints.Add(c.position);
        Debug.Log("[RobotPalletizer] AGV 路径点 " + agvRoutePoints.Count + " 个");
    }

    int NearestRouteIndex(Vector3 p)
    {
        int best = 0;
        float bd = float.MaxValue;
        for (int i = 0; i < agvRoutePoints.Count; i++)
        {
            Vector3 d = agvRoutePoints[i] - p;
            d.y = 0f;
            float m = d.sqrMagnitude;
            if (m < bd) { bd = m; best = i; }
        }
        return best;
    }

    /// <summary>沿绿道环线单向走到离目标最近的环线点，再短距离直线进位（所有车同向，不会顶头）。</summary>
    IEnumerator DriveViaRoute(Transform agvT, Vector3 target, float timeout)
    {
        // 目标就在旁边时直接开过去（短距离泊车进位）。但凡要跑一段路的，一律沿单行道环线走——
        // 否则车会斜穿货垛区/车间空地，看起来不是“沿绿色道路行驶”。
        Vector3 flat = new Vector3(target.x - agvT.position.x, 0f, target.z - agvT.position.z);
        float direct = flat.magnitude;
        if (direct < 2.5f)
        {
            Vector3 ddir = direct > 1e-4f ? flat / direct : agvT.forward;
            bool oncoming = false;
            for (int i = 0; i < agvPool.Length; i++)
            {
                var o = agvPool[i];
                if (o == null || o == agvT) continue;
                Vector3 toO = o.position - agvT.position; toO.y = 0f;
                float dO = toO.magnitude;
                if (dO < 0.2f || dO > 6f) continue;
                if (Vector3.Dot(toO / dO, ddir) < 0.4f) continue;        // 不在正前方
                if (Vector3.Dot(o.forward, ddir) < -0.2f) { oncoming = true; break; }
            }
            if (!oncoming)
            {
                yield return DriveTo(agvT, target, timeout);
                yield break;
            }
        }
        int n = CruiseLoop.Length;
        int a = NearestLoopIndex(agvT.position);
        int b = NearestLoopIndex(target);
        int steps = (b - a + n) % n;
        if (steps == 0)
        {
            // 目标就在当前环线点旁边：直接短距离进位
            yield return DriveTo(agvT, target, timeout);
            yield break;
        }
        // 先并入最近的环线点，再沿环线方向前进
        yield return DriveTo(agvT, LoopPoint(a), timeout);
        for (int k = 1; k <= steps; k++)
            yield return DriveTo(agvT, LoopPoint((a + k) % n), timeout);
        yield return DriveTo(agvT, target, timeout);
    }

    int NearestLoopIndex(Vector3 p)
    {
        int best = 0;
        float bd = float.MaxValue;
        for (int i = 0; i < CruiseLoop.Length; i++)
        {
            Vector3 d = LoopPoint(i) - p;
            d.y = 0f;
            float m = d.sqrMagnitude;
            if (m < bd) { bd = m; best = i; }
        }
        return best;
    }

    Vector3 LoopPoint(int i)
    {
        return new Vector3(CruiseLoop[i].x + worldOffset.x, agvGroundY, CruiseLoop[i].z + worldOffset.z);
    }

    /// <summary>把车辆位置夹在车间范围内：任何情况下都不许开出车间场景。</summary>
    static Vector3 ClampToHall(Vector3 p)
    {
        p.x = Mathf.Clamp(p.x, hallMinX, hallMaxX);
        p.z = Mathf.Clamp(p.z, hallMinZ, hallMaxZ);
        return p;
    }

    // 绿色通道巡游环线（简洁闭环，无死路、不回头）
    // 方向：主干道向东 → 东侧车道向南 → 北上 → 直路5 向西 → 直路9 向南 → 直路8 向西 → 直路7 向南，
    // 与送料/运成品在主干道上的行进方向一致，避免顶头
    static readonly Vector3[] CruiseLoop = new Vector3[]
    {
        new Vector3(-115.15f, 0f, -44.08f),   // 主干道·工位A
        new Vector3(-114.14f, 0f, -43.96f),   // 东侧车道·南
        new Vector3(-114.14f, 0f, -42.72f),   // 东侧车道·工位B侧（任务车从这里西进 B）
        new Vector3(-114.14f, 0f, -36.00f),   // 东侧车道
        new Vector3(-114.30f, 0f, -32.33f),   // 丁字路2
        new Vector3(-115.43f, 0f, -32.36f),   // 直路5
        new Vector3(-116.51f, 0f, -32.51f),   // 直角弯1
        new Vector3(-116.66f, 0f, -34.50f),   // 直路9 南行
        new Vector3(-116.90f, 0f, -37.28f),   // 直路8 西行
        new Vector3(-119.99f, 0f, -37.41f),   // 直角弯2
        new Vector3(-120.14f, 0f, -38.50f),   // 直路7 南行
        new Vector3(-120.12f, 0f, -43.91f),   // 丁字路4（西侧）
        new Vector3(-116.63f, 0f, -43.92f),   // 丁字路3
    };

    // 绿道行车带（minX, minZ, maxX, maxZ）：按车宽收窄到中心线 ±0.10m，
    // 只把真正压在行车线上的模型算障碍，避免大设备包围盒误挡整条道
    static readonly Vector4[] LaneRects = new Vector4[]
    {
        new Vector4(-114.24f, -43.96f, -114.04f, -31.92f),   // 东侧车道
        new Vector4(-125.77f, -44.18f, -114.39f, -43.98f),   // 南侧主干道
        new Vector4(-121.53f, -49.22f, -121.33f, -26.69f),   // 西侧车道
        new Vector4(-120.24f, -43.66f, -120.04f, -37.67f),   // 直路7
        new Vector4(-119.79f, -37.38f, -116.81f, -37.18f),   // 直路8
        new Vector4(-116.76f, -39.75f, -116.56f, -32.71f),   // 直路9
        new Vector4(-116.35f, -32.46f, -114.52f, -32.26f),   // 直路5
        new Vector4(-116.75f, -43.66f, -116.55f, -39.69f),   // 直路6
    };

    /// <summary>空闲车沿绿色通道单向巡游；被任务占用（busy）时停下让位。</summary>
    /// <summary>跟车减速系数：前方 4m 内有车时按距离减速，避免几台车贴成一串。</summary>
    /// <summary>
    /// 车辆优先级：正在执行搬运任务的 > 空闲巡游的。
    /// 同级必须用全局一致的编号（实例号），两套单元共用环线时，
    /// 两边算出的先后才相反互补——否则会互相认为“对方会让我”，双双停死。
    /// </summary>
    int CarPriority(Transform c)
    {
        return (IsCarBusy(c) ? 1 << 30 : 0) + (c.GetInstanceID() & 0x3fffffff);
    }

    float FollowFactor(Transform car, Vector3 dir)
    {
        float bestGap = float.MaxValue;
        bool iAmBusy = IsCarBusy(car);
        for (int i = 0; i < allAgvs.Count; i++)
        {
            var o = allAgvs[i];
            if (o == null || o == car) continue;
            // 任务车和空闲车互相不等待：各走各的，只有同类型车辆之间才跟车/互让。
            // 否则空闲车会在路口等任务车，看起来像卡住。
            if (iAmBusy != IsCarBusy(o)) continue;
            Vector3 to = o.position - car.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d > 5f || d < 1e-4f) continue;
            if (Vector3.Dot(to / d, dir) <= 0.2f) continue;   // 只对前方的车让行
            // 互让判定：如果对方也认为我们在它前方（交汇口、任务车回环线时常见），
            // 必须由优先级决定谁让——否则两台车会同时停车互等死，或者都不让直接贴到一起。
            Vector3 toMe = -to / d;
            bool otherAlsoYields = Vector3.Dot(toMe, o.forward) > 0.2f;
            if (otherAlsoYields && CarPriority(car) > CarPriority(o)) continue;   // 对方会让我们，正常通过
            if (d < bestGap) bestGap = d;
        }
        // 前方 5m 内开始减速，2.5m 内直接停住等（不再蹭到跟前）
        const float holdGap = 2.5f, targetGap = 5.0f;
        if (bestGap >= targetGap) return 1f;
        if (bestGap <= holdGap) return 0f;
        return (bestGap - holdGap) / (targetGap - holdGap);
    }

    IEnumerator CruiseCar(Transform car)
    {
        int wp = 0;
        float best = float.MaxValue;
        for (int i = 0; i < CruiseLoop.Length; i++)
        {
            Vector3 d = LoopPoint(i) - car.position; d.y = 0f;
            if (d.sqrMagnitude < best) { best = d.sqrMagnitude; wp = i; }
        }
        wp = (wp + 1) % CruiseLoop.Length;   // 进入环线时朝下一个点开，保证顺着车流方向
        bool needRejoin = false;
        while (true)
        {
            if (IsCarBusy(car))
            {
                needRejoin = true;
                yield return null;
                continue;
            }
            if (needRejoin)
            {
                // 任务结束回到车道：朝最近路径点的“下一个点”并入，保证顺着环线方向开。
                // 若直接朝最近点开，可能在东侧车道往南逆行，和对向车顶头。
                needRejoin = false;
                wp = (NearestLoopIndex(car.position) + 1) % CruiseLoop.Length;
            }
            {
                Vector3 wpPos = LoopPoint(wp);
                Vector3 flat = wpPos - car.position; flat.y = 0f;
                float d = flat.magnitude;
                if (d < 0.2f)
                {
                    wp = (wp + 1) % CruiseLoop.Length;
                }
                else
                {
                    Vector3 dir = flat / d;
                    float step = agvSpeed * Time.deltaTime * FollowFactor(car, dir);
                    bool blocked = AgvBlocked(car, car.position + dir * (step + 0.12f));
                    if (!blocked)
                    {
                        // 车头先对准行进方向，再沿车身前进；不对准不横移
                        car.rotation = Quaternion.RotateTowards(car.rotation,
                            Quaternion.LookRotation(dir, Vector3.up), agvTurnSpeed * Time.deltaTime);
                        Vector3 nose = car.forward;
                        nose.y = 0f;
                        if (Vector3.Angle(nose, dir) < 20f)
                            car.position = ClampToHall(Vector3.MoveTowards(car.position, wpPos, step));
                    }
                    // 被挡就原地等，不转向、不绕行、不穿模
                }
            }
            yield return null;
        }
    }

    IEnumerator DriveTo(Transform agvT, Vector3 target, float timeout)
    {
        const float r = 0.12f;
        while (timeout > 0f)
        {
            Vector3 to = target - agvT.position;
            to.y = 0f;
            float d = Vector3.Distance(agvT.position, target);
            if (d < 0.012f) break;
            Vector3 dir = to.sqrMagnitude > 1e-4f ? to.normalized : agvT.forward;
            float step = agvSpeed * agvSpeedMul * Time.deltaTime * FollowFactor(agvT, dir);

            // 目标附近不判障：要钻进料架/库位
            bool nearTarget = (new Vector3(agvT.position.x - target.x, 0f, agvT.position.z - target.z)).sqrMagnitude < 0.8f * 0.8f;
            bool blocked = !nearTarget && AgvBlocked(agvT, agvT.position + dir * (step + r));

            if (!blocked)
            {
                // 车头（窄段所在的长轴 +Z）朝行进方向；没对准就先转，不横移
                agvT.rotation = Quaternion.RotateTowards(agvT.rotation,
                    Quaternion.LookRotation(dir, Vector3.up), agvTurnSpeed * Time.deltaTime);
                Vector3 nose = agvT.forward;
                nose.y = 0f;
                if (Vector3.Angle(nose, dir) < 20f)
                {
                    // 必须朝目标点本身走。若朝“前方 1 米”走，步长大于剩余距离时会冲过目标，
                    // 下一帧目标又在身后，车就会围着路径点左右振荡、永远到不了，连累后车一起堵死。
                    Vector3 goal = new Vector3(target.x, agvT.position.y, target.z);
                    agvT.position = ClampToHall(Vector3.MoveTowards(agvT.position, goal, step));
                }
            }
            // 被挡就原地等，不绕行、不穿模
            timeout -= Time.deltaTime;
            yield return null;
        }
        if (Vector3.Distance(agvT.position, target) < 0.4f) agvT.position = target;
    }

    void HideWarehouseStacks()
    {
        foreach (var nm in hideAtRuntime)
        {
            foreach (var g in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (!g.scene.IsValid() || g.name != nm) continue;
                if (g.transform.parent != null && g.transform.parent.name == "成品库") g.SetActive(false);
            }
        }
    }

    void HideStaticStack()
    {
        foreach (var b in originals) b.gameObject.SetActive(false);
        for (int i = 0; i < palletGroup.childCount; i++)
        {
            var c = palletGroup.GetChild(i);
            if (IsRealBox(c) || c.name == "Box_38" || c.name == "Box_39") c.gameObject.SetActive(false);
        }
    }

    void SpawnFeedInitial()
    {
        feed.Clear();
        for (int i = 0; i < conveyorSlotLocal.Count; i++) SpawnBoxAtSlot(i);
    }

    Transform SpawnBoxAtSlot(int idx)
    {
        var box = Instantiate(boxTemplate, conveyor);
        box.name = "FeedBox_" + idx;
        box.localPosition = conveyorSlotLocal[idx];
        box.localRotation = conveyorSlotRot[idx];
        box.localScale = Vector3.one;
        box.gameObject.SetActive(true);
        feed.Add(box);
        return box;
    }

    // =========================================================
    // 标定：测出每个控制量对“手腕俯仰 / 夹爪朝向”的影响
    // =========================================================
    void Calibrate()
    {
        baseRest = baseJoint.localRotation;

        S0 = shoulder.position;
        armLen = Vector3.Distance(shoulder.position, wrist.position);
        toolLen = Vector3.Distance(wrist.position, gripAnchor.position);

        // 记录大臂/腕部相对“肘”的初始局部变换，以及立柱顶端在“肘”局部坐标里的位置与转轴
        pivotLocalInElbow = elbow.InverseTransformPoint(shoulder.position);
        boomAxisLocal = elbow.InverseTransformDirection(Vector3.forward).normalized;
        boomLocal0Pos = boomMesh.localPosition;
        boomLocal0Rot = boomMesh.localRotation;
        wristLocal0Pos = wrist.localPosition;
        wristLocal0Rot = wrist.localRotation;

        yawRest = YawDeg(wrist.position - baseJoint.position);
        pitchRest = PitchDeg(wrist.position - shoulder.position);
        toolTiltRest = ToolTiltDeg();
        jawAxisLocal = wrist.InverseTransformDirection(Vector3.right).normalized;

        // 底座 +3°
        ApplyControl(restSlideX, 3f, 0f, 0f, 0f);
        yawSignPerDeg = (YawDeg(wrist.position - baseJoint.position) - yawRest) / 3f;

        // 大臂 +3°
        ApplyControl(restSlideX, 0f, 3f, 0f, 0f);
        pitchSignPerDeg = (PitchDeg(wrist.position - shoulder.position) - pitchRest) / 3f;
        inheritSignPerDeg = (ToolTiltDeg() - toolTiltRest) / 3f;

        // 腕俯仰 +3°
        float tiltAtBoom0 = ToolTiltDeg();
        ApplyControl(restSlideX, 0f, 0f, 3f, 0f);
        wristSignPerDeg = (ToolTiltDeg() - toolTiltRest) / 3f;
        if (Mathf.Abs(wristSignPerDeg) < 0.01f) wristSignPerDeg = (ToolTiltDeg() - tiltAtBoom0) / 3f;

        // 腕回转 +5°：夹板闭合方向的朝向变化
        ApplyControl(restSlideX, 0f, 0f, 0f, 0f);
        float jawYaw0 = YawDeg(wrist.TransformDirection(jawAxisLocal));
        ApplyControl(restSlideX, 0f, 0f, 0f, 5f);
        float jawYaw1 = YawDeg(wrist.TransformDirection(jawAxisLocal));
        jawYawSignPerDeg = Mathf.DeltaAngle(jawYaw0, jawYaw1) / 5f;

        ApplyControl(restSlideX, 0f, 0f, 0f, 0f);

        // 保护：退化了就退回经验值
        if (Mathf.Abs(yawSignPerDeg) < 0.2f) yawSignPerDeg = -1f;
        if (Mathf.Abs(pitchSignPerDeg) < 0.2f) pitchSignPerDeg = 1f;
        if (Mathf.Abs(wristSignPerDeg) < 0.2f) wristSignPerDeg = 1f;
        if (Mathf.Abs(inheritSignPerDeg) < 0.2f) inheritSignPerDeg = 1f;
        if (Mathf.Abs(jawYawSignPerDeg) < 0.2f) jawYawSignPerDeg = -1f;

        if (logSolve)
            Debug.Log("[RobotPalletizer] 标定：yaw " + yawSignPerDeg.ToString("F2") +
                      "°/°  大臂 " + pitchSignPerDeg.ToString("F2") +
                      "°/°  腕俯仰 " + wristSignPerDeg.ToString("F2") +
                      "°/°  腕回转 " + jawYawSignPerDeg.ToString("F2") +
                      "°/°  传递 " + inheritSignPerDeg.ToString("F2") + "°/°");
    }

    static float YawDeg(Vector3 v) { return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; }

    static float PitchDeg(Vector3 v) { return Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg; }

    /// <summary>夹爪指向偏离正下方的角度（正 = 朝手臂正前方偏）。</summary>
    float ToolTiltDeg()
    {
        Vector3 d = gripAnchor.position - wrist.position;
        Vector3 fwd = wrist.position - shoulder.position;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
        fwd.Normalize();
        float horizontal = Vector3.Dot(new Vector3(d.x, 0f, d.z), fwd);
        return Mathf.Atan2(horizontal, -d.y) * Mathf.Rad2Deg;
    }

    // =========================================================
    // 姿态求解
    // =========================================================
    void ApplyControl(float slideX, float baseDeg, float boomDeg, float wristDeg, float wristYawDeg)
    {
        ApplyControl(slideX, baseDeg, 0f, boomDeg, wristDeg, wristYawDeg);
    }

    void ApplyControl(float slideX, float baseDeg, float leanDeg, float boomDeg, float wristDeg, float wristYawDeg)
    {
        var lp = slideNode.localPosition;
        lp.x = slideX;
        slideNode.localPosition = lp;
        baseJoint.localRotation = baseRest
            * Quaternion.AngleAxis(baseDeg, Vector3.right)
            * Quaternion.AngleAxis(leanDeg, Vector3.forward);

        // 大臂与腕部绕“立柱顶端”手动旋转（不经过肩节点，立柱保持不动）
        Quaternion R = Quaternion.AngleAxis(boomDeg, boomAxisLocal);
        boomMesh.localPosition = pivotLocalInElbow + R * (boomLocal0Pos - pivotLocalInElbow);
        boomMesh.localRotation = R * boomLocal0Rot;
        wrist.localPosition = pivotLocalInElbow + R * (wristLocal0Pos - pivotLocalInElbow);
        wrist.localRotation = R * wristLocal0Rot
                            * Quaternion.AngleAxis(wristDeg, Vector3.forward)
                            * Quaternion.AngleAxis(wristYawDeg, Vector3.right);

        currentControl = new Pose { slideX = slideX, baseDeg = baseDeg, boomDeg = boomDeg, wristDeg = wristDeg, wristYawDeg = wristYawDeg, leanDeg = leanDeg };
    }

    void ApplyPose(Pose p) { ApplyControl(p.slideX, p.baseDeg, p.leanDeg, p.boomDeg, p.wristDeg, p.wristYawDeg); }

    Pose CaptureControl() { return currentControl; }

    /// <summary>让夹爪保持竖直所需的腕部俯仰角。</summary>
    float LevelWrist(float boomDeg) { return -(inheritSignPerDeg * boomDeg) / wristSignPerDeg; }

    static float DeltaDeg(Quaternion rest, Quaternion cur, Vector3 axis)
    {
        Quaternion d = Quaternion.Inverse(rest) * cur;
        float ang;
        Vector3 ax;
        d.ToAngleAxis(out ang, out ax);
        if (ang > 180f) ang -= 360f;
        return ang * Mathf.Sign(Vector3.Dot(ax, axis));
    }

    /// <summary>
    /// 把夹爪锚点送到 target。码垛姿态用干净的四步解：滑轨走位 → 底座对准 →
    /// 大臂俯仰 → 腕部找平；不做数值迭代，姿态连续、可预测。
    /// </summary>
    Pose SolvePose(Vector3 target, float desiredJawYawDeg, bool levelTool, float prevBaseDeg = 0f)
    {
        var pose = new Pose();

        if (levelTool)
        {
            // ---- 码垛姿态：滑轨走位 + 底座水平瞄准（肩_2 贴着底座转、带着肘走）----
            Vector3 W = target + Vector3.up * toolLen;      // 夹爪竖直时手腕所在点
            float dx = W.x - S0.x;
            float c = W.z - S0.z;
            float dy = W.y - S0.y;
            float dyc = Mathf.Clamp(dy, -armLen * 0.9995f, armLen * 0.9995f);
            float H = Mathf.Sqrt(Mathf.Max(0f, armLen * armLen - dyc * dyc));   // 手腕必须落在这个水平半径上

            float s;   // 滑轨在世界 z 上的走位量
            if (H >= Mathf.Abs(dx))
            {
                float q = Mathf.Sqrt(H * H - dx * dx);
                float sA = c - q;
                float sB = c + q;
                float yawA = (Mathf.Atan2(dx, q) * Mathf.Rad2Deg - yawRest) / yawSignPerDeg;
                float yawB = (Mathf.Atan2(dx, -q) * Mathf.Rad2Deg - yawRest) / yawSignPerDeg;
                bool okA = sA >= slideLimitMin && sA <= slideLimitMax;
                bool okB = sB >= slideLimitMin && sB <= slideLimitMax;
                // 两个解都可行时选靠近上一箱的一侧，动作连续，不会来回甩
                if (okA && okB) s = Mathf.Abs(Mathf.DeltaAngle(yawA, prevBaseDeg)) <= Mathf.Abs(Mathf.DeltaAngle(yawB, prevBaseDeg)) ? sA : sB;
                else if (okA) s = sA;
                else if (okB) s = sB;
                else s = Mathf.Clamp(Mathf.Abs(sA - c) < Mathf.Abs(sB - c) ? sA : sB, slideLimitMin, slideLimitMax);
            }
            else
            {
                // 横向超出臂展：滑轨对到目标 z，手臂朝目标方向伸到最长
                s = Mathf.Clamp(c, slideLimitMin, slideLimitMax);
            }

            pose.slideX = restSlideX + s / Mathf.Max(1e-5f, slidePerUnit) * slideSignZ;
            float residZ = c - s;                            // 走位后还差多少 z
            float horizL = Mathf.Sqrt(dx * dx + residZ * residZ);
            pose.baseDeg = (Mathf.Atan2(dx, residZ) * Mathf.Rad2Deg - yawRest) / yawSignPerDeg;
            pose.boomDeg = (Mathf.Atan2(dy, Mathf.Max(1e-4f, horizL)) * Mathf.Rad2Deg - pitchRest) / pitchSignPerDeg;
            if (pose.boomDeg > 18f) pose.boomDeg = 18f;      // 别突然竖起来
            pose.wristDeg = LevelWrist(pose.boomDeg);
            pose.wristYawDeg = 0f;
            pose.leanDeg = 0f;
            ApplyPose(pose);

            // 腕部回转对准箱子朝向（取最近的一侧，角度归一到 ±180° 内）
            for (int i = 0; i < 3; i++)
            {
                float cur = JawYawOf(wrist.TransformDirection(jawAxisLocal));
                float err = Mathf.DeltaAngle(cur, desiredJawYawDeg);
                if (Mathf.Abs(err) > 90f) err = Mathf.DeltaAngle(cur, desiredJawYawDeg + 180f);
                if (Mathf.Abs(err) < 0.15f) break;
                pose.wristYawDeg = Mathf.DeltaAngle(0f,
                    pose.wristYawDeg + err / Mathf.Max(0.2f, Mathf.Abs(jawYawSignPerDeg)) * Mathf.Sign(jawYawSignPerDeg));
                ApplyPose(pose);
            }

            float levelErr = Vector3.Distance(gripAnchor.position, target);
            if (levelErr > 0.01f && logSolve)
                Debug.LogWarning("[RobotPalletizer] 目标 " + target.ToString("F2") + " 求解误差 " + levelErr.ToString("F3") + "m（可能超出臂展）");
            return pose;
        }

        // ---- 取料/过渡姿态：滑轨 + 底座 + 大臂 + 腕部联立（保留原求解） ----
        float dz = Mathf.Clamp(target.z - S0.z, slideLimitMin, slideLimitMax);
        pose.slideX = restSlideX + dz / Mathf.Max(1e-5f, slidePerUnit) * slideSignZ;
        float Sz = S0.z + dz;
        Vector3 Wt = target + Vector3.up * toolLen;
        float hx = Wt.x - S0.x;
        float hz = Wt.z - Sz;
        float dyv = Wt.y - S0.y;
        float horiz = Mathf.Sqrt(hx * hx + hz * hz);
        pose.baseDeg = (Mathf.Atan2(hx, hz) * Mathf.Rad2Deg - yawRest) / yawSignPerDeg;
        pose.boomDeg = (Mathf.Atan2(dyv, Mathf.Max(1e-4f, horiz)) * Mathf.Rad2Deg - pitchRest) / pitchSignPerDeg;
        pose.wristDeg = -(inheritSignPerDeg * pose.boomDeg) / wristSignPerDeg;
        pose.wristYawDeg = 0f;
        pose.leanDeg = 0f;   // 前倾实测不划算，保持 0
        ApplyPose(pose);

        for (int outer = 0; outer < 4; outer++)
        {
            RefinePosition(ref pose, target, false);
            RefineJaw(ref pose, desiredJawYawDeg);
        }

        if (pose.boomDeg > 18f) { pose.boomDeg = 18f; pose.wristDeg = LevelWrist(pose.boomDeg); ApplyPose(pose); }
        pose.wristYawDeg = Mathf.DeltaAngle(0f, pose.wristYawDeg);

        float finalErr = Vector3.Distance(gripAnchor.position, target);
        if (finalErr > 0.01f && logSolve)
            Debug.LogWarning("[RobotPalletizer] 目标 " + target.ToString("F2") + " 求解误差 " + finalErr.ToString("F3") + "m（可能超出臂展）");
        return pose;
    }

    /// <summary>
    /// 取/放前的悬停姿态：沿用落点姿态的底座角和夹爪朝向，只把大臂抬高。
    /// 这样从悬停下降到落点的过程中底座不摆、夹爪不转。
    /// </summary>
    Pose SolveSlotAbove(Vector3 target, float desiredJawYawDeg, Pose atPose)
    {
        var pose = new Pose();
        Vector3 W = target + Vector3.up * toolLen;
        float dx = W.x - S0.x;
        float c = W.z - S0.z;
        float dy = W.y - S0.y;
        float sAt = (atPose.slideX - restSlideX) * slidePerUnit * slideSignZ;
        float residZ = c - sAt;
        float horiz = Mathf.Sqrt(dx * dx + residZ * residZ);

        // 悬停就在落点正上方：滑轨、底座、夹爪朝向都不动，只抬高/压低大臂
        pose.slideX = atPose.slideX;
        pose.baseDeg = atPose.baseDeg;
        pose.wristYawDeg = atPose.wristYawDeg;
        pose.boomDeg = (Mathf.Atan2(dy, Mathf.Max(1e-4f, horiz)) * Mathf.Rad2Deg - pitchRest) / pitchSignPerDeg;
        if (pose.boomDeg > 18f) pose.boomDeg = 18f;
        pose.wristDeg = LevelWrist(pose.boomDeg);
        pose.leanDeg = 0f;
        ApplyPose(pose);
        return pose;
    }

    void RefinePosition(ref Pose pose, Vector3 target, bool levelTool)
    {
        if (levelTool)
        {
            // 只动滑轨/底座/大臂/底座前倾求位置；腕部始终找平（夹爪竖直），并做残余找平
            for (int round = 0; round < 2; round++)
            {
                for (int iter = 0; iter < 8; iter++)
                {
                    Vector3 err = target - gripAnchor.position;
                    if (err.magnitude < 0.0012f) break;
                    var c0 = new float[] { pose.slideX, pose.baseDeg, pose.boomDeg };
                    var h = new float[] { 0.002f, 0.4f, 0.4f };
                    var J = new float[3, 3];
                    Vector3 p0 = gripAnchor.position;
                    for (int k = 0; k < 3; k++)
                    {
                        var c1 = (float[])c0.Clone();
                        c1[k] += h[k];
                        ApplyControl(c1[0], c1[1], pose.leanDeg, LevelWrist(c1[2]), pose.wristYawDeg);
                        Vector3 dp = (gripAnchor.position - p0) / h[k];
                        J[0, k] = dp.x; J[1, k] = dp.y; J[2, k] = dp.z;
                        ApplyControl(c0[0], c0[1], pose.leanDeg, LevelWrist(c0[2]), pose.wristYawDeg);
                    }
                    float[] delta = SolveLinear(J, new float[] { err.x, err.y, err.z }, 3);
                    if (delta == null) break;
                    pose.slideX += Mathf.Clamp(delta[0], -0.05f, 0.05f);
                    pose.baseDeg += Mathf.Clamp(delta[1], -8f, 8f);
                    pose.boomDeg += Mathf.Clamp(delta[2], -8f, 8f);
                    pose.wristDeg = LevelWrist(pose.boomDeg);
                    ApplyPose(pose);
                }
                // 残余找平：把 ToolTilt 直接压到 0
                for (int i = 0; i < 4; i++)
                {
                    float tilt = ToolTiltDeg() - toolTiltRest;
                    if (Mathf.Abs(tilt) < 0.25f) break;
                    pose.wristDeg -= tilt / Mathf.Max(0.2f, Mathf.Abs(wristSignPerDeg)) * Mathf.Sign(wristSignPerDeg);
                    ApplyPose(pose);
                }
            }
        }
        else
        {
            // 过渡点允许腕部倾斜，4 自由度求解位置
            for (int iter = 0; iter < 8; iter++)
            {
                Vector3 err = target - gripAnchor.position;
                if (err.magnitude < 0.0012f) break;
                var c0 = new float[] { pose.slideX, pose.baseDeg, pose.boomDeg, pose.wristDeg };
                var h = new float[] { 0.002f, 0.4f, 0.4f, 0.4f };
                var J = new float[3, 4];
                Vector3 p0 = gripAnchor.position;
                for (int k = 0; k < 4; k++)
                {
                    var c1 = (float[])c0.Clone();
                    c1[k] += h[k];
                    ApplyControl(c1[0], c1[1], c1[2], c1[3], pose.wristYawDeg);
                    Vector3 dp = (gripAnchor.position - p0) / h[k];
                    J[0, k] = dp.x; J[1, k] = dp.y; J[2, k] = dp.z;
                    ApplyControl(c0[0], c0[1], c0[2], c0[3], pose.wristYawDeg);
                }
                float[] delta = SolveUnderdetermined(J, err);
                if (delta == null) break;
                pose.slideX += Mathf.Clamp(delta[0], -0.05f, 0.05f);
                pose.baseDeg += Mathf.Clamp(delta[1], -8f, 8f);
                pose.boomDeg += Mathf.Clamp(delta[2], -8f, 8f);
                pose.wristDeg += Mathf.Clamp(delta[3], -8f, 8f);
                ApplyPose(pose);
            }
        }
    }

    /// <summary>腕部回转，让左右夹板对准目标方向（取最近的一侧，避免 180° 大转身）。</summary>
    void RefineJaw(ref Pose pose, float desiredJawYawDeg)
    {
        ApplyPose(pose);
        for (int i = 0; i < 5; i++)
        {
            Vector3 jaw = wrist.TransformDirection(jawAxisLocal);
            float cur = Mathf.Atan2(jaw.x, jaw.z) * Mathf.Rad2Deg;
            float err = Mathf.DeltaAngle(cur, desiredJawYawDeg);
            if (Mathf.Abs(err) > 90f) err = Mathf.DeltaAngle(cur, desiredJawYawDeg + 180f);
            if (Mathf.Abs(err) < 0.12f) break;
            pose.wristYawDeg += err / Mathf.Max(0.2f, Mathf.Abs(jawYawSignPerDeg)) * Mathf.Sign(jawYawSignPerDeg);
            ApplyPose(pose);
        }
    }

    static float[] SolveUnderdeterminedN(float[,] J, float[] err, int n)
    {
        int m = 3;
        var A = new float[m, m];
        for (int i = 0; i < m; i++)
            for (int j = 0; j < m; j++)
            {
                float sum = 0f;
                for (int k = 0; k < n; k++) sum += J[i, k] * J[j, k];
                A[i, j] = sum;
            }
        for (int i = 0; i < m; i++) A[i, i] += 1e-4f;
        float[] lambda = SolveLinear(A, err, m);
        if (lambda == null) return null;
        var d = new float[n];
        for (int k = 0; k < n; k++)
        {
            float sum = 0f;
            for (int i = 0; i < m; i++) sum += J[i, k] * lambda[i];
            d[k] = sum;
        }
        return d;
    }

    /// <summary>3 个方程、4 个未知量的最小范数解（阻尼正规方程）。</summary>
    static float[] SolveUnderdetermined(float[,] J, Vector3 err)
    {
        int m = 3, n = 4;
        var A = new float[m, m];
        for (int i = 0; i < m; i++)
            for (int j = 0; j < m; j++)
            {
                float s = 0f;
                for (int k = 0; k < n; k++) s += J[i, k] * J[j, k];
                A[i, j] = s;
            }
        for (int i = 0; i < m; i++) A[i, i] += 1e-4f;
        float[] lambda = SolveLinear(A, new float[] { err.x, err.y, err.z }, m);
        if (lambda == null) return null;
        var d = new float[n];
        for (int k = 0; k < n; k++)
        {
            float s = 0f;
            for (int i = 0; i < m; i++) s += J[i, k] * lambda[i];
            d[k] = s;
        }
        return d;
    }

    bool InRail(float dz)
    {
        float z = S0.z + dz;
        return z >= laserMinZ && z <= laserMaxZ;
    }

    static float[] SolveLinear(float[,] a, float[] b, int n)
    {
        var m = new float[n, n + 1];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++) m[i, j] = a[i, j];
            m[i, n] = b[i];
        }
        for (int col = 0; col < n; col++)
        {
            int piv = col;
            for (int r = col + 1; r < n; r++) if (Mathf.Abs(m[r, col]) > Mathf.Abs(m[piv, col])) piv = r;
            if (Mathf.Abs(m[piv, col]) < 1e-7f) return null;
            if (piv != col) for (int j = col; j <= n; j++) { float t = m[col, j]; m[col, j] = m[piv, j]; m[piv, j] = t; }
            float inv = 1f / m[col, col];
            for (int j = col; j <= n; j++) m[col, j] *= inv;
            for (int r = 0; r < n; r++)
            {
                if (r == col) continue;
                float f = m[r, col];
                if (Mathf.Abs(f) < 1e-9f) continue;
                for (int j = col; j <= n; j++) m[r, j] -= f * m[col, j];
            }
        }
        var x = new float[n];
        for (int i = 0; i < n; i++) x[i] = m[i, n];
        return x;
    }

    void PrecomputePoses()
    {
        restPose = CaptureControl();

        // 取料点：夹板方向对齐箱子的短边（横着夹起来）
        Vector3 pickAt = conveyor.TransformPoint(conveyorSlotLocal[0]);
        float pickJawYaw = JawYawOf(conveyor.rotation * conveyorSlotRot[0] * Vector3.up);   // 夹板夹箱子长边（相对短边再转 90°）
        pickAbovePose = SolvePose(pickAt + Vector3.up * approachHeight, pickJawYaw, false);
        pickPose = SolvePose(pickAt, pickJawYaw, false);

        slotPoses = new Pose[palletSlots.Count];
        slotAbovePoses = new Pose[palletSlots.Count];
        float prevBase = restPose.baseDeg;
        for (int i = 0; i < palletSlots.Count; i++)
        {
            Vector3 at = palletSlots[i].worldPos;
            float jawYaw = JawYawOf(palletSlots[i].worldRot * Vector3.up);
            // 先算落点姿态（用上一箱的底座角选连续的一侧），悬停姿态沿用同一姿态只抬高
            slotPoses[i] = SolvePose(at, jawYaw, true, prevBase);
            slotAbovePoses[i] = SolveSlotAbove(at + Vector3.up * approachHeight, jawYaw, slotPoses[i]);
            prevBase = slotPoses[i].baseDeg;
        }
        ApplyPose(restPose);
    }

    static float JawYawOf(Vector3 dir) { return Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; }

    // =========================================================
    // 主循环
    // =========================================================
    void Update()
    {
        if (!ready) return;
        float dt = Time.deltaTime;

        // 夹板开合动画：默认张开 6mm，抓取时收拢贴住箱体，放下后张开
        if (clampA != null && clampB != null)
        {
            clampState = Mathf.MoveTowards(clampState, clampTarget, dt * 6f);
            float outward = clampGripLocal + clampTravelLocal * (1f - clampState);
            Vector3 drop = clampDropLocal * clampState;
            clampA.localPosition = clampA0 - clampDirLocal * outward + drop;
            clampB.localPosition = clampB0 + clampDirLocal * outward + drop;
        }

        if (blending)
        {
            blendT += dt / Mathf.Max(0.01f, blendDur);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(blendT));
            var p = new Pose
            {
                slideX = Mathf.Lerp(blendFrom.slideX, blendTo.slideX, k),
                baseDeg = Mathf.Lerp(blendFrom.baseDeg, blendTo.baseDeg, k),
                boomDeg = Mathf.Lerp(blendFrom.boomDeg, blendTo.boomDeg, k),
                wristDeg = Mathf.Lerp(blendFrom.wristDeg, blendTo.wristDeg, k),
                wristYawDeg = Mathf.LerpAngle(blendFrom.wristYawDeg, blendTo.wristYawDeg, k),
                leanDeg = Mathf.Lerp(blendFrom.leanDeg, blendTo.leanDeg, k)
            };
            ApplyPose(p);

            if (blendT >= 1f)
            {
                blending = false;
                var cb = onBlendDone;
                onBlendDone = null;
                if (cb != null) cb();
            }
        }

        FollowCarried(dt);
        if (blending) return;

        // 满架但触发时 AGV 正忙而被跳过：随时补触发，满垛不会一直赖在工位上没人运
        if (enableAgv && !agvBusy)
        {
            if (rackA != null && boxesA.Count >= boxCountPerRack) StartCoroutine(AgvTrip(0));
            if (rackB != null && boxesB.Count >= boxCountPerRack) StartCoroutine(AgvTrip(1));
        }

        switch (phase)
        {
            case Phase.Idle:
                timer -= dt;
                if (timer <= 0f && !feedBusy && racksReady && slotIndex < palletSlots.Count) BeginPick();
                break;

            case Phase.Grab:
                timer -= dt;
                if (timer <= 0f)
                {
                    SetPhase(Phase.Lift);
                    StartCoroutine(FeedRoutine());   // 抬起来之后再补箱，避免与被抓箱子重合
                    StartBlend(pickAbovePose, () =>
                    {
                        SetPhase(Phase.ToSlotAbove);
                        StartBlend(slotAbovePoses[slotIndex], () =>
                        {
                            SetPhase(Phase.ToSlot);
                            StartBlend(slotPoses[slotIndex], () =>
                            {
                                timer = releaseHold;
                                SetPhase(Phase.Release);
                            });
                        });
                    });
                }
                break;

            case Phase.Release:
                timer -= dt;
                if (timer <= 0f)
                {
                    PlaceBox();
                    SetPhase(Phase.Retract);
                    StartBlend(slotAbovePoses[slotIndex], AfterRetract);
                }
                break;

            case Phase.EndPause:
                // 只要 A 的料架就位、且 A 架上没有还没运走的满垛，就开下一轮；
                // 不等待 B 的搬运结束，否则机械臂会一直停着不动。
                // B 的新料架在后台补位，等下一轮码到 B 区时早就送回来了。
                if (rackA != null && (!enableAgv || boxesA.Count < boxCountPerRack))
                {
                    slotIndex = 0;
                    placed.Clear();
                    timer = 0.2f;
                    SetPhase(Phase.Idle);
                    Debug.Log("[RobotPalletizer] 新一轮码垛开始");
                }
                break;
        }
    }

    void SetPhase(Phase p) { phase = p; }

    void BeginPick()
    {
        if (feed.Count == 0 || feedBusy) return;
        pickBox = feed[0];
        SetPhase(Phase.ToPickAbove);
        StartBlend(pickAbovePose, () =>
        {
            SetPhase(Phase.ToPick);
            StartBlend(pickPose, () =>
            {
                GrabBox();
                timer = grabHold;
                SetPhase(Phase.Grab);
            });
        });
    }

    void AfterRetract()
    {
        slotIndex++;
        if (enableAgv && !agvBusy && slotIndex == boxCountPerRack && rackA != null) StartCoroutine(AgvTrip(0));
        if (enableAgv && !agvBusy && slotIndex >= palletSlots.Count && rackB != null) StartCoroutine(AgvTrip(1));
        if (slotIndex >= palletSlots.Count) { timer = endPause; SetPhase(Phase.EndPause); }
        else { timer = 0.12f; SetPhase(Phase.Idle); }
    }

    void StartBlend(Pose target, System.Action done)
    {
        blendFrom = CaptureControl();
        blendTo = target;
        blendT = 0f;

        float maxDeg = Mathf.Max(
            Mathf.Abs(target.baseDeg - blendFrom.baseDeg),
            Mathf.Max(Mathf.Abs(target.boomDeg - blendFrom.boomDeg),
            Mathf.Max(Mathf.Abs(target.wristDeg - blendFrom.wristDeg),
                       Mathf.Abs(Mathf.DeltaAngle(blendFrom.wristYawDeg, target.wristYawDeg)))));
        float slideDist = Mathf.Abs(target.slideX - blendFrom.slideX) * slidePerUnit;
        blendDur = Mathf.Clamp(Mathf.Max(maxDeg / Mathf.Max(1f, jointSpeedDeg), slideDist / Mathf.Max(0.01f, slideSpeed)), minBlendTime, maxBlendTime);

        onBlendDone = done;
        blending = true;
    }

    float grabJawYaw;                       // 抓取瞬间夹板朝向（世界偏航角）
    Quaternion grabBoxRot;                  // 抓取瞬间箱子的世界姿态（保持平放）                  // 抓取瞬间箱子的世界姿态（保持平放）

    void GrabBox()
    {
        if (feed.Count == 0) return;
        var box = feed[0];
        feed.RemoveAt(0);
        carried = box;
        carriedOffset = Vector3.zero;
        grabJawYaw = JawYawOf(wrist.TransformDirection(jawAxisLocal));
        grabBoxRot = box.rotation;
        // 抓取瞬间不转箱子、也不转夹爪：直接挂上去；换向放在搬运/码放阶段
        box.SetParent(gripAnchor, true);
        box.localPosition = Vector3.zero;
        clampTarget = 1f;
    }

    void FollowCarried(float dt)
    {
        // 箱子是夹爪锚点的子物体，刚性跟随，无需每帧补偿
    }

    void PlaceBox()
    {
        if (carried == null) return;
        var s = palletSlots[slotIndex];
        // 一律放到槽位上：机械臂够不到的低层/远列靠这里补正，避免箱子悬在半空
        carried.SetParent(palletGroup, false);
        carried.localPosition = s.localPos;
        carried.localRotation = s.localRot;
        carried.localScale = Vector3.one;
        placed.Add(carried);
        if (slotIndex < boxCountPerRack) boxesA.Add(carried); else boxesB.Add(carried);
        carried = null;
        clampTarget = 0f;
    }

    IEnumerator FeedRoutine()
    {
        feedBusy = true;
        int n = feed.Count;
        var fromPos = new Vector3[n];
        var fromRot = new Quaternion[n];
        for (int i = 0; i < n; i++) { fromPos[i] = feed[i].localPosition; fromRot[i] = feed[i].localRotation; }
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.05f, feedTime);
            float k = Mathf.SmoothStep(0f, 1f, t);
            for (int i = 0; i < n; i++)
            {
                if (feed[i] == null) continue;
                feed[i].localPosition = Vector3.Lerp(fromPos[i], conveyorSlotLocal[i], k);
                feed[i].localRotation = Quaternion.Slerp(fromRot[i], conveyorSlotRot[i], k);
            }
            yield return null;
        }
        SpawnBoxAtSlot(conveyorSlotLocal.Count - 1);
        feedBusy = false;
    }

    void RestartCycle()
    {
        for (int i = 0; i < placed.Count; i++) if (placed[i] != null) Destroy(placed[i].gameObject);
        placed.Clear();
        for (int i = 0; i < feed.Count; i++) if (feed[i] != null) Destroy(feed[i].gameObject);
        feed.Clear();
        slotIndex = 0;
        boxesA.Clear(); boxesB.Clear();
        if (enableAgv) RespawnPallets();
        SpawnFeedInitial();
        SetPhase(Phase.Idle);
        timer = 0.6f;
        clampTarget = 0f;
        StartBlend(restPose, null);
    }
}
