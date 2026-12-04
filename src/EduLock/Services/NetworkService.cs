using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Security.Principal;

namespace EduLock.Services;

public sealed record AdapterInfo(string Name, bool Connected, bool Enabled);

/// <summary>网络管控：网卡开关、hosts 屏蔽、连通状态查询。</summary>
public sealed class NetworkService
{
    private const string MarkerStart = "# === EduLock Block Start ===";
    private const string MarkerEnd = "# === EduLock Block End ===";

    private static string HostsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");

    public static bool IsAdministrator
    {
        get
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>列出物理网卡及其连接状态。</summary>
    public IReadOnlyList<AdapterInfo> GetAdapters()
    {
        var list = new List<AdapterInfo>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, NetConnectionStatus, NetEnabled FROM Win32_NetworkAdapter WHERE PhysicalAdapter = TRUE");
            foreach (ManagementObject mo in searcher.Get())
            {
                var name = mo["Name"]?.ToString() ?? "";
                var status = Convert.ToInt32(mo["NetConnectionStatus"] ?? 0);
                var enabled = mo["NetEnabled"] is bool b && b;
                list.Add(new AdapterInfo(name, status == 2, enabled));
            }
        }
        catch
        {
            // 无权限或 WMI 不可用时返回空。
        }

        return list;
    }

    public string StatusSummary()
    {
        var adapters = GetAdapters();
        if (adapters.Count == 0)
            return "未检测到网络适配器（或缺少权限）";

        var connected = adapters.Where(a => a.Connected).Select(a => a.Name).ToList();
        return connected.Count > 0
            ? "已连接：" + string.Join("，", connected)
            : $"未连接（共 {adapters.Count} 个适配器）";
    }

    public bool AnyConnected() => GetAdapters().Any(a => a.Connected);

    /// <summary>启用 / 禁用全部物理网卡，返回成功操作的网卡数量。</summary>
    public int SetAllEnabled(bool enabled)
    {
        var count = 0;
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, NetEnabled FROM Win32_NetworkAdapter WHERE PhysicalAdapter = TRUE");
            foreach (ManagementObject mo in searcher.Get())
            {
                var netEnabled = mo["NetEnabled"] is bool b && b;
                if (netEnabled == enabled)
                    continue;

                try
                {
                    mo.InvokeMethod(enabled ? "Enable" : "Disable", Array.Empty<object>());
                    count++;
                }
                catch
                {
                    // 单个网卡失败忽略。
                }
            }
        }
        catch
        {
            // 无权限时忽略。
        }

        return count;
    }

    /// <summary>把屏蔽域名写入 hosts 文件（带标记块，可回滚）。</summary>
    public bool ApplyHostsBlock(IEnumerable<string> domains)
    {
        var list = domains
            .Select(d => d.Trim())
            .Where(d => d.Length > 0)
            .Distinct()
            .ToList();

        if (list.Count == 0)
        {
            RemoveHostsBlock();
            return true;
        }

        try
        {
            var lines = File.Exists(HostsPath) ? File.ReadAllLines(HostsPath).ToList() : new List<string>();
            RemoveBlockSection(lines);
            lines.Add(MarkerStart);
            foreach (var domain in list)
                lines.Add($"0.0.0.0 {domain}");
            lines.Add(MarkerEnd);
            File.WriteAllLines(HostsPath, lines);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>移除 EduLock 写入的 hosts 屏蔽块。</summary>
    public void RemoveHostsBlock()
    {
        try
        {
            if (!File.Exists(HostsPath))
                return;

            var lines = File.ReadAllLines(HostsPath).ToList();
            if (RemoveBlockSection(lines))
                File.WriteAllLines(HostsPath, lines);
        }
        catch
        {
            // 无权限时忽略。
        }
    }

    private static bool RemoveBlockSection(List<string> lines)
    {
        var start = lines.FindIndex(l => l.Trim() == MarkerStart);
        if (start < 0)
            return false;

        var end = lines.FindIndex(start, l => l.Trim() == MarkerEnd);
        if (end < 0)
            end = lines.Count - 1;

        lines.RemoveRange(start, end - start + 1);
        return true;
    }
}
