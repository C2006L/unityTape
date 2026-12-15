# unityTape

Unity 胶布粘贴与撕下交互演示工程，包含立方体、球体和不规则曲面的局部贴合，以及三种贴图材质切换。

## 打开工程

使用 **Unity 2022.3.62f3**，在 Unity Hub 中添加仓库根目录。打开 `Assets/Scenes/main.unity`，等待依赖导入及脚本编译后进入 Play。

仓库包含 `Assets`（含 `.meta`）、`Packages`、`ProjectSettings` 和验证资料；`Library`、`Temp`、日志及用户设置由 Unity 在本机生成。

## 操作

- 左键拖动胶布：默认保持抓取时的角度，拖动时暂停待机漂浮。
- 按住 Ctrl 指向目标：绿色轮廓表示可以贴合；Ctrl + 左键确认或重新定位。
- Ctrl + 滚轮旋转粘贴方向，增加 Shift 可精调；Ctrl + H/V 横竖切换，Ctrl + Q/E 分步旋转。
- 立方体支持跨棱展开，悬空胶布增加整体避碰；详细范围与检查结果见 `WrapNotes.txt`。
- 通过界面粘贴、撕下、切换物体和材质。动画期间冲突操作被禁用；已贴合时先撕下再切换物体。
- 右键环绕、中键平移、普通滚轮缩放。
- 需要轻微拖动惯性时，在 `Tape Drag Controller` 中开启 `Enable Drag Sway`；建议从 `Tilt Max = 1.5`、`Tilt Speed = 2` 开始调试。

不规则曲面采用局部投影贴合；轮廓边缘、孔洞或过陡区域会拒绝粘贴，不保证任意复杂表面或背面环绕均可用。

## 检查与说明

Unity 菜单提供：

- `Tape/运行完整验收检查（三类物体）`
- `Tape/检查拖动角度与三类物体回归`
- `Tape/导出三类物体验收截图`

检查使用临时场景副本，完成后清理副本，不保存原主场景。已有报告和截图位于 `Validation/`。详细操作和修改说明见 `AcceptanceNotes.txt`、`DragMotionNotes.txt`、`SurfaceFixNotes.txt`。

当前验证记录覆盖三类物体和三种材质的九轮循环、45处动画几何检查、1,440次冲突请求，以及拖动姿态稳定性检查。报告反映指定场景与测试位置，不代替对新导入模型的检查。

## 发给协作者

完整工程与运行资源包的导入方法、依赖及集成注意事项见 [HANDOFF.md](HANDOFF.md)。菜单 `Tape/导出学长移植资源包` 可生成仅含运行资源的 `.unitypackage`。最新外观优化说明见 `AppearanceNotes.txt`。
