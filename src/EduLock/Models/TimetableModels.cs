using System.Collections.Generic;

namespace EduLock.Models;

/// <summary>课表档案（兼容 ClassIsland / Class Widgets 的 YAML 课表格式）。</summary>
public class TimetableProfile
{
    public int Version { get; set; } = 1;
    public List<SubjectInfo> Subjects { get; set; } = new();
    public List<DaySchedule> Schedules { get; set; } = new();
}

public class SubjectInfo
{
    public string Name { get; set; } = "";
    public string SimplifiedName { get; set; } = "";
    public string Teacher { get; set; } = "";
    public string Room { get; set; } = "";
}

public class DaySchedule
{
    public string Name { get; set; } = "";
    public List<ClassEntry> Classes { get; set; } = new();

    /// <summary>1=周一 … 7=周日。</summary>
    public int EnableDay { get; set; }

    public string Weeks { get; set; } = "all";
}

public class ClassEntry
{
    public string Subject { get; set; } = "";
    public string StartTime { get; set; } = "";
    public string EndTime { get; set; } = "";
}
