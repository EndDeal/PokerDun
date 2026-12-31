using System.Text.RegularExpressions;

namespace PokerDungeon.Tests.PlayMode
{
    internal static class SiegeFormationBenchmark
    {
        // Recreate pre-v12 formations without changing the live data used by campaign tests.
        internal static string Easy(string json, int percent)
        {
            json = Regex.Replace(json, @"(""DiscoveryRelics""\s*:\s*)\[[^\]]+\]",
                "${1}[48,49,50,51,52,53,54,55,56,57,58,59]");
            return Regex.Replace(json, @"(""Difficulty(?:Life|Power)""\s*:\s*\[\s*)\d+", "${1}" + percent);
        }
    }
}
