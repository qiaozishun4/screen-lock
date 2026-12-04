using System.Collections.Generic;

namespace EduLock.Models;

/// <summary>锁屏强度。</summary>
public enum ProtectionMode
{
    /// <summary>仅防护：不显示全屏遮罩，只按课表做提示与监控。</summary>
    ProtectOnly = 0,

    /// <summary>仅锁屏：全屏遮罩 + 密码解锁，不屏蔽系统快捷键。</summary>
    LockOnly = 1,

    /// <summary>完全锁定：全屏遮罩 + 密码解锁 + 屏蔽快捷键 + 禁用任务管理器。</summary>
    FullLock = 2,
}

/// <summary>自动锁屏时段策略。</summary>
public enum LockSpanMode
{
    /// <summary>关闭自动锁屏。</summary>
    Off = 0,

    /// <summary>仅在上课节次内锁屏，课间自动解锁。</summary>
    PeriodsOnly = 1,

    /// <summary>从当天第一节课开始到最后一节课结束全程锁屏（含课间）。</summary>
    WholeSchoolDay = 2,
}

public class ManagedApp
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public string Arguments { get; set; } = "";
}

public class AppSettings
{
    public string ClassName { get; set; } = "高一(1)班";
    public string? TimetablePath { get; set; }

    public LockSpanMode AutoLockMode { get; set; } = LockSpanMode.PeriodsOnly;
    public ProtectionMode Protection { get; set; } = ProtectionMode.FullLock;

    /// <summary>不触发自动锁屏的科目（如午休、早读、早操）。</summary>
    public List<string> ExemptSubjects { get; set; } = new() { "午休", "早读", "早操", "眼保健操" };

    public bool BlockKeyboard { get; set; } = true;
    public bool BlockTaskManager { get; set; } = true;

    /// <summary>锁定期间隐藏系统任务栏。</summary>
    public bool HideTaskbar { get; set; } = true;

    /// <summary>锁定期间断开网络（禁用网卡）。</summary>
    public bool CutNetworkOnLock { get; set; }

    /// <summary>锁定期间通过 hosts 屏蔽指定网站。</summary>
    public bool BlockSitesOnLock { get; set; }

    /// <summary>要屏蔽的网站域名列表。</summary>
    public List<string> BlockedSites { get; set; } = new();

    public string PasswordHash { get; set; } = "";
    public string PasswordSalt { get; set; } = "";

    public List<ManagedApp> Apps { get; set; } = new();
}
