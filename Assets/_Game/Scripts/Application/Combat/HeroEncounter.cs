using System.Collections.Generic;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Domain.Poker;

namespace PokerDungeon.Application.Combat
{
    public sealed class HeroEncounter
    {
        private readonly List<CardData> _cards = new List<CardData>(DungeonDefinition.CompleteZoneSize);

        internal HeroEncounter(int id, int health, CardGenerator generator, IRandomSource cloverRandom)
        {
            Id = id;
            Health = health;
            Generator = generator;
            CloverRandom = cloverRandom;
            Cards = _cards.AsReadOnly();
        }

        public int Id { get; }
        public int Health { get; internal set; }
        public int RoomIndex { get; internal set; } = -1;
        public int ZoneIndex { get; private set; } = -1;
        public int FirstRoomInZone { get; private set; }
        public HeroOutcome Outcome { get; internal set; }
        public IReadOnlyList<CardData> Cards { get; }
        public ZoneSuitCounts ZoneSuits { get; internal set; }
        public int DiamondCount => ZoneSuits.Diamonds;
        public decimal Curse { get; internal set; }
        internal bool HasCopiedCards { get; set; }
        internal List<DamageOverTime> Ticks { get; } = new List<DamageOverTime>();

        internal CardGenerator Generator { get; }
        internal HashSet<string> ExcludedCards { get; } = new HashSet<string>(System.StringComparer.Ordinal);
        internal IRandomSource CloverRandom { get; }

        internal void EnterZone(DungeonDefinition.ZoneLayout zone)
        {
            ZoneIndex = zone.Index;
            FirstRoomInZone = zone.StartRoom;
            ZoneSuits = default;
            Curse = 0;
            HasCopiedCards = false;
            Ticks.Clear();
            _cards.Clear();
            ExcludedCards.Clear();
            ExcludedCards.UnionWith(zone.ReservedCards);
        }

        internal void Reveal(CardData card, bool rewardOnly)
        {
            _cards.Add(card);
            if (!rewardOnly || card.Suit == CardSuit.Diamonds)
            {
                ZoneSuits = ZoneSuits.WithCard(card.Suit);
            }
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
        ZoneRetriggered,
        PeriodicDamage
    }

    public readonly struct CombatEvent
    {
        internal CombatEvent(CombatEventKind kind, int heroId, int roomIndex = -1,
            CardData card = default, int amount = 0, PokerHand? hand = null, RoomEffectKind effect = default)
        {
            Kind = kind;
            HeroId = heroId;
            RoomIndex = roomIndex;
            Card = card;
            Amount = amount;
            Hand = hand;
            Effect = effect;
        }

        public CombatEventKind Kind { get; }
        public int HeroId { get; }
        public int RoomIndex { get; }
        public CardData Card { get; }
        public int Amount { get; }
        public PokerHand? Hand { get; }
        public RoomEffectKind Effect { get; }
    }
}
