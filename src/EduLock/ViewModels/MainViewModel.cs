using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using EduLock.Models;
using EduLock.Services;

namespace EduLock.ViewModels;

public class MainViewModel : ObservableObject
{
    private static readonly CultureInfo Zh = new("zh-CN");

    private readonly SettingsService _settings;
    private readonly TimetableService _timetable;
    private readonly ScheduleMonitor _monitor;
    private readonly LockService _lock;
    private readonly VolumeService _volume;
    private readonly AppLaunchService _launcher;
    private readonly NetworkService _network;

    private string _lessonsSignature = "";
    private DateTime _lastVolumeSync = DateTime.MinValue;
    private DateTime _lastNetworkSync = DateTime.MinValue;

    public MainViewModel(
        SettingsService settings,
        TimetableService timetable,
        ScheduleMonitor monitor,
        LockService @lock,
        VolumeService volume,
        AppLaunchService launcher,
        NetworkService network)
    {
        _settings = settings;
        _timetable = timetable;
        _monitor = monitor;
        _lock = @lock;
        _volume = volume;
        _launcher = launcher;
        _network = network;

        LockNowCommand = new RelayCommand(() => _lock.Lock(LockReason.Manual));
        ImportTimetableCommand = new RelayCommand(async () => await ImportTimetableAsync());
        SaveSettingsCommand = new RelayCommand(SaveSettings);
        SetPasswordCommand = new RelayCommand(SetPassword);
        ToggleMuteCommand = new RelayCommand(ToggleMute);
        OpenDataFolderCommand = new RelayCommand(OpenDataFolder);
        AddAppCommand = new RelayCommand(AddApp);
        RemoveAppCommand = new RelayCommand(p => RemoveApp(p as ManagedAppItem));
        LaunchAppCommand = new RelayCommand(p => LaunchApp(p as ManagedAppItem));
        CutNetworkNowCommand = new RelayCommand(CutNetworkNow);
        RestoreNetworkNowCommand = new RelayCommand(RestoreNetworkNow);
        RefreshNetworkCommand = new RelayCommand(RefreshNetwork);

        LoadFromSettings();
        RefreshNetwork();
        _monitor.Tick += OnTick;
    }

    /// <summary>由视图注入：选择课表文件。</summary>
    public Func<Task<string?>>? PickTimetableFile { get; set; }

    public ObservableCollection<LessonItem> TodayLessons { get; } = new();

    public ObservableCollection<ManagedAppItem> Apps { get; } = new();

    public RelayCommand LockNowCommand { get; }
    public RelayCommand ImportTimetableCommand { get; }
    public RelayCommand SaveSettingsCommand { get; }
    public RelayCommand SetPasswordCommand { get; }
    public RelayCommand ToggleMuteCommand { get; }
    public RelayCommand OpenDataFolderCommand { get; }
    public RelayCommand AddAppCommand { get; }
    public RelayCommand RemoveAppCommand { get; }
    public RelayCommand LaunchAppCommand { get; }
    public RelayCommand CutNetworkNowCommand { get; }
    public RelayCommand RestoreNetworkNowCommand { get; }
    public RelayCommand RefreshNetworkCommand { get; }

    // ---- 实时状态 ----
    private string _clockText = "";
    public string ClockText { get => _clockText; set => SetProperty(ref _clockText, value); }

    private string _dateText = "";
    public string DateText { get => _dateText; set => SetProperty(ref _dateText, value); }

    private string _classText = "";
    public string ClassText { get => _classText; set => SetProperty(ref _classText, value); }

    private string _currentSubject = "—";
    public string CurrentSubject { get => _currentSubject; set => SetProperty(ref _currentSubject, value); }

    private string _currentDetail = "";
    public string CurrentDetail { get => _currentDetail; set => SetProperty(ref _currentDetail, value); }

    private string _remainingText = "";
    public string RemainingText { get => _remainingText; set => SetProperty(ref _remainingText, value); }

    private string _nextSubject = "—";
    public string NextSubject { get => _nextSubject; set => SetProperty(ref _nextSubject, value); }

    private string _nextDetail = "";
    public string NextDetail { get => _nextDetail; set => SetProperty(ref _nextDetail, value); }

    private string _statusText = "";
    public string StatusText { get => _statusText; set => SetProperty(ref _statusText, value); }

    private bool _isLocked;
    public bool IsLocked { get => _isLocked; set => SetProperty(ref _isLocked, value); }

    private bool _hasTimetable;
    public bool HasTimetable { get => _hasTimetable; set => SetProperty(ref _hasTimetable, value); }

    // ---- 音量 ----
    private double _volumePercent;
    public double VolumePercent
    {
        get => _volumePercent;
        set
        {
            if (SetProperty(ref _volumePercent, value))
            {
                try { _volume.SetVolume((float)(value / 100.0)); } catch { }
            }
        }
    }

    private bool _isMuted;
    public bool IsMuted { get => _isMuted; set => SetProperty(ref _isMuted, value); }

    public string MuteText => IsMuted ? "取消静音" : "静音";

    // ---- 设置项 ----
    private string _className = "";
    public string ClassName { get => _className; set => SetProperty(ref _className, value); }

    private int _autoLockIndex;
    public int AutoLockIndex { get => _autoLockIndex; set => SetProperty(ref _autoLockIndex, value); }

    private int _protectionIndex = 2;
    public int ProtectionIndex { get => _protectionIndex; set => SetProperty(ref _protectionIndex, value); }

    private bool _blockKeyboard = true;
    public bool BlockKeyboard { get => _blockKeyboard; set => SetProperty(ref _blockKeyboard, value); }

    private bool _blockTaskManager = true;
    public bool BlockTaskManager { get => _blockTaskManager; set => SetProperty(ref _blockTaskManager, value); }

    private bool _hideTaskbar = true;
    public bool HideTaskbar { get => _hideTaskbar; set => SetProperty(ref _hideTaskbar, value); }

    private bool _cutNetworkOnLock;
    public bool CutNetworkOnLock { get => _cutNetworkOnLock; set => SetProperty(ref _cutNetworkOnLock, value); }

    private bool _blockSitesOnLock;
    public bool BlockSitesOnLock { get => _blockSitesOnLock; set => SetProperty(ref _blockSitesOnLock, value); }

    private string _blockedSitesText = "";
    public string BlockedSitesText { get => _blockedSitesText; set => SetProperty(ref _blockedSitesText, value); }

    // ---- 网络状态 ----
    private string _networkStatus = "正在检测网络…";
    public string NetworkStatus { get => _networkStatus; set => SetProperty(ref _networkStatus, value); }

    public string NetworkAdminHint => NetworkService.IsAdministrator
        ? "当前以管理员身份运行，可执行断网 / hosts 屏蔽等操作。"
        : "当前非管理员身份，断网与 hosts 屏蔽可能无效，建议以管理员身份运行。";

    private string _exemptSubjects = "";
    public string ExemptSubjects { get => _exemptSubjects; set => SetProperty(ref _exemptSubjects, value); }

    private string _newPassword = "";
    public string NewPassword { get => _newPassword; set => SetProperty(ref _newPassword, value); }

    private string _timetablePathText = "";
    public string TimetablePathText { get => _timetablePathText; set => SetProperty(ref _timetablePathText, value); }

    public string[] AutoLockOptions { get; } = { "关闭自动锁屏", "仅上课时段锁屏", "全天在校时段锁屏" };

    public string[] ProtectionOptions { get; } = { "仅防护（不遮屏）", "仅锁屏（密码解锁）", "完全锁定（屏蔽快捷键）" };

    public void RefreshFromSettings() => LoadFromSettings();

    private void LoadFromSettings()
    {
        var s = _settings.Current;
        ClassName = s.ClassName;
        AutoLockIndex = (int)s.AutoLockMode;
        ProtectionIndex = (int)s.Protection;
        BlockKeyboard = s.BlockKeyboard;
        BlockTaskManager = s.BlockTaskManager;
        HideTaskbar = s.HideTaskbar;
        CutNetworkOnLock = s.CutNetworkOnLock;
        BlockSitesOnLock = s.BlockSitesOnLock;
        BlockedSitesText = string.Join(Environment.NewLine, s.BlockedSites);
        ExemptSubjects = string.Join("，", s.ExemptSubjects);
        TimetablePathText = string.IsNullOrEmpty(s.TimetablePath) ? "尚未导入课表" : s.TimetablePath;
        ClassText = s.ClassName;

        Apps.Clear();
        foreach (var app in s.Apps)
            Apps.Add(ManagedAppItem.From(app));
    }

    private void OnTick()
    {
        var now = DateTime.Now;
        ClockText = now.ToString("HH:mm:ss");
        DateText = now.ToString("yyyy年M月d日 dddd", Zh);
        ClassText = _settings.Current.ClassName;

        var current = _monitor.Current;
        var next = _monitor.Next;

        if (current is not null)
        {
            var subject = _timetable.GetSubject(current.Subject);
            CurrentSubject = current.Subject;
            CurrentDetail = Join(subject?.Teacher, subject?.Room);
            var left = TimetableService.ToTime(current.EndTime) - now.TimeOfDay;
            RemainingText = left > TimeSpan.Zero ? $"距下课 {Format(left)}" : "";
        }
        else
        {
            CurrentSubject = "课间休息";
            CurrentDetail = "";
            RemainingText = "";
        }

        if (next is not null)
        {
            var subject = _timetable.GetSubject(next.Subject);
            NextSubject = next.Subject;
            var start = TimetableService.ToTime(next.StartTime);
            var left = start - now.TimeOfDay;
            NextDetail = $"{TimetableService.FormatRange(next)}" + (left > TimeSpan.Zero ? $" · {Format(left)}后" : "");
        }
        else
        {
            NextSubject = "—";
            NextDetail = "";
        }

        StatusText = BuildStatus();
        IsLocked = _lock.IsLocked;

        UpdateLessons(now);
        SyncVolume();
        SyncNetwork();
    }

    private string BuildStatus()
    {
        if (_lock.IsLocked)
            return _lock.Reason == LockReason.Auto ? "已自动锁定（按课表）" : "已手动锁定";

        return _settings.Current.AutoLockMode switch
        {
            LockSpanMode.Off => "自动锁屏已关闭",
            LockSpanMode.PeriodsOnly => _monitor.AutoLockArmed ? "上课中，即将锁定…" : "课间，屏幕可用",
            LockSpanMode.WholeSchoolDay => _monitor.AutoLockArmed ? "在校时段，即将锁定…" : "非在校时段，屏幕可用",
            _ => "",
        };
    }

    private void UpdateLessons(DateTime now)
    {
        var classes = _timetable.GetTodayClasses(now);
        HasTimetable = classes.Count > 0;

        var signature = now.DayOfYear + "|" + string.Join(";", classes.Select(c => $"{c.Subject}{c.StartTime}{c.EndTime}"));
        if (signature != _lessonsSignature)
        {
            _lessonsSignature = signature;
            TodayLessons.Clear();
            foreach (var c in classes)
            {
                var subject = _timetable.GetSubject(c.Subject);
                TodayLessons.Add(new LessonItem
                {
                    Subject = c.Subject,
                    TimeRange = TimetableService.FormatRange(c),
                    Teacher = subject?.Teacher ?? "",
                    Room = subject?.Room ?? "",
                    Start = TimetableService.ToTime(c.StartTime),
                    End = TimetableService.ToTime(c.EndTime),
                });
            }
        }

        var current = _monitor.Current;
        foreach (var item in TodayLessons)
        {
            item.IsCurrent = current is not null
                && item.Subject == current.Subject
                && item.Start == TimetableService.ToTime(current.StartTime);
            item.IsPast = now.TimeOfDay >= item.End;
        }
    }

    private void SyncVolume()
    {
        if ((DateTime.Now - _lastVolumeSync).TotalMilliseconds < 1500)
            return;
        _lastVolumeSync = DateTime.Now;

        try
        {
            var scalar = _volume.GetVolume() * 100.0;
            if (Math.Abs(scalar - VolumePercent) > 1.5)
                SetProperty(ref _volumePercent, Math.Round(scalar), nameof(VolumePercent));

            var mute = _volume.GetMute();
            if (mute != IsMuted)
            {
                IsMuted = mute;
                OnPropertyChanged(nameof(MuteText));
            }
        }
        catch
        {
            // 无音频设备时忽略。
        }
    }

    private void ToggleMute()
    {
        try
        {
            _volume.ToggleMute();
            IsMuted = _volume.GetMute();
            OnPropertyChanged(nameof(MuteText));
        }
        catch { }
    }

    private void SyncNetwork()
    {
        if ((DateTime.Now - _lastNetworkSync).TotalSeconds < 3)
            return;
        _lastNetworkSync = DateTime.Now;
        RefreshNetwork();
    }

    private void RefreshNetwork()
    {
        try
        {
            NetworkStatus = _network.StatusSummary();
        }
        catch
        {
            NetworkStatus = "网络状态获取失败";
        }
    }

    private void CutNetworkNow()
    {
        var count = _network.SetAllEnabled(false);
        RefreshNetwork();
        StatusText = count > 0 ? $"已断开 {count} 个网卡" : "断网请求已发送（可能缺少权限）";
    }

    private void RestoreNetworkNow()
    {
        var count = _network.SetAllEnabled(true);
        RefreshNetwork();
        StatusText = count > 0 ? $"已恢复 {count} 个网卡" : "网络恢复请求已发送（可能缺少权限）";
    }

    private async Task ImportTimetableAsync()
    {
        if (PickTimetableFile is null)
            return;

        var path = await PickTimetableFile();
        if (string.IsNullOrEmpty(path))
            return;

        try
        {
            _timetable.Load(path);
            _settings.Current.TimetablePath = path;
            _settings.Save();
            TimetablePathText = path;
            _lessonsSignature = "";
            StatusText = "课表导入成功";
        }
        catch (Exception ex)
        {
            StatusText = "课表导入失败：" + ex.Message;
        }
    }

    private void SaveSettings()
    {
        var s = _settings.Current;
        s.ClassName = ClassName;
        s.AutoLockMode = (LockSpanMode)Math.Clamp(AutoLockIndex, 0, 2);
        s.Protection = (ProtectionMode)Math.Clamp(ProtectionIndex, 0, 2);
        s.BlockKeyboard = BlockKeyboard;
        s.BlockTaskManager = BlockTaskManager;
        s.HideTaskbar = HideTaskbar;
        s.CutNetworkOnLock = CutNetworkOnLock;
        s.BlockSitesOnLock = BlockSitesOnLock;
        s.BlockedSites = SplitList(BlockedSitesText);
        s.ExemptSubjects = ExemptSubjects
            .Split(new[] { ',', '，', '、', ' ', ';', '；', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => x.Length > 0)
            .Distinct()
            .ToList();
        s.Apps = Apps.Select(a => a.ToModel()).Where(a => !string.IsNullOrWhiteSpace(a.Path)).ToList();

        _settings.Save();
        // 自动锁屏开关会影响看门狗进程的启停。
        AppHost.SyncWatchdog();
        StatusText = "设置已保存";
    }

    private static List<string> SplitList(string? text) => (text ?? "")
        .Split(new[] { ',', '，', '、', ' ', ';', '；', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
        .Select(x => x.Trim())
        .Where(x => x.Length > 0)
        .Distinct()
        .ToList();

    private void SetPassword()
    {
        var password = (NewPassword ?? "").Trim();
        if (password.Length < 4)
        {
            StatusText = "密码至少需要 4 位";
            return;
        }

        _settings.SetPassword(password);
        NewPassword = "";
        StatusText = "教师密码已更新";
    }

    private void AddApp() => Apps.Add(new ManagedAppItem { Name = "新应用", Path = "" });

    private void RemoveApp(ManagedAppItem? item)
    {
        if (item is not null)
            Apps.Remove(item);
    }

    private void LaunchApp(ManagedAppItem? item)
    {
        if (item is null)
            return;
        _launcher.Launch(item.ToModel());
        StatusText = $"已启动：{item.Name}";
    }

    private void OpenDataFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{AppPaths.DataDir}\"",
                UseShellExecute = true,
            });
        }
        catch { }
    }

    private static string Join(string? a, string? b)
    {
        var parts = new[] { a, b }.Where(x => !string.IsNullOrWhiteSpace(x));
        return string.Join(" · ", parts);
    }

    private static string Format(TimeSpan span)
    {
        if (span < TimeSpan.Zero)
            span = TimeSpan.Zero;
        return span.TotalHours >= 1
            ? $"{(int)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}"
            : $"{span.Minutes:00}:{span.Seconds:00}";
    }
}
