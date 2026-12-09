using UnityEngine;

/// <summary>
/// 目标选择与描边：在平面 / 球面 / 任意网格三类表面里选更近的一个，
/// 支持手动切换、「切换物体」循环与三色高亮。
/// </summary>
public partial class TapeDemoController
{
    bool warnedInvalidTarget;
    float nextMeshRefresh;

    /// <summary>选更近的表面；都超过阈值时清空目标并返回 false（保持悬空）。</summary>
    bool RefreshTarget()
    {
        Vector3 probe = placementLocked ? placementPoint + placementNormal * 0.0001f : transform.position;
        // 长度方向优先跟随用户当前拿的朝向：水平拿着贴就是横贴，不再被表面 UV 拽歪
        Vector3 hint = placementLocked ? placementTangent : transform.forward;
        if (hint.sqrMagnitude < 1e-6f) hint = viewCamera != null ? viewCamera.transform.right : Vector3.right;

        float dp = float.MaxValue;
        float ds = float.MaxValue;
        float dm = float.MaxValue;

        if (cubeSurface != null)
        {
            plane.Setup(cubeSurface, probe, hint, length, width);
            dp = plane.DistanceTo(probe);
        }
        if (sphereSurface != null)
        {
            ball.Setup(sphereSurface, probe, hint, length, width);
            ds = ball.DistanceTo(probe);
        }
        if (meshSurface != null)
        {
            MeshCollider mc = meshSurface.GetComponentInChildren<MeshCollider>();
            if (mc != null)
            {
                // 不规则目标离得远时不重建采样网格，避免拖动时白白做几百次射线
                float boundsDist = Mathf.Sqrt(mc.bounds.SqrDistance(probe));
                bool need = (manualTarget && selectedIndex == 2) || boundsDist <= attachThreshold;
                if (need && (placementLocked || Time.unscaledTime >= nextMeshRefresh))
                {
                    nextMeshRefresh = Time.unscaledTime + 0.12f;
                    irregular.segU = Mathf.Clamp(meshSegU, 8, 128);
                    irregular.segV = Mathf.Clamp(meshSegV, 2, 24);
                    irregular.cacheMove = Mathf.Clamp(meshCacheMove, 0.005f, 0.05f);
                    irregular.repairEnable = meshRepairEnable;
                    irregular.cellFixEnable = meshCellFixEnable;
                    irregular.clearanceEnable = meshClearanceEnable;
                    irregular.Setup(meshSurface, probe, hint, length, width);
                    dm = irregular.IsValid ? irregular.DistanceTo(probe) : float.MaxValue;
                }
                else if (need && irregular.IsValid) dm = irregular.DistanceTo(probe);
            }
        }

        if (manualTarget)
        {
            ITapeSurface chosen = SurfaceAt(selectedIndex);
            if (chosen != null)
            {
                target = chosen;
                warnedInvalidTarget = false;
                return true;
            }
            if (selectedIndex == 2) { target = null; return false; }
            // 选中的网格没有 MeshCollider 或找不到表面：退回就近选择，避免「粘贴」点了没反应
            if (!warnedInvalidTarget)
            {
                Debug.LogWarning("[Tape] 选中的目标不可用（检查 MeshCollider / 网格是否为空），改为就近选择。");
                warnedInvalidTarget = true;
            }
        }

        ITapeSurface bestSurface = null;
        float best = float.MaxValue;

        if (cubeSurface != null) { best = dp; bestSurface = plane; }
        if (sphereSurface != null && ds < best) { best = ds; bestSurface = ball; }
        if (meshSurface != null && irregular.IsValid && dm < best) { best = dm; bestSurface = irregular; }

        if (bestSurface == null || best > attachThreshold)
        {
            target = null;
            return false;
        }

        target = bestSurface;
        if (manualTarget) selectedIndex = IndexOf(bestSurface);
        return true;
    }

    /// <summary>按钮「切换物体」：在立方体 / 球体 / 不规则网格之间循环，并点亮对应描边。</summary>
    public void SwitchTarget()
    {
        if (!CanSwitchTarget) return;
        if (!drivingInternally) StopAutoDemo();   // 手动点按钮 → 立刻打断演示

        int current = manualTarget ? selectedIndex : IndexOf(target);
        if (!manualTarget && target == null) current = -1;   // 自动且未靠近：从第一个可用目标开始

        int next = NextIndex(current);
        if (next < 0)
        {
            Debug.LogWarning("[Tape] 场景里没有可用的贴合目标。");
            return;
        }

        if (state == State.Floating) ReleasePlacement();
        selectedIndex = next;
        manualTarget = true;
        RefreshTarget();
        UpdateHighlight();
        Debug.Log("[Tape] 当前目标 → " + CurrentTargetName + "（手动选择，粘贴会贴到它）");
    }

    /// <summary>演示模式用：直接选中 0=立方体 / 1=球体 / 2=不规则网格。</summary>
    public void SelectTarget(int index)
    {
        if (!CanSwitchTarget) return;
        if (state == State.Floating) ReleasePlacement();
        manualTarget = true;
        selectedIndex = Mathf.Clamp(index, 0, 2);
        RefreshTarget();
        UpdateHighlight();
        Debug.Log("[Tape] 当前目标 → " + CurrentTargetName + "（直接选择）");
    }

    /// <summary>状态文字用：手动时只说选中的，自动时说明就近吸附到谁。</summary>
    public string CurrentTargetName
    {
        get
        {
            if (manualTarget) return TargetName(selectedIndex);
            if (target == null) return "自动（未靠近）";
            return "自动（" + TargetName(IndexOf(target)) + "）";
        }
    }

    /// <summary>日志用：当前真正贴住/将要贴住的表面描述。</summary>
    public string TargetDescription
    {
        get
        {
            if (target == plane) return "Cube 平面";
            if (target == ball) return "Sphere 球面";
            if (target == irregular) return "不规则网格" +
                (meshSurface != null ? "（" + meshSurface.name + "）" : "");
            return "未选中目标";
        }
    }

    /// <summary>用目标面的法线 + 切向重建朝向：局部 +Z 沿切线、+Y 沿副切线。</summary>
    void AlignToSurface()
    {
        if (target == null) return;
        Vector3 p0, n0, p1, n1;
        target.Sample(0.5f, 0.5f, out p0, out n0);
        target.Sample(0.55f, 0.5f, out p1, out n1);

        // 优先保持用户当前的长度朝向（水平拿着贴 → 横贴）；只有与法线几乎平行时才退回表面 u 方向
        Vector3 tangent = Vector3.ProjectOnPlane(transform.forward, n0);
        if (tangent.sqrMagnitude < 0.04f) tangent = Vector3.ProjectOnPlane(p1 - p0, n0);
        if (tangent.sqrMagnitude < 1e-8f) tangent = Vector3.ProjectOnPlane(Vector3.forward, n0);
        tangent.Normalize();
        // 网格约定：局部 +Z = 长度、+Y = 宽度、+X = 厚度（法线）
        // LookRotation(切线, 切线×法线) → 局部 +Z=切线、+X=外法线
        Vector3 up = Vector3.Cross(tangent, n0);
        transform.rotation = Quaternion.LookRotation(tangent, up);
        Debug.Log("[Tape] 朝向已按表面重建：法线 " + n0.ToString("F2") + "，切向 " + tangent.ToString("F2"));
    }

    void UpdateHighlight()
    {
        bool attached = state == State.Adhered || (state == State.Adhering && progress > 0.55f);
        bool hint = state == State.Floating && dragHint && target != null;   // 拖动时靠近就亮描边
        bool chosen = manualTarget && state == State.Floating;              // 手动选中的目标常亮

        if (attached)
        {
            // 贴住时只亮真正贴住的那个面（中途点「切换物体」也不会串）
            ShowOutline(cubeHighlight, attachedSurface == (ITapeSurface)plane, false, false);
            ShowOutline(sphereHighlight, attachedSurface == (ITapeSurface)ball, false, false);
            ShowOutline(meshHighlight, attachedSurface == (ITapeSurface)irregular, false, false);
            return;
        }

        bool on = hint || chosen;
        ShowOutline(cubeHighlight, on && target == (ITapeSurface)plane, hint, chosen && !hint);
        ShowOutline(sphereHighlight, on && target == (ITapeSurface)ball, hint, chosen && !hint);
        ShowOutline(meshHighlight, on && target == (ITapeSurface)irregular, hint, chosen && !hint);
    }

    static void ShowOutline(Outline outline, bool on, bool hint, bool chosen)
    {
        if (outline == null) return;
        if (outline.enabled != on) outline.enabled = on;
        if (!on) return;
        Color c = hint ? new Color(1f, 0.8f, 0.42f, 1f)
                : chosen ? new Color(0.55f, 0.74f, 0.9f, 1f)   // 手动选中：淡蓝，便于和贴住时的橙色区分
                : new Color(0.78f, 0.47f, 0.24f, 1f);
        if (outline.OutlineColor != c) outline.OutlineColor = c;
    }

    /// <summary>按索引取表面；索引 2 在不规则网格无效时返回 null。</summary>
    ITapeSurface SurfaceAt(int index)
    {
        if (index == 0) return cubeSurface != null ? (ITapeSurface)plane : null;
        if (index == 1) return sphereSurface != null ? (ITapeSurface)ball : null;
        if (index == 2) return meshSurface != null && irregular.IsValid ? (ITapeSurface)irregular : null;
        return null;
    }

    int IndexOf(ITapeSurface surface)
    {
        if (surface == null) return -1;
        if (surface == (ITapeSurface)plane) return 0;
        if (surface == (ITapeSurface)ball) return 1;
        if (surface == (ITapeSurface)irregular) return 2;
        return -1;
    }

    /// <summary>从 from 开始找下一个可用目标；没有则返回 -1。</summary>
    int NextIndex(int from)
    {
        for (int step = 1; step <= 3; step++)
        {
            int i = ((from + step) % 3 + 3) % 3;
            if (i == 0 && cubeSurface == null) continue;
            if (i == 1 && sphereSurface == null) continue;
            if (i == 2 && (meshSurface == null || meshSurface.GetComponentInChildren<MeshCollider>() == null)) continue;
            return i;
        }
        return -1;
    }

    static string TargetName(int index)
    {
        if (index == 0) return "立方体";
        if (index == 1) return "球体";
        return "不规则网格";
    }

    /// <summary>判断碰撞体是不是三个贴合目标之一（Ctrl+点击定位时用）。</summary>
    public bool IsPasteTarget(Collider c)
    {
        if (c == null) return false;
        return BelongsTo(c.transform, cubeSurface) ||
               BelongsTo(c.transform, sphereSurface) ||
               BelongsTo(c.transform, meshSurface);
    }

    static bool BelongsTo(Transform t, Transform root)
    {
        return root != null && (t == root || t.IsChildOf(root));
    }

    /// <summary>先找规范名，再退回 Unity 默认名，重命名前后都能跑。</summary>
    static GameObject FindByName(string current, string legacy)
    {
        GameObject go = GameObject.Find(current);
        return go != null ? go : GameObject.Find(legacy);
    }
}
