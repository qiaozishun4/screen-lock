using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace EduLock.Services;

/// <summary>低级键盘钩子：锁屏期间屏蔽 Win 键、Alt+Tab、Alt+F4、Ctrl+Esc 等常见“破解”组合键。</summary>
public sealed class KeyboardHook : IDisposable
{
    private const uint WM_QUIT = 0x0012;

    private NativeMethods.LowLevelKeyboardProc? _proc;
    private IntPtr _hook = IntPtr.Zero;
    private Thread? _thread;
    private uint _threadId;
    private volatile bool _blocking;

    public bool IsBlocking
    {
        get => _blocking;
        set => _blocking = value;
    }

    public void Start()
    {
        if (_thread is not null)
            return;

        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "EduLock.KeyboardHook",
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    private void Run()
    {
        _threadId = NativeMethods.GetCurrentThreadId();
        _proc = HookCallback;
        _hook = NativeMethods.SetWindowsHookEx(
            NativeMethods.WH_KEYBOARD_LL,
            _proc,
            NativeMethods.GetModuleHandle(null),
            0);

        while (NativeMethods.GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            NativeMethods.TranslateMessage(ref msg);
            NativeMethods.DispatchMessage(ref msg);
        }

        if (_hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _blocking)
        {
            var message = wParam.ToInt32();
            if (message is NativeMethods.WM_KEYDOWN or NativeMethods.WM_KEYUP
                or NativeMethods.WM_SYSKEYDOWN or NativeMethods.WM_SYSKEYUP)
            {
                var vk = Marshal.ReadInt32(lParam);
                if (ShouldBlock(vk))
                    return 1;
            }
        }

        return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private static bool ShouldBlock(int vk)
    {
        var alt = IsDown(NativeMethods.VK_MENU);
        var ctrl = IsDown(NativeMethods.VK_CONTROL);
        var shift = IsDown(NativeMethods.VK_SHIFT);

        if (vk is NativeMethods.VK_LWIN or NativeMethods.VK_RWIN)
            return true;
        if (alt && vk is NativeMethods.VK_TAB or NativeMethods.VK_ESCAPE or NativeMethods.VK_F4)
            return true;
        if (ctrl && vk == NativeMethods.VK_ESCAPE)
            return true;
        if (ctrl && shift && vk == NativeMethods.VK_ESCAPE)
            return true;

        return false;
    }

    private static bool IsDown(int vk) => (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;

    public void Dispose()
    {
        if (_thread is null)
            return;

        if (_threadId != 0)
            NativeMethods.PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);

        if (!_thread.Join(1000) && _hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }

        _thread = null;
        _proc = null;
    }
}
