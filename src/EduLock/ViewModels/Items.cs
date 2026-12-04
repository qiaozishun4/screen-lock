using System;
using EduLock.Models;

namespace EduLock.ViewModels;

public class LessonItem : ObservableObject
{
    public string Subject { get; init; } = "";
    public string TimeRange { get; init; } = "";
    public string Teacher { get; init; } = "";
    public string Room { get; init; } = "";
    public TimeSpan Start { get; init; }
    public TimeSpan End { get; init; }

    private bool _isCurrent;
    public bool IsCurrent
    {
        get => _isCurrent;
        set => SetProperty(ref _isCurrent, value);
    }

    private bool _isPast;
    public bool IsPast
    {
        get => _isPast;
        set => SetProperty(ref _isPast, value);
    }
}

public class ManagedAppItem : ObservableObject
{
    private string _name = "";
    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    private string _path = "";
    public string Path
    {
        get => _path;
        set => SetProperty(ref _path, value);
    }

    private string _arguments = "";
    public string Arguments
    {
        get => _arguments;
        set => SetProperty(ref _arguments, value);
    }

    public static ManagedAppItem From(ManagedApp m) => new()
    {
        Name = m.Name,
        Path = m.Path,
        Arguments = m.Arguments,
    };

    public ManagedApp ToModel() => new()
    {
        Name = Name,
        Path = Path,
        Arguments = Arguments,
    };
}
