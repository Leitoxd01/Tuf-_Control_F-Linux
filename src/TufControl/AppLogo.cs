// SPDX-License-Identifier: GPL-3.0-only
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace TufControl;

internal static class AppLogo
{
    internal static Stream Open() => typeof(AppLogo).Assembly.GetManifestResourceStream("TufControl.Logo.png")
        ?? throw new InvalidDataException("Falta el logo integrado de TUF Control");

    private static readonly Lazy<WindowIcon> Shared = new(() =>
    {
        using var stream = Open();
        return new WindowIcon(stream);
    });
    internal static WindowIcon Icon => Shared.Value;
    internal static WindowIcon Tray()
    {
        using var small = typeof(AppLogo).Assembly.GetManifestResourceStream("TufControl.Tray.png");
        return small == null ? Icon : new WindowIcon(small);
    }
    internal static Bitmap Header()
    {
        using var stream = Open();
        return Bitmap.DecodeToWidth(stream, 64);
    }
}
