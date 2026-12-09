using UnityEngine;

/// <summary>
/// 演示模式：按固定脚本自动播放一遍完整流程（约 25 秒），方便一次录成片子。
/// 每一步都调用现有公开方法（AdhereTape / DetachTape / CycleMaterial / SelectTarget），
/// 不复制任何动画逻辑；任意键盘/鼠标输入或点任一现有按钮都会立刻打断，交回手动。
/// 用法：Inspector 勾选 autoDemo（进入 Play 自动开始，也可在 Play 中再勾一次重播），
/// 或脚本里调用 StartAutoDemo()。
/// </summary>
public partial class TapeDemoController
{
    [Header("演示模式（勾选 autoDemo 自动播放；任意键/鼠标/按钮立即打断）")]
    public bool autoDemo;

    bool demoRunning;
    bool autoDemoPrev;
    float demoTimer;
    int demoStep;
    bool drivingInternally;      // 演示内部调用公开方法时置位，避免自己把自己打断
    int demoStoppedFrame = -1;   // 打断发生在哪一帧：防止“停止 + 同一帧点击”又立刻重启

    public bool IsDemoRunning { get { return demoRunning; } }

    /// <summary>开始演示：先复位到悬空状态，保证每次播放起点一致。</summary>
    public void StartAutoDemo()
    {
        if (IsAnimating) return;
        if (Time.frameCount == demoStoppedFrame) return;   // 同一帧刚被打断，不要重开
        if (demoRunning) return;
        ResetToFloating();
        demoRunning = true;
        demoStep = 0;
        demoTimer = 0f;
        Debug.Log("[Tape] 演示开始（约 25 秒；按任意键/鼠标或点按钮可打断）");
    }

    /// <summary>停止演示：只关计时器，不改变当前状态，后续手动操作照常可用。</summary>
    public void StopAutoDemo()
    {
        if (!demoRunning) return;
        demoRunning = false;
        drivingInternally = false;
        demoStoppedFrame = Time.frameCount;
        Debug.Log("[Tape] 演示结束，交回手动控制");
    }

    void TickDemo(float dt)
    {
        if (autoDemo != autoDemoPrev)
        {
            autoDemoPrev = autoDemo;
            if (autoDemo) StartAutoDemo(); else StopAutoDemo();
        }
        if (!demoRunning) return;

        if (Input.anyKeyDown)
        {
            StopAutoDemo();
            Debug.Log("[Tape] 检测到键盘/鼠标输入，演示中断");
            return;
        }

        demoTimer += dt;
        switch (demoStep)
        {
            case 0:    // 1) 悬空浮动展示 5 秒
                if (demoTimer >= 5f) GoStep(1);
                break;
            case 1:    // 2) 贴 Cube：等贴合完成 + 停 3 秒
                if (state == State.Adhered && demoTimer >= adhereDuration + 3f) GoStep(2);
                break;
            case 2:    // 3) 三种材质，每种 1.5 秒
            case 3:
            case 4:
                if (demoTimer >= 1.5f) { InternalCycle(); GoStep(demoStep + 1); }
                break;
            case 5:    // 4) 平铺 ×1.0 / ×1.5 / ×2.0，每档 1.5 秒
            case 6:
            case 7:
                if (demoTimer >= 1.5f) GoStep(demoStep + 1);
                break;
            case 8:    // 5) 撕下（进入本步时已回到 ×1.0）→ 等回到悬空 + 停 1.7 秒
                if (state == State.Floating && demoTimer >= 2.5f) GoStep(9);
                break;
            case 9:    // 6) 切球 → 贴球：等贴合完成 + 停 3 秒
                if (state == State.Adhered && demoTimer >= adhereDuration + 3f) GoStep(10);
                break;
            case 10:   // 7) 撕下球 → 结束
                if (state == State.Floating && demoTimer >= 1.4f) StopAutoDemo();
                break;
        }
    }

    /// <summary>进入下一步（每步的“动作”集中在这里，时间统一在这里清零）。</summary>
    void GoStep(int next)
    {
        demoStep = next;
        demoTimer = 0f;
        switch (next)
        {
            case 1:
                InternalAdhere();
                break;
            case 5:
                SetTiling(1f);
                break;
            case 6:
                SetTiling(1.5f);
                break;
            case 7:
                SetTiling(2f);
                break;
            case 8:
                SetTiling(1f);
                InternalDetach();
                break;
            case 9:
                SelectTarget(1);
                InternalAdhere();
                break;
            case 10:
                InternalDetach();
                break;
        }
        Debug.Log("[Tape] 演示步骤 → " + next);
    }

    void InternalAdhere() { drivingInternally = true; AdhereTape(); drivingInternally = false; }
    void InternalDetach() { drivingInternally = true; DetachTape(); drivingInternally = false; }
    void InternalCycle() { drivingInternally = true; CycleMaterial(); drivingInternally = false; }

    void SetTiling(float m)
    {
        if (materialSwitcher != null) materialSwitcher.SetTilingMultiplier(m);
    }
}
