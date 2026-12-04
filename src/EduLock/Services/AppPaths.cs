using System;
using System.IO;

namespace EduLock.Services;

/// <summary>绿色版数据目录：优先放在 exe 旁，不可写时回退到 %LocalAppData%。</summary>
public static class AppPaths
{
    private static string? _dataDir;

    public static string DataDir => _dataDir ??= Resolve();

    public static string SettingsFile => Path.Combine(DataDir, "settings.json");

    private static string Resolve()
    {
        var beside = Path.Combine(AppContext.BaseDirectory, "EduLock-data");
        if (TryEnsureWritable(beside, out _))
            return beside;

        var fallback = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "EduLock");
        Directory.CreateDirectory(fallback);
        return fallback;
    }

    private static bool TryEnsureWritable(string dir, out string error)
    {
        error = "";
        try
        {
            Directory.CreateDirectory(dir);
            var probe = Path.Combine(dir, ".write-test");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
