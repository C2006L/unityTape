using UnityEngine;

/// <summary>
/// 贴住后的“小不完美”：两侧长边微翘、端部翘起、宽度方向低频褶皱。
/// 全部是沿表面法线（局部 X）的向外偏移，且幅度远小于净距 ε(3mm)，所以不会穿进被贴物。
/// 纯几何量，不含时间项 —— 贴住后形状是静止的，不会抖动。
/// </summary>
[System.Serializable]
public struct TapeDetail
{
    [Header("边缘微翘（只影响贴住后）")]
    public bool edgeEnable;        // 独立开关
    public float edgeLift;         // 长边最大翘起（米），默认 0.4mm
    public float edgeWidth;        // 长边受影响宽度（米），默认 2mm
    public float endLift;          // 端部最大翘起（米），默认 1mm
    public float endWidth;         // 端部受影响长度（米），默认 6mm

    [Header("轻微褶皱（只影响贴住后）")]
    public bool wrinkleEnable;     // 独立开关
    public float wrinkleAmount;    // 褶皱振幅（米），默认 0.3mm（< 0.5mm）
    public float wrinkleWaves;     // 宽度方向完整周期数，默认 1.5（1–2 个波峰）

    [HideInInspector] public float amount;   // 0..1：贴合末段渐渐出现，撕下开头迅速消失

    public void SetDefaults()
    {
        edgeEnable = true;
        edgeLift = 0.0004f;
        edgeWidth = 0.002f;
        endLift = 0.0010f;
        endWidth = 0.006f;
        wrinkleEnable = true;
        wrinkleAmount = 0.0003f;
        wrinkleWaves = 1.5f;
        amount = 0f;
    }

    /// <summary>返回沿法线的偏移（米）。u/v 是 0..1 的原始 UV，length/width 是真实米数。</summary>
    public float Offset(float u, float v, float length, float width)
    {
        if (amount <= 0f) return 0f;

        float h = 0f;
        if (edgeEnable)
        {
            float side = Mathf.Clamp01(1f - Mathf.Min(v, 1f - v) * width / Mathf.Max(1e-5f, edgeWidth));
            float end = Mathf.Clamp01(1f - Mathf.Min(u, 1f - u) * length / Mathf.Max(1e-5f, endWidth));
            // 二次衰减：只在最外侧 1–2mm 抬起来，且永远为正（只向外翘，不向内凹）
            h += edgeLift * side * side + endLift * end * end;
        }
        if (wrinkleEnable)
        {
            // 宽度方向的低频起伏；沿长度方向用 sin(πu) 让幅度中间大、两端小（两端正好归零）
            float wave = Mathf.Cos(Mathf.PI * 2f * wrinkleWaves * (v - 0.5f));
            h += wrinkleAmount * (wave + 1f) * 0.5f * Mathf.Sin(Mathf.PI * u);
        }
        return h * amount;
    }
}
