using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DbdCallouts.Detection;

public static class GameProcess
{
    public static readonly string[] ProcessNames =
    {
        "DeadByDaylight-Win64-Shipping",
        "DeadByDaylight-EGS-Shipping",
        "DeadByDaylight-WinGDK-Shipping",
        "DeadByDaylight-WinGRTS-Shipping",
    };

    public sealed record RunningGame(string Name, IReadOnlySet<int> ProcessIds);

    public static bool IsRunning() => Find() is not null;

    public static string? FindRunningName() => Find()?.Name;

    public static RunningGame? Find()
    {
        foreach (var name in ProcessNames)
        {
            var processes = Process.GetProcessesByName(name);
            var ids = processes.Select(p => p.Id).ToHashSet();
            foreach (var p in processes) p.Dispose();
            if (ids.Count > 0) return new RunningGame(name, ids);
        }
        return null;
    }

    public static bool IsForeground(RunningGame game)
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero) return true;
        GetWindowThreadProcessId(window, out var pid);
        return game.ProcessIds.Contains((int)pid);
    }

    public static int ForegroundProcessId()
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero) return 0;
        GetWindowThreadProcessId(window, out var pid);
        return (int)pid;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
}
