using System;
using Avalonia.Threading;
using EduLock.Models;

namespace EduLock.Services;

/// <summary>按课表节奏驱动自动锁屏/解锁，并对外广播每秒的时间与课程状态。</summary>
public class ScheduleMonitor
{
    private readonly SettingsService _settings;
    private readonly TimetableService _timetable;
    private readonly LockService _lock;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    private TimeSpan _overrideUntil = TimeSpan.MinValue;

    public ScheduleMonitor(SettingsService settings, TimetableService timetable, LockService @lock)
    {
        _settings = settings;
        _timetable = timetable;
        _lock = @lock;
        _lock.Unlocked += OnUnlocked;
        _timer.Tick += (_, _) => OnTick();
    }

    /// <summary>每秒钟触发一次，供界面刷新。</summary>
    public event Action? Tick;

    public ClassEntry? Current { get; private set; }

    public ClassEntry? Next { get; private set; }

    /// <summary>当前是否处于自动锁屏生效时段。</summary>
    public bool AutoLockArmed { get; private set; }

    public void Start() => _timer.Start();

    public void Stop() => _timer.Stop();

    private void OnUnlocked(bool manual)
    {
        if (!manual)
            return;

        // 教师手动解锁后，本节次内不再自动锁屏。
        _overrideUntil = Current is not null
            ? TimetableService.ToTime(Current.EndTime)
            : DateTime.Now.TimeOfDay + TimeSpan.FromMinutes(5);
    }

    private void OnTick()
    {
        var now = DateTime.Now;
        Current = _timetable.GetCurrent(now);
        Next = _timetable.GetNext(now);

        EvaluateAutoLock(now);

        Tick?.Invoke();
    }

    private void EvaluateAutoLock(DateTime now)
    {
        var settings = _settings.Current;

        if (settings.AutoLockMode == LockSpanMode.Off)
        {
            AutoLockArmed = false;
            if (_lock.IsLocked && _lock.Reason == LockReason.Auto)
                _lock.Unlock(false);
            return;
        }

        if (now.TimeOfDay < _overrideUntil)
        {
            AutoLockArmed = false;
            return;
        }

        var desired = settings.AutoLockMode == LockSpanMode.WholeSchoolDay
            ? IsWithinSchoolDay(now)
            : IsEnforcedLesson(Current);

        AutoLockArmed = desired;

        if (desired && !_lock.IsLocked)
            _lock.Lock(LockReason.Auto);
        else if (!desired && _lock.IsLocked && _lock.Reason == LockReason.Auto)
            _lock.Unlock(false);
    }

    private bool IsEnforcedLesson(ClassEntry? lesson)
    {
        if (lesson is null)
            return false;
        return !_settings.Current.ExemptSubjects.Contains(lesson.Subject);
    }

    private bool IsWithinSchoolDay(DateTime now)
    {
        var classes = _timetable.GetTodayClasses(now);
        if (classes.Count == 0)
            return false;

        var first = TimetableService.ToTime(classes[0].StartTime);
        var last = TimetableService.ToTime(classes[^1].EndTime);
        return now.TimeOfDay >= first && now.TimeOfDay < last;
    }
}
