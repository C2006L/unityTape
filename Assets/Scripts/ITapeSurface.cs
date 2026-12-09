using UnityEngine;

/// <summary>
/// 贴合目标的统一接口：不管贴平面还是球面，都只问它「u,v 处的表面点和法线」。
/// </summary>
public interface ITapeSurface
{
    /// <summary>胶布沿表面贴合的总长度（世界单位）。</summary>
    float Length { get; }

    /// <summary>胶布当前位置到这块表面的最近距离，用于选目标。</summary>
    float DistanceTo(Vector3 worldPoint);

    /// <summary>u/v 都是 0~1；返回表面上的世界坐标点与外法线。</summary>
    void Sample(float u, float v, out Vector3 position, out Vector3 normal);
}
