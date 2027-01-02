using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        // Keep references in summon order even after a casualty leaves the field.
        // Per-hit bookkeeping only updates counters. Allocate the report once at settlement.
        private readonly List<SiegeUnit> _participants = new List<SiegeUnit>(128);
        public IReadOnlyList<SiegeUnit> Participants => _participants;
        private int _potionDamage;
        private bool _recorded;

        internal SiegeRecord Settle(DateTime ended, int titleId, int backId)
        {
            if (IsPractice || _recorded || Phase is not ("won" or "lost")) return null;
            var fighters = new SiegeFighterRecord[_participants.Count];
            for (int i = 0; i < fighters.Length; ++i)
                fighters[i] = new SiegeFighterRecord(_participants[i]);
            var record = new SiegeRecord(this, ended, _relics.ToArray(), fighters, _potionDamage, titleId, backId);
            _recorded = true;
            _participants.Clear();
            return record;
        }
    }

    [DataContract]
    public sealed class SiegeFighterRecord
    {
        [DataMember(IsRequired = true)] public int Id { get; private set; }
        [DataMember(IsRequired = true)] public string Key { get; private set; }
        [DataMember(IsRequired = true)] public int Wave { get; private set; }
        [DataMember(IsRequired = true)] public int Dealt { get; private set; }
        [DataMember(IsRequired = true)] public int Taken { get; private set; }
        [DataMember(IsRequired = true)] public int Blocked { get; private set; }
        [DataMember(IsRequired = true)] public int Kills { get; private set; }
        [DataMember(EmitDefaultValue = false)] public int BestSurvival { get; private set; }
        public long Contribution => (long)Dealt + Taken + Blocked;

        internal SiegeFighterRecord(SiegeUnit unit)
        {
            Id = unit.Id;
            Key = unit.Key;
            Wave = unit.SummonedAt;
            Dealt = unit.Dealt;
            Taken = unit.Taken;
            Blocked = unit.Blocked;
            Kills = unit.Kills;
            BestSurvival = unit.BestSurvival;
        }

        internal bool Valid => Id > 0 && Key?.Length == 2 && SiegeHand.Clans.IndexOf(Key[0]) >= 0 &&
            Key[1] >= '0' && Key[1] <= '9' && Wave >= 1 && Dealt >= 0 && Taken >= 0 &&
            Blocked >= 0 && Blocked <= int.MaxValue - Taken && Kills >= 0 && Kills <= Dealt && BestSurvival >= 0;
    }

    [DataContract]
    public sealed class SiegeRecord
    {
        // Preserve the local time seen at settlement, even if the device later changes time zone.
        [DataMember(Name = "EndedTicks", IsRequired = true)] private long _endedTicks;
        public DateTime Ended => new DateTime(_endedTicks, DateTimeKind.Local);
        [DataMember(IsRequired = true)] public int Difficulty { get; private set; }
        [DataMember(IsRequired = true)] public bool Won { get; private set; }
        [DataMember(IsRequired = true)] public int Wave { get; private set; }
        // Older records did not track survivors. Preserve that distinction when saving again.
        [DataMember(Name = "CastleHp", EmitDefaultValue = false)] private int? _legacyCastle;
        [DataMember(Name = "Survivors", EmitDefaultValue = false)] private int? _survivors;
        public int Survivors => _survivors ?? -1;
        [DataMember(IsRequired = true)] public int PotionDamage { get; private set; }
        [DataMember(IsRequired = true)] public int[] Relics { get; private set; }
        [DataMember(IsRequired = true)] public SiegeFighterRecord[] Fighters { get; private set; }
        [DataMember(EmitDefaultValue = false)] public SiegeBattleReview LastBattle { get; private set; }
        // Missing and unequipped both read as -1. Zero is a real cosmetic.
        [DataMember(Name = "TitleId", EmitDefaultValue = false)] private int? _titleId;
        [DataMember(Name = "BackId", EmitDefaultValue = false)] private int? _backId;
        public int TitleId => _titleId ?? -1;
        public int BackId => _backId ?? -1;
        // Older and resumed campaigns have no observations. Never infer them from the current balance.
        [DataMember(Name = "Journey", EmitDefaultValue = false)] private Journey _journey;
        public bool HasJourney => _journey != null;
        public string JourneyId => _journey?.Id;
        public int BestHandRank => _journey?.BestHandRank ?? -1;
        public bool SpecialRoyal => _journey?.SpecialRoyal == true;
        public int[] MagicUses => _journey?.MagicUses ?? Array.Empty<int>();
        public int[] SynergyTiers => _journey?.SynergyTiers ?? Array.Empty<int>();
        public SiegeVisit[] Visits => _journey?.Visits ?? Array.Empty<SiegeVisit>();
        public int[] VisitIds => Array.ConvertAll(Visits, visit => visit.Id);
        public SiegeFighterRecord Mvp => Leader(false);
        public SiegeFighterRecord LongestSurvivor => Leader(true);

        private SiegeFighterRecord Leader(bool survival)
        {
            // Fighters are in summon order. Equal scores keep the first ally, zero wins no award.
            SiegeFighterRecord best = null;
            long high = 0;
            foreach (var fighter in Fighters)
            {
                long score = survival ? fighter.BestSurvival : fighter.Contribution;
                if (score <= high) continue;
                high = score;
                best = fighter;
            }
            return best;
        }

        [DataContract]
        private sealed class Journey
        {
            [DataMember(IsRequired = true)] public string Id;
            [DataMember(IsRequired = true)] public int BestHandRank;
            [DataMember(IsRequired = true)] public bool SpecialRoyal;
            [DataMember(IsRequired = true)] public int[] MagicUses;
            [DataMember(IsRequired = true)] public int[] SynergyTiers;
            [DataMember(IsRequired = true)] public SiegeVisit[] Visits;

            internal Journey(SiegeRun run)
            {
                // A local identifier lets the codex recover a missing write without counting a run twice.
                Id = Guid.NewGuid().ToString("N");
                BestHandRank = run.BestHandRank;
                SpecialRoyal = run.SpecialRoyal;
                MagicUses = (int[])run.MagicUses.Clone();
                SynergyTiers = new int[8];
                for (int i = 0; i < SynergyTiers.Length; ++i)
                    SynergyTiers[i] = SiegeHand.SynergyTier(run.SynergyCount(i));
                Visits = new SiegeVisit[run.EncounterLog.Count];
                for (int i = 0; i < Visits.Length; ++i) Visits[i] = run.EncounterLog[i];
            }

            internal bool Valid(int wave)
            {
                if (!Guid.TryParseExact(Id, "N", out _) || BestHandRank is < -1 or > 9 ||
                    MagicUses?.Length != 8 || SynergyTiers?.Length != 8 || Visits == null || Visits.Length > 5)
                    return false;
                int used = 0;
                foreach (int n in MagicUses)
                {
                    if (n < 0 || n > wave - used) return false;
                    used += n;
                }
                if (SpecialRoyal && (BestHandRank != 9 || used == 0)) return false;
                foreach (int tier in SynergyTiers)
                    if (tier is not (0 or 2 or 4 or 6)) return false;
                int last = 0, seen = 0;
                foreach (var visit in Visits)
                {
                    if (visit == null || (uint)visit.Id >= SiegeRun.EncounterCount || (seen & (1 << visit.Id)) != 0 ||
                        visit.Wave <= last || visit.Wave > wave || (uint)visit.Choice > 3 ||
                        visit.Passed && (visit.Positive || visit.Choice == 0) ||
                        !TextValid(visit.Title) || !TextValid(visit.Option) || !TextValid(visit.Result)) return false;
                    last = visit.Wave;
                    seen |= 1 << visit.Id;
                }
                return true;
            }

            private static bool TextValid(string text)
            {
                if (string.IsNullOrWhiteSpace(text) || text.Length > 512) return false;
                foreach (char c in text)
                    if (c == '<' || c == '>' || char.IsControl(c) && c != '\n') return false;
                return true;
            }
        }

        internal SiegeRecord(SiegeRun run, DateTime ended, int[] relics, SiegeFighterRecord[] fighters,
            int potionDamage, int titleId, int backId)
        {
            _endedTicks = (ended.Kind == DateTimeKind.Utc ? ended.ToLocalTime() : ended).Ticks;
            Difficulty = run.Difficulty;
            Won = run.Phase == "won";
            Wave = run.Wave;
            _survivors = run.Survivors;
            PotionDamage = potionDamage;
            Relics = relics;
            Fighters = fighters;
            LastBattle = run.LastBattle;
            if (run.Veterans) _journey = new Journey(run);
            if (titleId >= 0) _titleId = titleId;
            if (backId >= 0) _backId = backId;
        }

        internal bool IsValid()
        {
            if (TitleId is < -1 or >= SiegeAchievements.Count || BackId is < -1 or >= SiegeAchievements.Count ||
                LastBattle != null && !LastBattle.IsValid(Wave, Won)) return false;
            if (_endedTicks < 0 || _endedTicks > DateTime.MaxValue.Ticks || Difficulty < 0 || Difficulty > 12 ||
                Wave < 1 || Wave > 50 || PotionDamage < 0 || Won && Wave != 50 ||
                Relics == null || Relics.Length > 18 || Fighters == null || Fighters.Length > 4096) return false;
            if (_survivors.HasValue == _legacyCastle.HasValue ||
                _legacyCastle < 0 || Won && _legacyCastle == 0 ||
                _survivors < 0 || _survivors > Fighters.Length || Won && _survivors == 0) return false;
            if (HasJourney && !_journey.Valid(Wave)) return false;
            ulong seen = 0;
            foreach (int id in Relics)
            {
                if ((uint)id >= SiegeBalance.RelicCount || (seen & (1UL << id)) != 0) return false;
                seen |= 1UL << id;
            }
            int previous = 0;
            foreach (var unit in Fighters)
            {
                if (unit == null || !unit.Valid || unit.Wave > Wave || unit.Id <= previous) return false;
                if (unit.BestSurvival > (HasJourney ? Wave - unit.Wave + 1 : 0)) return false;
                previous = unit.Id;
            }
            return true;
        }
    }

    [DataContract]
    public sealed class SiegeHistory
    {
        public const int Capacity = 50;
        [DataMember(IsRequired = true)] public int Version { get; private set; } = 1;
        [DataMember(Name = "Records", IsRequired = true)] private List<SiegeRecord> _records = new List<SiegeRecord>(Capacity);
        public IReadOnlyList<SiegeRecord> Records => _records;

        public bool Add(SiegeRun run, DateTime ended, int titleId = -1, int backId = -1)
        {
            if (titleId is < -1 or >= SiegeAchievements.Count || backId is < -1 or >= SiegeAchievements.Count) return false;
            var record = run?.Settle(ended, titleId, backId);
            if (record == null) return false;
            if (_records.Count == Capacity) _records.RemoveAt(Capacity - 1);
            _records.Insert(0, record);
            return true;
        }

        public bool IsValid()
        {
            if (Version != 1 || _records == null || _records.Count > Capacity) return false;
            foreach (var record in _records)
                if (record == null || !record.IsValid()) return false;
            return true;
        }
    }
}
