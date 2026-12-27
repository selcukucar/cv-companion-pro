using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

/// <summary>Window sizes for high-DPI screens. Sizes in the code are written for 100% scaling.</summary>
internal static class Ui
{
    private static readonly float Factor = ScreenFactor();

    private static float ScreenFactor()
    {
        using (var screen = Graphics.FromHwnd(IntPtr.Zero)) return screen.DpiX / 96f;
    }

    public static int Scale(int pixels) { return (int)Math.Round(pixels * Factor); }

    public static Size Scale(int width, int height) { return new Size(Scale(width), Scale(height)); }

    /// <summary>Shrinks and moves a window that would not fit on the screen, e.g. with large text at 200% scaling.</summary>
    public static void Fit(Form form)
    {
        if (form.WindowState != FormWindowState.Normal) return;
        Rectangle area = Screen.FromControl(form).WorkingArea;
        form.MinimumSize = new Size(Math.Min(form.MinimumSize.Width, area.Width), Math.Min(form.MinimumSize.Height, area.Height));
        if (form.Width > area.Width || form.Height > area.Height)
            form.Size = new Size(Math.Min(form.Width, area.Width), Math.Min(form.Height, area.Height));
        form.Location = new Point(
            Math.Max(area.Left, Math.Min(form.Left, area.Right - form.Width)),
            Math.Max(area.Top, Math.Min(form.Top, area.Bottom - form.Height)));
    }

    public static void KeepOnScreen(Form form) { form.Shown += delegate { Fit(form); }; }

    /// <summary>The window in front: the newest open dialog, or the given main window.</summary>
    public static Form Front(Form main)
    {
        return Application.OpenForms.Cast<Form>().LastOrDefault(form => form.Visible && !form.IsDisposed) ?? main;
    }
}
