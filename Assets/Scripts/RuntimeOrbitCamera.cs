using UnityEngine;

/// <summary>
/// 运行时环绕相机：右键绕观察目标旋转、滚轮推拉、中键平移、R 复位。
/// 左键完全不参与相机控制（留给 TapeDragController 抓胶布），两者互不抢键。
/// 相机始终看向目标，Up 固定为世界 +Y，不会翻滚。
/// </summary>
[DisallowMultipleComponent]
public class RuntimeOrbitCamera : MonoBehaviour
{
    [Header("观察目标")]
    public Vector3 initialTarget;        // 菜单会把它设成 Cube/Sphere 的中点
    public Transform pivot;              // 可选：指定后跟随它的实时位置（默认留空，用 initialTarget）

    [Header("距离与手感")]
    public float minDistance = 1.5f;     // 最近推拉距离，避免穿进球体
    public float maxDistance = 8f;       // 最远推拉距离，避免飞出天外
    public float rotateSpeed = 0.3f;     // 旋转灵敏度：度 / 像素
    public float zoomSpeed = 0.15f;      // 滚轮灵敏度：每格按指数缩放
    public float panSpeed = 1.2f;        // 平移灵敏度：拖满一屏高约等于 1.2 倍当前距离
    public float smoothSpeed = 12f;      // 平滑跟随速度（帧率无关）

    float yaw, pitch, distance;          // 当前（平滑后）状态
    float goalYaw, goalPitch, goalDistance;
    Vector3 target, goalTarget;

    float startYaw, startPitch, startDistance;
    Vector3 startTarget;                 // R 复位用
    Vector3 lastMouse;
    bool orbiting, panning;

    void Start() { Init(); }

    void Init()
    {
        target = pivot != null ? pivot.position : initialTarget;
        if (initialTarget == Vector3.zero && pivot == null) AutoTarget();

        // 用当前相机位姿反推 yaw/pitch/距离，开局视角保持原样不跳
        Vector3 toCam = transform.position - target;
        if (toCam.sqrMagnitude < 1e-6f) toCam = new Vector3(0f, 0f, -3f);
        distance = Mathf.Clamp(toCam.magnitude, minDistance, maxDistance);
        Vector3 e = Quaternion.LookRotation(-toCam.normalized, Vector3.up).eulerAngles;
        yaw = e.y;
        pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -85f, 85f);

        goalYaw = yaw; goalPitch = pitch; goalDistance = distance; goalTarget = target;
        startYaw = yaw; startPitch = pitch; startDistance = distance; startTarget = target;
        lastMouse = Input.mousePosition;
        Apply();
    }

    void AutoTarget()
    {
        GameObject cube = FindByName("DemoTarget_Cube", "Cube");
        GameObject sphere = FindByName("DemoTarget_Sphere", "Sphere");
        if (cube != null && sphere != null)
            initialTarget = (cube.transform.position + sphere.transform.position) * 0.5f;
        else if (cube != null) initialTarget = cube.transform.position;
        else if (sphere != null) initialTarget = sphere.transform.position;
        target = initialTarget;
    }

    void Update()
    {
        HandleInput();

        // 帧率无关的平滑：1 - exp(-k·dt) 在任意帧率下收敛速度一致
        float k = 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime);
        yaw = Mathf.LerpAngle(yaw, goalYaw, k);
        pitch = Mathf.Lerp(pitch, goalPitch, k);
        distance = Mathf.Lerp(distance, goalDistance, k);
        target = Vector3.Lerp(target, pivot != null ? pivot.position : goalTarget, k);
        Apply();
    }

    /// <summary>只读右键 / 中键 / 滚轮 / R，绝不读左键，避免和胶布拖拽抢键。</summary>
    void HandleInput()
    {
        Vector3 mouse = Input.mousePosition;
        float dx = mouse.x - lastMouse.x;
        float dy = mouse.y - lastMouse.y;
        lastMouse = mouse;
        // Game 视图失焦再回来时鼠标会瞬移，丢掉这一帧的异常位移
        if (Mathf.Abs(dx) > Screen.width * 0.4f || Mathf.Abs(dy) > Screen.height * 0.4f) { dx = 0f; dy = 0f; }

        if (Input.GetMouseButtonDown(1)) orbiting = true;
        if (Input.GetMouseButtonUp(1)) orbiting = false;
        if (Input.GetMouseButtonDown(2)) panning = true;
        if (Input.GetMouseButtonUp(2)) panning = false;

        if (orbiting)
        {
            goalYaw += dx * rotateSpeed;
            goalPitch = Mathf.Clamp(goalPitch - dy * rotateSpeed, -85f, 85f);
        }
        else if (panning)
        {
            Quaternion rot = Quaternion.Euler(goalPitch, goalYaw, 0f);
            float scale = panSpeed * distance / Mathf.Max(1f, Screen.height);
            goalTarget -= (rot * Vector3.right * dx + rot * Vector3.up * dy) * scale;
        }

        float scroll = Input.mouseScrollDelta.y;
        if (!Input.GetKey(KeyCode.LeftControl) && !Input.GetKey(KeyCode.RightControl) && Mathf.Abs(scroll) > 0.01f)
            goalDistance = Mathf.Clamp(goalDistance * Mathf.Exp(-scroll * zoomSpeed), minDistance, maxDistance);

        if (Input.GetKeyDown(KeyCode.R)) ResetView();
    }

    void Apply()
    {
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);   // 无翻滚，Up 恒为世界 +Y
        transform.rotation = rot;
        transform.position = target - rot * Vector3.forward * distance;
    }

    /// <summary>R：平滑回到进入 Play 时的视角。</summary>
    public void ResetView()
    {
        goalYaw = startYaw;
        goalPitch = startPitch;
        goalDistance = startDistance;
        goalTarget = startTarget;
        Debug.Log("[Tape] 相机视角已复位");
    }

    /// <summary>先找规范名，再退回 Unity 默认名，重命名前后都能跑。</summary>
    static GameObject FindByName(string current, string legacy)
    {
        GameObject go = GameObject.Find(current);
        return go != null ? go : GameObject.Find(legacy);
    }
}
