using System.Collections.Generic;

namespace WsoGodot.Battle.Abilities;

internal static class ClimaxEffects
{
    private static readonly HashSet<int> AnthemCards =
    [
        26, 37, 78, 92, 676, 685, 5088, 5094, 5222, 5224, 5538, 5540, 5590, 5656,
        5820, 5847, 5848, 5874, 5898, 5899, 6222, 6538, 7315, 7506, 9159, 9304, 9482, 9484
    ];

    internal static bool IsAnthem(int cardId) => AnthemCards.Contains(cardId);
    internal static bool IsSoulTwo(int cardId) => cardId is 38 or 93;
    internal static string OnPlay(int cardId) => cardId switch
    {
        5873 or 5876 => "standby_climax",
        9307 => "stock_climax",
        _ => null
    };
}
