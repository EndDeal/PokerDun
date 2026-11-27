using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Domain.Poker;

namespace PokerDungeon.Application.Combat
{
    public sealed class DungeonDefinition
    {
        public const int CompleteZoneSize = 5;

        private readonly HashSet<string> _reservedCards = new HashSet<string>(StringComparer.Ordinal);
        private readonly decimal[] _handDamage = new decimal[Enum.GetValues(typeof(PokerHand)).Length];
        private readonly decimal[] _handMultipliers = new decimal[Enum.GetValues(typeof(PokerHand)).Length];

        public DungeonDefinition(
            IReadOnlyList<RoomDefinition> rooms, CardCatalog cards, Func<PokerHand, decimal> getMultiplier,
            HeroDefinition hero, int coreHealth, int heroCount, int spawnInterval, SuitEffectRules suitEffects)
        {
            if (rooms == null || rooms.Count == 0 || rooms.Count > CompleteZoneSize)
            {
                throw new ArgumentException("A zone must contain one to five rooms.", nameof(rooms));
            }
            if (coreHealth <= 0 || heroCount <= 0 || spawnInterval <= 0)
            {
                throw new ArgumentException("Core health, hero count and spawn interval must be positive.");
            }

            Cards = cards ?? throw new ArgumentNullException(nameof(cards));
            Hero = hero ?? throw new ArgumentNullException(nameof(hero));
            Rooms = Array.AsReadOnly(rooms.ToArray());
            CoreHealth = coreHealth;
            HeroCount = heroCount;
            SpawnInterval = spawnInterval;
            SuitEffects = suitEffects ?? throw new ArgumentNullException(nameof(suitEffects));

            ValidateCards();
            ValidateRoomDamage();
            var complete = Rooms.Count == CompleteZoneSize;
            if (complete && getMultiplier == null)
            {
                throw new ArgumentNullException(nameof(getMultiplier));
            }
            if (getMultiplier != null)
            {
                var strength = complete ? Rooms.Sum(room => room.EffectiveAttack) : 0;
                foreach (PokerHand hand in Enum.GetValues(typeof(PokerHand)))
                {
                    var multiplier = getMultiplier(hand);
                    if (multiplier <= 0)
                    {
                        throw new ArgumentOutOfRangeException(nameof(getMultiplier), $"Invalid multiplier for {hand}.");
                    }
                    var handDamage = strength * multiplier;
                    if (complete)
                    {
                        ValidateHandDamage(handDamage);
                    }
                    _handDamage[(int)hand] = handDamage;
                    _handMultipliers[(int)hand] = multiplier;
                }
            }

            // Validate the largest possible reward before the first combat step.
            CombatMath.KillReward(Hero.BaseGold, Rooms.Count, SuitEffects.DiamondBonus);
        }

        public IReadOnlyList<RoomDefinition> Rooms { get; }
        public CardCatalog Cards { get; }
        public HeroDefinition Hero { get; }
        public int CoreHealth { get; }
        public int HeroCount { get; }
        public int SpawnInterval { get; }
        public SuitEffectRules SuitEffects { get; }

        internal decimal GetHandDamage(PokerHand hand) => _handDamage[(int)hand];
        internal decimal GetHandMultiplier(PokerHand hand) => _handMultipliers[(int)hand];

        internal DungeonDefinition WithGrowth(IReadOnlyList<RoomDefinition> rooms,
            Func<PokerHand, decimal> getMultiplier, int coreHealth)
        {
            return new DungeonDefinition(rooms, Cards, getMultiplier, Hero, coreHealth, HeroCount, SpawnInterval, SuitEffects);
        }
        internal HashSet<string> CreateCardExclusions() => new HashSet<string>(_reservedCards, StringComparer.Ordinal);

        private void ValidateRoomDamage()
        {
            for (var index = 0; index < Rooms.Count; index++)
            {
                var damage = Rooms[index].EffectiveAttack;
                CombatMath.AttackDamage(damage, 1, SuitEffects.GetWeaknessMultiplier(index + 1));
                CombatMath.AttackDamage(damage, SuitEffects.GetRoomSpadeMultiplier(CardSuit.Spades),
                    SuitEffects.GetWeaknessMultiplier(index));
            }
        }

        private void ValidateHandDamage(decimal baseDamage)
        {
            for (var spades = 0; spades <= Rooms.Count; spades++)
            {
                CombatMath.AttackDamage(baseDamage, SuitEffects.GetZoneSpadeMultiplier(spades),
                    SuitEffects.GetWeaknessMultiplier(Rooms.Count - spades));
            }
        }

        private void ValidateCards()
        {
            var roomIds = new HashSet<string>(StringComparer.Ordinal);
            var fixedRooms = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var room in Rooms)
            {
                if (room == null || !roomIds.Add(room.Id))
                {
                    throw new ArgumentException($"Missing room or duplicate room ID '{room?.Id}'.");
                }
                if (room.FixedCardId == null)
                {
                    continue;
                }

                var cardId = Cards.GetCard(room.FixedCardId).CardId;
                if (fixedRooms.TryGetValue(cardId, out var otherRoom))
                {
                    throw new ArgumentException($"Fixed card '{cardId}' is shared by rooms '{otherRoom}' and '{room.Id}'.");
                }
                fixedRooms.Add(cardId, room.Id);
                _reservedCards.Add(cardId);
            }

            var previousPools = new List<string[]>();
            foreach (var room in Rooms)
            {
                if (room.Pool == null)
                {
                    continue;
                }

                var candidates = room.Pool.GetPositiveCandidates()
                    .Select(card => ValidateCandidate(room, card))
                    .Where(cardId => !_reservedCards.Contains(cardId)).ToArray();
                var remaining = new HashSet<string>(candidates, StringComparer.Ordinal);
                if (CanExhaust(previousPools, 0, new HashSet<string>(StringComparer.Ordinal), remaining))
                {
                    throw new ArgumentException($"Room '{room.Id}' can exhaust card pool '{room.PoolId}'.");
                }
                previousPools.Add(candidates);
            }
        }

        private string ValidateCandidate(RoomDefinition room, CardData card)
        {
            var catalogCard = Cards.GetCard(card.CardId);
            if (catalogCard.Rank != card.Rank || catalogCard.Suit != card.Suit)
            {
                throw new ArgumentException($"Card '{card.CardId}' in room '{room.Id}' does not match the dungeon catalog.");
            }
            return card.CardId;
        }

        private static bool CanExhaust(IReadOnlyList<string[]> pools, int index, HashSet<string> used, HashSet<string> remaining)
        {
            if (remaining.Count == 0)
            {
                return true;
            }
            if (remaining.Count > pools.Count - index)
            {
                return false;
            }

            foreach (var cardId in pools[index])
            {
                if (!used.Add(cardId))
                {
                    continue;
                }
                var removed = remaining.Remove(cardId);
                var exhausted = CanExhaust(pools, index + 1, used, remaining);
                used.Remove(cardId);
                if (removed)
                {
                    remaining.Add(cardId);
                }
                if (exhausted)
                {
                    return true;
                }
            }
            return false;
        }
    }

    public sealed class RoomDefinition
    {
        public RoomDefinition(string id, int baseAttack, decimal rarityMultiplier, string cardId)
            : this(id, baseAttack, rarityMultiplier)
        {
            FixedCardId = RequireId(cardId, nameof(cardId));
        }

        public RoomDefinition(string id, int baseAttack, decimal rarityMultiplier, string poolId, WeightedCardPool pool)
            : this(id, baseAttack, rarityMultiplier)
        {
            PoolId = RequireId(poolId, nameof(poolId));
            Pool = pool ?? throw new ArgumentNullException(nameof(pool));
        }

        private RoomDefinition(string id, int baseAttack, decimal rarityMultiplier)
        {
            Id = RequireId(id, nameof(id));
            if (baseAttack <= 0 || rarityMultiplier <= 0)
            {
                throw new ArgumentException($"Room '{id}' requires positive attack and rarity multiplier.");
            }
            BaseAttack = baseAttack;
            EffectiveAttack = baseAttack * rarityMultiplier;
        }

        public string Id { get; }
        public int BaseAttack { get; }
        public decimal EffectiveAttack { get; }
        public string FixedCardId { get; }
        public string PoolId { get; }
        public WeightedCardPool Pool { get; }

        private static string RequireId(string id, string parameter)
        {
            return string.IsNullOrWhiteSpace(id) ? throw new ArgumentException("An ID is required.", parameter) : id;
        }
    }

    public sealed class HeroDefinition
    {
        public HeroDefinition(int health, int coreDamage, int baseGold)
        {
            if (health <= 0 || coreDamage <= 0 || baseGold < 0)
            {
                throw new ArgumentException("Hero health and core damage must be positive, and base gold cannot be negative.");
            }
            Health = health;
            CoreDamage = coreDamage;
            BaseGold = baseGold;
        }

        public int Health { get; }
        public int CoreDamage { get; }
        public int BaseGold { get; }
    }
}
