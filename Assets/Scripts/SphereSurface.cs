using UnityEngine;

/// <summary>
/// 球面目标：以球心为中心，用「沿大圆的弧长」做参数，把整条胶布吸附到半径 R 的球面上。
/// u 方向走大圆（长度），v 方向在球面上横向偏移。
/// </summary>
public class SphereSurface : ITapeSurface
{
    Vector3 center;
    float radius;
    Vector3 n0;                     // 起始点的外法线
    Vector3 t0;                     // 长度方向（切平面内）
    Vector3 b0;                     // 宽度方向（切平面内）
    float length;
    float width;

    public float Length { get { return length; } }

    public void Setup(Transform sphere, Vector3 probe, Vector3 tangentHint, float stripLength, float stripWidth)
    {
        length = stripLength;
        width = stripWidth;
        center = sphere.position;
        radius = Mathf.Max(Mathf.Abs(sphere.lossyScale.x),
                   Mathf.Max(Mathf.Abs(sphere.lossyScale.y), Mathf.Abs(sphere.lossyScale.z))) * 0.5f;
        if (radius < 1e-3f) radius = 0.5f;

        Vector3 dir = probe - center;
        if (dir.sqrMagnitude < 1e-6f) dir = Vector3.right;
        n0 = dir.normalized;

        // 长度方向取“相机水平方向”在切平面上的投影，保证图案方向稳定、看起来横贴
        t0 = Vector3.ProjectOnPlane(tangentHint, n0);
        if (t0.sqrMagnitude < 0.02f) t0 = Vector3.ProjectOnPlane(Vector3.forward, n0);
        if (t0.sqrMagnitude < 0.02f) t0 = Vector3.ProjectOnPlane(Vector3.right, n0);
        t0.Normalize();
        b0 = Vector3.Cross(n0, t0).normalized;
    }

    public float DistanceTo(Vector3 worldPoint)
    {
        return Mathf.Abs(Vector3.Distance(worldPoint, center) - radius);
    }

    /// <summary>返回精确落在球面上的点；离面净距由 TapeShape 统一加。</summary>
    public void Sample(float u, float v, out Vector3 position, out Vector3 normal)
    {
        // s：沿表面的弧长 → 圆心角 θ；横向同理用弧长 / 半径
        float theta = ((u - 0.5f) * length) / radius;
        float phi = ((v - 0.5f) * width) / radius;

        Vector3 n1 = n0 * Mathf.Cos(theta) + t0 * Mathf.Sin(theta);
        Vector3 n2 = n1 * Mathf.Cos(phi) + b0 * Mathf.Sin(phi);

        position = center + n2 * radius;
        normal = n2;
    }
}
