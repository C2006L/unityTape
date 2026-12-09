using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 场景光照：主光 / 补光 / 轮廓光三盏平行光 + 程序化渐变天空盒 + 环境光。
/// 全部参数集中在下面的常量里，菜单可重复执行；灯和天空盒材质都按名字/路径复用，不会重复创建。
/// </summary>
public static class TapeDemoLighting
{
    const string SkyboxMatPath = "Assets/Art/Materials/Tape_GradientSkybox.mat";
    public const string KeyName = "TapeLight_Key";
    public const string FillName = "TapeLight_Fill";
    public const string RimName = "TapeLight_Rim";

    // ---- 可调参数（改完再点一次菜单即可生效）----
    static readonly Color KeyColor = new Color(1f, 0.95f, 0.88f, 1f);      // 主光：暖白
    static readonly Color FillColor = new Color(0.68f, 0.80f, 1f, 1f);     // 补光：冷白
    static readonly Color RimColor = new Color(1f, 0.96f, 0.90f, 1f);      // 轮廓光：中性微暖
    static readonly Vector3 KeyEuler = new Vector3(45f, 135f, 0f);         // 左前上方 45°
    static readonly Vector3 FillEuler = new Vector3(25f, -130f, 0f);       // 主光的对侧
    static readonly Vector3 RimEuler = new Vector3(18f, 40f, 0f);          // 背后偏上
    const float KeyIntensity = 0.80f;
    const float FillIntensity = 0.30f;    // 约主光 37%
    const float RimIntensity = 0.16f;
    const float KeyShadowStrength = 0.45f; // 柔和、很淡的阴影

    public static readonly Color SkyTop = new Color(0.30f, 0.36f, 0.46f, 1f);      // 顶部冷灰蓝
    public static readonly Color SkyHorizon = new Color(0.62f, 0.58f, 0.52f, 1f); // 地平暖白
    public static readonly Color SkyGround = new Color(0.14f, 0.13f, 0.12f, 1f);
    const float SkyGlow = 0.12f;

    [MenuItem("Tape/光照/应用三点光")]
    static void ApplyMenu()
    {
        string fail = Apply();
        if (!string.IsNullOrEmpty(fail)) Debug.LogError("[Tape] 光照应用失败：" + fail);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Tape] 三点光已应用（主光 " + KeyIntensity + " / 补光 " + FillIntensity +
                  " / 轮廓光 " + RimIntensity + "，渐变天空盒 + 天空盒环境光）");
    }

    /// <summary>幂等：按名字找灯，找不到才新建；找到旧的 "Directional Light" 就改名复用。</summary>
    public static string Apply()
    {
        string fail = "";

        Light key = EnsureLight(KeyName, "Directional Light", KeyColor, KeyIntensity,
                                KeyEuler, LightShadows.Soft, KeyShadowStrength);
        Light fill = EnsureLight(FillName, null, FillColor, FillIntensity,
                                 FillEuler, LightShadows.None, 0f);
        Light rim = EnsureLight(RimName, null, RimColor, RimIntensity,
                                RimEuler, LightShadows.None, 0f);
        if (key == null || fill == null || rim == null) fail += "灯创建失败；";

        RenderSettings.sun = key;

        Material sky = EnsureSkybox(key);
        if (sky == null) fail += "渐变天空盒材质缺失；";
        else RenderSettings.skybox = sky;

        // 环境光取天空盒（会自动生成环境探针，胶带与 Cube/Sphere 都能吃到天空的颜色）
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.reflectionIntensity = 0.9f;
        RenderSettings.defaultReflectionResolution = 256;
        DynamicGI.UpdateEnvironment();
        return fail;
    }

    /// <summary>恢复 Unity 默认光照：删掉补光/轮廓光，主光还原，天空盒换回内置默认。</summary>
    [MenuItem("Tape/光照/恢复默认光照")]
    static void RestoreMenu()
    {
        RemoveLight(FillName);
        RemoveLight(RimName);
        Light key = EnsureLight(KeyName, "Directional Light", new Color(1f, 0.9568f, 0.8392f, 1f),
                                1f, new Vector3(50f, -30f, 0f), LightShadows.Soft, 1f);
        if (key != null) key.gameObject.name = "Directional Light";
        RenderSettings.sun = key;
        RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.reflectionIntensity = 1f;
        DynamicGI.UpdateEnvironment();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Tape] 光照已恢复默认（只剩一盏 Directional Light + 内置天空盒）");
    }

    static Light EnsureLight(string name, string legacyName, Color color, float intensity,
                             Vector3 euler, LightShadows shadows, float shadowStrength)
    {
        GameObject go = GameObject.Find(name);
        if (go == null && !string.IsNullOrEmpty(legacyName))
        {
            go = GameObject.Find(legacyName);
            if (go != null)
            {
                Undo.RecordObject(go, "Rename Light");
                go.name = name;
                Debug.Log("[Tape] 复用旧灯 " + legacyName + " → " + name);
            }
        }
        if (go == null)
        {
            go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            Debug.Log("[Tape] 新建灯 " + name);
        }
        Light light = go.GetComponent<Light>();
        if (light == null) light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.shadows = shadows;
        light.shadowStrength = shadowStrength;
        light.renderMode = LightRenderMode.Auto;
        go.transform.rotation = Quaternion.Euler(euler);
        EditorUtility.SetDirty(light);
        return light;
    }

    static void RemoveLight(string name)
    {
        GameObject go = GameObject.Find(name);
        if (go == null) return;
        Undo.DestroyObjectImmediate(go);
        Debug.Log("[Tape] 删除灯 " + name);
    }

    /// <summary>渐变天空盒材质：没有就建、有就复用（同一个路径，不会产生第二份资源）。</summary>
    static Material EnsureSkybox(Light key)
    {
        Shader shader = Shader.Find("Tape/GradientSkybox");
        if (shader == null)
        {
            Debug.LogError("[Tape] 找不到 Tape/GradientSkybox 着色器，检查 Assets/Art/Shaders/TapeGradientSkybox.shader");
            return null;
        }
        if (!AssetDatabase.IsValidFolder("Assets/Art/Materials"))
            AssetDatabase.CreateFolder("Assets/Art", "Materials");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMatPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, SkyboxMatPath);
            Debug.Log("[Tape] 新建渐变天空盒材质 " + SkyboxMatPath);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }
        mat.SetColor("_TopColor", SkyTop);
        mat.SetColor("_HorizonColor", SkyHorizon);
        mat.SetColor("_GroundColor", SkyGround);
        mat.SetFloat("_Glow", SkyGlow);
        // 光晕方向 = 主光“来自”的方向（灯光 forward 是光传播方向，取反得到太阳方向）
        if (key != null) mat.SetVector("_SunDir", -key.transform.forward);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }
}
