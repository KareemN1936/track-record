using TrackRecord.Media;
using Player = TrackRecord.Media.PlayerChoice.Player;

namespace TrackRecord.Tests;

public class PlayerChoiceTests
{
    private const string Spotify = "Spotify.exe";
    private const string Browser = "MSEdge";
    private const string Store = "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify";

    [Fact]
    public void OutsideASessionOnlySpotifyCounts()
    {
        Assert.Equal(1, Pick(false, false, null, new(Browser, true, true), new(Store, false, false)));
        Assert.Equal(-1, Pick(false, false, null, new Player(Browser, true, true)));
        Assert.Equal(-1, Pick(false, false, null));
    }

    [Fact]
    public void WhoeverWantsLyricsForEverythingGetsTheCurrentPlayer() =>
        Assert.Equal(1, Pick(true, false, null, new(Spotify, false, false), new(Browser, false, true)));

    [Fact]
    public void ASessionHearsWhateverPlays()
    {
        Assert.Equal(0, Pick(false, true, null, new Player(Browser, true, true)));
        Assert.Equal(1, Pick(false, true, Spotify, new(Spotify, false, true), new(Browser, true, false)));
    }

    [Fact]
    public void MusicComesBeforeAVideoThatPlaysAtTheSameTime() =>
        Assert.Equal(1, Pick(false, true, Browser, new(Browser, true, true), new(Spotify, true, false)));

    [Fact]
    public void PausingDoesNotSwitchToAnotherPlayer() =>
        Assert.Equal(1, Pick(false, true, Browser, new(Spotify, false, true), new(Browser, false, false)));

    [Fact]
    public void WhenThePlayerClosesAnotherOneIsTaken() => Assert.Equal(0, Pick(false, true, Browser, new Player(Spotify, false, false)));

    private static int Pick(bool anyPlayer, bool isStudying, string? last, params Player[] players) =>
        PlayerChoice.Pick(players, anyPlayer, isStudying, last);
}
