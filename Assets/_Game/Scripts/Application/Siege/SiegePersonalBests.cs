using System;
using System.Runtime.Serialization;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    // The numeric order is part of the codex save format. Each metric has its own holder.
    public enum SiegeBestStat { Kills, Damage, Survival, Defense }

    [DataContract]
    public sealed class SiegePersonalBest
    {
        [DataMember(IsRequired = true)] public int Value { get; private set; }
        [DataMember(IsRequired = true)] public int FighterId { get; private set; }
        [DataMember(IsRequired = true)] public int SummonedAt { get; private set; }
        [DataMember(IsRequired = true)] public int Difficulty { get; private set; }
        [DataMember(IsRequired = true)] public int FinalWave { get; private set; }
        [DataMember(IsRequired = true)] public bool Won { get; private set; }
        [DataMember(Name = "EndedTicks", IsRequired = true)] private long _endedTicks;
        public DateTime Ended => new DateTime(_endedTicks, DateTimeKind.Local);

        internal SiegePersonalBest(SiegeRecord record, SiegeFighterRecord fighter, int value)
        {
            Value = value;
            FighterId = fighter.Id;
            SummonedAt = fighter.Wave;
            Difficulty = record.Difficulty;
            FinalWave = record.Wave;
            Won = record.Won;
            _endedTicks = record.Ended.Ticks;
        }

        internal bool Valid(SiegeBestStat stat) =>
            Value >= 0 && FighterId > 0 && SummonedAt >= 1 && SummonedAt <= FinalWave &&
            Difficulty is >= 0 and <= 12 && FinalWave <= 50 && (!Won || FinalWave == 50) &&
            _endedTicks >= 0 && _endedTicks <= DateTime.MaxValue.Ticks &&
            (stat != SiegeBestStat.Survival || Value <= FinalWave - SummonedAt + 1);
    }

    // A published table is immutable, so a queued save can retain it while the next run ends.
    [DataContract]
    public sealed class SiegePersonalBests
    {
        private const int Species = 40, StatCount = 4;
        [DataMember(Name = "Holders", IsRequired = true)] private readonly SiegePersonalBest[] _holders;

        internal SiegePersonalBests() => _holders = new SiegePersonalBest[Species * StatCount];
        private SiegePersonalBests(SiegePersonalBest[] holders) => _holders = holders;

        // A missing observation (especially pre-v28 survival) is distinct from a measured zero.
        public SiegePersonalBest Get(int species, SiegeBestStat stat) =>
            (uint)species < Species && (uint)stat < StatCount ? _holders[species * StatCount + (int)stat] : null;

        internal bool IsValid()
        {
            if (_holders == null || _holders.Length != Species * StatCount) return false;
            for (int i = 0; i < _holders.Length; i++)
                if (_holders[i] != null && !_holders[i].Valid((SiegeBestStat)(i % StatCount))) return false;
            for (int species = 0; species < Species; species++)
            {
                var kills = Get(species, SiegeBestStat.Kills);
                var damage = Get(species, SiegeBestStat.Damage);
                var defense = Get(species, SiegeBestStat.Defense);
                // Only survival can be absent from an observed species in a legacy report.
                if (kills == null)
                {
                    if (damage != null || defense != null || Get(species, SiegeBestStat.Survival) != null) return false;
                }
                else if (damage == null || defense == null || kills.Value > damage.Value) return false;
            }
            return true;
        }

        // History is replayed oldest first and fighters arrive in summon order. A tie never
        // replaces its original holder, even after that run leaves the 50-report history.
        internal SiegePersonalBests Merge(SiegeRecord record)
        {
            var result = _holders;
            foreach (var fighter in record.Fighters)
            {
                int species = SiegeHand.Clans.IndexOf(fighter.Key[0]) * 10 + (fighter.Key[1] - '0');
                Consider(SiegeBestStat.Kills, fighter.Kills);
                Consider(SiegeBestStat.Damage, fighter.Dealt);
                Consider(SiegeBestStat.Defense, fighter.Taken + fighter.Blocked);
                if (record.HasJourney) Consider(SiegeBestStat.Survival, fighter.BestSurvival);

                void Consider(SiegeBestStat stat, int value)
                {
                    int index = species * StatCount + (int)stat;
                    if (result[index] != null && result[index].Value >= value) return;
                    if (result == _holders) result = (SiegePersonalBest[])_holders.Clone();
                    result[index] = new SiegePersonalBest(record, fighter, value);
                }
            }
            return result == _holders ? this : new SiegePersonalBests(result);
        }
    }
}
