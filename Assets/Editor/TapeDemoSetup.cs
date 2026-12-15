using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 菜单「Tape/一键接线」：每一步独立执行并打日志，单步失败不阻断后续；
/// 最后用显式路径保存场景并读回校验。
/// </summary>
public static class TapeDemoSetup
{
    const string ScenePath = "Assets/Scenes/main.unity";

    [MenuItem("Tape/一键接线")]
    static void Setup()
    {
        List<string> errors = new List<string>();

        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Tape] 请先退出 Play 模式，再点「Tape/一键接线」。");
            return;
        }

        Scene scene = EditorSceneManager.GetActiveScene();
        if (!scene.isLoaded)
        {
            Debug.LogError("[Tape] 当前没有打开场景，请先打开 " + ScenePath + "。");
            return;
        }
        Debug.Log("[Tape] 开始接线，当前场景：" + scene.name);

        Step(errors, "贴图重命名", delegate
        {
            string fail = TapeDemoAssets.RenameTextures();
            if (!string.IsNullOrEmpty(fail)) errors.Add("贴图重命名部分失败：" + fail);
        });

        Step(errors, "贴图颗粒", delegate
        {
            string fail = TapeDemoAssets.EnsureTextureGrain();
            if (!string.IsNullOrEmpty(fail)) errors.Add("贴图颗粒部分失败：" + fail);
        });

        Material[] mats = null;
        Step(errors, "生成材质", delegate
        {
            mats = TapeDemoAssets.CreateMaterials();
            Debug.Log("[Tape] 材质数量：" + (mats == null ? 0 : mats.Length));
        });

        Step(errors, "场景光照（三点光 + 渐变天空盒）", delegate
        {
            string fail = TapeDemoLighting.Apply();
            if (!string.IsNullOrEmpty(fail)) errors.Add("场景光照部分失败：" + fail);
        });

        GameObject canvasGo = GameObject.Find("Canvas");
        Debug.Log("[Tape] Canvas 查找结果：" + (canvasGo == null ? "未找到" : "找到 " + canvasGo.name));

        if (canvasGo != null)
        {
            Step(errors, "修复 Canvas 缩放", delegate
            {
                RectTransform rt = canvasGo.GetComponent<RectTransform>();
                if (rt != null)
                {
                    Vector3 old = rt.localScale;
                    rt.localScale = Vector3.one;
                    Debug.Log("[Tape] Canvas.localScale：" + old + " → " + rt.localScale);
                }
                if (canvasGo.GetComponent<CanvasScaler>() == null) canvasGo.AddComponent<CanvasScaler>();
            });
            Step(errors, "EventSystem 检查", delegate { TapeDemoSceneTools.EnsureEventSystem(); });
        }

        Step(errors, "目标物体重命名", delegate
        {
            RenameIfNeeded("Cube", "DemoTarget_Cube");
            RenameIfNeeded("Sphere", "DemoTarget_Sphere");
        });

        Button[] buttons = canvasGo != null ? canvasGo.GetComponentsInChildren<Button>(true) : new Button[0];
        Debug.Log("[Tape] Canvas 下按钮数量：" + buttons.Length + "，文本：" + TapeDemoSceneTools.Labels(buttons));

        List<Button> used = new List<Button>();
        Button btnAdhere = TapeDemoSceneTools.Resolve(buttons, used, "粘贴", "粘贴", "粘附");
        Button btnDetach = TapeDemoSceneTools.Resolve(buttons, used, "撕下", "撕下", null);
        Button btnSwitch = TapeDemoSceneTools.Resolve(buttons, used, "切换材质", "切换", "切换材质");

        Step(errors, "按钮排版", delegate
        {
            if (btnSwitch != null)
            {
                RectTransform group = btnSwitch.transform.parent as RectTransform;
                if (group != null)
                {
                    group.sizeDelta = new Vector2(420f, 170f);
                    group.anchoredPosition = new Vector2(250f, -110f);
                    VerticalLayoutGroup v = group.GetComponent<VerticalLayoutGroup>();
                    if (v != null)
                    {
                        v.spacing = 10f;
                        v.padding = new RectOffset(12, 12, 12, 12);
                        v.childAlignment = TextAnchor.UpperLeft;
                    }
                    Debug.Log("[Tape] 按钮容器 " + group.name + " 改为 420x170 @ (250,-110)");
                }
            }
            if (btnAdhere != null)
            {
                RectTransform row = btnAdhere.transform.parent as RectTransform;
                if (row != null)
                {
                    row.sizeDelta = new Vector2(250f, 60f);
                    Debug.Log("[Tape] 按钮行 " + row.name + " 改为 250x60");
                }
            }
        });

        Step(errors, "按钮字体", delegate
        {
            TMP_FontAsset cn = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Art/Fonts/STZHONGS SDF.asset");
            Debug.Log("[Tape] 中文字体：" + (cn == null ? "未找到，保留原字体" : cn.name));
            TapeDemoSceneTools.SetFont(btnAdhere, cn);
            TapeDemoSceneTools.SetFont(btnDetach, cn);
            TapeDemoSceneTools.SetFont(btnSwitch, cn);
        });

        Step(errors, "切换按钮改名", delegate
        {
            if (btnSwitch == null) return;
            TMP_Text label = btnSwitch.GetComponentInChildren<TMP_Text>(true);
            if (label != null && label.text.Trim() == "切换")
            {
                TapeDemoSceneTools.SetLabel(btnSwitch, "切换材质");
                Debug.Log("[Tape] 第三个按钮文字：切换 → 切换材质");
            }
        });

        GameObject tapeGo = GameObject.Find("Tape");
        Debug.Log("[Tape] Tape 查找结果：" + (tapeGo == null ? "未找到" : "找到 " + tapeGo.name));

        TapeDemoController ctrl = null;
        if (tapeGo == null)
        {
            errors.Add("场景里找不到 Tape");
        }
        else
        {
            Step(errors, "胶布网格与组件", delegate
            {
                Vector3 oldScale = tapeGo.transform.localScale;
                tapeGo.transform.localScale = Vector3.one;
                Debug.Log("[Tape] Tape.localScale：" + oldScale + " → " + tapeGo.transform.localScale);

                // 朝向不再沿用旧 rotation：贴附时由 TapeDemoController 按目标面的法线+切向重建
                Vector3 oldEuler = tapeGo.transform.localEulerAngles;
                tapeGo.transform.localRotation = Quaternion.identity;
                Debug.Log("[Tape] Tape.localRotation：" + oldEuler + " → " + tapeGo.transform.localEulerAngles);

                // 先拿到控制器：网格的厚度 / 端部锯齿要跟它的 Inspector 参数一致
                ctrl = TapeDemoSceneTools.Ensure<TapeDemoController>(tapeGo);
                // 厚度迁移：旧默认 1mm → 新默认 0.5mm。
                // 只迁移“恰好等于 1mm”的情况（视为没改过的旧默认值）；用户手动调成其它值一律不动。
                if (Mathf.Approximately(ctrl.thickness, 0.001f)) ctrl.thickness = 0.0005f;   // 1mm → 0.5mm
                if (ctrl.tearAmount <= 0f) ctrl.tearAmount = 0.002f;    // 端部最多内缩 2mm
                // 新增的「收尾手感 / 贴住细节」参数：老场景第一次跑菜单时补上默认值
                if (ctrl.overshootDepth <= 0f) ctrl.overshootDepth = 0.0005f;
                if (ctrl.detachPreStretch <= 0f) ctrl.detachPreStretch = 0.0004f;
                if (ctrl.detail.edgeWidth <= 0f || ctrl.detail.endWidth <= 0f) ctrl.detail.SetDefaults();

                // 网格中心在原点：长度沿 +Z、宽度沿 +Y、厚度沿 +X，与 Collider 一致
                Mesh mesh = TapeDemoAssets.CreateTapeMesh(0.4f, 0.15f, 0f, ctrl.thickness, ctrl.tearAmount);
                MeshFilter filter = TapeDemoSceneTools.Ensure<MeshFilter>(tapeGo);
                filter.sharedMesh = mesh;

                BoxCollider box = tapeGo.GetComponent<BoxCollider>();
                if (box == null) box = TapeDemoSceneTools.Ensure<BoxCollider>(tapeGo);
                // Collider 保持 6mm 厚：0.2mm 的胶布完全在里面，拖拽手感不变
                box.size = new Vector3(0.006f, 0.15f, 0.4f);
                box.center = Vector3.zero;
                box.isTrigger = false;
                Debug.Log("[Tape] BoxCollider size=" + box.size + "，center=" + box.center);

                Renderer tapeRenderer = tapeGo.GetComponent<Renderer>();
                if (tapeRenderer != null && mats != null && mats.Length > 0)
                    tapeRenderer.sharedMaterial = mats[0];

                ctrl.length = 0.4f;
                ctrl.width = 0.15f;
                ctrl.surfaceGap = 0.0008f;      // 贴面净距 ε（可在 Inspector 调）
                ctrl.attachThreshold = 1.0f;
                ctrl.adhereFadeEnable = true;
                if (ctrl.adhereFadeDuration <= 0f) ctrl.adhereFadeDuration = 0.25f;
                ctrl.viewCamera = Camera.main;
                Debug.Log("[Tape] 贴面净距 ε=" + ctrl.surfaceGap + "，相机=" +
                          (ctrl.viewCamera == null ? "未找到" : ctrl.viewCamera.name));

                GameObject cubeGo = TapeDemoSceneTools.FindTarget("DemoTarget_Cube", "Cube");
                GameObject sphereGo = TapeDemoSceneTools.FindTarget("DemoTarget_Sphere", "Sphere");
                ctrl.cubeSurface = cubeGo != null ? cubeGo.transform : null;
                ctrl.sphereSurface = sphereGo != null ? sphereGo.transform : null;

                // 第三步目标：程序化不规则网格（已有则复用，没有就创建并保存网格资源）
                GameObject meshGo = TapeDemoIrregular.EnsureExists();
                ctrl.meshSurface = meshGo != null ? meshGo.transform : null;
                ctrl.meshHighlight = meshGo != null ? meshGo.GetComponent<Outline>() : null;
                Debug.Log("[Tape] 贴合目标：Cube=" + (cubeGo != null) + "，Sphere=" + (sphereGo != null) +
                          "，Irregular=" + (meshGo != null));

                TapeMaterialSwitcher switcher = TapeDemoSceneTools.Ensure<TapeMaterialSwitcher>(tapeGo);
                switcher.materials = mats;
                switcher.target = tapeRenderer;
                // 各图案独立设置密度，UI 倍率在各自基准上叠加
                switcher.baseTiling = new Vector2(3f,1.125f);
                switcher.usePerMaterialTiling = true;
                switcher.materialTilings = new[] { new Vector2(3f,1.125f), new Vector2(2f,0.75f), new Vector2(2.5f,0.9375f) };
                ctrl.materialSwitcher = switcher;
                Debug.Log("[Tape] Tape 已挂 TapeDemoController + TapeMaterialSwitcher，材质数组 " +
                          (mats == null ? 0 : mats.Length) + " 项，基准平铺=" + switcher.baseTiling);

                TapeFloat floater = TapeDemoSceneTools.Ensure<TapeFloat>(tapeGo);
                ctrl.floatMotion = floater;
                Debug.Log("[Tape] 待机浮动：开关=" + floater.enable + "，幅度=" + floater.amplitude +
                          "m，周期=" + floater.period + "s，倾斜=" + floater.tiltDeg + "°");

                TapeDragController drag = TapeDemoSceneTools.Ensure<TapeDragController>(tapeGo);
                drag.controller = ctrl;
                drag.cam = Camera.main;
                Debug.Log("[Tape] Tape 已挂 TapeDragController（相机=" +
                          (drag.cam == null ? "未找到" : drag.cam.name) + "）");
            });
        }

        if (ctrl != null)
        {
            Step(errors, "描边", delegate
            {
                GameObject cubeGo = TapeDemoSceneTools.FindTarget("DemoTarget_Cube", "Cube");
                GameObject sphereGo = TapeDemoSceneTools.FindTarget("DemoTarget_Sphere", "Sphere");
                GameObject meshGo = TapeDemoSceneTools.FindTarget("DemoTarget_Irregular", "DemoTarget_Mesh");
                ctrl.cubeHighlight = TapeDemoSceneTools.SetupOutline(cubeGo);
                ctrl.sphereHighlight = TapeDemoSceneTools.SetupOutline(sphereGo);
                ctrl.meshHighlight = TapeDemoSceneTools.SetupOutline(meshGo);
                if (ctrl.cubeSurface == null && cubeGo != null) ctrl.cubeSurface = cubeGo.transform;
                if (ctrl.sphereSurface == null && sphereGo != null) ctrl.sphereSurface = sphereGo.transform;
                if (ctrl.meshSurface == null && meshGo != null) ctrl.meshSurface = meshGo.transform;
                Debug.Log("[Tape] 高亮描边：Cube=" + (cubeGo != null) + "，Sphere=" + (sphereGo != null) +
                          "，Irregular=" + (meshGo != null));
            });

            Step(errors, "目标外观（Cube/Sphere 材质）", delegate
            {
                Material[] targetMats = TapeDemoAssets.CreateTargetMaterials();
                GameObject cubeGo = TapeDemoSceneTools.FindTarget("DemoTarget_Cube", "Cube");
                GameObject sphereGo = TapeDemoSceneTools.FindTarget("DemoTarget_Sphere", "Sphere");
                Renderer cubeR = cubeGo != null ? cubeGo.GetComponent<Renderer>() : null;
                Renderer sphereR = sphereGo != null ? sphereGo.GetComponent<Renderer>() : null;
                if (cubeR != null) { cubeR.sharedMaterial = targetMats[0]; EditorUtility.SetDirty(cubeR); }
                if (sphereR != null) { sphereR.sharedMaterial = targetMats[1]; EditorUtility.SetDirty(sphereR); }
                Debug.Log("[Tape] 目标材质已替换：Cube=" + (cubeR != null ? "DemoTarget_Cube" : "缺失") +
                          "，Sphere=" + (sphereR != null ? "DemoTarget_Sphere" : "缺失"));
            });

            Step(errors, "按钮绑定", delegate
            {
                if (btnAdhere == null) errors.Add("按钮「粘贴」缺失，未绑定");
                else TapeDemoSceneTools.Bind(btnAdhere, ctrl.AdhereTape);
                if (btnDetach == null) errors.Add("按钮「撕下」缺失，未绑定");
                else TapeDemoSceneTools.Bind(btnDetach, ctrl.DetachTape);
                if (btnSwitch == null) errors.Add("按钮「切换材质」缺失，未绑定");
                else TapeDemoSceneTools.Bind(btnSwitch, ctrl.CycleMaterial);
            });

            Step(errors, "材质 UI（下拉 + 平铺档位 + 状态文字）", delegate
            {
                TMP_FontAsset cn = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Art/Fonts/STZHONGS SDF.asset");
                if (cn == null) Debug.LogWarning("[Tape] 找不到中文字体，UI 文字可能是方块");
                TapeMaterialSwitcher sw = ctrl.materialSwitcher != null
                    ? ctrl.materialSwitcher
                    : (tapeGo != null ? tapeGo.GetComponent<TapeMaterialSwitcher>() : null);
                if (sw == null) { errors.Add("TapeMaterialSwitcher 缺失，材质 UI 无法接线"); return; }
                TapeUiPanel panel = TapeDemoUiBuilder.Build(canvasGo, sw, ctrl, cn);
                if (panel == null) { errors.Add("Canvas 缺失，材质 UI 没建出来"); return; }
                if (panel.switchTarget != null) TapeDemoSceneTools.Bind(panel.switchTarget, ctrl.SwitchTarget);
                else errors.Add("「切换物体」按钮缺失，未绑定");
                Debug.Log("[Tape] 「切换物体」按钮已绑定 → TapeDemoController.SwitchTarget");
            });
        }
        else
        {
            errors.Add("TapeDemoController 未挂上，三个按钮无法绑定");
        }

        Step(errors, "运行时相机控制", delegate
        {
            // 用 Camera.main 查找，不依赖物体名是否叫 "Main Camera"
            Camera cam = Camera.main;
            if (cam == null)
            {
                errors.Add("找不到带 MainCamera 标签的相机，未挂 RuntimeOrbitCamera");
                return;
            }
            RuntimeOrbitCamera orbit = TapeDemoSceneTools.Ensure<RuntimeOrbitCamera>(cam.gameObject);
            GameObject cubeGo = TapeDemoSceneTools.FindTarget("DemoTarget_Cube", "Cube");
            GameObject sphereGo = TapeDemoSceneTools.FindTarget("DemoTarget_Sphere", "Sphere");
            if (cubeGo != null && sphereGo != null)
                orbit.initialTarget = (cubeGo.transform.position + sphereGo.transform.position) * 0.5f;
            else if (cubeGo != null) orbit.initialTarget = cubeGo.transform.position;
            else if (sphereGo != null) orbit.initialTarget = sphereGo.transform.position;
            orbit.minDistance = 1.5f;
            orbit.maxDistance = 8f;
            Debug.Log("[Tape] 相机 " + cam.name + " 已挂 RuntimeOrbitCamera，观察目标=" +
                      orbit.initialTarget.ToString("F2"));
        });

        Step(errors, "保存场景", delegate
        {
            EditorSceneManager.MarkSceneDirty(scene);
            DateTime before = File.Exists(ScenePath) ? File.GetLastWriteTimeUtc(ScenePath) : DateTime.MinValue;
            bool ok = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            DateTime after = File.Exists(ScenePath) ? File.GetLastWriteTimeUtc(ScenePath) : DateTime.MinValue;
            long bytes = File.Exists(ScenePath) ? new FileInfo(ScenePath).Length : 0;
            Debug.Log("[Tape] SaveScene 返回 " + ok + "；文件时间 " + before.ToString("HH:mm:ss") +
                      " → " + after.ToString("HH:mm:ss") + "；字节 " + bytes);
            if (!ok) errors.Add("EditorSceneManager.SaveScene 返回 false");
            else if (after <= before) Debug.LogWarning("[Tape] 保存后文件时间未变化，场景可能没有真正写入");
            else Debug.Log("[Tape] 场景保存成功：" + ScenePath);
        });

        if (tapeGo != null) Selection.activeGameObject = tapeGo;

        if (errors.Count > 0)
            Debug.LogError("[Tape] 完成，但有 " + errors.Count + " 个步骤出错：\n - " + string.Join("\n - ", errors.ToArray()));
        else
            Debug.Log("[Tape] 全部完成，无错误。");
    }

    static void Step(List<string> errors, string name, Action action)
    {
        try { action(); }
        catch (Exception e)
        {
            errors.Add(name + " → " + e.Message);
            Debug.LogError("[Tape] 步骤「" + name + "」失败：" + e);
        }
    }

    /// <summary>把 Unity 默认名换成含义明确的英文名；已经改过就跳过（幂等）。</summary>
    static void RenameIfNeeded(string legacy, string current)
    {
        if (GameObject.Find(current) != null)
        {
            Debug.Log("[Tape] " + current + " 已是规范名，跳过重命名");
            return;
        }
        GameObject go = GameObject.Find(legacy);
        if (go == null)
        {
            Debug.LogWarning("[Tape] 场景里找不到 " + legacy + "，跳过重命名");
            return;
        }
        Undo.RecordObject(go, "Rename " + legacy);
        go.name = current;
        Debug.Log("[Tape] 物体重命名：" + legacy + " → " + current);
    }
}
