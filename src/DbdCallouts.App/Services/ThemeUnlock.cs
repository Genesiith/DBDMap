using System.Security.Cryptography;
using System.Text;

namespace DbdCallouts.App.Services;

/// <summary>
/// The reserved theme opens with a code given by the author. Only a fingerprint of each code is stored here,
/// so the codes can't be read from the program.
/// </summary>
public static class ThemeUnlock
{
    private static readonly HashSet<string> Fingerprints = new(StringComparer.OrdinalIgnoreCase)
    {
        "8943a91c9f8a232ccfd6f89ed58853b237599cff72df682ef4ea68715118819d",
        "91a8f80f1a3ac6e2527c1aa9e04243fa1128a05c09afdf7e66a224d9f891886a",
        "434d3aa19bf0177595cc3bfd88c0a22b76970b95aee38404218dde24f6e46cbd",
        "02f7dbbf1c98e63db5f1ae947a92babeb797c16be95cc2b2f30f9c780e46fd81",
        "1520b68f92fd61269d5da58524f8ebc9c6a80bfa13f6af1e4b317dde3f197023",
        "900ae5472afbc4412dd8e6055959ff0ff30f87ec84dc62aa5d016df3c15e002d",
        "f5ac080f4fb914f20e1a650fef7f821b9d7bfbd3f71f70628d206b89d3c8b6bd",
        "ac179ad882d05f6ab94c995bd2f29691782a587e4c4d8bcf2f4fe88f30cc0e30",
        "5ed17e7cdabfac0400bbad4da55bfd6991bdbacc076e8e157785e6c1168fda9c",
        "a8bb07c6342dab73f1c9a480d2090ecba6016f90e4e87a7283ae2c675ae0644d",
    };

    public static bool IsValid(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return false;
        var normal = new string(code.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("dbdmap-theme:" + normal)));
        return Fingerprints.Contains(hash);
    }
}
