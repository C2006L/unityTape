using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 材质面板：把场景里的下拉菜单接成「材质选择器」，再加三个平铺档位按钮和一行状态文字。
/// 监听全部在运行时用代码添加（不写进场景），所以重复 Play 不会重复绑定。
/// </summary>
public class TapeUiPanel : MonoBehaviour
{
    public TapeMaterialSwitcher switcher;
    public TapeDemoController controller;   // 只用来显示「当前目标」
    public TMP_Dropdown dropdown;      // 场景里原本空着的下拉，现在作为材质选择器
    public TMP_Text status;            // 「当前目标 + 当前材质 + 当前平铺」文字标签
    public Button tiling1;             // 平铺 ×1.0
    public Button tiling15;            // 平铺 ×1.5
    public Button tiling2;             // 平铺 ×2.0
    public Button switchTarget;        // 「切换物体」按钮（绑定由菜单做）

    Button pasteButton, detachButton;
    bool bound;
    string lastStatus;

    void Awake()
    {
        // 保险：Canvas 被误拖成 Scale 0 时，整块 UI（含按钮）会缩成不可见、不可点的点。
        // 运行时自动复位，避免又出现“按钮不见了”。
        Vector3 s = transform.localScale;
        if (Mathf.Abs(s.x) < 1e-4f || Mathf.Abs(s.y) < 1e-4f)
        {
            Vector3 broken = s;
            if (Mathf.Abs(s.x) < 1e-4f) s.x = 1f;
            if (Mathf.Abs(s.y) < 1e-4f) s.y = 1f;
            if (Mathf.Abs(s.z) < 1e-4f) s.z = 1f;
            transform.localScale = s;
            Debug.LogWarning("[Tape] Canvas 缩放异常 " + broken + "，已自动复位为 " + s + "（否则按钮不可见）");
        }
    }

    void OnEnable()
    {
        if (switcher != null) switcher.onChanged += Refresh;
    }

    void OnDisable()
    {
        if (switcher != null) switcher.onChanged -= Refresh;
    }

    void Start()
    {
        Bind();
        Refresh();
        RefreshControls();
    }

    /// <summary>状态文字每帧只在内容变化时重写，目标从自动到手动切换时能立刻反映。</summary>
    void LateUpdate()
    {
        RefreshControls();
        if (switcher == null || status == null) return;
        string t = (controller != null ? controller.StateLabel + " / " + controller.CurrentTargetName + "\n" : "") +
                   "材质：" + switcher.CurrentName +
                   "（" + (switcher.Index + 1) + "/" + switcher.Count + "）　平铺 ×" +
                   switcher.TilingMultiplier.ToString("0.0");
        if (t == lastStatus) return;
        status.text = t;
        lastStatus = t;
    }

    void RefreshControls()
    {
        if (controller == null) return;
        if (pasteButton != null) pasteButton.interactable = controller.CanPaste;
        if (detachButton != null) detachButton.interactable = controller.CanDetach;
        if (switchTarget != null) switchTarget.interactable = controller.CanSwitchTarget;
    }

    void Bind()
    {
        if (bound) return;
        bound = true;
        // Find the existing serialized OnClick bindings; no scene rewiring required.
        foreach (Button button in GetComponentsInChildren<Button>(true))
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            {
                if (button.onClick.GetPersistentTarget(i) != controller) continue;
                string method = button.onClick.GetPersistentMethodName(i);
                if (method == "AdhereTape") pasteButton = button;
                if (method == "DetachTape") detachButton = button;
                if (method == "SwitchTarget") switchTarget = button;
            }
        if (dropdown != null) dropdown.onValueChanged.AddListener(OnDropdown);
        if (tiling1 != null) tiling1.onClick.AddListener(delegate { SetTiling(1f); });
        if (tiling15 != null) tiling15.onClick.AddListener(delegate { SetTiling(1.5f); });
        if (tiling2 != null) tiling2.onClick.AddListener(delegate { SetTiling(2f); });
    }

    void OnDropdown(int i)
    {
        if (switcher != null) switcher.SetIndex(i);
    }

    void SetTiling(float m)
    {
        if (switcher != null) switcher.SetTilingMultiplier(m);
        Debug.Log("[Tape] 平铺倍率 → ×" + m.ToString("0.0"));
    }

    /// <summary>把下拉选项、当前选中项、状态文字都拉回和材质状态一致。</summary>
    void Refresh()
    {
        if (switcher == null) return;

        if (dropdown != null && switcher.Count > 0)
        {
            if (dropdown.options == null || dropdown.options.Count != switcher.Count)
            {
                dropdown.ClearOptions();
                List<string> names = new List<string>();
                for (int i = 0; i < switcher.Count; i++)
                    names.Add(switcher.displayNames != null && i < switcher.displayNames.Length
                        ? switcher.displayNames[i] : "材质 " + (i + 1));
                dropdown.AddOptions(names);
            }
            dropdown.SetValueWithoutNotify(switcher.Index);
            dropdown.RefreshShownValue();
        }

        lastStatus = null;   // 让 LateUpdate 立刻重写状态文字
    }
}
