# 胶布演示工程交接说明

适用版本：Unity 2022.3.62f3，Built-in Render Pipeline（内置渲染管线）。
源代码：https://github.com/C2006L/unityTape

## 发给学长的文件

- `TapeDemo_FullProject.zip`：完整工程，解压后在 Unity Hub 添加 `project/`，打开 `Assets/Scenes/main.unity` 后 Play。包含源码、资源、项目设置和验证资料，不含 Library、Git 历史和本机设置。
- `TapeDemo_Runtime.unitypackage`：导入学长现有工程的运行资源。包含场景、全部胶布运行脚本、材质、字体、QuickOutline 运行资源及 TMP Essentials；不包含项目设置、Packages 配置和本工程 Editor 自动搭建/验收工具。
- 完整工程保留原始 Packages 配置，首次打开需联网解析依赖。核心运行依赖为 TextMeshPro 3.0.7、Unity UI 1.0.0；Version Control、Timeline、Visual Scripting 等不是本演示运行必需。

## 导入现有工程

1. 先在学长工程的副本中操作。通过 Package Manager 确认有 TextMeshPro 和 Unity UI（本包不替换目标工程的 manifest）。推荐相同 Unity 版本。
2. 项目使用传统 `UnityEngine.Input`，Player > Active Input Handling 选择 Input Manager (Old) 或 Both，按 Unity 提示重启编辑器。
3. Assets > Import Package > Custom Package，选择 `TapeDemo_Runtime.unitypackage`。保留 `.meta` 和 GUID。资源沿用 `Assets/Art`、`Assets/Scripts`、`Assets/Scenes/main.unity` 等原路径。
4. 如果工程已有 QuickOutline 的 `Outline` 类或 TMP Essentials，导入窗口需核对对应文件，优先复用已有的相同版本，不要留下重复 `Outline` 类或两份 TMP Settings。普通 Art/Scripts 文件夹可合并；同路径同名的自有文件应先移走，避免覆盖。
5. 先单独打开 `Assets/Scenes/main.unity` 并 Play，验证三类物体和材质、粘贴与撕下。需要独立演示场景时，将该场景加入 Build Settings。
6. 要合入学长原场景，可将 main 场景以 Additive 打开，复制胶布、三个目标与演示 UI；在 Inspector 显式重新绑定 TapeDemoController 的 cube/sphere/mesh、描边、materialSwitcher、viewCamera 和 UI 引用。只保留一套实际使用的 Camera/AudioListener/EventSystem，避免双相机或双输入；引用实际使用的相机。

包针对内置渲染管线验证。学长工程若用 URP/HDRP，胶布着色器和 QuickOutline 需要先适配对应管线，直接导入不代表已经完成兼容。

## 操作与验证建议

- 左键拖动胶布；Ctrl 指向表面预览，Ctrl + 左键确认或重新定位。
- Ctrl + 滚轮旋转，Shift 精调；Ctrl + H/V 横竖切换，Ctrl + Q/E 旋转，Ctrl + Backspace 重置角度。
- 点击粘贴，完成后撕下，等待新胶布出现，重复一轮。
- 切换立方体、球体、不规则物体及三种材质；立方体支持跨棱、跨角贴合。
- 右键环绕相机、中键平移、滚轮缩放。
- 不规则模型需可采样的 MeshCollider；当前算法适合局部闭合、近似星形曲面。孔洞、悬垂、过陡区可能拒绝粘贴，不保证任意复杂模型。
- 自检报告见完整工程 `Validation/selfcheck-20261215/`，外观对比见 `Validation/appearance-before-after.png`。

## 实现入口

- `TapeDemoController` 的 partial 文件：状态、操作、目标选择、网格形状。
- `PlaneSurface`、`SphereSurface`、`MeshSurface`：三类曲面采样与约束。
- `TapeDragController`：拖动、Ctrl 定位与旋转。
- `TapeStripMesh`、`TapeShape`、`TapeNormals`：网格、贴合变形与法线。
- `TapeMaterialSwitcher`、`TapeUiPanel`：材质与交互界面。

已有测试覆盖三类目标×三种材质的九轮循环、跨棱跨角及姿态回归；测试不等同于在学长原工程中的现场集成通过。移植时保留 QuickOutline、TMP、字体等原有第三方许可文件。
