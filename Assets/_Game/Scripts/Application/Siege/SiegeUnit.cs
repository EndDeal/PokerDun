using System;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public sealed class SiegeUnit
    {
        public int Id { get; }
        public int SummonRelicId { get; }
        public string Key => Stats.Key;
        public int Hp { get; internal set; }
        public int MaxHp { get; internal set; }
        public float Attack => (float)Damage;
        public float X => (float)PosX;
        public float Y => (float)PosY;
        public float AttackTime => (float)Math.Max(0, Swing);
        public int Clan { get; }
        public bool Ally => Clan >= 0;
        public int SummonWave => SummonedAt;
        public int DamageDealt => Dealt;
        public int DamageTaken => Taken;
        public int DamageBlocked => Blocked;
        public int Survived { get; internal set; }
        public int BestSurvival { get; internal set; }

        internal SiegeStats Stats { get; }
        // Run totals follow the individual, including through Retain and revival.
        internal int SummonedAt, Dealt, Taken, Blocked, Kills;
        internal bool Front => Ally && !Stats.Back;
        internal double Damage { get; set; }
        internal double PosX { get; set; }
        internal double PosY { get; set; }
        internal double Swing { get; set; }
        internal double Cooldown { get; set; }
        internal double Pace { get; }
        internal double SpawnDelay { get; set; }
        internal double LastAttack { get; set; } = -10;
        internal double ShieldUntil { get; set; }
        internal double Carry { get; set; }
        internal int Streak { get; set; }
        internal int MissTicks, BlockedTicks, BlockedTarget;
        internal void ResetPursuit() => MissTicks = BlockedTicks = BlockedTarget = 0;
        internal int Assigned { get; set; }
        internal bool Revived { get; set; }
        internal bool Struck { get; set; }
        internal bool Veteran { get; private set; }
        internal bool VeteranCueSent { get; set; }

        internal SiegeUnit(int id, SiegeStats stats, SiegeRandom random, int summonRelicId)
            : this(id, stats, summonRelicId, .15 + random.Next() * .25, .9 + .035 * (random.Next() * 6), false) { }

        // Restoring a survivor must not draw fresh pace or cooldown values from the combat stream.
        internal SiegeUnit(int id, SiegeStats stats, int summonRelicId, double cooldown, double pace, bool veteran)
        {
            Id = id;
            SummonRelicId = summonRelicId;
            Stats = stats;
            Clan = stats.Key.Length == 2 ? SiegeHand.Clans.IndexOf(stats.Key[0]) : -1;
            Cooldown = cooldown;
            Pace = pace;
            Veteran = veteran;
        }

        internal void Retain()
        {
            Veteran = true;
            Cooldown = .2;
            ResetCombat();
        }

        // Both a fresh summon and a retained ally begin preparation without attack effects.
        internal void ResetCombat()
        {
            VeteranCueSent = false;
            Struck = Revived = false;
            ResetPursuit();
            Streak = 0;
            ShieldUntil = Swing = SpawnDelay = 0;
            LastAttack = -10;
        }

        internal bool Heal(double ratio)
        {
            if (Hp <= 0 || Hp >= MaxHp) return false;
            Hp = Math.Min(MaxHp, Hp + (int)Math.Ceiling(MaxHp * ratio));
            return true;
        }
    }
}
