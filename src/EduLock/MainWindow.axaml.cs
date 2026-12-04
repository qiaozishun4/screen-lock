using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using EduLock.ViewModels;

namespace EduLock;

public partial class MainWindow : Window
{
    private bool _allowClose;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.PickTimetableFile = PickTimetableFileAsync;
        TrySetIcon();
        Closing += OnClosing;
    }

    private void TrySetIcon()
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri("avares://EduLock/Assets/icon.png"));
            Icon = new WindowIcon(stream);
        }
        catch
        {
            // 图标缺失时忽略。
        }
    }

    private async Task<string?> PickTimetableFileAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "选择课表文件",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("课表文件") { Patterns = new[] { "*.yml", "*.yaml", "*.txt" } },
                FilePickerFileTypes.All,
            },
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowClose)
            return;

        // 关闭窗口时缩到托盘，保证课表监控与自动锁屏继续运行。
        e.Cancel = true;
        Hide();
    }

    public void AllowCloseAndExit()
    {
        _allowClose = true;
        Close();
    }
}
