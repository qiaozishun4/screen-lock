using Avalonia;
using System;
using EduLock.Services;

namespace EduLock;

class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // 看门狗模式：以独立进程监控主程序，进程被结束后重新拉起。
        if (args.Length >= 2 && args[0] == "--watchdog" && int.TryParse(args[1], out var parentPid))
        {
            WatchdogRunner.Run(parentPid);
            return;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
