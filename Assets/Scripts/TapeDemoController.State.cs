using UnityEngine;

/// <summary>状态机：Floating → Adhering → Adhered → Detaching → Floating。只推进时间与状态，不改形状。</summary>
public partial class TapeDemoController
{
    /// <summary>推进一帧状态。返回 false 表示“这一帧要提前结束”（撕下刚完成的帧沿用原行为）。</summary>
    bool TickState(float dt)
    {
        switch (state)
        {
            case State.Floating:
                RefreshTarget();                       // 拖动时跟着最近的表面算吸附提示
                // Finish the old strip's disappearance, then supply a visible new strip.
                if (hiddenAfterDetach)
                {
                    timer += dt;
                    if (timer >= 0.35f) { hiddenAfterDetach = false; timer = 0f; }
                }
                alpha = hiddenAfterDetach ? 0f : Mathf.MoveTowards(alpha, 1f, dt / 0.25f);
                shapeDirty = true;                     // 浮动/卷曲每帧都在动
                break;

            case State.Adhering:
                timer += dt;
                progress = Mathf.Clamp01(timer / adhereDuration);
                // 起始淡入：与贴合进度同时开始，0.25s 内 alpha 0 → 1（可关、可调）
                alpha = adhereFadeEnable && adhereFadeDuration > 1e-4f
                    ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(timer / adhereFadeDuration))
                    : 1f;
                if (timer >= adhereDuration) { progress = 1f; alpha = 1f; state = State.Adhered; }
                shapeDirty = true;                     // 插值过程中形状一直在变
                break;

            case State.Adhered:
                progress = 1f;                         // 形状已定：不重算法线
                break;

            case State.Detaching:
                timer += dt;
                shapeDirty = true;
                // 起手「黏连预拉」：先沿法线鼓起 0.3–0.5mm 但还没离面，再进入原来的上翘流程。
                // 这段时间是从原有上翘时长里让出来的，所以总时长仍是 0.8s，不会被拉长。
                float pre = preStretchEnable ? Mathf.Min(detachPreDuration, detachLiftDuration * 0.4f) : 0f;
                if (timer < pre)
                {
                    liftAngle = 0f;
                    flyOffset = detachPreStretch * Mathf.SmoothStep(0f, 1f, timer / pre);
                }
                else if (timer < detachLiftDuration)
                {
                    float k = (timer - pre) / Mathf.Max(1e-4f, detachLiftDuration - pre);
                    liftAngle = Mathf.SmoothStep(0f, 25f, k);
                    // 鼓起在 80ms 内收掉，避免和上翘叠加成“整条离面”
                    flyOffset = preStretchEnable
                        ? detachPreStretch * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, (timer - pre) / 0.08f)))
                        : 0f;
                }
                else
                {
                    float k = Mathf.Clamp01((timer - detachLiftDuration) / detachFlyDuration);
                    liftAngle = Mathf.SmoothStep(25f, 55f, k);
                    flyOffset = 0.18f * k * k;
                    alpha = 1f - k;
                    if (k >= 1f)
                    {
                        ResetToFloating(true); hiddenAfterDetach = true; alpha = 0f;
                        if (materialSwitcher != null) materialSwitcher.SetAlpha(0f);
                        return false;
                    }
                }
                break;
        }
        return true;
    }
}
