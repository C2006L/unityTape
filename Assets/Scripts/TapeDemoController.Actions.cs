using UnityEngine;

/// <summary>
/// 对外接口：按钮 OnClick / 拖动控制器调用的公开方法。全部保留原方法名与签名。
/// 手动调用会立刻打断演示（内部演示自己调用时用 drivingInternally 跳过这一步）。
/// </summary>
public partial class TapeDemoController
{
    bool suppressPastePoint;   // AdhereAt / AdhereAtUV 自己指定了坐标时，不再被 pastePoint 覆盖

    public void AdhereTape()
    {
        if (!CanPaste) return;
        SetDragHint(false);
        if (!drivingInternally) StopAutoDemo();

        // 指定粘贴坐标：点「粘贴」前先把胶布中心移到这个位置，再按正常流程吸附
        if (usePastePoint && !suppressPastePoint)
        {
            ReleasePlacement();
            transform.position = pastePoint;
        }

        nextMeshRefresh = 0f;
        if (!placementLocked) irregular.ClearAnchor();
        if (!RefreshTarget())
        {
            Debug.LogWarning("[Tape] 无法贴合：" + (manualTarget && selectedIndex == 2
                ? irregular.FailureReason : "请靠近目标，或按住 Ctrl 指向表面定位"));
            return;
        }

        rotationBeforePaste = transform.rotation;   // 记住用户拿的朝向，撕下时还原
        hasRotationBeforePaste = true;

        UpdateFreePose();      // 先把当前悬空形状冻结成世界坐标，再改朝向，避免起点跳一下
        AlignToSurface();
        // Begin above the same surface chart, so intermediate interpolation cannot
        // take a straight shortcut through a convex object. Alpha starts at zero.
        for (int i = 0; i < freeWorld.Length; i++)
        {
            Vector3 p, n; target.Sample(u[i], v[i], out p, out n);
            freeWorld[i] = p + n * (surfaceGap + localX[i] + 0.025f + 0.05f * u[i]);
        }
        attachedSurface = target;   // 记录真正贴住的面，供描边使用

        if (target == (ITapeSurface)irregular)
            Debug.Log("[Tape] 不规则表面：三角形校正顶点 " + irregular.LastLiftedPoints +
                "，最大外抬 " + (irregular.LastMaxLift * 1000f).ToString("F2") +
                " mm，锚点 " + irregular.AnchorPosition.ToString("F4"));

        hiddenAfterDetach = false;
        timer = 0f; progress = 0f; liftAngle = 0f; flyOffset = 0f;
        // 验收要求「从透明状态淡入」：起点 alpha=0，Adhering 里用 0.25s 淡入
        alpha = adhereFadeEnable ? 0f : 1f;
        state = State.Adhering;
        if (materialSwitcher != null) materialSwitcher.SetAlpha(alpha);
        Redraw();
        Debug.Log("[Tape] 开始贴合：" + TargetDescription + "，净距 " + surfaceGap + " 米" +
                  (adhereFadeEnable ? "，淡入 " + adhereFadeDuration + "s" : "（未启用淡入）"));
    }

    public void DetachTape()
    {
        if (!CanDetach) return;
        if (!drivingInternally) StopAutoDemo();
        timer = 0f; progress = 1f; liftAngle = 0f; flyOffset = 0f; alpha = 1f;
        state = State.Detaching;
        Redraw();
    }

    public void CycleMaterial()
    {
        if (!drivingInternally) StopAutoDemo();
        if (materialSwitcher != null) materialSwitcher.Cycle();
    }

    /// <summary>拖动控制器调用：松手要清掉提示。</summary>
    public void SetDragHint(bool on)
    {
        if (on && !CanDrag) return;
        if (on && !drivingInternally) StopAutoDemo();
        dragHint = on;
        if (floatMotion != null) floatMotion.SetHeld(on);
        if (on)
        {
            hiddenAfterDetach = false;
            ReleasePlacement();
        }
    }

    /// <summary>把胶布摆成「标准水平」：长度轴水平、正面朝向相机。只在悬空状态生效。</summary>
    public void LevelTape()
    {
        if (state != State.Floating) return;

        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (fwd.sqrMagnitude < 1e-4f)
            fwd = Vector3.ProjectOnPlane(viewCamera != null ? viewCamera.transform.right : Vector3.right, Vector3.up);
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
        fwd.Normalize();

        Vector3 face = viewCamera != null ? -viewCamera.transform.forward : Vector3.up;
        Vector3 up = Vector3.Cross(fwd, face);
        if (up.sqrMagnitude < 1e-4f) up = Vector3.Cross(fwd, Vector3.up);
        transform.rotation = Quaternion.LookRotation(fwd, up);

        UpdateFreePose();
        Redraw();
        Debug.Log("[Tape] 角度已校正为水平：长度方向 " + fwd.ToString("F2"));
    }

    /// <summary>把胶布移动到一个世界坐标（只允许悬空状态），用于“指定粘贴位置”。</summary>
    public void MoveTo(Vector3 worldPoint)
    {
        if (state != State.Floating) return;
        ReleasePlacement();
        hiddenAfterDetach = false;
        transform.position = worldPoint;
        UpdateFreePose();
        Redraw();
    }

    /// <summary>在指定世界坐标处粘贴：先移动，再走正常吸附流程（已贴住时会先回到悬空）。</summary>
    public void AdhereAt(Vector3 worldPoint)
    {
        if (IsAnimating) return;
        if (state != State.Floating) ResetToFloating();   // 已贴住/动画中 → 立即回到悬空，允许改贴别处
        placementLocked = false;
        irregular.ClearAnchor();
        MoveTo(worldPoint);
        suppressPastePoint = true;
        AdhereTape();
        suppressPastePoint = false;
    }

    /// <summary>按「目标 + 表面参数」精确粘贴：u 沿长度、v 沿宽度，都是 0~1。</summary>
    public void AdhereAtUV(int index, float u, float v)
    {
        if (state != State.Floating) return;
        SelectTarget(index);
        if (target == null)
        {
            Debug.LogWarning("[Tape] AdhereAtUV：目标不可用，检查 MeshCollider / 网格是否为空。");
            return;
        }

        Vector3 p, n;
        target.Sample(Mathf.Clamp01(u), Mathf.Clamp01(v), out p, out n);
        transform.position = p + n * Mathf.Max(0.02f, surfaceGap + 0.01f);
        UpdateFreePose();

        suppressPastePoint = true;
        AdhereTape();
        suppressPastePoint = false;

        Debug.Log("[Tape] 精确定位粘贴：目标 " + CurrentTargetName +
                  "，uv=(" + u.ToString("F2") + ", " + v.ToString("F2") + ")");
    }
}
