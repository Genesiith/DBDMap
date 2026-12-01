using DbdCallouts.Core.Matching;

namespace DbdCallouts.Tests;

public class MapMatcherTests
{
    private readonly MapMatcher _matcher = new(TestCatalog.Instance);

    private void AssertMap(string expectedId, params string[] lines)
    {
        var result = _matcher.Match(lines);
        Assert.True(result.Accepted, $"Refusé : {result}");
        Assert.Equal(expectedId, result.Map!.Id);
    }

    private void AssertRejected(params string[] lines)
    {
        var result = _matcher.Match(lines);
        Assert.False(result.Accepted, $"Aurait dû être refusé : {result}");
    }

    // --- Écran d'intro (texte en bas à gauche : map puis royaume) ---

    [Fact] public void IntroScreen_English() => AssertMap("greenville-square", "GREENVILLE SQUARE", "WITHERED ISLE");
    [Fact] public void IntroScreen_MacMillan() => AssertMap("ironworks-of-misery", "IRONWORKS OF MISERY", "THE MACMILLAN ESTATE");
    [Fact] public void IntroScreen_French() => AssertMap("ironworks-of-misery", "FONDERIE DE SOUFFRANCE", "LA PROPRIÉTÉ MACMILLAN");
    [Fact] public void IntroScreen_FrenchWithoutAccents() => AssertMap("fractured-cowshed", "ETABLE EN RUINE", "COLDWIND FARM");

    // --- Menu Échap (une ligne "ROYAUME - MAP") ---

    [Fact] public void EscMenu_SingleLine() => AssertMap("greenville-square", "WITHERED ISLE - GREENVILLE SQUARE", "Statue01");
    [Fact] public void EscMenu_French() => AssertMap("toba-landing", "FORÊT PROFONDE DE DVARKA - SITE D'ATTERRISSAGE DE TOBA");

    // --- Erreurs d'OCR ---

    [Fact] public void OcrConfusions_ZeroAndOne() => AssertMap("ironworks-of-misery", "lRONW0RKS 0F MlSERY", "THE MACMlLLAN ESTATE");
    [Fact] public void OcrMissingLetter() => AssertMap("suffocation-pit", "SUFFOCATON PIT", "THE MACMILLAN ESTATE");
    [Fact] public void OcrApostropheVariants() => AssertMap("azarovs-resting-place", "AZAROV’S RESTING PLACE");
    [Fact] public void OcrNoise_AroundName() => AssertMap("coal-tower", "~ COAL TOWER .", "THE MACMILLAN ESTATE");
    [Fact] public void OcrBothLinesMerged() => AssertMap("coal-tower", "COAL TOWER THE MACMILLAN ESTATE");
    [Fact] public void OcrLongNameWrappedOnTwoLines() => AssertMap("rpd-west", "RACCOON CITY POLICE STATION", "WEST WING", "RACCOON CITY");

    // --- Pièges ---

    /// <summary>En FR, le royaume "Forêt profonde de Dvarka" contient "Forêt profonde" (= Shelter Woods).</summary>
    [Fact] public void FrenchRealmLine_IsNotShelterWoods() => AssertMap("nostromo-wreckage", "ÉPAVE DU NOSTROMO", "FORÊT PROFONDE DE DVARKA");

    [Fact] public void ShelterWoods_French() => AssertMap("shelter-woods", "FORÊT PROFONDE", "LA PROPRIÉTÉ MACMILLAN");

    [Fact] public void EastAndWestWing_AreDistinguished()
    {
        AssertMap("rpd-east", "RACCOON CITY POLICE STATION EAST WING", "RACCOON CITY");
        AssertMap("rpd-west", "RACCOON CITY POLICE STATION WEST WING", "RACCOON CITY");
    }

    [Fact] public void TruncatedWing_IsRejected() => AssertRejected("RACCOON CITY POLICE STATION", "RACCOON CITY");

    [Fact] public void RealmAlone_WithSeveralMaps_IsRejected() => AssertRejected("THE MACMILLAN ESTATE");

    [Fact] public void RealmAlone_WithSingleMap_IsInferred() => AssertMap("lampkin-lane", "HADDONFIELD");

    [Fact] public void RomanNumeralVariant() => AssertMap("badham-preschool", "BADHAM PRESCHOOL III", "SPRINGWOOD");

    [Fact] public void ShortName_TheGame() => AssertMap("the-game", "THE GAME", "GIDEON MEAT PLANT");

    // --- Rien de faux ---

    [Fact] public void Empty_IsRejected() => AssertRejected();
    [Fact] public void Garbage_IsRejected() => AssertRejected("xkq zz", "@@##");
    [Fact] public void LobbyText_IsRejected() => AssertRejected("PLAY", "BACK [ESC]", "x1.10", "231 2 028 577 667");
    [Fact] public void ScoreboardText_IsRejected() => AssertRejected("MATCH", "SCOREBOARD", "CONTINUE", "FENG MIN Feng Min_04 BOT");
    [Fact] public void LoadingTip_IsRejected() =>
        AssertRejected("Survivors are awarded Bloodpoints for completing objectives, evading the Killer, surviving", "trials and helping other Survivors.");

    [Fact]
    public void EveryMapName_IsRecognizedExactly()
    {
        foreach (var map in TestCatalog.Instance.Maps)
        {
            AssertMap(map.Id, map.En.ToUpperInvariant(), map.RealmEntry.En.ToUpperInvariant());
            AssertMap(map.Id, map.Fr.ToUpperInvariant(), map.RealmEntry.Fr.ToUpperInvariant());
        }
    }
}
