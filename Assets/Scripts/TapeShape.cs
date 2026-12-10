using UnityEngine;

/// <summary>
/// 唯一的顶点算法：每个顶点从「悬空世界位姿」平移到「表面点 + 法线 × (ε + 厚度)」，
/// 用 u 决定贴合先后（从左往右扫），再沿法线叠上撕起量、离面距离、末段压入与贴住后的小起伏。
/// 只负责位置；法线由 TapeNormals 按最终几何重算，所以卷曲后明暗会跟着曲率走。
/// </summary>
public static class TapeShape
{
    public static void Apply(Mesh mesh, Matrix4x4 worldToLocal, ITapeSurface surface,
                             Vector3[] freeWorld, float[] u, float[] v, float[] localX, Vector3[] verts,
                             float surfaceGap, float ramp, float progress,
                             float liftAngleDeg, float flyOffset, float length, float width,
                             float pressDepth, TapeDetail detail, int[] cachedTriangles = null)
    {
        // 还没开始贴：原样画悬空形状（拖动时就是这一帧的位姿，卷曲已经烘进 freeWorld）
        if (surface == null || progress <= 0f)
        {
            for (int i = 0; i < verts.Length; i++)
                verts[i] = worldToLocal.MultiplyPoint3x4(freeWorld[i]);
            mesh.vertices = verts;
            return;
        }

        float sin = Mathf.Sin(liftAngleDeg * Mathf.Deg2Rad);
        // 两端各留过渡带：progress=0 全悬空，progress=1 全贴合
        float front = Mathf.Lerp(-ramp, 1f + ramp, progress);

        for (int i = 0; i < verts.Length; i++)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((front - u[i]) / Mathf.Max(0.001f, ramp)));   // 1=已贴面，0=还悬空
            Vector3 p;
            Vector3 n;
            surface.Sample(u[i], v[i], out p, out n);

            // 撕下：左端（u=0）抬得最多，右端仍贴面，形成“边缘先离开曲面”
            float peelFront = Mathf.Clamp01(liftAngleDeg / 55f);
            float peel = sin * Mathf.Max(0f, peelFront - u[i]) * length;
            // 贴住后的小起伏（边缘微翘 / 褶皱）：按该顶点的贴合程度 k 淡入，未贴到的部分不受影响
            float lift = detail.Offset(u[i], v[i], length, width) * k;
            // 贴合点 = 表面点 + 法线 × (净距 ε + 自身厚度 + 离面距离 + 撕起量 - 末段压入 + 起伏)
            Vector3 stick = p + n * (surfaceGap + localX[i] + flyOffset + peel - pressDepth * k + lift);
            verts[i] = worldToLocal.MultiplyPoint3x4(Vector3.Lerp(freeWorld[i], stick, k));
        }

        PlaneSurface box = surface as PlaneSurface;
        if(box!=null)box.ConstrainMesh(verts,worldToLocal,cachedTriangles??mesh.triangles);
        mesh.vertices = verts;
    }
}
