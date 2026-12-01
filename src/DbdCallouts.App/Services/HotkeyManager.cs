using System.Windows.Input;
using System.Windows.Interop;
using DbdCallouts.App.Native;
using DbdCallouts.Core;

namespace DbdCallouts.App.Services;

/// <summary>Combinaison de touches, ex. "Ctrl+Alt+M".</summary>
public readonly record struct HotkeyGesture(ModifierKeys Modifiers, Key Key)
{
    public static bool TryParse(string? text, out HotkeyGesture gesture)
    {
        gesture = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var modifiers = ModifierKeys.None;
        Key? key = null;
        foreach (var raw in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "ctrl": case "control": modifiers |= ModifierKeys.Control; break;
                case "alt": modifiers |= ModifierKeys.Alt; break;
                case "shift": case "maj": modifiers |= ModifierKeys.Shift; break;
                case "win": modifiers |= ModifierKeys.Windows; break;
                default:
                    if (key is not null) return false;
                    if (raw.Length == 1 && char.IsDigit(raw[0])) { key = Key.D0 + (raw[0] - '0'); break; }
                    if (!Enum.TryParse<Key>(raw, ignoreCase: true, out var k)) return false;
                    key = k;
                    break;
            }
        }
        if (key is null || IsModifierKey(key.Value)) return false;
        gesture = new HotkeyGesture(modifiers, key.Value);
        return true;
    }

    public static bool IsModifierKey(Key key) => key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
        or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.System;

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(Key is >= Key.D0 and <= Key.D9 ? ((int)(Key - Key.D0)).ToString() : Key.ToString());
        return string.Join("+", parts);
    }
}

/// <summary>
/// Raccourcis globaux via RegisterHotKey (API Windows standard, pas de hook clavier bas niveau).
/// Les messages arrivent sur une fenêtre invisible qui nous appartient.
/// </summary>
public sealed class HotkeyManager : IDisposable
{
    private readonly HwndSource _source;
    private readonly Dictionary<int, (string Name, HotkeyGesture Gesture, Action Action)> _registered = new();
    private readonly List<(string Name, HotkeyGesture Gesture, Action Action)> _definitions = new();
    private int _nextId = 0xB000;
    private bool _suspended;

    public HotkeyManager()
    {
        var parameters = new HwndSourceParameters("DbdCallouts.Hotkeys") { Width = 0, Height = 0, WindowStyle = 0 };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    /// <summary>Remplace tous les raccourcis. Renvoie les noms de ceux qui n'ont pas pu être enregistrés.</summary>
    public IReadOnlyList<string> SetAll(IEnumerable<(string Name, string Gesture, Action Action)> hotkeys)
    {
        _definitions.Clear();
        var invalid = new List<string>();
        foreach (var (name, text, action) in hotkeys)
        {
            if (string.IsNullOrWhiteSpace(text)) continue; // raccourci désactivé
            if (HotkeyGesture.TryParse(text, out var gesture)) _definitions.Add((name, gesture, action));
            else invalid.Add(Core.Loc.T($"{name} ({text}: invalid combination)", $"{name} ({text} : combinaison invalide)"));
        }
        invalid.AddRange(Apply());
        return invalid;
    }

    /// <summary>Coupe temporairement les raccourcis (pendant la saisie d'un raccourci dans les réglages).</summary>
    public void Suspend()
    {
        if (_suspended) return;
        _suspended = true;
        UnregisterAll();
    }

    public void Resume()
    {
        if (!_suspended) return;
        _suspended = false;
        Apply();
    }

    private List<string> Apply()
    {
        UnregisterAll();
        var failed = new List<string>();
        if (_suspended) return failed;

        foreach (var (name, gesture, action) in _definitions)
        {
            var id = _nextId++;
            var vk = (uint)KeyInterop.VirtualKeyFromKey(gesture.Key);
            if (NativeMethods.RegisterHotKey(_source.Handle, id, ToNative(gesture.Modifiers) | NativeMethods.MOD_NOREPEAT, vk))
            {
                _registered[id] = (name, gesture, action);
            }
            else
            {
                failed.Add(Core.Loc.T($"{name} ({gesture}: already used by another app)", $"{name} ({gesture} : déjà utilisé par une autre appli)"));
                Log.Warn($"Raccourci {gesture} pour « {name} » refusé par Windows (déjà pris ?).");
            }
        }
        return failed;
    }

    private void UnregisterAll()
    {
        foreach (var id in _registered.Keys) NativeMethods.UnregisterHotKey(_source.Handle, id);
        _registered.Clear();
    }

    private static uint ToNative(ModifierKeys modifiers)
    {
        uint result = 0;
        if (modifiers.HasFlag(ModifierKeys.Alt)) result |= NativeMethods.MOD_ALT;
        if (modifiers.HasFlag(ModifierKeys.Control)) result |= NativeMethods.MOD_CONTROL;
        if (modifiers.HasFlag(ModifierKeys.Shift)) result |= NativeMethods.MOD_SHIFT;
        if (modifiers.HasFlag(ModifierKeys.Windows)) result |= NativeMethods.MOD_WIN;
        return result;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && _registered.TryGetValue(wParam.ToInt32(), out var entry))
        {
            handled = true;
            try { entry.Action(); }
            catch (Exception ex) { Log.Error($"Erreur dans le raccourci « {entry.Name} »", ex); }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterAll();
        _source.Dispose();
    }
}
