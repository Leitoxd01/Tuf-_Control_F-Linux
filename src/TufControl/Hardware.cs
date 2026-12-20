// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace TufControl;

internal sealed record CommandResult(bool Ok, string Output, string Error)
{
    public string Message => Ok ? Output : (string.IsNullOrWhiteSpace(Error) ? "No disponible" : Error);
}

internal sealed record DisplayInfo(bool Supported, string Backend, string OutputName, string Resolution, int LowHz, int HighHz);

internal sealed record HardwareCapabilities(bool Aura, bool Backlight, bool FanCurves, IReadOnlyList<string> AuraModes);

internal sealed record Snapshot(
    double? Cpu, double? Gpu, int? CpuFan, int? GpuFan,
    IReadOnlyList<double> Disks, string GpuRuntime,
    string Profile, IReadOnlyList<string> AvailableProfiles,
    int? BatteryLevel, string BatteryState, int? BatteryThreshold,
    bool BatteryThresholdSupported, bool? TurboEnabled, bool? SavedTurboEnabled, string TurboPath,
    string CpuDriver, string ScreenModes, bool? AcConnected, HardwareCapabilities Capabilities, string LedBrightness);

internal static class Hardware
{
    private const string IntelTurbo = "/sys/devices/system/cpu/intel_pstate/no_turbo";
    private const string GenericTurbo = "/sys/devices/system/cpu/cpufreq/boost";
    private const string Helper = "/usr/local/libexec/tuf-control-helper";
    private const string BoostCommand = "/usr/local/bin/tuf-control-boost";
    private static readonly Lazy<string> LazyModelName = new(DetectModelName);
    private static readonly Lazy<string> LazyCpuName = new(DetectCpuName);
    private static readonly Lazy<(string? RuntimePath, string Label)> LazyGpu = new(DetectDiscreteGpu);
    private static Lazy<DisplayInfo> LazyDisplay = new(DetectDisplay);
    private static Lazy<HardwareCapabilities> Features = new(DetectFeatures);
    private static Lazy<IReadOnlyList<string>> Profiles = new(DetectProfiles);

    public static string ModelName => LazyModelName.Value;
    public static string CpuName => LazyCpuName.Value;
    public static string GpuLabel => LazyGpu.Value.Label;
    public static DisplayInfo Display => LazyDisplay.Value;

    private static string DetectModelName()
    {
        var product = Read("/sys/class/dmi/id/product_name");
        if (!string.IsNullOrWhiteSpace(product))
            return product;
        return "ASUS TUF / ROG";
    }

    private static string DetectCpuName()
    {
        try
        {
            if (File.Exists("/proc/cpuinfo"))
            {
                foreach (var line in File.ReadLines("/proc/cpuinfo"))
                {
                    if (line.StartsWith("model name", StringComparison.Ordinal))
                    {
                        var idx = line.IndexOf(':');
                        if (idx > 0) return line[(idx + 1)..].Trim();
                    }
                }
            }
        }
        catch { }
        return "Procesador";
    }

    private static (string? RuntimePath, string Label) DetectDiscreteGpu()
    {
        string? nvidiaPath = null;
        string? amdDiscretePath = null;
        try
        {
            foreach (var dev in Directory.GetDirectories("/sys/bus/pci/devices"))
            {
                var cls = Read(Path.Combine(dev, "class")) ?? "";
                if (!cls.StartsWith("0x0300", StringComparison.OrdinalIgnoreCase) &&
                    !cls.StartsWith("0x0302", StringComparison.OrdinalIgnoreCase))
                    continue;
                var vendor = Read(Path.Combine(dev, "vendor")) ?? "";
                var bootVga = Read(Path.Combine(dev, "boot_vga"));
                var runtime = Path.Combine(dev, "power", "runtime_status");
                if (vendor.Equals("0x10de", StringComparison.OrdinalIgnoreCase))
                {
                    nvidiaPath = runtime;
                    break;
                }
                if (vendor.Equals("0x1002", StringComparison.OrdinalIgnoreCase) && bootVga == "0")
                    amdDiscretePath = runtime;
            }
        }
        catch { }

        var path = nvidiaPath ?? amdDiscretePath;
        var label = nvidiaPath != null ? "GPU NVIDIA" : amdDiscretePath != null ? "GPU AMD" : "GPU";
        if (nvidiaPath != null)
        {
            var nv = Run("nvidia-smi", 2500, "--query-gpu=name", "--format=csv,noheader");
            if (nv.Ok && !string.IsNullOrWhiteSpace(nv.Output))
                label = nv.Output.Split('\n')[0].Trim();
        }
        return (path, label);
    }

    private static DisplayInfo DetectDisplay()
    {
        static bool Has(string name) => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name));
        static DisplayInfo? Query(string tool, string option, Func<string, DisplayInfo?> parse)
        {
            if (!TrustedBinDirs.Any(dir => File.Exists(Path.Combine(dir, tool)))) return null;
            var result = Run(tool, 3000, option);
            return result.Ok ? parse(result.Output) : null;
        }
        var desktop = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "";
        bool wayland = Has("WAYLAND_DISPLAY") || Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland";
        bool kde = Has("KDE_FULL_SESSION") || desktop.Contains("KDE", StringComparison.OrdinalIgnoreCase);
        DisplayInfo? detected = null;
        if (Has("HYPRLAND_INSTANCE_SIGNATURE"))
            detected = Query("hyprctl", "monitors", ParseHyprctl);
        if (kde || desktop.Length == 0)
            detected ??= Query("kscreen-doctor", "-o", ParseKscreenDoctor);
        if (!wayland && Has("DISPLAY"))
            detected ??= Query("xrandr", "--query", ParseXrandr);
        return detected ?? new DisplayInfo(false, "none", "", "", 0, 0);
    }

    public static bool HasTrayHost()
    {
        // Without a notification host, closing the window must still let the user exit.
        if (!File.Exists("/usr/bin/gdbus")) return false;
        var host = Run("/usr/bin/gdbus", 1200, "call", "--session", "--dest",
            "org.kde.StatusNotifierWatcher", "--object-path", "/StatusNotifierWatcher",
            "--method", "org.freedesktop.DBus.Properties.Get",
            "org.kde.StatusNotifierWatcher", "IsStatusNotifierHostRegistered");
        return host.Ok && host.Output.Contains("true", StringComparison.OrdinalIgnoreCase);
    }

    private static DisplayInfo? ParseKscreenDoctor(string output)
    {
        var clean = Regex.Replace(output, @"\x1B\[[0-9;]*[mK]", "");
        string? currentOut = null, bestOut = null, bestRes = null;
        var rates = new List<int>();
        var bestRates = new List<int>();

        foreach (var raw in clean.Split('\n'))
        {
            var line = raw.Trim();
            var outMatch = Regex.Match(line, @"^Output:\s+\d+\s+(\S+)");
            if (outMatch.Success)
            {
                if (currentOut != null && bestOut == null && rates.Count > 0)
                {
                    bestOut = currentOut;
                    bestRates = new List<int>(rates);
                }
                currentOut = outMatch.Groups[1].Value;
                rates.Clear();
                if (currentOut.StartsWith("eDP", StringComparison.OrdinalIgnoreCase))
                    bestOut = currentOut;
                continue;
            }
            if (currentOut == null) continue;
            var modeMatches = Regex.Matches(line, @"(\d{3,4}x\d{3,4})@(\d+(?:\.\d+)?)(\*?)");
            foreach (Match m in modeMatches)
            {
                var res = m.Groups[1].Value;
                if (int.TryParse(m.Groups[2].Value.Split('.')[0], out var hz) && hz >= 30 && hz <= 480)
                {
                    if (m.Groups[3].Value == "*" || bestRes == null)
                        bestRes = res;
                    if (res == bestRes && !rates.Contains(hz))
                        rates.Add(hz);
                }
            }
            if (currentOut == bestOut && rates.Count > 0)
                bestRates = new List<int>(rates);
        }

        if (bestOut == null || bestRes == null || bestRates.Count == 0) return null;
        bestRates.Sort();
        var low = bestRates.FirstOrDefault(r => r >= 48 && r <= 75);
        if (low == 0) low = bestRates[0];
        var high = bestRates[^1];
        if (high == low && bestRates.Count > 1) low = bestRates[0];
        return new DisplayInfo(true, "kscreen-doctor", bestOut, bestRes, low, high);
    }

    private static DisplayInfo? ParseXrandr(string output)
    {
        string? currentOut = null, bestOut = null, bestRes = null;
        var rates = new List<int>();
        foreach (var raw in output.Split('\n'))
        {
            var outMatch = Regex.Match(raw, @"^(\S+)\s+connected\b");
            if (outMatch.Success)
            {
                if (bestOut?.StartsWith("eDP", StringComparison.OrdinalIgnoreCase) == true && rates.Count > 0) break;
                currentOut = outMatch.Groups[1].Value;
                if (currentOut.StartsWith("eDP", StringComparison.OrdinalIgnoreCase) || bestOut == null)
                {
                    bestOut = currentOut;
                    bestRes = null;
                    rates.Clear();
                }
                continue;
            }
            if (currentOut != null && currentOut == bestOut)
            {
                var modeMatch = Regex.Match(raw, @"^\s+(\d{3,4}x\d{3,4})\s+(.+)$");
                if (modeMatch.Success)
                {
                    var res = modeMatch.Groups[1].Value;
                    var rest = modeMatch.Groups[2].Value;
                    if (rest.Contains('*') || bestRes == null)
                    {
                        if (bestRes != res) rates.Clear();
                        bestRes = res;
                        foreach (Match rm in Regex.Matches(rest, @"(\d+(?:\.\d+)?)"))
                        {
                            if (int.TryParse(rm.Groups[1].Value.Split('.')[0], out var hz) && hz >= 30 && hz <= 480 && !rates.Contains(hz))
                                rates.Add(hz);
                        }
                    }
                }
            }
        }
        if (bestOut == null || bestRes == null || rates.Count == 0) return null;
        rates.Sort();
        var low = rates.FirstOrDefault(r => r >= 48 && r <= 75);
        if (low == 0) low = rates[0];
        var high = rates[^1];
        return new DisplayInfo(true, "xrandr", bestOut, bestRes, low, high);
    }

    internal static DisplayInfo? ParseHyprctl(string output)
    {
        foreach (var block in Regex.Split(output, @"(?m)(?=^Monitor )"))
        {
            var m = Regex.Match(block, @"^Monitor (eDP[-\w]*)\s+\(ID[^)]*\):\s*(\d+x\d+)@");
            if (!m.Success) continue;
            var res = m.Groups[2].Value;
            var list = Regex.Match(block, @"availableModes:\s*([^\n]+)").Groups[1].Value;
            var rates = Regex.Matches(list, @"\b" + Regex.Escape(res) + @"@(\d{2,3})(?:\.\d+)?Hz")
                .Select(x => int.Parse(x.Groups[1].Value)).Where(x => x is >= 30 and <= 480).ToArray();
            if (rates.Length > 0)
                return new DisplayInfo(true, "hyprctl", m.Groups[1].Value, res, rates.Min(), rates.Max());
        }
        return null;
    }

    private static HardwareCapabilities DetectFeatures()
    {
        var info = Run("asusctl", 6000, "info", "--show-supported");
        if (!info.Ok) return new(false, false, false, Array.Empty<string>());
        var modes = new List<string>();
        var inModes = false;
        foreach (var line in info.Output.Split('\n'))
        {
            if (line.StartsWith("Supported Aura Modes:", StringComparison.Ordinal)) { inModes = true; continue; }
            if (inModes)
            {
                if (line.Contains(']')) break;
                var m = Regex.Match(line, @"\b(Static|Breathe|RainbowCycle|RainbowWave|Pulse)\b");
                if (m.Success) modes.Add(m.Groups[1].Value);
            }
        }
        return new(info.Output.Contains("\"xyz.ljones.Aura\"", StringComparison.Ordinal),
            info.Output.Contains("\"xyz.ljones.Backlight\"", StringComparison.Ordinal),
            info.Output.Contains("\"xyz.ljones.FanCurves\"", StringComparison.Ordinal), modes);
    }
    public static HardwareCapabilities Capabilities => Features.Value;

    private static IReadOnlyList<string> DetectProfiles()
    {
        var r = Run("asusctl", 3500, "profile", "list");
        if (!r.Ok) return Array.Empty<string>();
        return Regex.Matches(r.Output, @"\b(LowPower|Balanced|Performance|Quiet|Custom)\b")
            .Cast<Match>().Select(m => m.Value).Distinct(StringComparer.Ordinal).ToArray();
    }

    private static bool? ReadAc()
    {
        try
        {
            foreach (var dir in Directory.GetDirectories("/sys/class/power_supply"))
            {
                var kind = Read(Path.Combine(dir, "type"));
                if (kind is "Mains" or "USB_PD" or "USB_C")
                {
                    var online = Read(Path.Combine(dir, "online"));
                    if (online is "0" or "1") return online == "1";
                }
            }
        }
        catch { }
        return null;
    }

    public static string? Read(string path)
    {
        try { return File.ReadAllText(path).Trim(); }
        catch { return null; }
    }

    private static readonly string[] TrustedBinDirs = { "/usr/bin", "/usr/local/bin", "/usr/sbin", "/bin", "/sbin" };

    private static string ResolveExecutable(string executable)
    {
        if (Path.IsPathRooted(executable)) return executable;
        foreach (var dir in TrustedBinDirs)
        {
            var candidate = Path.Combine(dir, executable);
            if (File.Exists(candidate)) return candidate;
        }
        throw new FileNotFoundException("No se encontró la herramienta en rutas del sistema", executable);
    }

    public static CommandResult Run(string executable, int timeoutMs = 5000, params string[] arguments)
    {
        try
        {
            var resolved = ResolveExecutable(executable);
            using var p = new Process();
            p.StartInfo = new ProcessStartInfo(resolved)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            foreach (var arg in arguments) p.StartInfo.ArgumentList.Add(arg);
            p.Start();
            var stdoutTask = p.StandardOutput.ReadToEndAsync();
            var stderrTask = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(entireProcessTree: true); } catch { /* already exited */ }
                Diagnostics.Error(Path.GetFileName(executable), "timeout");
                return new(false, "", $"Tiempo de espera agotado: {Path.GetFileName(executable)}");
            }
            Task.WaitAll(stdoutTask, stderrTask);
            if (p.ExitCode != 0) Diagnostics.Error(Path.GetFileName(executable), $"exit={p.ExitCode}");
            return new(p.ExitCode == 0, stdoutTask.Result.Trim(), stderrTask.Result.Trim());
        }
        catch (Exception ex) { Diagnostics.Error(Path.GetFileName(executable), ex.GetType().Name); return new(false, "", ex.Message); }
    }

    public static async Task<CommandResult> RunAsync(string executable, int timeoutMs = 120000, params string[] arguments)
        => await Task.Run(() => Run(executable, timeoutMs, arguments));

    private static string Engine => Path.Combine(AppContext.BaseDirectory, "tuf-control-rs");

    public static Snapshot Collect(bool resume = false)
    {
        var fields = SensorReader.Read(Engine, resume);
        if (resume)
        {
            var display = new Lazy<DisplayInfo>(DetectDisplay);
            var features = new Lazy<HardwareCapabilities>(DetectFeatures);
            var profiles = new Lazy<IReadOnlyList<string>>(DetectProfiles);
            _ = display.Value;
            _ = features.Value;
            _ = profiles.Value;
            LazyDisplay = display;
            Features = features;
            Profiles = profiles;
        }
        static int? Value(string field) => int.TryParse(field.Split(' ')[0], out var v) ? v : null;
        static double? Temperature(string field) =>
            double.TryParse(field.Trim().Split(' ')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
        var cpu = Temperature(fields[0]);
        var cpuFan = Value(fields[1]);
        var gpuFan = Value(fields[2]);
        var disks = fields[3].Split('/').Select(Temperature).OfType<double>().ToList();
        double? gpu = null;
        var gpuRuntimePath = LazyGpu.Value.RuntimePath;
        var runtime = (gpuRuntimePath != null ? Read(gpuRuntimePath) : null) ?? "desconocido";
        if (runtime == "active" && gpuRuntimePath != null)
        {
            if (GpuLabel.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
            {
                // NVIDIA: consultar temperatura vía nvidia-smi
                var n = Run("nvidia-smi", 2500, "--query-gpu=temperature.gpu", "--format=csv,noheader,nounits");
                if (n.Ok && double.TryParse(n.Output.Split('\n').FirstOrDefault(), NumberStyles.Any,
                        CultureInfo.InvariantCulture, out var nv)) gpu = nv;
            }
        }

        var profile = fields[4] switch
        {
            "low-power" => "LowPower", "balanced" => "Balanced", "performance" => "Performance",
            _ => Regex.Match(Run("asusctl", 3500, "profile", "get").Output, @"Active profile:\s*(\w+)").Groups[1].Value
        };
        var allowedProfiles = Profiles.Value;
        int? percent = Value(fields[6]), threshold = Value(fields[7]);
        var batteryState = fields[13];
        var supported = fields[14] == "true";
        string driver = fields[15];
        bool? turbo = fields[5] switch { "Activo" => true, "Inactivo" => false, _ => null };
        var turboPath = !turbo.HasValue ? "" : fields[17] == "intel" ? IntelTurbo : GenericTurbo;
        var saved = fields[16];
        bool? savedTurbo = saved switch { "on" => true, "off" => false, _ => null };
        return new Snapshot(cpu, gpu, cpuFan, gpuFan, disks, runtime, profile, allowedProfiles,
            percent, batteryState, threshold, supported, turbo, savedTurbo, turboPath, driver,
            "No consultado", fields[8] switch { "Conectado" => true, "Batería" => false, _ => ReadAc() }, Capabilities,
            Capabilities.Backlight ? fields[10] : "No disponible");
    }

    public static bool HelperInstalled => File.Exists(Helper);
    public static bool BoostControlInstalled => HelperInstalled && File.Exists(BoostCommand);
    public static Task<CommandResult> SetTurbo(bool enabled)
        => RunAsync(Engine, 125000, "--apply", "turbo", enabled ? "on" : "off");

    public static Task<CommandResult> SetBatteryLimit(int limit)
    {
        if (limit is < 40 or > 100)
            return Task.FromResult(new CommandResult(false, "", "Límite de batería fuera de rango (40-100)."));
        return RunAsync(Engine, 125000, "--apply", "battery", limit.ToString(CultureInfo.InvariantCulture));
    }

    public static Task<CommandResult> SetProfile(string profile)
    {
        if (profile is not ("LowPower" or "Balanced" or "Performance" or "Quiet" or "Custom"))
            return Task.FromResult(new CommandResult(false, "", "Perfil de energía inválido."));
        return RunAsync(Engine, 20000, "--apply", "profile", profile);
    }

    public static async Task<CommandResult> SetScreenRefreshRate(int hz)
    {
        if (hz < 24 || hz > 500)
            return new CommandResult(false, "", "Frecuencia de pantalla fuera de rango válido (24–500 Hz).");
        var disp = Display;
        if (!disp.Supported)
            return new CommandResult(false, "", "No se detectó información de pantalla. No es posible cambiar la frecuencia.");
        if (hz != disp.LowHz && hz != disp.HighHz)
            return new(false, "", "La frecuencia no corresponde a la pantalla detectada.");
        return disp.Backend switch
        {
            "kscreen-doctor" => await RunAsync("kscreen-doctor", 5000,
                $"output.{disp.OutputName}.mode.{disp.Resolution}@{hz}"),
            "xrandr" => await RunAsync("xrandr", 5000,
                "--output", disp.OutputName, "--mode", disp.Resolution, "--rate", hz.ToString()),
            "hyprctl" => await RunAsync("hyprctl", 5000,
                "keyword", "monitor", $"{disp.OutputName},{disp.Resolution}@{hz},auto,1"),
            _ => new CommandResult(false, "", $"Backend de pantalla desconocido: {disp.Backend}.")
        };
    }

    public static CommandResult FanSupport()
        => new(Capabilities.FanCurves, Capabilities.FanCurves ? "Interfaz FanCurves disponible" :
            "Este equipo no expone xyz.ljones.FanCurves a través de asusctl.", "");

    public static string? GpuRuntimePath => LazyGpu.Value.RuntimePath;

    public static Task<CommandResult> SetBrightness(string level)
    {
        if (!Capabilities.Backlight || !new[] { "off", "low", "med", "high" }.Contains(level))
            return Task.FromResult(new CommandResult(false, "", "Brillo no compatible o valor inválido."));
        return RunAsync(Engine, 20000, "--apply", "brightness", level);
    }

    public static Task<CommandResult> SetLighting(string mode, string color)
    {
        if (!Capabilities.Aura || !Capabilities.AuraModes.Contains(mode))
            return Task.FromResult(new CommandResult(false, "", "Efecto Aura no compatible con este equipo."));
        if (!Regex.IsMatch(color, "^[a-fA-F0-9]{6}$"))
            return Task.FromResult(new CommandResult(false, "", "Color RGB inválido (6 caracteres hexadecimales)."));
        var effect = mode switch
        {
            "Static" => "static", "Breathe" => "breathe", "Pulse" => "pulse",
            "RainbowCycle" => "rainbow-cycle", "RainbowWave" => "rainbow-wave",
            _ => ""
        };
        return RunAsync(Engine, 20000, "--apply", "rgb", effect, color);
    }
}
