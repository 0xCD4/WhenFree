using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace WhenFree.App;

/// <summary>Draws the tray icon (a small clock) at runtime — no binary assets.</summary>
internal static class TrayIconFactory
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(nint handle);

    public static Icon Create()
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var fill = new SolidBrush(Color.FromArgb(0, 120, 212));
            g.FillEllipse(fill, 2, 2, 28, 28);
            using var hand = new Pen(Color.White, 3)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            };
            g.DrawLine(hand, 16, 16, 16, 7);
            g.DrawLine(hand, 16, 16, 23, 20);
        }

        nint handle = bitmap.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(handle);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }
}
