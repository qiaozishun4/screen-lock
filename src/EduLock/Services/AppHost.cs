using System;
using System.Diagnostics;
using System.IO;
using EduLock.Models;

namespace EduLock.Services;

/// <summary>应用级服务的集中装配与持有。</summary>
public static class AppHost
{
    public static SettingsService Settings { get; private set; } = null!;
    public static TimetableService Timetable { get; private set; } = null!;
    public static LockService Lock { get; private set; } = null!;
    public static ScheduleMonitor Monitor { get; private set; } = null!;
    public static VolumeService Volume { get; private set; } = null!;
    public static AppLaunchService Launcher { get; private set; } = null!;
    public static NetworkService Network { get; private set; } = null!;

    private static Process? _watchdog;

    public static void Initialize()
    {
        Settings = new SettingsService();
        Settings.Load();

        Timetable = new TimetableService();
        var path = Settings.Current.TimetablePath;
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            try { Timetable.Load(path); }
            catch { /* 课表损坏时忽略，用户可重新导入 */ }
        }

        Network = new NetworkService();
        Lock = new LockService(Settings, Timetable, Network);
        Monitor = new ScheduleMonitor(Settings, Timetable, Lock);
        Volume = new VolumeService();
        Launcher = new AppLaunchService();

        Monitor.Start();
        SyncWatchdog();
    }

    /// <summary>根据当前“自动锁屏”是否开启，启动或停止看门狗进程。</summary>
    public static void SyncWatchdog()
    {
        if (Settings.Current.AutoLockMode != LockSpanMode.Off)
            StartWatchdog();
        else
            StopWatchdog();
    }

    public static void Shutdown()
    {
        // 先杀掉看门狗，确保用户主动退出时不会被重新拉起。
        StopWatchdog();
        Monitor?.Stop();
        Lock?.DisposeHook();
    }

    private static void StartWatchdog()
    {
        if (_watchdog is { HasExited: false })
            return;

        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                return;

            _watchdog = Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                Arguments = $"--watchdog {Environment.ProcessId}",
                UseShellExecute = false,
            });
        }
        catch
        {
            // 看门狗启动失败不影响主功能。
        }
    }

    private static void StopWatchdog()
    {
        try
        {
            if (_watchdog is { HasExited: false })
                _watchdog.Kill();
        }
        catch
        {
            // 忽略。
        }

        _watchdog = null;
    }
}
