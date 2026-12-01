using System.Runtime.InteropServices;
using ClassroomScoreboard.Core;

namespace ClassroomScoreboard;

internal static class NativeWindow
{
    private const uint Nearest = 2;
    private const uint NoActivateOrZOrder = 0x0014;

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public Rect Monitor, Work; public uint Flags; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMax { public Point Reserved, MaxSize, MaxPosition, MinTrack, MaxTrack; }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref Rect rect, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out Rect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    public static IntPtr Hook(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int getMinMaxInfo = 0x0024;
        if (message != getMinMaxInfo || GetMonitor(MonitorFromWindow(window, Nearest)) is not { } monitor)
            return IntPtr.Zero;
        var info = Marshal.PtrToStructure<MinMax>(lParam);
        info.MaxPosition = new() { X = monitor.Work.Left - monitor.Monitor.Left, Y = monitor.Work.Top - monitor.Monitor.Top };
        info.MaxSize = new() { X = monitor.Work.Right - monitor.Work.Left, Y = monitor.Work.Bottom - monitor.Work.Top };
        Marshal.StructureToPtr(info, lParam, false);
        handled = true;
        return IntPtr.Zero;
    }

    public static WindowPlacement? GetPlacement(IntPtr window) => GetWindowRect(window, out var rect)
        ? new(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top) : null;

    public static void Restore(IntPtr window, WindowPlacement placement)
    {
        var x = (int)Math.Clamp(placement.X, -100_000, 100_000);
        var y = (int)Math.Clamp(placement.Y, -100_000, 100_000);
        var width = (int)Math.Clamp(placement.Width, 350, 100_000);
        var height = (int)Math.Clamp(placement.Height, 250, 100_000);
        var rectangle = new Rect { Left = x, Top = y, Right = x + width, Bottom = y + height };
        if (GetMonitor(MonitorFromRect(ref rectangle, Nearest)) is not { } monitor)
            return;
        Place(window, monitor.Work, x, y, width, height);
    }

    public static void Center(IntPtr window, int width, int height, double scale)
    {
        if (GetMonitor(MonitorFromWindow(window, Nearest)) is not { } monitor)
            return;
        var work = monitor.Work;
        width = (int)(width * scale);
        height = (int)(height * scale);
        Place(window, work, work.Left + (work.Right - work.Left - width) / 2,
            work.Top + (work.Bottom - work.Top - height) / 2, width, height);
    }

    private static void Place(IntPtr window, Rect work, int x, int y, int width, int height)
    {
        width = Math.Min(work.Right - work.Left, width);
        height = Math.Min(work.Bottom - work.Top, height);
        x = Math.Clamp(x, work.Left, work.Right - width);
        y = Math.Clamp(y, work.Top, work.Bottom - height);
        SetWindowPos(window, IntPtr.Zero, x, y, width, height, NoActivateOrZOrder);
    }

    private static MonitorInfo? GetMonitor(IntPtr handle)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfo(handle, ref info) ? info : null;
    }
}
