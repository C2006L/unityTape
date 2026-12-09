using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 菜单「Tape/创建不规则目标」：生成一个程序化的起伏网格（类似石头），
/// 挂 MeshCollider + Outline，接到 TapeDemoController.meshSurface，
/// 用来验证「任意不规则表面贴合」而不必先导入外部模型。
/// 网格会保存为 Assets/Art/Meshes/DemoTarget_Irregular.asset；换成自己的模型时，
/// 只需把模型拖进场景、加 MeshCollider，再把 Mesh Surface 字段指向它。
/// </summary>
public static class TapeDemoIrregular
{
    const string MeshFolder = "Assets/Art/Meshes";
    const string MeshPath = MeshFolder + "/DemoTarget_Irregular.asset";
    const string SphereMatPath = "Assets/Art/Materials/DemoTarget_Sphere.mat";
    const string MatPath = "Assets/Art/Materials/DemoTarget_Irregular.mat";

    [MenuItem("Tape/创建不规则目标", false, 22)]
    public static void CreateFromMenu()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Tape] 请先退出 Play 模式，再创建不规则目标。");
            return;
        }

        GameObject go = EnsureExists();
        if (go == null) return;

        Selection.activeGameObject = go;
        EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log("[Tape] 已创建不规则目标；按 Ctrl+S 保存场景后进入 Play，" +
                  "点「切换物体」即可切到「不规则网格」。");
    }

    /// <summary>检查缩放旋转后的立方体及不规则模型最终三角面的残留穿模。</summary>
    [MenuItem("Tape/校验不规则贴合（自检）", false, 23)]
    public static void ValidateFromMenu()
    {
        TapeSurfaceRegression.Run();
    }

    /// <summary>已有则复用并重新接线；没有则创建网格资源和场景对象。</summary>
    public static GameObject EnsureExists()
    {
        GameObject existing = TapeDemoSceneTools.FindTarget("DemoTarget_Irregular", "DemoTarget_Mesh");
        if (existing != null)
        {
            Wire(existing);
            return existing;
        }

        if (!AssetDatabase.IsValidFolder(MeshFolder))
            AssetDatabase.CreateFolder("Assets/Art", "Meshes");

        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (mesh == null)
        {
            mesh = BuildRock(0.42f, 48, 24);
            mesh.name = "DemoTarget_Irregular";
            AssetDatabase.CreateAsset(mesh, MeshPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(MeshPath);
        }

        GameObject go = new GameObject("DemoTarget_Irregular");
        Undo.RegisterCreatedObjectUndo(go, "Create Irregular Target");
        go.transform.position = new Vector3(1.55f, 1.18f, 0.15f);
        go.transform.localScale = new Vector3(1.10f, 0.82f, 1.00f);

        MeshFilter filter = go.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = ResolveMaterial();

        MeshCollider collider = go.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        collider.convex = false;

        TapeDemoSceneTools.SetupOutline(go);
        Wire(go);

        Debug.Log("[Tape] 不规则目标已生成：顶点 " + mesh.vertexCount + "，三角面 " +
                  (mesh.triangles.Length / 3) + "，MeshCollider=非凸");
        return go;
    }

    static Material ResolveMaterial()
    {
        // 优先用独立石材：否则不规则网格和球体共用同一材质，看起来像同一种物体
        Material stone = AssetDatabase.LoadAssetAtPath<Material>(TapeDemoAssets.StoneMatPath);
        if (stone == null) stone = TapeDemoAssets.EnsureStoneMaterial();
        if (stone != null) return stone;

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(SphereMatPath);
        if (mat != null) return mat;

        Material[] mats = TapeDemoAssets.CreateTargetMaterials();
        if (mats != null && mats.Length > 1 && mats[1] != null) return mats[1];

        mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Standard"));
            mat.color = new Color(0.58f, 0.64f, 0.70f, 1f);
            mat.SetFloat("_Glossiness", 0.1f);
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        return mat;
    }

    static void Wire(GameObject go)
    {
        TapeDemoController ctrl = UnityEngine.Object.FindObjectOfType<TapeDemoController>();
        if (ctrl == null)
        {
            Debug.LogWarning("[Tape] 场景里没有 TapeDemoController，先跑「Tape/一键接线」。");
            return;
        }

        ctrl.meshSurface = go.transform;
        ctrl.meshHighlight = go.GetComponent<Outline>();
        EditorUtility.SetDirty(ctrl);
        Debug.Log("[Tape] 不规则目标已接到 TapeDemoController.meshSurface / meshHighlight");
    }

    /// <summary>UV 球 + 多组低频径向起伏；星形结构保证射线投影和法线方向都稳定。</summary>
    static Mesh BuildRock(float radius, int lon, int lat)
    {
        int nx = lon + 1;
        int ny = lat + 1;
        Vector3[] verts = new Vector3[nx * ny];
        Vector2[] uvs = new Vector2[nx * ny];
        int[] tris = new int[lon * lat * 6];
        int t = 0;

        for (int y = 0; y < ny; y++)
        {
            float v = y / (float)lat;
            float theta = v * Mathf.PI;
            for (int x = 0; x < nx; x++)
            {
                float u = x / (float)lon;
                float phi = u * Mathf.PI * 2f;
                Vector3 dir = new Vector3(
                    Mathf.Sin(theta) * Mathf.Cos(phi),
                    Mathf.Cos(theta),
                    Mathf.Sin(theta) * Mathf.Sin(phi));

                // 三组不同频率的起伏叠在一起，避免规则球面感；幅度控制在 ±18% 内，保持星形
                float bump = 1f
                    + 0.10f * Mathf.Sin(3f * phi + 0.7f) * Mathf.Sin(2f * theta)
                    + 0.06f * Mathf.Sin(5f * phi - 1.1f) * Mathf.Sin(3f * theta + 0.4f)
                    + 0.035f * Mathf.Sin(9f * phi + 0.3f) * Mathf.Sin(5f * theta);

                verts[y * nx + x] = dir * (radius * bump);
                uvs[y * nx + x] = new Vector2(u, 1f - v);
            }
        }

        for (int y = 0; y < lat; y++)
        {
            for (int x = 0; x < lon; x++)
            {
                int a = y * nx + x;
                int b = a + 1;
                int c = a + nx;
                int d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "TapeIrregularDemo";
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        // 兜底：如果整体法线朝内（绕序反了），翻转三角形，保证正面可见
        Vector3[] normals = mesh.normals;
        float dot = 0f;
        for (int i = 0; i < normals.Length; i++) dot += Vector3.Dot(normals[i], verts[i]);
        if (dot < 0f)
        {
            int[] flipped = mesh.triangles;
            for (int i = 0; i < flipped.Length; i += 3)
            {
                int tmp = flipped[i + 1];
                flipped[i + 1] = flipped[i + 2];
                flipped[i + 2] = tmp;
            }
            mesh.triangles = flipped;
            mesh.RecalculateNormals();
        }

        return mesh;
    }
}
