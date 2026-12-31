using System;
using System.Collections.Generic;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    // Discoveries span runs. Keys are gameplay identifiers, independent of art and display names.
    public sealed class SiegeCodex
    {
        private const int RelicCount = 48;
        private readonly HashSet<string> _units = new HashSet<string>(46, StringComparer.Ordinal);
        private readonly HashSet<int> _relics = new HashSet<int>(RelicCount);
        private readonly int[] _traitTotals = new int[4];

        public int TraitTotal(int clan) => (uint)clan < _traitTotals.Length ? _traitTotals[clan] : 0;

        public bool AddTraits(int clan, int delta)
        {
            if ((uint)clan >= _traitTotals.Length || delta <= 0) return false;
            int remaining = int.MaxValue - _traitTotals[clan];
            if (remaining == 0) return false;
            _traitTotals[clan] += Math.Min(delta, remaining);
            return true;
        }

        public bool KnowsUnit(string key) => key != null && _units.Contains(key);
        public bool KnowsRelic(int id) => _relics.Contains(id);

        public bool DiscoverUnit(string key)
        {
            bool monster = key != null && key.Length == 2 && SiegeHand.Clans.IndexOf(key[0]) >= 0 &&
                key[1] >= '0' && key[1] <= '9';
            return (monster || key is "knight" or "guard" or "mage" or "king" or "midboss" or "finalboss") && _units.Add(key);
        }

        public bool DiscoverRelic(int id) => id >= 0 && id < RelicCount && _relics.Add(id);

        // Observe immediately after Fight and again during combat, including reinforcement spawns.
        public bool Observe(SiegeRun run)
        {
            if (run == null) return false;
            bool changed = false;
            var relics = run.Relics;
            for (int i = 0; i < relics.Count; i++)
                changed |= DiscoverRelic(relics[i]);

            // The next wave's enemies already exist during its shop and hand preview.
            bool encountered = run.Phase is "battle" or "won" or "lost" || run.EliteReward;
            var units = run.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (!unit.Ally && !encountered) continue;
                // Only the codex distinguishes the two boss appearances from the ordinary king.
                string key = unit.Key;
                if (key == "king")
                {
                    if (run.Wave == 30) key = "midboss";
                    else if (run.Wave == 50) key = "finalboss";
                }
                changed |= DiscoverUnit(key);
            }
            return changed;
        }

        // Only persistence needs copies. Never expose the mutable sets to callers.
        public string[] CopyUnitKeys()
        {
            var keys = new string[_units.Count];
            _units.CopyTo(keys);
            Array.Sort(keys, StringComparer.Ordinal);
            return keys;
        }

        public int[] CopyRelicIds()
        {
            var ids = new int[_relics.Count];
            _relics.CopyTo(ids);
            Array.Sort(ids);
            return ids;
        }
    }
}
