using System;
using System.Collections.Generic;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    // Discoveries span runs. Keys are gameplay identifiers, independent of art and display names.
    public sealed class SiegeCodex
    {
        private const int RelicCount = SiegeBalance.RelicCount;
        private readonly HashSet<string> _units = new HashSet<string>(49, StringComparer.Ordinal);
        private readonly HashSet<int> _relics = new HashSet<int>(RelicCount);
        private readonly int[] _traitTotals = new int[4];

        public int DiscoveredRelics => _relics.Count;
        public int DiscoveredMonsters { get; private set; }
        public int DiscoveredInvaders => _units.Count - DiscoveredMonsters;
        public int HighestDifficulty { get; private set; }
        public SiegeCareer Career { get; private set; } = new SiegeCareer();
        public SiegePersonalBests PersonalBests { get; private set; } = new SiegePersonalBests();

        public bool RestorePersonalBests(SiegePersonalBests bests)
        {
            if (bests == null || !bests.IsValid()) return false;
            PersonalBests = bests;
            return true;
        }

        private bool UpdatePersonalBests(SiegeRecord record)
        {
            if (record == null || !record.IsValid()) return false;
            var next = PersonalBests.Merge(record);
            if (next == PersonalBests) return false;
            PersonalBests = next;
            foreach (var fighter in record.Fighters) DiscoverUnit(fighter.Key);
            return true;
        }

        public bool RecordResult(SiegeRecord record)
        {
            bool changed = UpdatePersonalBests(record);
            return RecordCareer(record) || changed;
        }

        // Receipts apply to lifetime sums only. Reconsider every retained report for
        // maxima, including older reports with per-fighter totals but no journey.
        public bool RecoverResults(IReadOnlyList<SiegeRecord> records)
        {
            bool changed = RecoverCareer(records);
            for (int i = records.Count - 1; i >= 0; i--)
                changed |= UpdatePersonalBests(records[i]);
            return changed;
        }

        public bool RestoreCareer(SiegeCareer career)
        {
            if (career == null || !career.IsValid()) return false;
            Career = career;
            return true;
        }

        public bool RecordCareer(SiegeRecord record)
        {
            if (record == null || !record.HasJourney || Career.Contains(record.JourneyId) ||
                !record.IsValid()) return false;
            Career = new SiegeCareer(Career, record);
            foreach (var fighter in record.Fighters) DiscoverUnit(fighter.Key);
            return true;
        }

        // A crash can leave history one write ahead of the codex. Only replay its unrecorded prefix.
        public bool RecoverCareer(IReadOnlyList<SiegeRecord> records)
        {
            int pending = 0;
            while (pending < records.Count && records[pending].HasJourney &&
                   !Career.Contains(records[pending].JourneyId)) pending++;
            bool changed = false;
            while (pending > 0) changed |= RecordCareer(records[--pending]);
            return changed;
        }

        public bool CompleteDifficulty(int difficulty)
        {
            if (difficulty != HighestDifficulty || difficulty >= 12) return false;
            HighestDifficulty++;
            return true;
        }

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

        public bool CanOfferRelic(int id, SiegeBalance balance)
        {
            if (id is >= 44 and < 48)
                return TraitTotal(id - 44) >= balance.TraitGoals[id - 44];
            // Existing profiles can keep relics they found before the gate was introduced.
            return DiscoveredRelics >= balance.DiscoveryGoal(id) || KnowsRelic(id);
        }

        public int AvailableDiscoveryRelics(SiegeBalance balance)
        {
            int count = 0;
            foreach (int id in balance.DiscoveryRelics)
                if (CanOfferRelic(id, balance)) count++;
            return count;
        }

        public bool DiscoverUnit(string key)
        {
            bool monster = key != null && key.Length == 2 && SiegeHand.Clans.IndexOf(key[0]) >= 0 &&
                key[1] >= '0' && key[1] <= '9';
            if (monster)
            {
                if (!_units.Add(key)) return false;
                DiscoveredMonsters++;
                return true;
            }
            return (key is "knight" or "guard" or "mage" or "king" or "midboss" or "finalboss" or "raider" or "bastion" or "bomber") && _units.Add(key);
        }

        public bool DiscoverRelic(int id) => id >= 0 && id < RelicCount && _relics.Add(id);

        internal static string EncounterKey(SiegeUnit unit, int wave)
        {
            if (unit.Key != "king") return unit.Key;
            return wave == 30 ? "midboss" : wave == 50 ? "finalboss" : "king";
        }

        // Observe immediately after Fight and again during combat, including reinforcement spawns.
        public bool Observe(SiegeRun run)
        {
            if (run == null || run.IsPractice || run.RetryPending) return false;
            bool changed = run.RecordConfirmedUnits(this);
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
                changed |= DiscoverUnit(EncounterKey(unit, run.Wave));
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
