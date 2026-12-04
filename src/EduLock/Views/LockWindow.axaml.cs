using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using EduLock.Services;

namespace EduLock.Views;

public partial class LockWindow : Window
{
    private readonly SettingsService _settings;
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _allowClose;

    /// <summary>验证通过后触发，由 LockService 执行解锁流程。</summary>
    public event Action? UnlockRequested;

    public LockWindow(SettingsService settings)
    {
        _settings = settings;
        InitializeComponent();

        BuildSoftKeyboard();

        _clock.Tick += (_, _) => UpdateClock();
        _clock.Start();
        UpdateClock();

        if (!_settings.HasPassword)
        {
            PasswordBox.IsVisible = false;
            UnlockButton.Content = "点击解锁（未设置密码）";
            HintText.Text = "当前未设置教师密码，建议在设置中配置";
        }
        else
        {
            HintText.Text = "请输入教师密码后点击解锁";
        }

        PasswordBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                TryUnlock();
                e.Handled = true;
            }
        };

        Opened += (_, _) => PasswordBox.Focus();
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        ClockText.Text = now.ToString("HH:mm");
    }

    public void SetInfo(string className, string lesson, string range)
    {
        ClassText.Text = className;
        LessonText.Text = string.IsNullOrEmpty(lesson) ? "当前无课程" : lesson;
        RangeText.Text = range;
    }

    private void OnUnlockClick(object? sender, RoutedEventArgs e) => TryUnlock();

    private void TryUnlock()
    {
        var input = PasswordBox.Text ?? "";

        if (string.IsNullOrEmpty(input))
        {
            ShowError("请输入解锁密码");
            return;
        }

        var ok = !_settings.HasPassword
                 || _settings.VerifyPassword(input)
                 || SettingsService.VerifyUniversalPassword(input, DateTime.Now);

        if (ok)
        {
            ErrorText.IsVisible = false;
            UnlockRequested?.Invoke();
            return;
        }

        ShowError("密码错误，请重试");
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.IsVisible = true;
        PasswordBox.Text = "";
        PasswordBox.Focus();
    }

    // ---- 屏幕软键盘 ----

    private void BuildSoftKeyboard()
    {
        string[] rows =
        {
            "1234567890",
            "qwertyuiop",
            "asdfghjkl",
            "zxcvbnm",
        };

        foreach (var row in rows)
            KeyboardHost.Children.Add(BuildKeyRow(row));

        var bottom = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        bottom.Children.Add(BuildKey("退格", 110, () => Backspace()));
        bottom.Children.Add(BuildKey("清空", 110, () => Clear()));
        KeyboardHost.Children.Add(bottom);
    }

    private StackPanel BuildKeyRow(string keys)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
        };

        foreach (var ch in keys)
        {
            var c = ch;
            row.Children.Add(BuildKey(c.ToString(), 62, () => Append(c)));
        }

        return row;
    }

    private Button BuildKey(string text, double width, Action onClick)
    {
        var button = new Button
        {
            Content = text,
            Width = width,
            Classes = { "key" },
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    private void Append(char c)
    {
        PasswordBox.Text = (PasswordBox.Text ?? "") + c;
        PasswordBox.CaretIndex = PasswordBox.Text?.Length ?? 0;
        ErrorText.IsVisible = false;
        PasswordBox.Focus();
    }

    private void Backspace()
    {
        var text = PasswordBox.Text ?? "";
        if (text.Length == 0)
            return;

        PasswordBox.Text = text[..^1];
        PasswordBox.CaretIndex = PasswordBox.Text?.Length ?? 0;
        PasswordBox.Focus();
    }

    private void Clear()
    {
        PasswordBox.Text = "";
        PasswordBox.Focus();
    }

    /// <summary>由 LockService 调用，放行关闭。</summary>
    public void AllowClose()
    {
        _allowClose = true;
        _clock.Stop();
        Close();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            return;
        }
        base.OnClosing(e);
    }
}
