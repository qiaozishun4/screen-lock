using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace EduLock.Services;

/// <summary>
/// 看门狗：作为独立进程监控主程序。主程序若被强行结束（且仍处于需锁屏状态），
/// 看门狗会重新拉起主程序，从而重新进入锁定流程。
/// </summary>
public static class WatchdogRunner
{
    /// <summary>主程序存活时间短于该值时视为崩溃重启，放弃再拉起，避免死循环。</summary>
    private static readonly TimeSpan MinLifetime = TimeSpan.FromSeconds(10);

    public static void Run(int parentPid)
    {
        try
        {
            Process parent;
            try
            {
                parent = Process.GetProcessById(parentPid);
            }
            catch
            {
                return; // 主程序已不存在。
            }

            var started = DateTime.UtcNow;
            parent.WaitForExit();
            var lifetime = DateTime.UtcNow - started;

            if (lifetime < MinLifetime)
                return;

            if (!ShouldRelock())
                return;

            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                return;

            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
        }
        catch
        {
            // 看门狗任何异常都直接退出，不影响系统。
        }
    }

    /// <summary>读取配置：只有自动锁屏未关闭时才需要重新拉起主程序。</summary>
    private static bool ShouldRelock()
    {
        try
        {
            var file = Path.Combine(AppContext.BaseDirectory, "EduLock-data", "settings.json");
            if (!File.Exists(file))
            {
                file = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "EduLock",
                    "settings.json");
            }

            if (!File.Exists(file))
                return false;

            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            return doc.RootElement.TryGetProperty("AutoLockMode", out var value)
                   && value.ValueKind == JsonValueKind.Number
                   && value.GetInt32() != 0;
        }
        catch
        {
            return false;
        }
    }
}
