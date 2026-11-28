using System.Collections.Generic;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Domain.Poker;

namespace PokerDungeon.Application.Combat
{
    public sealed class HeroEncounter
    {
        internal HeroEncounter(int id, HeroDefinition definition, bool isElite)
        {
            Id = id;
            Definition = definition;
            Health = definition.Health;
            IsElite = isElite;
        }

        public int Id { get; }
        public long Health { get; internal set; }
        public long MaxHealth => Definition.Health;
        public bool IsElite { get; }
        internal HeroDefinition Definition { get; }
        public int RoomIndex { get; internal set; } = -1;
        public HeroOutcome Outcome { get; internal set; }
        public decimal Curse { get; internal set; }
        internal List<DamageOverTime> Ticks { get; } = new List<DamageOverTime>();

        internal CombatHit TakeHit(long damage)
        {
            Health = CombatMath.RemainingHealth(Health, damage);
            return new CombatHit(Id, damage, Health);
        }
    }

    internal sealed class DamageOverTime
    {
        public DamageOverTime(RoomEffectKind kind, decimal damage, decimal spadeMultiplier)
        {
            Kind = kind;
            Damage = damage;
            SpadeMultiplier = spadeMultiplier;
        }

        public RoomEffectKind Kind { get; }
        public decimal Damage { get; }
        public decimal SpadeMultiplier { get; }
        public int RemainingTicks { get; set; } = 3;
    }

    public enum HeroOutcome
    {
        Active,
        Killed,
        Escaped
    }

    public enum CombatEventKind
    {
        HeroSpawned,
        CardRevealed,
        RoomAttacked,
        ZoneAttacked,
        HeroKilled,
        GoldGranted,
        CoreHit,
        Defeated,
        PeriodicDamage,
        Explosion
    }

    public readonly struct CombatHit
    {
        internal CombatHit(int heroId, long damage, long health)
        {
            HeroId = heroId;
            Damage = damage;
            Health = health;
        }

        public int HeroId { get; }
        public long Damage { get; }
        public long Health { get; }
    }

    public readonly struct CombatEvent
    {
        internal CombatEvent(CombatEventKind kind, int heroId = 0, int roomIndex = -1,
            CardData card = default, long amount = 0, PokerHand? hand = null, RoomEffectKind effect = default,
            IReadOnlyList<CombatHit> hits = null, bool rewardOnly = false)
        {
            Kind = kind;
            HeroId = heroId;
            RoomIndex = roomIndex;
            Card = card;
            Amount = hits != null && hits.Count != 0 ? hits[0].Damage : amount;
            Hand = hand;
            Effect = effect;
            Hits = hits ?? System.Array.Empty<CombatHit>();
            RewardOnly = rewardOnly;
        }

        public CombatEventKind Kind { get; }
        public int HeroId { get; }
        public int RoomIndex { get; }
        public CardData Card { get; }
        public long Amount { get; }
        public PokerHand? Hand { get; }
        public RoomEffectKind Effect { get; }
        public IReadOnlyList<CombatHit> Hits { get; }
        public bool RewardOnly { get; }
    }
}
