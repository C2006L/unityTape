using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 悬空拖动：按住胶布，就在「垂直于相机」的平面上跟着鼠标移动，默认保持抓取朝向，可选轻微惯性摆动。
/// 只负责悬空位姿；贴附/撕开动画仍由 TapeDemoController 管，两者职责分开。
/// </summary>
[DisallowMultipleComponent]
public class TapeDragController : MonoBehaviour
{
    public TapeDemoController controller;   // 由「Tape/一键接线」赋值
    public Camera cam;                      // 由「Tape/一键接线」赋值
    [Header("拖动角度（默认精确拖动，不自动旋转）")]
    [Tooltip("开启后才随鼠标速度轻微摆动；关闭时保持拿起时的角度")]
    public bool enableDragSway = false;
    [Range(0f, 10f)] public float tiltMax = 3f;              // 摆动最大倾角（度）
    public float tiltSpeed = 5f;            // 每秒跨过一个视口宽/高所对应的倾角
    public float surfaceMargin = 0.08f;     // 靠近 Cube/Sphere 时，胶布至少停在表面外这么多
    public bool levelOnGrab = false;         // 可选：抓住胶布时自动校正成标准水平（R 键可随时再校正）

    Plane dragPlane;
    bool dragging;
    Vector3 lastPointer;
    bool returningToRest;
    Vector3 grabOffset;                     // 抓取点与胶布中心的差，避免一抓就跳
    Quaternion baseRotation;                // 摆动的基准朝向
    Vector3 sway;
    float startDepth;                       // 抓取那一刻胶布到相机的深度（拖动平面基准）
    float dragDepth;                        // 当前拖动平面到相机的距离
    readonly RaycastHit[] hits = new RaycastHit[8];

    void Awake()
    {
        if (controller == null) controller = GetComponent<TapeDemoController>();
        if (cam == null) cam = Camera.main;
    }

    LineRenderer placementLine;
    Material placementMaterial;
    float placementAngle, nextPreviewTime;
    bool previewShown;
    RaycastHit placementHit;
    bool FindTargetHit(out RaycastHit found)
    {
        found = default(RaycastHit);
        float nearest = float.MaxValue;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        foreach (RaycastHit h in Physics.RaycastAll(ray, 100f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!controller.IsPasteTarget(h.collider) || h.distance >= nearest) continue;
            nearest = h.distance; found = h;
        }
        return nearest < float.MaxValue;
    }
    void UpdatePlacement()
    {
        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        previewShown = ctrl && controller != null && !controller.IsAnimating &&
            (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject());
        if (!previewShown) { if (placementLine != null) placementLine.enabled = false; return; }
        if (dragging) EndDrag();
        bool fine=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
        if(Input.GetKeyDown(KeyCode.H))placementAngle=0f;
        if(Input.GetKeyDown(KeyCode.V))placementAngle=90f;
        if(Input.GetKeyDown(KeyCode.Q))placementAngle-=fine?1f:15f;
        if(Input.GetKeyDown(KeyCode.E))placementAngle+=fine?1f:15f;
        if(Input.GetKeyDown(KeyCode.Backspace))placementAngle=0f;
        bool angleKey=Input.GetKeyDown(KeyCode.H)||Input.GetKeyDown(KeyCode.V)||Input.GetKeyDown(KeyCode.Q)||Input.GetKeyDown(KeyCode.E)||Input.GetKeyDown(KeyCode.Backspace);
        float scroll = Input.mouseScrollDelta.y;
        placementAngle += scroll * ((Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) ? 1f : 5f);
        if (!FindTargetHit(out placementHit))
        { previewShown = false; if (placementLine != null) placementLine.enabled = false; return; }
        bool click = Input.GetMouseButtonDown(0);
        if (!click && !angleKey && scroll == 0f && Time.unscaledTime < nextPreviewTime) return;
        nextPreviewTime = Time.unscaledTime + 0.12f;
        ITapeSurface surface;
        bool valid = controller.PreparePlacement(placementHit, placementAngle, out surface);
        if (placementLine == null)
        {
            GameObject go = new GameObject("TapePlacementPreview");
            placementLine = go.AddComponent<LineRenderer>();
            placementMaterial = new Material(Shader.Find("Sprites/Default"));
            placementLine.sharedMaterial = placementMaterial;
            placementLine.useWorldSpace = true; placementLine.loop = true;
            placementLine.widthMultiplier = 0.0015f; placementLine.positionCount = 128;
        }
        placementLine.enabled = true;
        placementLine.startColor = placementLine.endColor = valid ? new Color(0.2f, 1f, 0.5f) : new Color(1f, 0.25f, 0.15f);
        Vector3 t = Quaternion.AngleAxis(placementAngle, placementHit.normal) *
            Vector3.ProjectOnPlane(cam.transform.right, placementHit.normal).normalized;
        Vector3 bit = Vector3.Cross(placementHit.normal, t);
        for (int i = 0; i < 128; i++)
        {
            float q = (i % 32) / 32f; int edge = i / 32;
            float u = edge == 0 ? q : edge == 1 ? 1f : edge == 2 ? 1f - q : 0f;
            float v = edge == 0 ? 0f : edge == 1 ? q : edge == 2 ? 1f : 1f - q;
            Vector3 p, n;
            if (valid) surface.Sample(u, v, out p, out n);
            else { p = placementHit.point + t * ((u - 0.5f) * controller.length) + bit * ((v - 0.5f) * controller.width); n = placementHit.normal; }
            placementLine.SetPosition(i, p + n * (controller.surfaceGap + 0.002f));
        }
        if (click && valid) { controller.AdhereAtHit(placementHit, placementAngle); placementLine.enabled = false; }
    }
    void OnGUI()
    {
        GUI.Box(new Rect(12, Screen.height - 60, Mathf.Min(700, Screen.width - 24), 48),
            controller != null && controller.IsAnimating ? controller.StateLabel + "，请等待动画结束" :
            previewShown ? controller.PlacementMessage + "\n角度 " + Mathf.Repeat(placementAngle,360f).ToString("F0") + "°；H横贴 / V竖贴 / Q、E旋转（Shift精调）" : "按住 Ctrl 指向表面预览；Ctrl + 左键粘贴/重新定位；Ctrl + 滚轮旋转（Shift 精调）");
    }
    void OnDestroy()
    {
        if (placementLine != null) Destroy(placementLine.gameObject);
        if (placementMaterial != null) Destroy(placementMaterial);
    }

    void OnDisable()
    {
        if (dragging && controller != null) controller.SetDragHint(false);
        dragging = false;
        returningToRest = false;
        if (placementLine != null) placementLine.enabled = false;
    }

    void Update()
    {
        if (cam == null) return;

        // R 键：随时把胶布校正回标准水平（悬空状态才生效）
        if (Input.GetKeyDown(KeyCode.R) && controller != null && controller.CanDrag)
        {
            controller.LevelTape();
            if (dragging) { baseRotation = transform.rotation; sway = Vector3.zero; }
            returningToRest = false;
        }

        UpdatePlacement();
        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) return;

        if (!dragging)
        {
            RecoverRotation(Time.deltaTime);
            if (Input.GetMouseButtonDown(0)) TryBegin();
            return;
        }

        if (!Input.GetMouseButton(0) || (controller != null && !controller.CanDrag))
        {
            EndDrag();
            return;
        }

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);

        // 光标压在 Cube/Sphere 上时把平面前收一点，让胶布停在目标的「前方」而不是穿进去；
        // 离开目标后缓回抓取时的深度，保持「离相机固定距离」的手感。
        float nearest = NearestTarget(ray);
        float goal = nearest < startDepth - 0.02f
            ? Mathf.Max(0.2f, nearest - surfaceMargin)
            : startDepth;
        dragDepth = Mathf.Lerp(dragDepth, goal, 1f - Mathf.Exp(-8f * dt));

        Vector3 forward = cam.transform.forward;
        dragPlane.SetNormalAndPosition(-forward, cam.transform.position + forward * dragDepth);

        float enter;
        if (!dragPlane.Raycast(ray, out enter)) return;   // 射线与平面平行时本帧不动

        Vector3 point = ray.GetPoint(enter);
        Vector3 pointer = Input.mousePosition;
        // Use pointer displacement, not the depth-adjusted world point. Moving the
        // drag plane toward an object must never create fake lateral angular input.
        Vector2 viewportVelocity = new Vector2(
            (pointer.x - lastPointer.x) / Mathf.Max(1f, cam.pixelWidth),
            (pointer.y - lastPointer.y) / Mathf.Max(1f, cam.pixelHeight)) / dt;
        lastPointer = pointer;
        transform.position = point + grabOffset;
        UpdateDragRotation(viewportVelocity, dt);
    }

    /// <summary>射线打中自己才开拖；贴附/撕开期间拒绝。</summary>
    void TryBegin()
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        // 用 NonAlloc 逐个看，避免 Cube/Sphere 挡在胶布前面时点不中
        RaycastHit? tapeHit = null;
        int n = Physics.RaycastNonAlloc(ray, hits, 100f);
        for (int i = 0; i < n; i++)
        {
            if (hits[i].collider != null && hits[i].collider.gameObject == gameObject &&
                (tapeHit == null || hits[i].distance < tapeHit.Value.distance))
                tapeHit = hits[i];
        }
        if (tapeHit == null) return;
        RaycastHit hit = tapeHit.Value;

        if (controller != null && !controller.CanDrag)
        {
            Debug.Log("[Tape] 正在贴附/撕开或已贴住：等动画结束，或先点「撕下」再拖。");
            return;
        }

        dragPlane = new Plane(-cam.transform.forward, hit.point);
        dragDepth = Vector3.Dot(hit.point - cam.transform.position, cam.transform.forward);
        startDepth = dragDepth;                 // 之后只在这条深度附近微调，不漂移
        grabOffset = transform.position - hit.point;
        BeginDragPose(Input.mousePosition);
        Debug.Log("[Tape] 抓住胶布开始拖动（垂直于相机的平面内移动）");
    }

    void EndDrag()
    {
        dragging = false;
        // Preserve the release frame. Optional sway settles smoothly afterwards.
        returningToRest = enableDragSway && (controller == null || controller.CanDrag);
        sway = Vector3.zero;
        if (controller != null) controller.SetDragHint(false);
        Debug.Log("[Tape] 松手，胶布停在这里；点「粘贴」才会贴上去");
    }

    void BeginDragPose(Vector3 pointer)
    {
        if (controller != null && !controller.CanDrag) return;
        if (levelOnGrab && controller != null) controller.LevelTape();
        baseRotation = transform.rotation;
        lastPointer = pointer;
        sway = Vector3.zero;
        returningToRest = false;
        dragging = true;
        if (controller != null) controller.SetDragHint(true);
    }

    void UpdateDragRotation(Vector2 viewportVelocity, float dt)
    {
        if (!enableDragSway)
        {
            sway = Vector3.zero;
            transform.rotation = baseRotation;
            return;
        }
        Vector3 worldTilt = -cam.transform.up * viewportVelocity.x + cam.transform.right * viewportVelocity.y;
        Vector3 desired = Quaternion.Inverse(baseRotation) * worldTilt * Mathf.Max(0f, tiltSpeed);
        desired = Vector3.ClampMagnitude(desired, Mathf.Clamp(tiltMax, 0f, 10f));
        sway = Vector3.Lerp(sway, desired, 1f - Mathf.Exp(-8f * Mathf.Max(0f, dt)));
        // Axis-angle imposes a true total-angle limit, including diagonal drags.
        transform.rotation = baseRotation * Quaternion.AngleAxis(sway.magnitude, sway.normalized);
    }

    void RecoverRotation(float dt)
    {
        if (!returningToRest) return;
        if (controller != null && !controller.CanDrag) { returningToRest = false; return; }
        transform.rotation = Quaternion.Slerp(transform.rotation, baseRotation, 1f - Mathf.Exp(-8f * Mathf.Max(0f, dt)));
        if (Quaternion.Angle(transform.rotation, baseRotation) < 0.01f)
        { transform.rotation = baseRotation; returningToRest = false; }
    }

    /// <summary>只看 Cube / Sphere / 不规则网格的碰撞体，返回沿射线到它们最近表面的距离。</summary>
    float NearestTarget(Ray ray)
    {
        if (controller == null) return float.MaxValue;
        int n = Physics.RaycastNonAlloc(ray, hits, 100f);
        float nearest = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.gameObject == gameObject) continue;
            if (!BelongsTo(c.transform, controller.cubeSurface) &&
                !BelongsTo(c.transform, controller.sphereSurface) &&
                !BelongsTo(c.transform, controller.meshSurface)) continue;
            if (hits[i].distance < nearest) nearest = hits[i].distance;
        }
        return nearest;
    }

    /// <summary>MeshCollider 可能挂在子物体上，所以按层级判断。</summary>
    static bool BelongsTo(Transform t, Transform root)
    {
        return root != null && (t == root || t.IsChildOf(root));
    }
}
