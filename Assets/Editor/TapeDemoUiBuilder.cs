using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 菜单用：把「材质选择」这套 UI 建好——
/// 复用在场景里的 TMP_Dropdown 作为材质选择器，另加一行状态文字和三个平铺档位按钮。
/// 全部按名字先找再建，重复点菜单不会多出第二份。
/// </summary>
public static class TapeDemoUiBuilder
{
    public const string StatusName = "TapeStatusLabel";
    public const string SwitchName = "TapeSwitchTargetButton";
    static readonly string[] TilingNames = { "TapeTiling_1_0", "TapeTiling_1_5", "TapeTiling_2_0" };
    static readonly float[] TilingSteps = { 1f, 1.5f, 2f };

    /// <summary>建/复用 UI 并返回挂在 Canvas 上的 TapeUiPanel（引用已赋好）。</summary>
    public static TapeUiPanel Build(GameObject canvasGo, TapeMaterialSwitcher switcher,
                                    TapeDemoController controller, TMP_FontAsset font)
    {
        if (canvasGo == null) return null;
        Transform canvas = canvasGo.transform;

        TMP_Dropdown dropdown = FindInChildren<TMP_Dropdown>(canvas);
        Debug.Log("[Tape] 材质下拉：" + (dropdown == null ? "场景里没有，跳过" : dropdown.name));
        if (dropdown != null && switcher != null && switcher.Count > 0)
        {
            dropdown.ClearOptions();
            System.Collections.Generic.List<string> names = new System.Collections.Generic.List<string>();
            for (int i = 0; i < switcher.Count; i++)
            {
                bool has = switcher.displayNames != null && i < switcher.displayNames.Length;
                names.Add(has ? switcher.displayNames[i] : "材质 " + (i + 1));
            }
            dropdown.AddOptions(names);
            SetTmpFont(dropdown.captionText, font);
            SetTmpFont(dropdown.itemText, font);
            EditorUtility.SetDirty(dropdown);
            Debug.Log("[Tape] 下拉已接成材质选择器，选项：" + string.Join(" / ", names.ToArray()));
        }

        TMP_Text status = EnsureStatus(canvas, font);
        Button[] tiling = new Button[TilingSteps.Length];
        for (int i = 0; i < TilingSteps.Length; i++)
            tiling[i] = EnsureTilingButton(canvas, i, font);
        Button switchBtn = EnsureSwitchButton(canvas, font);

        TapeUiPanel panel = TapeDemoSceneTools.Ensure<TapeUiPanel>(canvasGo);
        panel.switcher = switcher;
        panel.controller = controller;
        panel.dropdown = dropdown;
        panel.status = status;
        panel.tiling1 = tiling[0];
        panel.tiling15 = tiling[1];
        panel.tiling2 = tiling[2];
        panel.switchTarget = switchBtn;
        EditorUtility.SetDirty(panel);
        Debug.Log("[Tape] TapeUiPanel 已赋值（下拉=" + (dropdown != null) + "，状态文字=" + (status != null) +
                  "，平铺按钮=3，切换物体按钮=" + (switchBtn != null) + "）");
        return panel;
    }

    static TMP_Text EnsureStatus(Transform canvas, TMP_FontAsset font)
    {
        TMP_Text existing = FindInChildren<TMP_Text>(canvas, StatusName);
        if (existing != null)
        {
            LayoutStatus(existing.rectTransform);
            SetTmpFont(existing, font);
            return existing;
        }

        GameObject go = new GameObject(StatusName, typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        LayoutStatus(go.GetComponent<RectTransform>());

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.alignment = TextAlignmentOptions.Right;
        text.fontSize = 19f;
        text.color = new Color(0.95f, 0.94f, 0.91f, 1f);
        text.raycastTarget = false;
        text.text = "目标：自动\n材质：—";
        SetTmpFont(text, font);
        Undo.RegisterCreatedObjectUndo(go, "Create TapeStatusLabel");
        Debug.Log("[Tape] 已新建状态文字 " + StatusName);
        return text;
    }

    static void LayoutStatus(RectTransform rt)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(-190f, -104f);
        rt.sizeDelta = new Vector2(340f, 64f);
    }

    /// <summary>「切换物体」按钮：放在平铺档位下面，样式和它们一致。</summary>
    static Button EnsureSwitchButton(Transform canvas, TMP_FontAsset font)
    {
        Button existing = FindInChildren<Button>(canvas, SwitchName);
        if (existing != null)
        {
            SetButtonLabel(existing, "切换物体");
            SetTmpFont(existing.GetComponentInChildren<TMP_Text>(true), font);
            return existing;
        }

        GameObject go = new GameObject(SwitchName, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(canvas, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(-170f, -212f);
        rt.sizeDelta = new Vector2(300f, 44f);

        Image img = go.GetComponent<Image>();
        img.color = new Color(0.24f, 0.22f, 0.20f, 0.92f);
        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;

        GameObject labelGo = new GameObject("Label", typeof(RectTransform));
        labelGo.transform.SetParent(go.transform, false);
        RectTransform lrt = labelGo.GetComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = lrt.offsetMax = Vector2.zero;
        TextMeshProUGUI label = labelGo.AddComponent<TextMeshProUGUI>();
        label.text = "切换物体";
        label.fontSize = 20f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.96f, 0.95f, 0.92f, 1f);
        label.raycastTarget = false;
        SetTmpFont(label, font);

        Undo.RegisterCreatedObjectUndo(go, "Create " + SwitchName);
        Debug.Log("[Tape] 已新建按钮 " + SwitchName);
        return btn;
    }

    static Button EnsureTilingButton(Transform canvas, int i, TMP_FontAsset font)
    {
        string name = TilingNames[i];
        Button existing = FindInChildren<Button>(canvas, name);
        if (existing != null)
        {
            SetButtonLabel(existing, "×" + TilingSteps[i].ToString("0.0"));
            SetTmpFont(existing.GetComponentInChildren<TMP_Text>(true), font);
            return existing;
        }

        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(canvas, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(-310f + i * 100f, -160f);
        rt.sizeDelta = new Vector2(92f, 40f);

        Image img = go.GetComponent<Image>();
        img.color = new Color(0.24f, 0.22f, 0.20f, 0.92f);
        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;

        GameObject labelGo = new GameObject("Label", typeof(RectTransform));
        labelGo.transform.SetParent(go.transform, false);
        RectTransform lrt = labelGo.GetComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = lrt.offsetMax = Vector2.zero;
        TextMeshProUGUI label = labelGo.AddComponent<TextMeshProUGUI>();
        label.text = "×" + TilingSteps[i].ToString("0.0");
        label.fontSize = 20f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.96f, 0.95f, 0.92f, 1f);
        label.raycastTarget = false;
        SetTmpFont(label, font);

        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        Debug.Log("[Tape] 已新建平铺按钮 " + name);
        return btn;
    }

    static void SetButtonLabel(Button button, string label)
    {
        TMP_Text text = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
        if (text != null) text.text = label;
    }

    static void SetTmpFont(TMP_Text text, TMP_FontAsset font)
    {
        if (text == null || font == null) return;
        text.font = font;
        text.fontSharedMaterial = font.material;
        EditorUtility.SetDirty(text);
    }

    static T FindInChildren<T>(Transform root, string name) where T : Component
    {
        foreach (T c in root.GetComponentsInChildren<T>(true))
            if (c.gameObject.name == name) return c;
        return null;
    }

    static T FindInChildren<T>(Transform root) where T : Component
    {
        T[] list = root.GetComponentsInChildren<T>(true);
        return list.Length > 0 ? list[0] : null;
    }
}
