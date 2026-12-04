using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EduLock.Models;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace EduLock.Services;

public class TimetableService
{
    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    public TimetableProfile? Profile { get; private set; }

    public string ProfilePath { get; private set; } = "";

    public bool IsLoaded => Profile is { Schedules.Count: > 0 };

    public void Load(string path)
    {
        var yaml = File.ReadAllText(path);
        LoadFromYaml(yaml);
        ProfilePath = path;
    }

    public void LoadFromYaml(string yaml)
    {
        var profile = Deserializer.Deserialize<TimetableProfile>(yaml) ?? new TimetableProfile();
        foreach (var day in profile.Schedules)
        {
            day.Classes = day.Classes.OrderBy(c => ToTime(c.StartTime)).ToList();
        }
        Profile = profile;
    }

    public SubjectInfo? GetSubject(string name)
        => Profile?.Subjects.FirstOrDefault(s => s.Name == name);

    /// <summary>获取今天的课表（按 enable_day 匹配，周一=1）。</summary>
    public DaySchedule? GetTodaySchedule(DateTime now)
    {
        if (Profile is null)
            return null;
        var index = ((int)now.DayOfWeek + 6) % 7 + 1; // Monday=1 .. Sunday=7
        return Profile.Schedules.FirstOrDefault(s => s.EnableDay == index);
    }

    public List<ClassEntry> GetTodayClasses(DateTime now)
        => GetTodaySchedule(now)?.Classes ?? new List<ClassEntry>();

    public ClassEntry? GetCurrent(DateTime now)
    {
        var tod = now.TimeOfDay;
        return GetTodayClasses(now)
            .FirstOrDefault(c => tod >= ToTime(c.StartTime) && tod < ToTime(c.EndTime));
    }

    public ClassEntry? GetNext(DateTime now)
    {
        var tod = now.TimeOfDay;
        return GetTodayClasses(now)
            .Where(c => ToTime(c.StartTime) > tod)
            .OrderBy(c => ToTime(c.StartTime))
            .FirstOrDefault();
    }

    public static TimeSpan ToTime(string value)
    {
        if (TimeSpan.TryParse(value, out var ts))
            return ts;
        if (TimeSpan.TryParse(value + ":00", out ts))
            return ts;
        return TimeSpan.Zero;
    }

    public static string FormatRange(ClassEntry c) => $"{Short(c.StartTime)} - {Short(c.EndTime)}";

    private static string Short(string value)
    {
        var t = ToTime(value);
        return $"{t.Hours:00}:{t.Minutes:00}";
    }
}
