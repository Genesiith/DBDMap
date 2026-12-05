using System.Windows.Media;

namespace DbdCallouts.App.Services;

/// <summary>What kind of news a notification brings: it sets its icon and colour.</summary>
public enum Note
{
    Info,
    Done,
    Warning,
    Error,
    MapOn,
    MapOff,
    Floors,
    Update,
    Edit,
}

public static class Notes
{
    private static Color Neutral => ThemeService.Resource("KnobOffBrush");
    private static readonly Color Green = Color.FromRgb(0x3F, 0xB9, 0x50);
    private static readonly Color Amber = Color.FromRgb(0xE3, 0xA0, 0x08);
    private static readonly Color Red = Color.FromRgb(0xF0, 0x64, 0x6C);

    /// <summary>Plain information, neither good news nor a problem.</summary>
    public static bool IsNeutral(Note kind) => kind is not (Note.Done or Note.Warning or Note.Error or Note.MapOn);

    // Segoe Fluent Icons glyphs.
    public static (string Glyph, Color Color) Look(Note kind) => kind switch
    {
        Note.Done => ("", Green),
        Note.Warning => ("", Amber),
        Note.Error => ("", Red),
        Note.MapOn => ("", Green),
        Note.MapOff => ("", Neutral),
        Note.Floors => ("", Neutral),
        Note.Update => ("", Neutral),
        Note.Edit => ("", Neutral),
        _ => ("", Neutral),
    };
}
