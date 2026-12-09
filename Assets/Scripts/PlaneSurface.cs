using UnityEngine;

/// <summary>
/// 平面目标：Cube 上离胶布最近的那个面。u 沿面内一条切向走，v 沿另一条切向走。
/// </summary>
public class PlaneSurface : ITapeSurface
{
    Vector3 center;      // 胶布条带的中心（贴面位置）
    Vector3 normal;
    Vector3 lengthDir;   // 长度方向（切平面内）
    Vector3 widthDir;    // 宽度方向（切平面内）
    float length;
    float width;

    public float Length { get { return length; } }

    /// <summary>probe：胶布当前位置，用来决定贴在面内的哪一块。</summary>
    public void Setup(Transform cube, Vector3 probe, Vector3 tangentHint, float stripLength, float stripWidth)
    {
        length = stripLength;
        width = stripWidth;

        BoxCollider box = cube.GetComponent<BoxCollider>();
        Vector3 half = box != null ? box.size * 0.5f : Vector3.one * 0.5f;
        Vector3 origin = box != null ? box.center : Vector3.zero;
        Vector3 local = cube.InverseTransformPoint(probe) - origin;
        // Coordinates and extents must both be in local space; scaling happens once.
        float rx = Mathf.Abs(local.x) / Mathf.Max(half.x, 1e-4f);
        float ry = Mathf.Abs(local.y) / Mathf.Max(half.y, 1e-4f);
        float rz = Mathf.Abs(local.z) / Mathf.Max(half.z, 1e-4f);
        int axis = rx >= ry && rx >= rz ? 0 : (ry >= rz ? 1 : 2);
        Vector3 nLocal = Vector3.zero;
        nLocal[axis] = local[axis] >= 0f ? 1f : -1f;
        normal = cube.localToWorldMatrix.inverse.transpose.MultiplyVector(nLocal).normalized;
        Vector3 faceCenter = cube.TransformPoint(origin + Vector3.Scale(nLocal, half));

        // 长度方向：取“相机水平方向”在该面上的投影 → 屏幕上看起来是横贴的
        lengthDir = Vector3.ProjectOnPlane(tangentHint, normal);
        if (lengthDir.sqrMagnitude < 0.02f) lengthDir = Vector3.ProjectOnPlane(Vector3.forward, normal);
        if (lengthDir.sqrMagnitude < 0.02f) lengthDir = Vector3.ProjectOnPlane(Vector3.right, normal);
        lengthDir.Normalize();
        widthDir = Vector3.Cross(normal, lengthDir).normalized;

        // Reserve each corner's footprint in both face axes, including rotated strips.
        Vector3 dl = cube.InverseTransformVector(lengthDir);
        Vector3 dw = cube.InverseTransformVector(widthDir);
        Vector3 anchor = local;
        for (int k = 0; k < 3; k++)
        {
            if (k == axis) { anchor[k] = nLocal[k] * half[k]; continue; }
            float reserve = Mathf.Abs(dl[k]) * length * 0.5f + Mathf.Abs(dw[k]) * width * 0.5f;
            float room = Mathf.Max(0f, half[k] - reserve);
            anchor[k] = Mathf.Clamp(anchor[k], -room, room);
        }
        center = cube.TransformPoint(origin + anchor);
    }

    public float DistanceTo(Vector3 worldPoint)
    {
        Vector3 p = worldPoint - center;
        float n = Vector3.Dot(p, normal);
        float dl = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(p, lengthDir)) - length * 0.5f);
        float dw = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(p, widthDir)) - width * 0.5f);
        return Mathf.Sqrt(n * n + dl * dl + dw * dw);
    }

    /// <summary>返回精确落在平面上的点；离面净距由 TapeShape 统一加。</summary>
    public void Sample(float u, float v, out Vector3 position, out Vector3 normalOut)
    {
        position = center + lengthDir * ((u - 0.5f) * length) + widthDir * ((v - 0.5f) * width);
        normalOut = normal;
    }
}
