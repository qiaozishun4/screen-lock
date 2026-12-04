using System;
using System.Collections.Generic;
using System.Text;

namespace EduLock.Services;

/// <summary>显示 / 隐藏 Windows 任务栏（含多显示器的副任务栏）。</summary>
public static class TaskbarController
{
    private static readonly string[] TaskbarClasses = { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

    public static void SetVisible(bool visible)
    {
        foreach (var handle in FindTaskbars())
        {
            try
            {
                NativeMethods.ShowWindow(handle, visible ? NativeMethods.SW_SHOW : NativeMethods.SW_HIDE);
            }
            catch
            {
                // 忽略单个窗口失败。
            }
        }
    }

    private static IEnumerable<IntPtr> FindTaskbars()
    {
        var result = new List<IntPtr>();
        NativeMethods.EnumWindows((hWnd, _) =>
        {
            var sb = new StringBuilder(256);
            NativeMethods.GetClassName(hWnd, sb, sb.Capacity);
            var cls = sb.ToString();
            foreach (var target in TaskbarClasses)
            {
                if (string.Equals(cls, target, StringComparison.Ordinal))
                {
                    result.Add(hWnd);
                    break;
                }
            }
            return true;
        }, IntPtr.Zero);
        return result;
    }
}
