using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DbdCallouts.Detection;

/// <summary>
/// Le jeu tourne-t-il ? On regarde uniquement la LISTE des processus (leur nom), comme le Gestionnaire
/// des tâches. Aucun handle n'est ouvert sur le jeu, rien n'est lu dans sa mémoire.
/// </summary>
public static class GameProcess
{
    /// <summary>Steam, Epic, Microsoft Store / Xbox Game Pass.</summary>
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

    /// <summary>Nom et numéros (PID) des processus du jeu, tels que la liste des processus les donne.</summary>
    public static RunningGame? Find()
    {
        foreach (var name in ProcessNames)
        {
            var processes = Process.GetProcessesByName(name);
            var ids = processes.Select(p => p.Id).ToHashSet(); // déjà dans la liste : aucun accès au processus
            foreach (var p in processes) p.Dispose();
            if (ids.Count > 0) return new RunningGame(name, ids);
        }
        return null;
    }

    /// <summary>
    /// Le jeu est-il la fenêtre au premier plan ? On demande à Windows quelle fenêtre est devant et à quel
    /// PID elle appartient (comme la barre des tâches) : on ne touche ni à la fenêtre ni au processus du jeu.
    /// Sert à ne rien capturer quand le joueur est sur son bureau ou une autre appli.
    /// </summary>
    public static bool IsForeground(RunningGame game)
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero) return true; // inconnu (écran de verrouillage, transition) : on ne bloque pas
        GetWindowThreadProcessId(window, out var pid);
        return game.ProcessIds.Contains((int)pid);
    }

    /// <summary>PID de la fenêtre au premier plan (0 si aucune), sans toucher au processus en question.</summary>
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
