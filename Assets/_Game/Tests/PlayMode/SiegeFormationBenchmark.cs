using System.Reflection;
using System.Text.RegularExpressions;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Tests.PlayMode
{
    internal static class SiegeFormationBenchmark
    {
        // Freeze the combat version as well as the original balance. These drag
        // regressions require the exact IDs, positions and survivor count of the old run.
        internal static SiegeRun Legacy(int seed, string json)
        {
            var run = SiegeRun.CreateForProfile(seed, json, null, null, difficulty: 0);
            typeof(SiegeRun).GetField("_volleyRules", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(run, false);
            return run;
        }

        // Recreate pre-v12 formations without changing the live data used by campaign tests.
        internal static string Easy(string json, int percent)
        {
            // The 36/38/58/99-unit layouts depend on survivors from the original battles.
            json = Regex.Replace(json, @"(""AllySplashRadius""\s*:\s*)\d+", "${1}18");
            json = Regex.Replace(json, @"(""AllySplash""\s*:\s*)[\d.]+", "${1}0.6");
            json = Regex.Replace(json, @"(""DiscoveryRelics""\s*:\s*)\[[^\]]+\]",
                "${1}[48,49,50,51,52,53,54,55,56,57,58,59]");
            return Regex.Replace(json, @"(""Difficulty(?:Life|Power)""\s*:\s*\[\s*)\d+", "${1}" + percent);
        }
    }
}
