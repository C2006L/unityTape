using UnityEngine;

/// <summary>
/// 管「三套材质切换」：按下标取材质，切换时保留 UI 平铺倍率，各材质采用独立图案密度。
/// 平铺 = CurrentBaseTiling × tilingMultiplier，两者都在 Inspector 可改，运行时可调。
/// </summary>
public class TapeMaterialSwitcher : MonoBehaviour
{
    public Material[] materials;            // 三套贴图材质，由「Tape/一键接线」填好
    public Renderer target;                 // 默认就是自己身上的 Renderer
    public string[] displayNames = { "条纹", "格纹", "圆点" };   // UI 上显示的名字

    [Header("平铺（图案密度）")]
    public Vector2 baseTiling = new Vector2(3f, 1.125f);   // 旧接口保留，关闭分材质密度时使用
    [Tooltip("按材质分别设置密度，避免细条纹在远景产生格状干扰")]
    public bool usePerMaterialTiling = true;
    public Vector2[] materialTilings = { new Vector2(3f,1.125f), new Vector2(2f,0.75f), new Vector2(2.5f,0.9375f) };
    public Vector2 CurrentBaseTiling
    {
        get { return usePerMaterialTiling && materialTilings != null && index < materialTilings.Length && materialTilings[index].x > 0f && materialTilings[index].y > 0f ? materialTilings[index] : baseTiling; }
    }
    public Vector2 EffectiveTiling { get { return CurrentBaseTiling * tilingMultiplier; } }
    public float tilingMultiplier = 1f;                    // 1.0 / 1.5 / 2.0 三档，运行时由 UI 调

    public event System.Action onChanged;    // 任何一次材质/平铺变化后触发，供 UI 刷新

    Material current;                       // 运行时实例，避免改坏工程里的材质资源
    int index;
    float alpha = 1f;

    public int Index { get { return index; } }
    public float TilingMultiplier { get { return tilingMultiplier; } }
    public int Count { get { return materials == null ? 0 : materials.Length; } }

    public string CurrentName
    {
        get
        {
            if (displayNames == null || index >= displayNames.Length) return "材质 " + (index + 1);
            return displayNames[index];
        }
    }

    void Awake()
    {
        if (target == null) target = GetComponent<Renderer>();
        Apply();
    }

    /// <summary>按钮「切换材质」调用：下标 +1 循环，平铺倍率不变。</summary>
    public void Cycle()
    {
        if (Count == 0) return;
        index = (index + 1) % Count;
        Apply();
    }

    /// <summary>下拉菜单调用：直接跳到第 i 套材质。</summary>
    public void SetIndex(int i)
    {
        if (Count == 0) return;
        index = Mathf.Clamp(i, 0, Count - 1);
        Apply();
    }

    /// <summary>UI 三个档位调用：1.0 / 1.5 / 2.0，立即生效且换材质后仍保留。</summary>
    public void SetTilingMultiplier(float m)
    {
        tilingMultiplier = Mathf.Clamp(m, 0.25f, 4f);
        Apply();
    }

    void Apply()
    {
        if (materials == null || materials.Length == 0 || target == null) return;
        index = Mathf.Clamp(index, 0, materials.Length - 1);

        if (current != null)
        {
            if (Application.isPlaying) Destroy(current);
            else DestroyImmediate(current);
        }
        current = new Material(materials[index]);
        current.mainTextureScale = EffectiveTiling;   // 每种材质独立基准，保留 UI 倍率
        current.mainTextureOffset = Vector2.zero;
        target.sharedMaterial = current;
        SetAlpha(alpha);

        if (onChanged != null) onChanged();
    }

    /// <summary>撕下淡出用：0=全透明，1=不透明。</summary>
    public void SetAlpha(float a)
    {
        alpha = Mathf.Clamp01(a);
        if (current == null) return;
        Color c = current.color;
        c.a = alpha;
        current.SetColor("_Color", c);
    }
}
