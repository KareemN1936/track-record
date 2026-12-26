namespace TrackRecord.Media;

/// <summary>Picks which of the open players to listen to.</summary>
public static class PlayerChoice
{
    public readonly record struct Player(string Id, bool IsPlaying, bool IsCurrent);

    public static bool IsSpotify(string? id) => id?.Contains("spotify", StringComparison.OrdinalIgnoreCase) == true;

    /// <param name="players">Every player Windows knows about.</param>
    /// <param name="anyPlayer">The user wants lyrics for whatever plays, so take the one Windows itself calls current.</param>
    /// <param name="isStudying">A session counts what is heard, wherever it comes from: Spotify, a browser, anything.</param>
    /// <param name="last">The player followed so far. It is kept when everything is paused.</param>
    /// <returns>A place in the list, or -1 for none.</returns>
    public static int Pick(IReadOnlyList<Player> players, bool anyPlayer, bool isStudying, string? last)
    {
        if (isStudying)
        {
            return First(
                static player => player.IsPlaying && IsSpotify(player.Id),
                static player => player.IsPlaying && player.IsCurrent,
                static player => player.IsPlaying,
                player => player.Id == last,
                static player => IsSpotify(player.Id),
                static player => player.IsCurrent
            );
        }

        return anyPlayer ? First(static player => player.IsCurrent) : First(static player => IsSpotify(player.Id));

        int First(params ReadOnlySpan<Func<Player, bool>> wishes)
        {
            foreach (var wish in wishes)
            {
                for (var i = 0; i < players.Count; i++)
                {
                    if (wish(players[i]))
                    {
                        return i;
                    }
                }
            }

            return -1;
        }
    }
}
