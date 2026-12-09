using UnityEngine;

/// <summary>
/// 按几何重算法线：顶点已经按“面组”分裂（顶面 / 底面 / 两条侧壁 / 两个端头各用一份顶点），
/// 所以每个顶点只平均自己所属的面法线 —— 顶面内部平滑，顶面与侧壁交界保持硬边，
/// 不需要额外的平滑组标记。面积加权（叉积长度正比于两倍面积），开销够小。
/// </summary>
public static class TapeNormals
{
    /// <summary>预计算“顶点 → 所属三角形”的 CSR 邻接表，只在 Awake 建一次。</summary>
    public static void Prepare(int[] tris, int vertexCount, out int[] offsets, out int[] list)
    {
        offsets = new int[vertexCount + 1];
        for (int i = 0; i < tris.Length; i++) offsets[tris[i] + 1]++;
        for (int i = 0; i < vertexCount; i++) offsets[i + 1] += offsets[i];

        list = new int[tris.Length];
        int[] cursor = new int[vertexCount];
        for (int i = 0; i < vertexCount; i++) cursor[i] = offsets[i];
        for (int t = 0; t < tris.Length; t += 3)
        {
            list[cursor[tris[t]]++] = t;
            list[cursor[tris[t + 1]]++] = t;
            list[cursor[tris[t + 2]]++] = t;
        }
    }

    /// <summary>
    /// 按当前顶点位置重算法线（局部空间）。只在网格形状真正变化的那一帧调用。
    /// </summary>
    public static void Apply(Vector3[] verts, int[] tris, int[] offsets, int[] list, Vector3[] normals)
    {
        for (int vIndex = 0; vIndex < verts.Length; vIndex++)
        {
            Vector3 sum = Vector3.zero;
            for (int k = offsets[vIndex]; k < offsets[vIndex + 1]; k++)
            {
                int t = list[k];
                Vector3 a = verts[tris[t]];
                Vector3 b = verts[tris[t + 1]];
                Vector3 c = verts[tris[t + 2]];
                sum += Vector3.Cross(b - a, c - a);   // 长度 ∝ 2×三角形面积，天然面积加权
            }
            // 退化三角形（撕下时两端几乎重合）保留上一帧法线，避免 NaN / 全黑
            if (sum.sqrMagnitude > 1e-14f) normals[vIndex] = sum.normalized;
        }
    }
}
