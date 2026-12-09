using UnityEngine;

/// <summary>
/// 形状驱动：把“悬空浮动 / 卷曲 → 贴合进度 → 贴住细节 → 压弹 → 撕下预拉”全部写成顶点位置，
/// 再按最终几何重算法线。只读状态、不推进状态机。
/// </summary>
public partial class TapeDemoController
{
    void UpdateFreePose()
    {
        Matrix4x4 toWorld = transform.localToWorldMatrix;
        // 待机浮动：本地绕长度轴（Z）轻微倾斜 + 世界空间上下偏移
        Quaternion tilt = floatMotion != null ? Quaternion.Euler(0f, 0f, floatMotion.Tilt) : Quaternion.identity;
        Vector3 offset = floatMotion != null ? floatMotion.WorldOffset : Vector3.zero;
        for (int i = 0; i < baseVerts.Length; i++)
        {
            // 悬空卷曲：纯几何偏移场（局部 X），叠加在倾斜之前，与上下起伏互不干扰
            Vector3 curl = floatMotion != null
                ? floatMotion.CurlOffset(u[i], v[i], floatMotion.CurlWeight)
                : Vector3.zero;
            freeWorld[i] = toWorld.MultiplyPoint3x4(tilt * (baseVerts[i] + curl)) + offset;
        }
    }

    void Redraw()
    {
        // 贴住后的起伏：贴合末段渐入，贴住后保持，撕下开头 0.12s 内快速消失
        detail.amount = DetailAmount();
        // 末段压入：只用最后 12% 的时间，正弦进出，progress 到 1 时正好归零（不会跳）
        float press = 0f;
        if (overshootEnable && state == State.Adhering && progress > 1f - overshootPortion)
        {
            float k = (progress - (1f - overshootPortion)) / Mathf.Max(1e-4f, overshootPortion);
            press = overshootDepth * Mathf.Sin(Mathf.PI * k);
        }
        press = Mathf.Min(press, surfaceGap * 0.5f);   // 安全上限：最多压到 ε 的一半，绝不会穿模

        TapeShape.Apply(mesh, transform.worldToLocalMatrix, target, freeWorld,
                        u, v, localX, verts, surfaceGap, rampLength, progress,
                        liftAngle, flyOffset, length, width, press, detail);
        // 位置写完之后按几何重算法线：卷曲、贴合、撕起的明暗才会跟着形状变化
        TapeNormals.Apply(verts, tris, normalOffsets, normalList, normals);
        mesh.normals = normals;
    }

    /// <summary>贴住后细节的出现权重：贴合末段渐入、贴住保持、撕下开头 0.12s 消失。</summary>
    float DetailAmount()
    {
        if (state == State.Adhering)
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((progress - 0.6f) / 0.4f));
        if (state == State.Adhered) return 1f;
        if (state == State.Detaching)
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(timer / 0.12f));
        return 0f;
    }
}
