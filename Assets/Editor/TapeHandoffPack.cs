using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Runtime assets only: never imports this project's Editor tools or project settings.
public static class TapeHandoffPack
{
    static readonly string[] Roots = {
        "Assets/Art", "Assets/Scripts", "Assets/Scenes/main.unity",
        "Assets/QuickOutline/Scripts", "Assets/QuickOutline/Resources",
        "Assets/TextMesh Pro/Fonts", "Assets/TextMesh Pro/Shaders",
        "Assets/TextMesh Pro/Resources", "Assets/TextMesh Pro/Sprites"
    };

    [MenuItem("Tape/导出学长移植资源包")]
    public static void Export()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("请退出 Play 后导出。");
        string output = null;
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (args[i] == "-tapeHandoffOutput") output = args[i + 1];
        if (string.IsNullOrEmpty(output))
            output = EditorUtility.SaveFilePanel("导出移植资源包", Path.GetDirectoryName(Application.dataPath), "TapeDemo_Runtime", "unitypackage");
        if (string.IsNullOrEmpty(output)) return;
        var paths = AssetDatabase.GetAllAssetPaths()
            .Where(p => Roots.Any(r => p == r || p.StartsWith(r + "/", StringComparison.Ordinal)))
            .ToArray();
        // Gather dependencies explicitly: IncludeDependencies can pull unrelated script assemblies.
        var assets = paths.Concat(AssetDatabase.GetDependencies(paths, true))
            .Where(p => p.StartsWith("Assets/", StringComparison.Ordinal) &&
                !p.StartsWith("Assets/Editor/", StringComparison.Ordinal) &&
                !p.StartsWith("Assets/__Tape", StringComparison.Ordinal))
            .Distinct().OrderBy(p => p, StringComparer.Ordinal).ToArray();
        if (!assets.Contains("Assets/Scenes/main.unity")) throw new Exception("主场景缺失，取消导出。");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
        AssetDatabase.ExportPackage(assets, output, ExportPackageOptions.Default);
        File.WriteAllLines(Path.ChangeExtension(output, ".assets.txt"), assets);
        Debug.Log("PASS handoff export: " + assets.Length + " asset paths -> " + output);
    }
}
