using DbdCallouts.Core.Imaging;

namespace DbdCallouts.Core.Detection;

public static class Zones
{
    public const string Intro = "intro";
    public const string EscMenu = "escMenu";
    public const string BottomRight = "bottomRight";
    public const string RoleCue = "roleCue";

    public static Dictionary<string, RelativeRect> Defaults() => new()
    {
        [Intro] = new RelativeRect(0.00, 0.72, 0.55, 0.24),
        [EscMenu] = new RelativeRect(0.25, 0.78, 0.50, 0.12),
        [BottomRight] = new RelativeRect(0.70, 0.82, 0.29, 0.15),
        [RoleCue] = new RelativeRect(0.78, 0.02, 0.22, 0.08),
    };
}
