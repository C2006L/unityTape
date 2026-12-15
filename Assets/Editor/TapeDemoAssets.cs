using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 「Tape/一键接线」用的资源工具：贴图导入设置、三套材质、胶布网格资源。
/// </summary>
public static class TapeDemoAssets
{
    public const string MatFolder = "Assets/Art/Materials";
    public const string MeshPath = "Assets/Art/Meshes/TapeStrip.asset";
    public const string TargetTexPath = "Assets/Art/Textures/Target_Speckle_BaseColor.png";
    /// <summary>隐藏标记（Unity 忽略以点开头的文件）：记录“贴图颗粒”已经叠过一次。</summary>
    const string GrainMarker = "Assets/Art/Textures/.grain_v1";

    public static readonly string[] TexturePaths =
    {
        "Assets/Art/Textures/Tape_Stripe_BaseColor.png",
        "Assets/Art/Textures/Tape_Plaid_BaseColor.png",
        "Assets/Art/Textures/Tape_Dots_BaseColor.png"
    };

    /// <summary>旧名（小写），只用于「贴图重命名」这一步迁移，迁完就不再需要。</summary>
    static readonly string[] LegacyTexturePaths =
    {
        "Assets/Art/Textures/tape_stripe.png",
        "Assets/Art/Textures/tape_plaid.png",
        "Assets/Art/Textures/tape_dots.png"
    };

    /// <summary>
    /// 把三张贴图改成规范文件名（Tape_*_BaseColor）。用 AssetDatabase.MoveAsset 连 .meta 一起挪，
    /// guid 不变，所以已经引用它们的材质不会断。返回失败说明（空串=全部成功）。
    /// </summary>
    public static string RenameTextures()
    {
        string failed = "";
        for (int i = 0; i < TexturePaths.Length; i++)
        {
            string oldPath = LegacyTexturePaths[i];
            string newPath = TexturePaths[i];
            if (!File.Exists(oldPath))
            {
                Debug.Log("[Tape] 贴图已是规范名或不存在，跳过：" + newPath);
                continue;
            }
            string guidBefore = AssetDatabase.AssetPathToGUID(oldPath);
            string err = AssetDatabase.MoveAsset(oldPath, newPath);
            if (!string.IsNullOrEmpty(err))
            {
                failed += oldPath + " → " + newPath + "：" + err + "；";
                Debug.LogError("[Tape] 贴图重命名失败：" + oldPath + " → " + newPath + "：" + err);
                continue;
            }
            AssetDatabase.Refresh();
            string guidAfter = AssetDatabase.AssetPathToGUID(newPath);
            bool metaOk = File.Exists(newPath) && File.Exists(newPath + ".meta");
            Debug.Log("[Tape] 贴图重命名：" + oldPath + " → " + newPath +
                      "；guid " + guidBefore + " → " + guidAfter + "；meta=" + metaOk);
            if (guidBefore != guidAfter) failed += newPath + " 的 guid 变了；";
            if (!metaOk) failed += newPath + " 缺少 meta；";
        }
        return failed;
    }

    static readonly string[] MaterialNames = { "Tape_Stripe", "Tape_Plaid", "Tape_Dots" };

    static readonly Color[] Tints =
    {
        new Color(1f, 1f, 1f, 1f),
        new Color(1f, 0.94f, 0.86f, 1f),
        new Color(0.93f, 0.95f, 0.96f, 1f)
    };

    public static Material[] CreateMaterials()
    {
        FixTextureImport();

        Shader shader = Shader.Find("Tape/TapeSurface");
        if (shader == null)
        {
            Debug.LogError("[Tape] 找不到 Tape/TapeSurface 着色器，检查 Assets/Art/Shaders/TapeSurface.shader 是否编译通过。");
            shader = Shader.Find("Standard");
        }

        Material[] mats = new Material[TexturePaths.Length];
        for (int i = 0; i < mats.Length; i++)
        {
            string path = MatFolder + "/" + MaterialNames[i] + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.shader != shader) mat.shader = shader;
            mat.mainTexture = LoadTexture(TexturePaths[i], LegacyTexturePaths[i]);
            mat.mainTextureScale = Vector2.one;
            mat.color = Tints[i];
            ApplyTapeLook(mat);
            EditorUtility.SetDirty(mat);
            if (mat.mainTexture == null)
                Debug.LogError("[Tape] 材质 " + MaterialNames[i] + " 没拿到贴图，检查 " + TexturePaths[i]);
            else
                Debug.Log("[Tape] 材质 " + MaterialNames[i] + " 贴图=" + mat.mainTexture.name +
                          "（guid " + AssetDatabase.AssetPathToGUID(TexturePaths[i]) + "）");
            mats[i] = mat;
        }

        AssetDatabase.SaveAssets();
        return mats;
    }

    /// <summary>
    /// 给三套贴图叠一层“轻微不均匀”：周期正弦脏度 + alpha 微不均。
    /// 全部是整数周期的正弦叠加，横向/纵向到边界数值完全相等 → 无缝可平铺；
    /// 幅度 ≤2%，不影响图案识别。只做一次（用隐藏标记文件），重复点菜单不会反复叠加。
    /// </summary>
    public static string EnsureTextureGrain()
    {
        if (File.Exists(GrainMarker))
        {
            Debug.Log("[Tape] 贴图颗粒已存在，跳过：" + GrainMarker);
            return "";
        }

        string failed = "";
        foreach (string path in TexturePaths)
        {
            if (!File.Exists(path)) { failed += path + " 不存在；"; continue; }

            Texture2D src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!src.LoadImage(File.ReadAllBytes(path)))
            {
                Object.DestroyImmediate(src);
                failed += path + " 解码失败；";
                continue;
            }

            int w = src.width;
            int h = src.height;
            Color32[] srcPixels = src.GetPixels32();
            Color32[] px = new Color32[srcPixels.Length];
            float tau = Mathf.PI * 2f;

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    float n = Mathf.Sin(tau * (2f * u + 0.3f)) * Mathf.Sin(tau * (3f * v + 0.7f)) * 0.5f
                            + Mathf.Sin(tau * (5f * u - 2f * v) + 1.1f) * 0.3f
                            + Mathf.Sin(tau * (9f * u + 7f * v) + 2.2f) * 0.15f;
                    float tint = 1f + n * 0.02f;                                             // 亮度 ±2%
                    float a = 0.95f + (0.5f + 0.5f * Mathf.Sin(tau * (u + 2f * v))) * 0.04f;  // alpha 0.95–0.99

                    Color32 c = srcPixels[y * w + x];
                    px[y * w + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.Round(c.r * tint), 0f, 255f),
                        (byte)Mathf.Clamp(Mathf.Round(c.g * tint), 0f, 255f),
                        (byte)Mathf.Clamp(Mathf.Round(c.b * tint), 0f, 255f),
                        (byte)Mathf.Clamp(Mathf.Round(255f * a), 0f, 255f));
                }
            }

            Texture2D dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            dst.SetPixels32(px);
            dst.Apply();
            File.WriteAllBytes(path, dst.EncodeToPNG());
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(dst);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.sRGBTexture = true;
                imp.mipmapEnabled = true;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 8;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            Debug.Log("[Tape] 贴图颗粒：" + path + " " + w + "×" + h + "（无缝周期噪声，alpha 0.95–0.99）");
        }

        if (string.IsNullOrEmpty(failed))
        {
            File.WriteAllText(GrainMarker, "v1\n");
            AssetDatabase.Refresh();
        }
        return failed;
    }

    /// <summary>三套材质统一写入同一组“胶布质感”参数，切换材质时不会丢菲涅尔/噪点。</summary>
    static void ApplyTapeLook(Material mat)
    {
        mat.SetColor("_FresnelColor", new Color(1f, 0.95f, 0.86f, 1f));
        mat.SetFloat("_FresnelPower", 4f);
        mat.SetFloat("_FresnelStrength", 0.14f);
        mat.SetFloat("_EdgeFade", 0.22f);
        mat.SetFloat("_EdgeWidth", 0.06f);
        mat.SetFloat("_NoiseStrength", 0.10f);
        mat.SetFloat("_NoiseScale", 120f);
        mat.SetFloat("_SpecStrength", 0.05f);
        mat.SetFloat("_SpecPower", 9f);
        // 环境反射用与渐变天空盒相同的两段颜色，视觉上“反的就是头顶那片天”
        mat.SetColor("_EnvTopColor", TapeDemoLighting.SkyTop);
        mat.SetColor("_EnvHorizonColor", TapeDemoLighting.SkyHorizon);
        mat.SetFloat("_EnvReflStrength", 0.05f);
    }

    /// <summary>把运行时同款网格存成资源（有厚度 + 端部锯齿），菜单重复点会重建覆盖，不会产生第二个资源。</summary>
    public static Mesh CreateTapeMesh(float length, float width, float faceX,
                                      float thickness = 0.0005f, float tear = 0.002f)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Art/Meshes"))
            AssetDatabase.CreateFolder("Assets/Art", "Meshes");

        AssetDatabase.DeleteAsset(MeshPath);
        Mesh mesh = TapeStripMesh.Build(length, width, faceX, thickness, tear);
        AssetDatabase.CreateAsset(mesh, MeshPath);
        Debug.Log("[Tape] 已重建胶布网格 " + MeshPath + "：顶点 " + mesh.vertexCount +
                  "，三角面 " + (mesh.triangles.Length / 3) +
                  "，厚度 " + (thickness * 1000f).ToString("0.00") + "mm");
        return mesh;
    }

    /// <summary>
    /// 给 Cube / Sphere 换掉默认灰材质：同一张 512² 细噪点贴图 + 不同色调，低调且能看出 UV 正常。
    /// 返回 [Cube 材质, Sphere 材质]。
    /// </summary>
    public static Material[] CreateTargetMaterials()
    {
        EnsureTargetTexture();
        // 三个物体靠“色调 + 光泽”拉开：暖沙（Cube）、冷蓝灰（Sphere）、暖石（Rock）
        // 原来光泽度统一 0.1、金属度 0，全是纯漫反射 → 发灰发闷、轮廓靠背景硬撑。
        Material cube = EnsureTargetMat("DemoTarget_Cube", new Color(0.76f, 0.65f, 0.49f, 1f), new Vector2(2f, 2f), 0.32f, 0.06f);
        Material sphere = EnsureTargetMat("DemoTarget_Sphere", new Color(0.50f, 0.64f, 0.80f, 1f), new Vector2(3f, 3f), 0.40f, 0.10f);
        AssetDatabase.SaveAssets();
        return new Material[] { cube, sphere };
    }

    /// <summary>不规则目标专用石材：比球体更暖、更粗糙、贴图更密，避免和球体被看成同一种材质。</summary>
    public const string StoneMatPath = "Assets/Art/Materials/DemoTarget_Irregular.mat";

    public static Material EnsureStoneMaterial()
    {
        EnsureTargetTexture();
        Material stone = EnsureTargetMat("DemoTarget_Irregular",
            new Color(0.63f, 0.50f, 0.38f, 1f), new Vector2(4f, 4f), 0.22f, 0.03f);
        AssetDatabase.SaveAssets();
        return stone;
    }

    /// <summary>菜单入口：一键应用材质优化，不触碰灯光/相机，保持原有光影风格。</summary>
    [MenuItem("Tape/优化材质表现", false, 24)]
    public static void PolishMaterialsFromMenu()
    {
        Material[] mats = CreateTargetMaterials();
        Material stone = EnsureStoneMaterial();

        GameObject rock = GameObject.Find("DemoTarget_Irregular");
        if (rock == null) rock = GameObject.Find("DemoTarget_Mesh");
        if (rock != null)
        {
            MeshRenderer r = rock.GetComponentInChildren<MeshRenderer>();
            if (r != null && r.sharedMaterial != stone)
            {
                r.sharedMaterial = stone;
                EditorUtility.SetDirty(r);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(r.gameObject.scene);
                Debug.Log("[Tape] 不规则目标已换用独立石材：" + stone.name);
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[Tape] 材质优化完成：Cube(" + mats[0].name + ", gloss " + mats[0].GetFloat("_Glossiness") +
                  ") / Sphere(" + mats[1].name + ", gloss " + mats[1].GetFloat("_Glossiness") +
                  ") / Rock(" + stone.name + ", gloss " + stone.GetFloat("_Glossiness") + ")");
    }

    static Material EnsureTargetMat(string name, Color tint, Vector2 tiling, float glossiness = 0.1f, float metallic = 0f)
    {
        string path = MatFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Standard");
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.shader != shader) mat.shader = shader;
        mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(TargetTexPath);
        mat.mainTextureScale = tiling;
        mat.color = tint;
        mat.SetFloat("_Glossiness", glossiness);
        mat.SetFloat("_Metallic", metallic);
        mat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");   // 确保高光开启，形体转折才看得出来
        EditorUtility.SetDirty(mat);
        Debug.Log("[Tape] 目标材质 " + name + "：贴图=" + (mat.mainTexture != null) +
                  "，tiling=" + tiling + "，gloss=" + glossiness + "，metallic=" + metallic);
        return mat;
    }

    /// <summary>生成一张低对比的细噪点贴图（只在不存在时生成一次，重复点菜单不会覆盖）。</summary>
    static void EnsureTargetTexture()
    {
        if (File.Exists(TargetTexPath))
        {
            Debug.Log("[Tape] 目标贴图已存在：" + TargetTexPath);
            return;
        }

        int n = 512;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGB24, false);
        UnityEngine.Random.InitState(20261107);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float low = 0.84f + Mathf.PerlinNoise(x * 0.04f, y * 0.04f) * 0.12f;   // 低频起伏
                float grain = (UnityEngine.Random.value - 0.5f) * 0.06f;               // 细噪点
                float v = Mathf.Clamp01(low + grain);
                tex.SetPixel(x, y, new Color(v, v, v));
            }
        }
        tex.Apply();
        File.WriteAllBytes(TargetTexPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(TargetTexPath);

        TextureImporter imp = AssetImporter.GetAtPath(TargetTexPath) as TextureImporter;
        if (imp != null)
        {
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.sRGBTexture = true;
            imp.mipmapEnabled = true;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 8;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }
        Debug.Log("[Tape] 已生成目标贴图 " + TargetTexPath);
    }

    static Texture2D LoadTexture(string path, string legacy)
    {
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null && !string.IsNullOrEmpty(legacy))
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(legacy);   // 迁移没成功时兜底，不至于丢图
        return tex;
    }

    static void FixTextureImport()
    {
        foreach (string path in TexturePaths)
        {
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null)
            {
                Debug.LogWarning("[Tape] 贴图尚未被 Unity 导入：" + path);
                continue;
            }
            imp.wrapMode = TextureWrapMode.Repeat;   // 无缝平铺
            imp.sRGBTexture = true;                  // 颜色贴图走 sRGB
            imp.mipmapEnabled = true;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 8;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }
    }
}
