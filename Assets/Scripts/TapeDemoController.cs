using UnityEngine;

/// <summary>
/// 胶布主控（入口文件）：保留全部 Inspector 参数与运行时缓存、启动装配、每帧调度、复位。
/// 其余职责拆在同名的 partial 文件里：
///   TapeDemoController.State.cs   —— 状态机与状态迁移
///   TapeDemoController.Shape.cs   —— 顶点位置输出（悬空卷曲 / 贴合 / 贴住细节 / 压弹）
///   TapeDemoController.Targets.cs —— 目标选择与描边高亮
///   TapeDemoController.Actions.cs —— 按钮调用的公开接口
///   TapeDemoController.Demo.cs    —— 演示模式
/// </summary>
[DisallowMultipleComponent]
public partial class TapeDemoController : MonoBehaviour
{
    [Header("贴合目标与高亮")]
    public Transform cubeSurface;
    public Transform sphereSurface;
    public Outline cubeHighlight;
    public Outline sphereHighlight;

    [Header("不规则曲面目标（验收必需，需要 MeshCollider）")]
    public Transform meshSurface;
    public Outline meshHighlight;

    [Header("不规则表面采样精度")]
    [Range(8, 128)] public int meshSegU = 64;      // 长度方向段数
    [Range(2, 24)] public int meshSegV = 12;       // 宽度方向段数
    public float meshCacheMove = 0.02f;            // 胶布移动超过 2cm 才重算
    public bool meshRepairEnable = true;           // 逐点穿模校验（压回 / 贴回）
    public bool meshCellFixEnable = true;          // 弦差修正（单元格中点补偿）
    public bool meshClearanceEnable = true;        // 凸脊抬升（消除中段切入）

    [Header("粘贴定位（可选）")]
    public bool usePastePoint;                     // 勾选后点「粘贴」先移动到 pastePoint
    public Vector3 pastePoint;                     // 世界坐标：胶布中心要贴到的位置

    [Header("目标切换（点「切换物体」后生效）")]
    public bool manualTarget;      // 没点过按钮时为 false：保持原来的「就近自动吸附」
    public int selectedIndex;      // 0 = 立方体，1 = 球体，2 = 不规则网格

    [Header("材质")]
    public TapeMaterialSwitcher materialSwitcher;

    [Header("待机浮动（只在悬空状态生效）")]
    public TapeFloat floatMotion;

    [Header("相机（用它决定“横贴”的切向）")]
    public Camera viewCamera;

    [Header("尺寸与手感")]
    public float length = 0.4f;
    public float width = 0.15f;
    public float thickness = 0.0005f;      // 胶布厚度：0.5mm，沿表面法线方向
    public float tearAmount = 0.002f;      // 端部撕裂幅度：两列端头最多内缩 2mm（固定种子）
    public float surfaceGap = 0.0008f;      // 贴面净距 ε：表面点 + 法线 × ε
    public float rampLength = 0.16f;
    public float attachThreshold = 1.0f;   // 超过这个距离就保持悬空
    public float adhereDuration = 0.8f;
    public float detachLiftDuration = 0.32f;
    public float detachFlyDuration = 0.48f;

    [Header("粘贴起始淡入（验收要求：从透明状态淡入）")]
    public bool adhereFadeEnable = true;
    [Range(0.05f, 0.8f)] public float adhereFadeDuration = 0.25f;

    [Header("贴合收尾（每项可单独关掉）")]
    public bool overshootEnable = true;      // 粘贴末段：压入一点再回弹
    public float overshootDepth = 0.0005f;   // 压入 0.5mm（代码会夹到 ε 的一半以内，绝不穿模）
    public float overshootPortion = 0.12f;   // 只占最后 12%（0.8s 里约 96ms）
    public bool preStretchEnable = true;     // 撕下起手：先鼓起（黏连预拉）
    public float detachPreStretch = 0.0004f; // 向外鼓起 0.4mm
    public float detachPreDuration = 0.1f;   // 预拉 100ms（从原有上翘时长里让出，总时长不变）

    [Header("贴住后的真实度（只影响 Adhered）")]
    public TapeDetail detail = new TapeDetail
    {
        edgeEnable = true, edgeLift = 0.0004f, edgeWidth = 0.002f,
        endLift = 0.0010f, endWidth = 0.006f,
        wrinkleEnable = true, wrinkleAmount = 0.0003f, wrinkleWaves = 1.5f
    };

    enum State { Floating, Adhering, Adhered, Detaching }

    State state = State.Floating;
    float timer;
    float progress;
    float liftAngle;
    float flyOffset;
    float alpha = 1f;
    bool dragHint;
    bool hiddenAfterDetach;

    readonly PlaneSurface plane = new PlaneSurface();
    readonly SphereSurface ball = new SphereSurface();
    readonly MeshSurface irregular = new MeshSurface();
    ITapeSurface target;
    ITapeSurface attachedSurface;   // 真正贴住的那个面（中途切目标也不会让描边乱跳）
    Quaternion rotationBeforePaste; // 贴之前用户拿的朝向：撕下后还原，避免残留倾斜
    bool hasRotationBeforePaste;

    Mesh mesh;
    Vector3[] baseVerts;      // 悬空时的本地标准形状
    Vector3[] freeWorld;      // 悬空形状的世界坐标（拖动与贴附起点都靠它）
    Vector3[] verts;
    Vector3[] normalScratch;
    Vector3[] normals;
    float[] u;
    float[] v;
    float[] localX;           // 顶点的厚度坐标（0 = 贴面那一层，thickness = 外表面）
    int[] tris;               // 三角形索引缓存（mesh.triangles 每次都会拷贝，缓存下来供法线重算）
    int[] normalOffsets;      // 顶点 → 三角形邻接表（CSR）
    int[] normalList;
    bool shapeDirty = true;   // 形状真的变了才重算法线；贴住后不动就不算

    /// <summary>只有悬空状态可以拖；贴附/撕开动画期间禁止拖动。</summary>
    public bool CanDrag { get { return state == State.Floating; } }

    public bool IsAnimating { get { return state == State.Adhering || state == State.Detaching; } }
    public bool CanPaste { get { return state == State.Floating; } }
    public bool CanDetach { get { return state == State.Adhered; } }
    public bool CanSwitchTarget { get { return state == State.Floating; } }
    public string StateLabel
    {
        get
        {
            if (state == State.Adhering) return "粘贴中";
            if (state == State.Detaching) return "撕下中";
            if (state == State.Adhered) return "已贴合";
            return hiddenAfterDetach ? "新胶布准备中" : "待粘贴";
        }
    }

    void Awake()
    {
        if (viewCamera == null) viewCamera = Camera.main;
        if (cubeSurface == null)
        {
            GameObject go = FindByName("DemoTarget_Cube", "Cube");
            if (go != null) cubeSurface = go.transform;
        }
        if (sphereSurface == null)
        {
            GameObject go = FindByName("DemoTarget_Sphere", "Sphere");
            if (go != null) sphereSurface = go.transform;
        }
        if (cubeHighlight == null && cubeSurface != null)
            cubeHighlight = cubeSurface.GetComponent<Outline>();
        if (sphereHighlight == null && sphereSurface != null)
            sphereHighlight = sphereSurface.GetComponent<Outline>();
        if (meshSurface == null)
        {
            GameObject go = FindByName("DemoTarget_Irregular", "DemoTarget_Mesh");
            if (go != null) meshSurface = go.transform;
        }
        if (meshHighlight == null && meshSurface != null)
            meshHighlight = meshSurface.GetComponent<Outline>();
        if (adhereFadeDuration <= 0f) adhereFadeDuration = 0.25f;
        if (materialSwitcher == null) materialSwitcher = GetComponent<TapeMaterialSwitcher>();
        if (floatMotion == null) floatMotion = GetComponent<TapeFloat>();

        BuildMesh();
        RefreshTarget();
        UpdateFreePose();
        Redraw();
        shapeDirty = false;   // 之后只在 Floating / 动画帧里重算
    }

    void BuildMesh()
    {
        // 局部标准形状：长度沿 +Z、宽度沿 +Y、厚度沿 +X（中心在原点，便于 Collider 对齐）
        mesh = TapeStripMesh.Build(length, width, 0f, thickness, tearAmount);
        MeshFilter filter = GetComponent<MeshFilter>();
        if (filter == null) filter = gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        baseVerts = mesh.vertices;
        Vector3[] meshNormals = mesh.normals;    // 初值：第一帧 Redraw 会按几何重算覆盖
        freeWorld = new Vector3[baseVerts.Length];
        verts = new Vector3[baseVerts.Length];
        normals = new Vector3[baseVerts.Length];
        normalScratch = new Vector3[(TapeStripMesh.SegLength+1)*(TapeStripMesh.SegWidth+1)];
        localX = new float[baseVerts.Length];
        tris = mesh.triangles;
        TapeNormals.Prepare(tris, baseVerts.Length, out normalOffsets, out normalList);

        Vector2[] uv = mesh.uv;
        u = new float[uv.Length];
        v = new float[uv.Length];
        for (int i = 0; i < uv.Length; i++)
        {
            u[i] = uv[i].x;
            v[i] = uv[i].y;
            normals[i] = meshNormals[i];
            localX[i] = Mathf.Max(0f, baseVerts[i].x);   // 底层 0，顶层 thickness
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        TickDemo(dt);                                                  // 演示序列（未开启时是空转）
        if (floatMotion != null) floatMotion.TickCurl(dt, state == State.Floating);
        if (!TickState(dt)) return;                                    // 撕下结束那一帧沿用原来的提前返回

        if (state == State.Floating) UpdateFreePose();  // 拖动改的是 Transform，这里跟着刷新
        if (shapeDirty) { Redraw(); shapeDirty = false; }
        UpdateHighlight();
        if (materialSwitcher != null) materialSwitcher.SetAlpha(alpha);
    }

    void ResetToFloating(bool keepPlacement = false)
    {
        hiddenAfterDetach = false;
        SetDragHint(false);
        if (!keepPlacement) ReleasePlacement();
        state = State.Floating;
        timer = 0f; progress = 0f; liftAngle = 0f; flyOffset = 0f;
        if (floatMotion != null)
        {
            floatMotion.ResetPhase();   // 浮动从零相位重新开始，避免跳一下
            floatMotion.ResetCurl();    // 卷曲从 0 淡入，刚撕下时不会突然卷起来
        }
        // 撕下后回到贴之前用户拿的朝向：避免“贴在斜面上撕下后仍然歪着”
        if (hasRotationBeforePaste) transform.rotation = rotationBeforePaste;
        UpdateFreePose();
        Redraw();
    }
}
