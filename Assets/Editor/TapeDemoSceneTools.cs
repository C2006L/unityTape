using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 「Tape/一键接线」用到的小工具：EventSystem、描边、按钮查找/复制、OnClick 绑定、字体。
/// </summary>
public static class TapeDemoSceneTools
{
    /// <summary>场景里没有 EventSystem 就补一个，否则复用。</summary>
    public static void EnsureEventSystem()
    {
        EventSystem existing = Object.FindObjectOfType<EventSystem>();
        if (existing != null)
        {
            Debug.Log("[Tape] EventSystem 已存在：" + existing.name);
            return;
        }
        GameObject go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        Undo.RegisterCreatedObjectUndo(go, "Create EventSystem");
        Debug.Log("[Tape] EventSystem 缺失，已新建（含 StandaloneInputModule）");
    }

    /// <summary>挂描边并统一样式，默认关闭；贴住时由主控打开。</summary>
    public static Outline SetupOutline(GameObject go)
    {
        if (go == null) return null;
        Outline outline = go.GetComponent<Outline>();
        if (outline == null) outline = go.AddComponent<Outline>();
        outline.OutlineMode = Outline.Mode.OutlineVisible;
        outline.OutlineColor = new Color(0.78f, 0.47f, 0.24f, 1f);
        outline.OutlineWidth = 3f;
        outline.enabled = false;
        EditorUtility.SetDirty(outline);
        Debug.Log("[Tape] Outline 已挂到 " + go.name + "（默认关闭，宽 3，暖棕）");
        return outline;
    }

    /// <summary>清掉旧的 OnClick 再绑定，防止重复点击出问题。</summary>
    public static void Bind(Button button, UnityEngine.Events.UnityAction action)
    {
        while (button.onClick.GetPersistentEventCount() > 0)
            UnityEventTools.RemovePersistentListener(button.onClick, 0);
        UnityEventTools.AddPersistentListener(button.onClick, action);
        button.interactable = true;
        EditorUtility.SetDirty(button);
        Debug.Log("[Tape] 已绑定 " + button.name + " → " + action.Method.Name);
    }

    public static void SetFont(Button button, TMP_FontAsset font)
    {
        if (font == null || button == null) return;
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text == null) return;
        text.font = font;
        EditorUtility.SetDirty(text);
    }

    public static void SetLabel(Button button, string label)
    {
        if (button == null) return;
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text == null) return;
        text.text = label;
        EditorUtility.SetDirty(text);
    }

    /// <summary>按按钮上的文字找按钮，不依赖对象名。</summary>
    public static Button Find(Button[] list, string label)
    {
        if (list == null || string.IsNullOrEmpty(label)) return null;
        foreach (Button b in list)
        {
            TMP_Text text = b.GetComponentInChildren<TMP_Text>(true);
            if (text != null && text.text.Trim() == label.Trim()) return b;
        }
        return null;
    }

    /// <summary>按文字 → 顺序兜底 → 复制新建 的顺序拿到一个可用按钮，绝不返回 null（除非 Canvas 下没有按钮）。</summary>
    public static Button Resolve(Button[] list, List<Button> used, string role, string primary, string alternate)
    {
        Button b = Find(list, primary);
        if (b == null) b = Find(list, alternate);
        if (b != null && used.Contains(b)) b = null;

        if (b != null)
        {
            used.Add(b);
            Debug.Log("[Tape] 按钮「" + role + "」← 文本匹配 " + b.name + "（" + b.GetType().Name + "）");
            return b;
        }

        foreach (Button candidate in list)
        {
            if (!used.Contains(candidate))
            {
                b = candidate;
                break;
            }
        }
        if (b != null)
        {
            used.Add(b);
            Debug.Log("[Tape] 按钮「" + role + "」← 顺序兜底 " + b.name);
            return b;
        }

        b = CloneButton(list, role);
        if (b != null)
        {
            used.Add(b);
            Debug.Log("[Tape] 按钮「" + role + "」← 复制现有按钮新建，" + b.name);
        }
        return b;
    }

    static Button CloneButton(Button[] list, string role)
    {
        if (list == null || list.Length == 0) return null;
        Button template = list[0];
        Button clone = Object.Instantiate(template, template.transform.parent);
        clone.name = "Button (" + role + ")";
        Undo.RegisterCreatedObjectUndo(clone.gameObject, "Create " + role);
        SetLabel(clone, role);
        return clone;
    }

    public static string Labels(Button[] list)
    {
        if (list == null || list.Length == 0) return "（无）";
        string s = "";
        foreach (Button b in list)
        {
            TMP_Text text = b.GetComponentInChildren<TMP_Text>(true);
            s += (text != null ? text.text.Trim() : b.name) + " ";
        }
        return s;
    }

    public static T Ensure<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    /// <summary>先按规范名找，找不到再退回 Unity 默认名，重命名前后都能跑。</summary>
    public static GameObject FindTarget(string current, string legacy)
    {
        GameObject go = GameObject.Find(current);
        if (go == null) go = GameObject.Find(legacy);
        return go;
    }
}
