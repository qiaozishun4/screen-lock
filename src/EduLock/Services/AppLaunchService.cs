using System.Diagnostics;
using EduLock.Models;

namespace EduLock.Services;

public class AppLaunchService
{
    public void Launch(ManagedApp app)
    {
        if (string.IsNullOrWhiteSpace(app.Path))
            return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = app.Path,
                Arguments = app.Arguments,
                UseShellExecute = true,
                WorkingDirectory = System.IO.Path.GetDirectoryName(app.Path) ?? "",
            });
        }
        catch
        {
            // 启动失败静默处理，由界面提示。
        }
    }
}
