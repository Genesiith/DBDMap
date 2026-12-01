using DbdCallouts.Core.Matching;

namespace DbdCallouts.Tests;

public class NormalizerAndFuzzyTests
{
    [Theory]
    [InlineData("Léry's Memorial Institute", "LERYS MEMORIAL INSTITUTE")]
    [InlineData("  Wreckers'   Yard ", "WRECKERS YARD")]
    [InlineData("Azarov’s Resting Place", "AZAROVS RESTING PLACE")]
    [InlineData("WITHERED ISLE - GREENVILLE SQUARE", "WITHERED ISLE GREENVILLE SQUARE")]
    [InlineData("Étable en ruine", "ETABLE EN RUINE")]
    [InlineData(null, "")]
    public void Normalize(string? input, string expected) => Assert.Equal(expected, TextNormalizer.Normalize(input));

    [Fact]
    public void Fold_FixesOcrConfusions() => Assert.Equal("IRONWORKS OF MISERY", TextNormalizer.Fold("IR0NW0RKS 0F M1SERY"));

    [Fact] public void Ratio_Identical() => Assert.Equal(1.0, Fuzzy.Ratio("COAL TOWER", "COAL TOWER"));
    [Fact] public void Ratio_OneTypo() => Assert.InRange(Fuzzy.Ratio("COAL TOWEB", "COAL TOWER"), 0.89, 0.91);
    [Fact] public void Partial_FindsNameInsideNoise() => Assert.Equal(1.0, Fuzzy.PartialRatio("XX COAL TOWER YY", "COAL TOWER"));
    [Fact] public void Partial_ToleratesTypoInside() => Assert.True(Fuzzy.PartialRatio("XX COAL T0WER YY", "COAL TOWER") >= 0.9);
}
