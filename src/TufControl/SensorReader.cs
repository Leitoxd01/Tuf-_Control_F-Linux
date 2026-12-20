// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;

namespace TufControl;

internal static class SensorReader
{
    private static readonly object Gate = new();
    private static Process? worker;
    private static bool stopped;

    public static void Stop()
    {
        lock (Gate)
        {
            stopped = true;
            Reset();
        }
    }

    private static void Reset()
    {
        var process = worker;
        worker = null;
        if (process == null) return;
        try
        {
            process.StandardInput.Close();
            if (!process.WaitForExit(150)) process.Kill();
        }
        catch (InvalidOperationException) { }
        catch (IOException) { if (!process.HasExited) process.Kill(); }
        finally { process.Dispose(); }
    }

    public static string[] Read(string engine, bool restart)
    {
        lock (Gate)
        {
            if (stopped) throw new IOException("Aplicación cerrada");
            if (restart) Reset();
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (worker is { HasExited: true }) Reset();
                    worker ??= Process.Start(new ProcessStartInfo(engine, "--serve")
                    {
                        UseShellExecute = false,
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }) ?? throw new IOException("No se pudo iniciar el motor Rust");
                    worker.StandardInput.WriteLine("read");
                    worker.StandardInput.Flush();
                    var line = worker.StandardOutput.ReadLineAsync()
                        .WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                    var fields = line?.Split('\t');
                    if (fields?.Length != 19 || fields[0] != "v2")
                        throw new IOException("Respuesta del motor incompleta o incompatible");
                    return fields[1..];
                }
                catch (Exception ex) when (ex is IOException or TimeoutException or InvalidOperationException)
                {
                    Reset();
                    Diagnostics.Error("sensores", ex.GetType().Name);
                    if (attempt != 0) throw;
                }
            }
        }
    }
}
