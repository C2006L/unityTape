using UnityEngine;

/// <summary>
/// 造一条有厚度的胶布网格：长度沿 +Z、宽度沿 +Y、厚度沿 +X。
/// 顶层（bottomX + thickness）是贴图正面，底层（bottomX）朝向表面，四周带窄侧壁和两个端头。
/// 端部两列顶点按固定种子向内缩 tear（1–3mm），悬空和贴附状态都保留锯齿轮廓；
/// 只改这两列自己的 u，中间 UV 保持均匀，贴图平铺不受影响。
/// </summary>
public static class TapeStripMesh
{
    public const int SegLength = 96;   // 沿长度方向的分段
    public const int SegWidth = 24;     // 宽度方向 25 列顶点，匹配表面碰撞网格
    public const int TearSeed = 20261107;   // 固定种子：每次 Play 的端部形状完全一致

    public static Mesh Build(float length, float width, float bottomX,
                             float thickness = 0.0005f, float tear = 0.002f)
    {
        int nx = SegLength + 1;
        int ny = SegWidth + 1;
        int grid = nx * ny;               // 一层正/背面的顶点数
        int wall = nx * 2;                // 一条长侧壁的顶点数
        int cap = ny * 2;                 // 一个端头的顶点数
        int total = grid * 2 + wall * 2 + cap * 2;

        Vector3[] verts = new Vector3[total];
        Vector2[] uvs = new Vector2[total];
        Vector3[] nrms = new Vector3[total];

        float[] jitter = new float[ny];   // 端部每个宽度位置的内缩量（0..tear）
        for (int j = 0; j < ny; j++) jitter[j] = Hash(j) * tear;

        float xb = bottomX;
        float xt = bottomX + thickness;

        // ---------- 正面（+X）与背面（-X） ----------
        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < ny; j++)
            {
                float u = ColumnU(i, jitter[j], length);
                float v = j / (float)SegWidth;
                int k = i * ny + j;
                verts[k] = new Vector3(xt, (v - 0.5f) * width, (u - 0.5f) * length);
                verts[grid + k] = new Vector3(xb, verts[k].y, verts[k].z);
                uvs[k] = uvs[grid + k] = new Vector2(u, v);
                nrms[k] = Vector3.right;
                nrms[grid + k] = Vector3.left;
            }
        }

        // ---------- 两条长侧壁 ----------
        int w0 = 2 * grid;                // j = 0 侧（法线 -Y）
        int w1 = w0 + wall;               // j = ny-1 侧（法线 +Y）
        for (int i = 0; i < nx; i++)
        {
            float u0 = ColumnU(i, jitter[0], length);
            float u1 = ColumnU(i, jitter[ny - 1], length);
            int k0 = i * ny;
            int k1 = i * ny + ny - 1;
            verts[w0 + i * 2] = verts[k0];
            verts[w0 + i * 2 + 1] = verts[grid + k0];
            verts[w1 + i * 2] = verts[k1];
            verts[w1 + i * 2 + 1] = verts[grid + k1];
            uvs[w0 + i * 2] = uvs[w0 + i * 2 + 1] = new Vector2(u0, 0f);
            uvs[w1 + i * 2] = uvs[w1 + i * 2 + 1] = new Vector2(u1, 1f);
            nrms[w0 + i * 2] = nrms[w0 + i * 2 + 1] = Vector3.down;
            nrms[w1 + i * 2] = nrms[w1 + i * 2 + 1] = Vector3.up;
        }

        // ---------- 两个端头 ----------
        int c0 = w0 + wall * 2;           // i = 0 端（法线 -Z）
        int c1 = c0 + cap;                // i = nx-1 端（法线 +Z）
        for (int j = 0; j < ny; j++)
        {
            float u0 = ColumnU(0, jitter[j], length);
            float u1 = ColumnU(nx - 1, jitter[j], length);
            int k0 = j;
            int k1 = (nx - 1) * ny + j;
            verts[c0 + j * 2] = verts[k0];
            verts[c0 + j * 2 + 1] = verts[grid + k0];
            verts[c1 + j * 2] = verts[k1];
            verts[c1 + j * 2 + 1] = verts[grid + k1];
            uvs[c0 + j * 2] = uvs[c0 + j * 2 + 1] = new Vector2(u0, j / (float)SegWidth);
            uvs[c1 + j * 2] = uvs[c1 + j * 2 + 1] = new Vector2(u1, j / (float)SegWidth);
            nrms[c0 + j * 2] = nrms[c0 + j * 2 + 1] = Vector3.back;
            nrms[c1 + j * 2] = nrms[c1 + j * 2 + 1] = Vector3.forward;
        }

        // ---------- 三角形（Cull Off，主要靠上面设置的每面法线出光影） ----------
        int quadCount = SegLength * SegWidth * 2        // 正面 + 背面
                      + SegLength * 2                   // 两条侧壁
                      + SegWidth * 2;                   // 两个端头
        int[] tris = new int[quadCount * 6];
        int t = 0;
        for (int i = 0; i < SegLength; i++)
        {
            for (int j = 0; j < SegWidth; j++)
            {
                int a = i * ny + j;
                int b = a + 1;
                int c = (i + 1) * ny + j;
                int d = c + 1;
                // 绕序决定叉积法线的朝向：正面 +X、背面 -X、两侧 ±Y、两端 ∓Z
                Quad(tris, ref t, a, b, c, d);                                // 正面 +X
                QuadRev(tris, ref t, grid + a, grid + b, grid + c, grid + d);  // 背面 -X
                if (j == 0)
                    QuadRev(tris, ref t, w0 + i * 2, w0 + i * 2 + 1, w0 + (i + 1) * 2, w0 + (i + 1) * 2 + 1);  // -Y 侧
                if (j == SegWidth - 1)
                    Quad(tris, ref t, w1 + i * 2, w1 + i * 2 + 1, w1 + (i + 1) * 2, w1 + (i + 1) * 2 + 1);      // +Y 侧
            }
            if (i == 0)
                for (int j = 0; j < SegWidth; j++)
                    Quad(tris, ref t, c0 + j * 2, c0 + j * 2 + 1, c0 + (j + 1) * 2, c0 + (j + 1) * 2 + 1);     // -Z 端
            if (i == SegLength - 1)
                for (int j = 0; j < SegWidth; j++)
                    QuadRev(tris, ref t, c1 + j * 2, c1 + j * 2 + 1, c1 + (j + 1) * 2, c1 + (j + 1) * 2 + 1);  // +Z 端
        }

        Mesh mesh = new Mesh();
        mesh.name = "TapeStrip";
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.normals = nrms;
        // 贴到球面时胶布可能离 Tape 物体很远，给一个足够大的固定包围盒，避免被视锥裁剪
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(6f, 6f, 6f));
        return mesh;
    }

    /// <summary>第 i 列的 u；两端各列按 jitter 向内缩（只缩不伸，长度不变）。</summary>
    static float ColumnU(int i, float jitter, float length)
    {
        if (i == 0) return jitter / length;
        if (i == SegLength) return 1f - jitter / length;
        return i / (float)SegLength;
    }

    static void Quad(int[] tris, ref int t, int a, int b, int c, int d)
    {
        tris[t++] = a; tris[t++] = b; tris[t++] = c;
        tris[t++] = b; tris[t++] = d; tris[t++] = c;
    }

    /// <summary>反绕序：让叉积法线指向另一侧（背面 / 内法线朝外的面用这个）。</summary>
    static void QuadRev(int[] tris, ref int t, int a, int b, int c, int d)
    {
        tris[t++] = a; tris[t++] = c; tris[t++] = b;
        tris[t++] = b; tris[t++] = c; tris[t++] = d;
    }

    /// <summary>固定种子的确定性哈希（0..1），不碰 UnityEngine.Random 的全局状态。</summary>
    static float Hash(int j)
    {
        int h = (j + 1) * 73856093 ^ TearSeed;
        h = (h ^ (h >> 13)) * 1274126177;
        return (h & 0x7fffffff) / (float)0x7fffffff;
    }
}
