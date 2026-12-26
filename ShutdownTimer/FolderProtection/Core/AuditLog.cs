using System;
using System.IO;
using System.Text;

namespace FolderGuard.Core;

/// <summary>
/// 安全审计日志：记录解锁、密码验证失败、重新锁定、加密完成/失败等事件。
/// 保存为 %LOCALAPPDATA%\FolderGuard\logs\audit.log（纯文本，超过 1MB 自动轮换）。
/// </summary>
public static class AuditLog
{
    private static readonly object Gate = new();

    public static string FilePath
        => Path.Combine(Path.GetDirectoryName(Log.FilePath) ?? AppPaths.LogDir, "audit.log");

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                string path = FilePath;
                string? dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var fi = new FileInfo(path);
                if (fi.Exists && fi.Length > 1024 * 1024) fi.Delete();
                File.AppendAllText(path,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine,
                    Encoding.UTF8);
            }
        }
        catch { }
    }

    /// <summary>读取最后 maxLines 行（供页面查看）。</summary>
    public static string ReadTail(int maxLines = 200)
    {
        try
        {
            if (!File.Exists(FilePath)) return "（暂无审计日志）";
            string[] lines = File.ReadAllLines(FilePath);
            int start = Math.Max(0, lines.Length - maxLines);
            return string.Join(Environment.NewLine, lines, start, lines.Length - start);
        }
        catch (Exception ex) { return ex.Message; }
    }
}