// SPDX-License-Identifier: GPL-3.0-only
namespace TufControl;

internal static class Diagnostics
{
    private static readonly object Gate = new();
    private static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "state", "tuf-control-rust");
    public static string LogPath => Path.Combine(DirectoryPath, "errores.log");

    public static void Error(string area, string reason)
    {
        lock (Gate)
        {
            try
            {
                if (new DirectoryInfo(DirectoryPath).LinkTarget != null) return;
                const UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                Directory.CreateDirectory(DirectoryPath, mode | UnixFileMode.UserExecute);
                File.SetUnixFileMode(DirectoryPath, mode | UnixFileMode.UserExecute);
                var info = new FileInfo(LogPath);
                if (info.LinkTarget != null) return;
                if (info.Exists && info.Length >= 262144) File.Move(LogPath, LogPath + ".1", true);
                using var stream = new FileStream(LogPath, new FileStreamOptions {
                    Mode = FileMode.Append, Access = FileAccess.Write, Share = FileShare.Read, UnixCreateMode = mode
                });
                using var writer = new StreamWriter(stream);
                writer.WriteLine($"{DateTimeOffset.Now:O} {area} {reason}");
            }
            catch (Exception) { /* Un fallo del registro no debe interrumpir el panel. */ }
        }
    }
}
