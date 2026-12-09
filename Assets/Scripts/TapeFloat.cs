using UnityEngine;

/// <summary>
/// 待机浮动：给悬空状态的胶布加一点缓慢的上下起伏和轻微倾斜，看起来像「悬在半空」。
/// 只提供数值，不动物体本身；TapeDemoController 只在悬空状态读它，
/// 所以贴附 / 贴住 / 撕开期间自动不起作用，不会和动画打架。
/// </summary>
[DisallowMultipleComponent]
public class TapeFloat : MonoBehaviour
{
    public bool enable = true;          // Inspector 开关
    public float amplitude = 0.01f;     // 上下起伏 ±1cm（峰峰值 2cm）
    public float period = 3f;           // 一个完整来回 3 秒
    public float tiltDeg = 3f;          // 绕长度轴的最大倾斜角（度），别太大会蹭到 Cube 表面

    [Header("悬空卷曲（只在 Floating 状态生效，贴附期间自动归零）")]
    public float curlEnds = 0.015f;     // 两端沿厚度方向翘起的量（米）：0.4m 条带约 3.7%
    public float curlBowl = 0.0015f;     // 宽度方向碗状深度（米）：中间比两侧低 1.5mm
    public float curlBlendTime = 0.25f; // 卷曲淡入时间（秒），撕下回到悬空时不会突然弹起来
    public bool curlEnable = true;      // 表情感不对时可整体关掉

    float t;
    float curlWeight = 1f;

    public bool IsHeld { get; private set; }
    public void SetHeld(bool held) { IsHeld = held; }

    void Update() { TickFloat(Time.deltaTime); }
    void TickFloat(float dt)
    {
        if (enable && !IsHeld) t += Mathf.Max(0f, dt);
    }

    /// <summary>回到悬空时把相位归零，避免从动画回来时突然跳一下。</summary>
    public void ResetPhase() { t = 0f; }

    /// <summary>控制器每帧调用：悬空时卷曲权重趋向 1，其它状态趋向 0。</summary>
    public void TickCurl(float dt, bool floating)
    {
        if (IsHeld && floating) return;
        float target = floating ? 1f : 0f;
        curlWeight = Mathf.MoveTowards(curlWeight, target, dt / Mathf.Max(0.01f, curlBlendTime));
    }

    /// <summary>撕下回到悬空时先清零，再淡入，避免贴附后回来的第一帧整条突然卷起。</summary>
    public void ResetCurl() { curlWeight = 0f; }

    /// <summary>当前卷曲权重（0=完全平直，1=完整卷曲）。</summary>
    public float CurlWeight { get { return curlWeight; } }

    /// <summary>
    /// 离面偏移场（局部空间，只沿厚度轴 X）：
    /// 长度方向二次曲线（两端抬起、中段最贴），宽度方向碗状（中间略低、两侧略高）。
    /// 与上下起伏 / 倾斜叠加时互不影响，因为它是纯几何量、不含时间项。
    /// </summary>
    public Vector3 CurlOffset(float u, float v, float weight)
    {
        if (!enable || !curlEnable) return Vector3.zero;
        float s = (u - 0.5f) * 2f;      // 长度方向：-1 一端 … +1 另一端
        float w = (v - 0.5f) * 2f;      // 宽度方向：-1 一侧 … +1 另一侧
        float ends = curlEnds * (s * s);
        float bowl = -curlBowl * (1f - w * w);
        return new Vector3((ends + bowl) * weight, 0f, 0f);
    }

    /// <summary>世界空间的上下偏移；关闭时恒为零。</summary>
    public Vector3 WorldOffset
    {
        get
        {
            if (!enable) return Vector3.zero;
            return Vector3.up * (Mathf.Sin(t * Mathf.PI * 2f / Mathf.Max(0.2f, period)) * amplitude);
        }
    }

    /// <summary>绕长度轴的倾斜角；相位错开 0.7 弧度，起伏与倾斜不同步，更像自然漂浮。</summary>
    public float Tilt
    {
        get
        {
            if (!enable) return 0f;
            return Mathf.Sin(t * Mathf.PI * 2f / Mathf.Max(0.2f, period) + 0.7f) * tiltDeg;
        }
    }
}
