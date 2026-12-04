using System;
using System.Collections.Generic;
using System.Diagnostics;
using Avalonia.Threading;
using EduLock.Models;
using EduLock.Views;
using Microsoft.Win32;

namespace EduLock.Services;

public enum LockReason
{
    Manual,
    Auto,
}

public class LockService
{
    private const string PolicyKey = @"Software\Microsoft\Windows\CurrentVersion\Policies\System";

    private readonly SettingsService _settings;
    private readonly TimetableService _timetable;
    private readonly NetworkService _network;
    private readonly KeyboardHook _keyboardHook = new();
    private readonly DispatcherTimer _guardTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

    private LockWindow? _window;
    private IntPtr _hwnd = IntPtr.Zero;
    private object? _previousTaskManagerValue;
    private bool _taskManagerTouched;
    private bool _taskbarHidden;

    public LockService(SettingsService settings, TimetableService timetable, NetworkService network)
    {
        _settings = settings;
        _timetable = timetable;
        _network = network;
        _guardTimer.Tick += (_, _) => Reassert();
    }

    public event Action? StateChanged;

    /// <summary>解锁后触发，参数为是否为教师手动解锁。</summary>
    public event Action<bool>? Unlocked;

    public bool IsLocked => _window is not null && _window.IsVisible;

    public LockReason Reason { get; private set; } = LockReason.Manual;

    public void Lock(LockReason reason)
    {
        if (IsLocked)
        {
            Reason = reason;
            return;
        }

        Reason = reason;

        if (_settings.Current.Protection == ProtectionMode.ProtectOnly)
        {
            // 仅防护：不覆盖屏幕，只保持后台监控。
            StateChanged?.Invoke();
            return;
        }

        var window = new LockWindow(_settings);
        window.UnlockRequested += () => Unlock(true);
        window.SetInfo(_settings.Current.ClassName, CurrentLessonText(), CurrentLessonRange());
        _window = window;

        if (_settings.Current.BlockKeyboard)
        {
            _keyboardHook.Start();
            _keyboardHook.IsBlocking = true;
        }

        if (_settings.Current.Protection == ProtectionMode.FullLock && _settings.Current.BlockTaskManager)
            SetTaskManagerDisabled(true);

        window.Show();
        window.Activate();

        _hwnd = window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;

        ApplyNetworkControls();

        if (_settings.Current.HideTaskbar)
        {
            TaskbarController.SetVisible(false);
            _taskbarHidden = true;
        }

        // 立即强制置顶并隐藏任务栏，随后由守护计时器持续维持。
        Reassert();
        _guardTimer.Start();
        StateChanged?.Invoke();
    }

    public void Unlock(bool manual = true)
    {
        _keyboardHook.IsBlocking = false;

        if (_taskManagerTouched)
            SetTaskManagerDisabled(false);

        _guardTimer.Stop();

        RestoreNetworkControls();

        if (_taskbarHidden)
        {
            TaskbarController.SetVisible(true);
            _taskbarHidden = false;
        }

        var window = _window;
        _window = null;
        _hwnd = IntPtr.Zero;
        window?.AllowClose();

        StateChanged?.Invoke();
        Unlocked?.Invoke(manual);
    }

    /// <summary>按配置对锁屏期间的网络进行管控。</summary>
    private void ApplyNetworkControls()
    {
        var s = _settings.Current;

        if (s.CutNetworkOnLock)
            _network.SetAllEnabled(false);

        if (s.BlockSitesOnLock)
            _network.ApplyHostsBlock(s.BlockedSites);
    }

    private void RestoreNetworkControls()
    {
        var s = _settings.Current;

        if (s.CutNetworkOnLock)
            _network.SetAllEnabled(true);

        // 无论是否开启屏蔽，都清理 EduLock 写入的 hosts 标记块。
        _network.RemoveHostsBlock();
    }

    /// <summary>锁屏期间一旦出现就立即隐藏的 Shell 宿主进程（开始菜单 / 搜索 / 操作中心）。</summary>
    private static readonly HashSet<string> ShellHostProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "StartMenuExperienceHost",
        "SearchHost",
        "ShellExperienceHost",
    };

    /// <summary>周期性维持锁屏窗口置顶、隐藏任务栏并保持前台，防止被其它窗口覆盖。</summary>
    private void Reassert()
    {
        if (_window is null)
            return;

        if (_hwnd == IntPtr.Zero)
            _hwnd = _window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;

        // 主动关闭/隐藏可能因触屏手势或 Win 键弹出的开始菜单、搜索、操作中心。
        DismissShellWindows();

        if (_hwnd != IntPtr.Zero)
        {
            NativeMethods.SetWindowPos(
                _hwnd,
                NativeMethods.HWND_TOPMOST,
                0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        }

        if (_taskbarHidden)
            TaskbarController.SetVisible(false);

        // 当前台被别的窗口（开始菜单 / 任意程序）夺走时，强制抢回锁屏窗口。
        var fg = NativeMethods.GetForegroundWindow();
        if (fg != _hwnd)
            ForceForeground(_hwnd);

        if (!_window.IsActive)
            _window.Activate();
    }

    private void DismissShellWindows()
    {
        NativeMethods.EnumWindows((h, _) =>
        {
            if (!NativeMethods.IsWindowVisible(h))
                return true;

            NativeMethods.GetWindowThreadProcessId(h, out var pid);
            if (pid == 0)
                return true;

            try
            {
                using var proc = Process.GetProcessById((int)pid);
                if (ShellHostProcesses.Contains(proc.ProcessName))
                {
                    NativeMethods.ShowWindow(h, NativeMethods.SW_HIDE);
                    NativeMethods.PostMessage(h, NativeMethods.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                }
            }
            catch
            {
                // 进程已退出等情况忽略。
            }

            return true;
        }, IntPtr.Zero);
    }

    /// <summary>绕过前台锁定限制，强制把指定窗口设为前台窗口。</summary>
    private static void ForceForeground(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
            return;

        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground == hwnd)
            return;

        var fgThread = NativeMethods.GetWindowThreadProcessId(foreground, out _);
        var curThread = NativeMethods.GetCurrentThreadId();

        bool attached = false;
        if (fgThread != 0 && fgThread != curThread)
        {
            attached = NativeMethods.AttachThreadInput(curThread, fgThread, true);
        }

        NativeMethods.SetForegroundWindow(hwnd);
        NativeMethods.ShowWindow(hwnd, NativeMethods.SW_SHOW);

        if (attached)
            NativeMethods.AttachThreadInput(curThread, fgThread, false);
    }

    private string CurrentLessonText()
    {
        var current = _timetable.GetCurrent(DateTime.Now);
        if (current is null)
            return "当前无课程";
        var subject = _timetable.GetSubject(current.Subject);
        var teacher = subject?.Teacher;
        return string.IsNullOrWhiteSpace(teacher)
            ? current.Subject
            : $"{current.Subject} · {teacher}";
    }

    private string CurrentLessonRange()
    {
        var current = _timetable.GetCurrent(DateTime.Now);
        return current is null ? "" : TimetableService.FormatRange(current);
    }

    private void SetTaskManagerDisabled(bool disabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(PolicyKey);
            if (key is null)
                return;

            if (disabled)
            {
                _previousTaskManagerValue = key.GetValue("DisableTaskMgr");
                key.SetValue("DisableTaskMgr", 1, RegistryValueKind.DWord);
                _taskManagerTouched = true;
            }
            else
            {
                if (_previousTaskManagerValue is null)
                    key.DeleteValue("DisableTaskMgr", false);
                else
                    key.SetValue("DisableTaskMgr", _previousTaskManagerValue, RegistryValueKind.DWord);
                _taskManagerTouched = false;
            }
        }
        catch
        {
            // 无权限时忽略。
        }
    }

    public void DisposeHook()
    {
        _keyboardHook.Dispose();
    }
}
