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
    private const string SavedBoost = "/etc/tuf-control/boost.state";
    private static readonly Lazy<string> LazyModelName = new(DetectModelName);
    private static readonly Lazy<string> LazyCpuName = new(DetectCpuName);
    private static readonly Lazy<(string? RuntimePath, string Label)> LazyGpu = new(DetectDiscreteGpu);
    private static readonly Lazy<DisplayInfo> LazyDisplay = new(DetectDisplay);
    private static readonly Lazy<HardwareCapabilities> Features = new(DetectFeatures);
    private static readonly Lazy<IReadOnlyList<string>> Profiles = new(DetectProfiles);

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
        // 1. KDE Plasma (kscreen-doctor)
        var kd = Run("kscreen-doctor", 3000, "-o");
        if (kd.Ok && !string.IsNullOrWhiteSpace(kd.Output))
        {
            var info = ParseKscreenDoctor(kd.Output);
            if (info != null) return info;
        }

        // 2. X11 (xrandr)
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
        {
            var xr = Run("xrandr", 3000, "--query");
            if (xr.Ok && !string.IsNullOrWhiteSpace(xr.Output))
            {
                var info = ParseXrandr(xr.Output);
                if (info != null) return info;
            }
        }

        // 3. Hyprland (hyprctl)
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HYPRLAND_INSTANCE_SIGNATURE")))
        {
            var hc = Run("hyprctl", 2500, "monitors");
            if (hc.Ok && !string.IsNullOrWhiteSpace(hc.Output))
            {
                var info = ParseHyprctl(hc.Output);
                if (info != null) return info;
            }
        }

        return new DisplayInfo(false, "none", "eDP-1", "1920x1080", 60, 144);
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
                if (bestOut != null && bestRes != null && rates.Count > 0) break;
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

    private static DisplayInfo? ParseHyprctl(string output)
    {
        var m = Regex.Match(output, @"Monitor\s+(\S+)\s+\(ID[^)]*\):\s*\n\s*(\d+x\d+)@(\d+)");
        if (!m.Success) return null;
        var outName = m.Groups[1].Value;
        var res = m.Groups[2].Value;
        var curHz = int.TryParse(m.Groups[3].Value, out var h) ? h : 144;
        var high = Math.Max(curHz, 120);
        return new DisplayInfo(true, "hyprctl", outName, res, 60, high);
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
        return executable;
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
                return new(false, "", $"Tiempo de espera agotado: {Path.GetFileName(executable)}");
            }
            Task.WaitAll(stdoutTask, stderrTask);
            return new(p.ExitCode == 0, stdoutTask.Result.Trim(), stderrTask.Result.Trim());
        }
        catch (Exception ex) { return new(false, "", ex.Message); }
    }

    public static async Task<CommandResult> RunAsync(string executable, int timeoutMs = 120000, params string[] arguments)
        => await Task.Run(() => Run(executable, timeoutMs, arguments));

    public static Snapshot Collect()
    {
        double? cpu = null, gpu = null;
        int? cpuFan = null, gpuFan = null;
        var disks = new List<double>();
        var sensorText = Run("sensors", 3500);
        var block = "";
        if (sensorText.Ok)
        {
            foreach (var line in sensorText.Output.Split('\n'))
            {
                if (line.Length > 0 && !char.IsWhiteSpace(line[0]) &&
                    !line.StartsWith("Adapter:", StringComparison.Ordinal) && !line.Contains(':'))
                    block = line.Trim();
                var temperature = Regex.Match(line, @"\+([0-9]+(?:\.[0-9]+)?)\s*°C");
                double? t = temperature.Success && double.TryParse(temperature.Groups[1].Value,
                    NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
                var fan = Regex.Match(line, @"([0-9]+)\s*RPM");
                int? rpm = fan.Success && int.TryParse(fan.Groups[1].Value, out var r) ? r : null;
                // Intel CPU: paquete completo
                if (block.StartsWith("coretemp") && line.Contains("Package id") && t.HasValue) cpu = t;
                // AMD CPU (Ryzen): Tctl o Tdie del bloque k10temp
                if (block.StartsWith("k10temp") && cpu == null && t.HasValue &&
                    (line.Contains("Tctl:") || line.Contains("Tdie:"))) cpu = t;
                if (block.StartsWith("nvme") && line.Contains("Composite:") && t.HasValue) disks.Add(t.Value);
                if (block.StartsWith("asus") && line.Contains("cpu_fan:") && rpm.HasValue) cpuFan = rpm;
                if (block.StartsWith("asus") && line.Contains("gpu_fan:") && rpm.HasValue) gpuFan = rpm;
                // AMD discrete GPU: temperatura edge desde el bloque amdgpu en sensors
                if (block.StartsWith("amdgpu") && line.Contains("edge:") && t.HasValue && gpu == null) gpu = t;
            }
        }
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

        var profileOutput = Run("asusctl", 3500, "profile", "get");
        var match = Regex.Match(profileOutput.Output, @"Active profile:\s*(\w+)");
        var profile = match.Success ? match.Groups[1].Value : "No disponible";
        var allowedProfiles = Profiles.Value;

        int? percent = null, threshold = null;
        var batteryState = "No disponible";
        var supported = false;
        try
        {
            foreach (var dir in Directory.GetDirectories("/sys/class/power_supply", "BAT*"))
            {
                var c = Read(Path.Combine(dir, "capacity"));
                if (int.TryParse(c, out var capacity)) percent = capacity;
                batteryState = Read(Path.Combine(dir, "status")) ?? "No disponible";
                var control = Path.Combine(dir, "charge_control_end_threshold");
                supported = File.Exists(control);
                if (int.TryParse(Read(control), out var current)) threshold = current;
                break;
            }
        }
        catch { /* no sysfs available */ }

        string turboPath = "", driver = Read("/sys/devices/system/cpu/cpu0/cpufreq/scaling_driver") ?? "Desconocido";
        bool? turbo = null;
        var it = Read(IntelTurbo);
        if (it is "0" or "1") { turboPath = IntelTurbo; turbo = it == "0"; }
        else
        {
            var gen = Read(GenericTurbo);
            if (gen is "0" or "1") { turboPath = GenericTurbo; turbo = gen == "1"; }
        }
        var saved = Read(SavedBoost);
        bool? savedTurbo = saved switch { "on" => true, "off" => false, _ => null };
        return new Snapshot(cpu, gpu, cpuFan, gpuFan, disks, runtime, profile, allowedProfiles,
            percent, batteryState, threshold, supported, turbo, savedTurbo, turboPath, driver,
            "No consultado", ReadAc(), Capabilities,
            Capabilities.Backlight ? Run("asusctl", 2500, "leds", "get").Output : "No disponible");
    }

    public static bool HelperInstalled => File.Exists(Helper);
    public static bool BoostControlInstalled => HelperInstalled && File.Exists(BoostCommand);
    public static Task<CommandResult> SetTurbo(bool enabled)
        => RunAsync("pkexec", 120000, Helper, "turbo", enabled ? "on" : "off");

    public static Task<CommandResult> SetBatteryLimit(int limit)
    {
        if (limit is < 40 or > 100)
            return Task.FromResult(new CommandResult(false, "", "Límite de batería fuera de rango (40-100)."));
        return RunAsync("pkexec", 120000, Helper, "battery", limit.ToString(CultureInfo.InvariantCulture));
    }

    public static Task<CommandResult> SetProfile(string profile)
    {
        if (profile is not ("LowPower" or "Balanced" or "Performance" or "Quiet" or "Custom"))
            return Task.FromResult(new CommandResult(false, "", "Perfil de energía inválido."));
        return RunAsync("asusctl", 20000, "profile", "set", profile);
    }

    public static async Task<CommandResult> SetScreenRefreshRate(int hz)
    {
        if (hz < 24 || hz > 500)
            return new CommandResult(false, "", "Frecuencia de pantalla fuera de rango válido (24–500 Hz).");
        var disp = Display;
        if (!disp.Supported)
            return new CommandResult(false, "", "No se detectó información de pantalla. No es posible cambiar la frecuencia.");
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
        return RunAsync("asusctl", 12000, "leds", "set", level);
    }

    public static Task<CommandResult> SetLighting(string mode, string color)
    {
        if (!Capabilities.Aura || !Capabilities.AuraModes.Contains(mode))
            return Task.FromResult(new CommandResult(false, "", "Efecto Aura no compatible con este equipo."));
        if (!Regex.IsMatch(color, "^[a-fA-F0-9]{6}$"))
            return Task.FromResult(new CommandResult(false, "", "Color RGB inválido (6 caracteres hexadecimales)."));
        string[] args = mode switch
        {
            "Static" => new[] { "aura", "effect", "static", "-c", color },
            "Breathe" => new[] { "aura", "effect", "breathe", "--colour", color, "--colour2", "000000", "--speed", "med" },
            "RainbowCycle" => new[] { "aura", "effect", "rainbow-cycle", "--speed", "med" },
            "RainbowWave" => new[] { "aura", "effect", "rainbow-wave", "--direction", "left", "--speed", "med" },
            "Pulse" => new[] { "aura", "effect", "pulse", "-c", color },
            _ => Array.Empty<string>()
        };
        return args.Length == 0 ? Task.FromResult(new CommandResult(false, "", "Modo inválido")) : RunAsync("asusctl", 15000, args);
    }
}
