// SPDX-License-Identifier: GPL-3.0-only
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Styling;

namespace TufControl;

internal static class Program
{
    private static FileStream? _instanceLock;

    [STAThread]
    public static void Main(string[] args)
    {
        if (!AcquireSingleInstanceLock())
            return;

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            _instanceLock?.Dispose();
        }
    }

    private static bool AcquireSingleInstanceLock()
    {
        try
        {
            var runtimeDir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            var dir = !string.IsNullOrWhiteSpace(runtimeDir) && Directory.Exists(runtimeDir)
                ? runtimeDir
                : Path.GetTempPath();
            var lockPath = Path.Combine(dir, $"tuf-control-{Environment.UserName}.lock");
            _instanceLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            if (OperatingSystem.IsLinux())
            {
                try { File.SetUnixFileMode(lockPath, UnixFileMode.UserRead | UnixFileMode.UserWrite); }
                catch { /* best effort */ }
            }
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch
        {
            return true;
        }
    }

    private static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TufApp>()
        .UsePlatformDetect()
        .WithInterFont()
        .LogToTrace();
}

public sealed class TufApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
