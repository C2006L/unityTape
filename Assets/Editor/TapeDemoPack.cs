using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 菜单「Tape/导出提交包」：把整个工程压成 zip 放到工程上级目录（也就是人机交互\ 下），
/// 排除缓存、Git 历史、本机用户设置和构建产物。
/// 不会自动执行，需要手动点。
/// </summary>
public static class TapeDemoPack
{
    const string GroupNo = "05";                 // 组号，按需改
    const string DemoName = "胶布演示";
    static readonly string[] ExcludedDirs = { "Library", "Temp", "Logs", "obj", ".vs", "Build", "Builds", "_backup", ".git", "UserSettings", ".idea", ".vscode", "MemoryCaptures", "Recordings" };

    [MenuItem("Tape/导出提交包")]
    static void Export()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Tape] 请先退出 Play 模式，再点「Tape/导出提交包」。");
            return;
        }

        string root = Directory.GetCurrentDirectory();          // Unity 的当前目录就是工程根
        if (!Directory.Exists(Path.Combine(root, "Assets")))
        {
            Debug.LogError("[Tape] 当前目录不像工程根（找不到 Assets）：" + root + "，打包取消。");
            return;
        }
        string outDir = Path.GetDirectoryName(root);            // …\人机交互
        string zipName = "数媒-" + GroupNo + "-" + DemoName + "-" + DateTime.Now.ToString("yyyyMMdd") + ".zip";
        string zipPath = Path.Combine(outDir, zipName);

        List<string> files = new List<string>();
        Collect(root, files);
        long total = 0;
        foreach (string f in files) total += new FileInfo(f).Length;
        Debug.Log("[Tape] 打包前：" + files.Count + " 个文件，共 " + Mb(total) + " MB → " + zipPath);

        if (File.Exists(zipPath)) File.Delete(zipPath);

        int skipped = 0;
        try
        {
            using (FileStream fs = new FileStream(zipPath, FileMode.CreateNew))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                foreach (string f in files)
                {
                    string rel = f.Substring(root.Length + 1).Replace('\\', '/');
                    try
                    {
                        // 写全名：UnityEngine 也有 CompressionLevel，会撞名
                        ZipArchiveEntry entry = zip.CreateEntry("Tape/" + rel,
                            System.IO.Compression.CompressionLevel.Optimal);
                        using (Stream s = entry.Open())
                        using (FileStream src = File.OpenRead(f))
                            src.CopyTo(s);
                    }
                    catch (Exception e)
                    {
                        skipped++;
                        Debug.LogWarning("[Tape] 跳过被占用/读不了的文件：" + rel + "（" + e.GetType().Name + "）");
                    }
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[Tape] 打包失败：" + e);
            return;
        }

        long zipBytes = File.Exists(zipPath) ? new FileInfo(zipPath).Length : 0;
        Debug.Log("[Tape] 打包完成：" + zipPath + "；体积 " + Mb(zipBytes) + " MB；跳过 " + skipped + " 个文件");
    }

    /// <summary>递归收集文件，遇到排除目录就整棵跳过。</summary>
    static void Collect(string dir, List<string> files)
    {
        foreach (string f in Directory.GetFiles(dir))
        {
            if (f.EndsWith(".tmp") || f.EndsWith(".lock")) continue;
            files.Add(f);
        }
        foreach (string d in Directory.GetDirectories(dir))
        {
            string name = Path.GetFileName(d);
            if (Array.Exists(ExcludedDirs, x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase))) continue;
            Collect(d, files);
        }
    }

    static string Mb(long bytes) { return (bytes / 1024f / 1024f).ToString("0.0"); }
}
