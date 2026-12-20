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
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Diagnostics.Error("aplicación", e.ExceptionObject.GetType().Name);
        try { Run(args); }
        catch (Exception ex)
        {
            Diagnostics.Error("inicio", ex.GetType().Name);
            Console.Error.WriteLine(ex.Message);
            Environment.ExitCode = 1;
        }
    }

    private static void Run(string[] args)
    {
        if (args is ["--probar-pantalla"])
        {
            const string panel = "Monitor eDP-1 (ID 0):\n 1920x1080@144.00\n";
            var modes = Hardware.ParseHyprctl(panel + "availableModes: 1920x1080@60.00Hz 1920x1080@144.00Hz 1280x720@240.00Hz");
            if (modes is not { LowHz: 60, HighHz: 144 } || Hardware.ParseHyprctl(panel) != null)
                throw new InvalidOperationException("Error de detección de pantalla");
            Console.WriteLine("Pantalla verificada");
            return;
        }
        if (args is ["--registro"]) { Console.WriteLine(Diagnostics.LogPath); return; }
        if (args is ["--copias"]) { Console.WriteLine(SettingsStore.ListBackups()); return; }
        if (args is ["--respaldo"]) { Console.WriteLine(SettingsStore.Backup()); return; }
        if (args.SequenceEqual(new[] { "--probar-reanudacion" }))
        {
            try
            {
                if (MainWindow.NeedsRecovery(TimeSpan.FromSeconds(4)) ||
                    !MainWindow.NeedsRecovery(TimeSpan.FromMinutes(1))) throw new Exception("Intervalo inválido");
                var before = Hardware.Collect();
                var after = Hardware.Collect(true);
                Console.WriteLine($"Recuperación simulada. CPU {before.Cpu} → {after.Cpu} °C");
            }
            finally { SensorReader.Stop(); }
            return;
        }
        if (args.SequenceEqual(new[] { "--medir" }))
        {
            try
            {
                var samples = new List<double>();
                for (int i = 0; i < 33; i++)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var sample = Hardware.Collect();
                    if (i >= 3) samples.Add(watch.Elapsed.TotalMilliseconds);
                }
                samples.Sort();
                Console.WriteLine($"30 lecturas, mediana {(samples[14]+samples[15])/2:F2} ms");
            }
            finally { SensorReader.Stop(); }
            return;
        }
        if (args.SequenceEqual(new[] { "--diagnostico" }))
        {
            var s = Hardware.Collect();
            SensorReader.Stop();
            Console.WriteLine($"CPU {s.Cpu} °C | RPM {s.CpuFan}/{s.GpuFan} | SSD {s.Disks.Count} | {s.Profile} | Batería {s.BatteryLevel}%");
            return;
        }
        if (!AcquireSingleInstanceLock())
            return;

        try
        {
            if (args is ["--restaurar", var name])
            {
                SettingsStore.Restore(name);
                Console.WriteLine("Configuración restaurada.");
                return;
            }
            if (args.Length > 0) throw new ArgumentException("Opción desconocida o incompleta.");
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            SensorReader.Stop();
            _instanceLock?.Dispose();
        }
    }

    private static bool AcquireSingleInstanceLock()
    {
        try
        {
            var runtimeDir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            if (string.IsNullOrWhiteSpace(runtimeDir) || !Path.IsPathFullyQualified(runtimeDir)
                || new DirectoryInfo(runtimeDir).LinkTarget != null
                || (File.GetUnixFileMode(runtimeDir) & (UnixFileMode.GroupWrite | UnixFileMode.OtherWrite)) != 0)
                throw new IOException("Directorio de sesión no válido");
            var lockPath = Path.Combine(runtimeDir, $"tuf-control-{Environment.UserName}.lock");
            if (new FileInfo(lockPath).LinkTarget != null) throw new IOException("Bloqueo no válido");
            _instanceLock = new FileStream(lockPath, new FileStreamOptions
            {
                Mode = FileMode.OpenOrCreate, Access = FileAccess.ReadWrite, Share = FileShare.None,
                UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
            });
            return true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Cierra otras instancias y verifica la sesión. " + ex.Message);
            Environment.ExitCode = 1;
            return false;
        }
    }

    private static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TufApp>()
        .UsePlatformDetect()
        .With(new X11PlatformOptions { WmClass = "tuf-control" })
        .WithInterFont()
        .LogToTrace();
}

public sealed class TufApp : Application
{
    public override void Initialize()
    {
        Name = "TUF Control";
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
