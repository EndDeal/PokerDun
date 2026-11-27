using System.Collections.Generic;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Domain.Poker;

namespace PokerDungeon.Application.Combat
{
    public sealed class HeroEncounter
    {
        private readonly List<CardData> _cards = new List<CardData>(DungeonDefinition.CompleteZoneSize);

        internal HeroEncounter(int id, int health, CardGenerator generator, HashSet<string> excludedCards, IRandomSource cloverRandom)
        {
            Id = id;
            Health = health;
            Generator = generator;
            ExcludedCards = excludedCards;
            CloverRandom = cloverRandom;
            Cards = _cards.AsReadOnly();
        }

        public int Id { get; }
        public int Health { get; internal set; }
        public int RoomIndex { get; internal set; } = -1;
        public HeroOutcome Outcome { get; internal set; }
        public IReadOnlyList<CardData> Cards { get; }
        public ZoneSuitCounts ZoneSuits { get; internal set; }
        public int DiamondCount => ZoneSuits.Diamonds;

        internal CardGenerator Generator { get; }
        internal HashSet<string> ExcludedCards { get; }
        internal IRandomSource CloverRandom { get; }

        internal void Reveal(CardData card, bool rewardOnly)
        {
            _cards.Add(card);
            if (!rewardOnly || card.Suit == CardSuit.Diamonds)
            {
                ZoneSuits = ZoneSuits.WithCard(card.Suit);
            }
        }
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
        ZoneRetriggered
    }

    public readonly struct CombatEvent
    {
        internal CombatEvent(CombatEventKind kind, int heroId, int roomIndex = -1,
            CardData card = default, int amount = 0, PokerHand? hand = null)
        {
            Kind = kind;
            HeroId = heroId;
            RoomIndex = roomIndex;
            Card = card;
            Amount = amount;
            Hand = hand;
        }

        public CombatEventKind Kind { get; }
        public int HeroId { get; }
        public int RoomIndex { get; }
        public CardData Card { get; }
        public int Amount { get; }
        public PokerHand? Hand { get; }
    }
}
