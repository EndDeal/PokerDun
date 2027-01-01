using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        // The book uses the same titles as the actual choices, even before the first visit.
        public static int EncounterCount => EncounterTitles.Length;
        public static string EncounterName(int id) => EncounterTitles[id];
    }

    // Immutable once published. In-flight profile saves can share the same snapshot.
    [DataContract]
    public sealed class SiegeCareer
    {
        private const int Species = 40;
        public const int CardCount = (int)SiegePotion.Joker - (int)SiegePotion.Glove + 1;
        [DataMember(Name = "Summons", IsRequired = true)] private readonly long[] _summons;
        [DataMember(Name = "Damage", IsRequired = true)] private readonly long[] _damage;
        [DataMember(Name = "Wins", IsRequired = true)] private readonly long[] _wins;
        [DataMember(Name = "Cards", IsRequired = true)] private readonly long[] _cards;
        [DataMember(Name = "Visits", IsRequired = true)] private readonly long[] _visits;
        [DataMember(Name = "Receipts", IsRequired = true)] private readonly string[] _receipts;
        [DataMember(IsRequired = true)] public int BestSurvival { get; private set; }
        [DataMember(IsRequired = true)] public bool SpecialRoyal { get; private set; }

        public long Summons(int id) => _summons[id];
        public long Damage(int id) => _damage[id];
        public long Wins(int id) => _wins[id];
        public long CardUses(int id) => _cards[id];
        public long Visits(int id) => _visits[id];
        public int UsedCards => Discovered(_cards);
        public int VisitedEvents => Discovered(_visits);
        private static int Discovered(long[] counts)
        {
            int known = 0;
            foreach (long value in counts) if (value > 0) known++;
            return known;
        }
        internal bool Contains(string id) => Array.IndexOf(_receipts, id) >= 0;

        internal SiegeCareer()
        {
            _summons = new long[Species];
            _damage = new long[Species];
            _wins = new long[Species];
            _cards = new long[CardCount];
            _visits = new long[SiegeRun.EncounterCount];
            _receipts = Array.Empty<string>();
        }

        private static long Add(long total, int amount) =>
            total > long.MaxValue - amount ? long.MaxValue : total + amount;

        internal SiegeCareer(SiegeCareer previous, SiegeRecord record)
        {
            _summons = (long[])previous._summons.Clone();
            _damage = (long[])previous._damage.Clone();
            _wins = (long[])previous._wins.Clone();
            _cards = (long[])previous._cards.Clone();
            _visits = (long[])previous._visits.Clone();
            // Only recent receipts are needed to reconcile both history files. Totals never roll off.
            _receipts = new string[Math.Min(previous._receipts.Length + 1, SiegeHistory.Capacity + 1)];
            Array.Copy(previous._receipts, 0, _receipts, 1, _receipts.Length - 1);
            _receipts[0] = record.JourneyId;
            BestSurvival = previous.BestSurvival;
            SpecialRoyal = previous.SpecialRoyal || record.SpecialRoyal;
            ulong present = 0;
            foreach (var fighter in record.Fighters)
            {
                int id = SiegeHand.Clans.IndexOf(fighter.Key[0]) * 10 + (fighter.Key[1] - '0');
                _summons[id] = Add(_summons[id], 1);
                _damage[id] = Add(_damage[id], fighter.Dealt);
                BestSurvival = Math.Max(BestSurvival, fighter.BestSurvival);
                ulong flag = 1UL << id;
                if (record.Won && (present & flag) == 0) _wins[id] = Add(_wins[id], 1);
                present |= flag;
            }
            var uses = record.MagicUses;
            for (int i = 0; i < uses.Length; i++) _cards[i] = Add(_cards[i], uses[i]);
            foreach (int id in record.VisitIds) _visits[id] = Add(_visits[id], 1);
        }

        internal bool IsValid()
        {
            static bool Valid(long[] counts, int size) =>
                counts != null && counts.Length == size && !Array.Exists(counts, value => value < 0);
            if (!Valid(_summons, Species) || !Valid(_damage, Species) || !Valid(_wins, Species) ||
                !Valid(_cards, CardCount) || !Valid(_visits, SiegeRun.EncounterCount) ||
                BestSurvival is < 0 or > 50 || _receipts == null || _receipts.Length > SiegeHistory.Capacity + 1)
                return false;
            for (int i = 0; i < Species; i++)
                if (_wins[i] > _summons[i] || _summons[i] == 0 && _damage[i] > 0) return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in _receipts)
                if (!Guid.TryParseExact(id, "N", out _) || !seen.Add(id)) return false;
            return !SpecialRoyal || UsedCards > 0;
        }
    }
}
