using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using EduLock.Services;
using EduLock.ViewModels;

namespace EduLock;

public partial class App : Application
{
    private TrayIcon? _trayIcon;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        AppHost.Initialize();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var viewModel = new MainViewModel(
                AppHost.Settings,
                AppHost.Timetable,
                AppHost.Monitor,
                AppHost.Lock,
                AppHost.Volume,
                AppHost.Launcher,
                AppHost.Network);

            var window = new MainWindow(viewModel);
            desktop.MainWindow = window;
            window.Show();

            SetupTray(desktop, window);
            desktop.Exit += (_, _) => AppHost.Shutdown();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void SetupTray(IClassicDesktopStyleApplicationLifetime desktop, MainWindow window)
    {
        try
        {
            var showItem = new NativeMenuItem("显示主界面");
            showItem.Click += (_, _) =>
            {
                window.Show();
                window.WindowState = WindowState.Normal;
                window.Activate();
            };

            var lockItem = new NativeMenuItem("立即锁屏");
            lockItem.Click += (_, _) => AppHost.Lock.Lock(LockReason.Manual);

            var exitItem = new NativeMenuItem("退出");
            exitItem.Click += (_, _) =>
            {
                AppHost.Shutdown();
                window.AllowCloseAndExit();
                desktop.Shutdown();
            };

            var menu = new NativeMenu();
            menu.Items.Add(showItem);
            menu.Items.Add(lockItem);
            menu.Items.Add(new NativeMenuItemSeparator());
            menu.Items.Add(exitItem);

            _trayIcon = new TrayIcon
            {
                ToolTipText = "电教管理 · EduLock",
                Menu = menu,
            };

            try
            {
                using var stream = AssetLoader.Open(new Uri("avares://EduLock/Assets/icon.png"));
                _trayIcon.Icon = new WindowIcon(stream);
            }
            catch
            {
                // 无图标时仍尝试显示托盘。
            }

            _trayIcon.Clicked += (_, _) =>
            {
                window.Show();
                window.Activate();
            };

            _trayIcon.IsVisible = true;
            TrayIcon.SetIcons(this, new TrayIcons { _trayIcon });
        }
        catch
        {
            // 托盘不可用时忽略，主窗口仍可用。
        }
    }
}
