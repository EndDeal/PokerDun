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

        private readonly ZoneLayout[] _zones;
        private readonly ZoneLayout[] _roomZones;
        private readonly decimal[] _handMultipliers = new decimal[Enum.GetValues(typeof(PokerHand)).Length];

        public DungeonDefinition(
            IReadOnlyList<RoomDefinition> rooms, CardCatalog cards, Func<PokerHand, decimal> getMultiplier,
            HeroDefinition hero, int coreHealth, int heroCount, SuitEffectRules suitEffects,
            IReadOnlyList<int> roomSlots = null, int slotCount = 0, decimal goldMultiplier = 1m, decimal coreDamageFactor = 1m,
            HeroDefinition elite = null)
        {
            if (rooms == null || (roomSlots == null && (rooms.Count == 0 || rooms.Count > CompleteZoneSize)))
            {
                throw new ArgumentException("A zone must contain one to five rooms.", nameof(rooms));
            }
            if (coreHealth <= 0 || heroCount <= 0 || goldMultiplier <= 0 ||
                coreDamageFactor < 0 || coreDamageFactor > 1)
            {
                throw new ArgumentException("Core health, hero count and gold multiplier must be positive.");
            }

            Cards = cards ?? throw new ArgumentNullException(nameof(cards));
            Hero = hero ?? throw new ArgumentNullException(nameof(hero));
            if ((hero.IsChampion && heroCount != 1) ||
                (elite != null && (heroCount < 2 || hero.IsChampion || elite.IsChampion || elite.Health < hero.Health)))
                throw new ArgumentException("Champion waves must be solo and an elite requires a normal wave.");
            Elite = elite;
            Rooms = Array.AsReadOnly(rooms.ToArray());
            SlotCount = roomSlots == null ? Rooms.Count : slotCount;
            RoomSlots = Array.AsReadOnly(roomSlots == null ? Enumerable.Range(0, Rooms.Count).ToArray() : roomSlots.ToArray());
            CoreHealth = coreHealth;
            HeroCount = heroCount;
            GoldMultiplier = goldMultiplier;
            CoreDamageFactor = coreDamageFactor;
            SuitEffects = suitEffects ?? throw new ArgumentNullException(nameof(suitEffects));

            if (RoomSlots.Count != Rooms.Count || SlotCount < Math.Max(1, Rooms.Count) ||
                RoomSlots.Any(slot => slot < 0 || slot >= SlotCount) ||
                RoomSlots.Zip(RoomSlots.Skip(1), (a, b) => a >= b).Any(invalid => invalid))
            {
                throw new ArgumentException("Occupied slots must be unique, ordered, and within the dungeon.");
            }
            var roomIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var room in Rooms)
            {
                if (room == null || !roomIds.Add(room.Id))
                {
                    throw new ArgumentException($"Missing room or duplicate room ID '{room?.Id}'.");
                }
            }
            _zones = new ZoneLayout[(SlotCount - 1) / CompleteZoneSize + 1];
            _roomZones = new ZoneLayout[Rooms.Count];
            for (var start = 0; start < Rooms.Count;)
            {
                var zoneIndex = RoomSlots[start] / CompleteZoneSize;
                var end = start + 1;
                while (end < Rooms.Count && RoomSlots[end] / CompleteZoneSize == zoneIndex)
                {
                    end++;
                }
                var zone = new ZoneLayout(zoneIndex, start, end, Rooms.Skip(start).Take(end - start).ToArray());
                _zones[zoneIndex] = zone;
                for (var i = start; i < end; i++) _roomZones[i] = zone;
                ValidateCards(zone);
                ValidateRoomDamage(zone);
                start = end;
            }
            if (_zones.Any(zone => zone?.IsComplete == true) && getMultiplier == null)
            {
                throw new ArgumentNullException(nameof(getMultiplier));
            }
            if (getMultiplier != null)
            {
                foreach (PokerHand hand in Enum.GetValues(typeof(PokerHand)))
                {
                    var multiplier = getMultiplier(hand);
                    if (multiplier <= 0)
                    {
                        throw new ArgumentOutOfRangeException(nameof(getMultiplier), $"Invalid multiplier for {hand}.");
                    }
                    foreach (var zone in _zones)
                    {
                        if (zone?.IsComplete == true)
                        {
                            zone.HandDamage[(int)hand] = zone.Strength * multiplier;
                            ValidateHandDamage(zone.HandDamage[(int)hand], zone.Curse);
                        }
                    }
                    _handMultipliers[(int)hand] = multiplier;
                }
            }

            // Validate the largest possible reward before the first combat step.
            CombatMath.KillReward(Hero.BaseGold, CompleteZoneSize, SuitEffects.DiamondBonus, GoldMultiplier);
            if (Elite != null)
                CombatMath.KillReward(Elite.BaseGold, CompleteZoneSize, SuitEffects.DiamondBonus, GoldMultiplier);
        }

        public IReadOnlyList<RoomDefinition> Rooms { get; }
        public IReadOnlyList<int> RoomSlots { get; }
        public int SlotCount { get; }
        public CardCatalog Cards { get; }
        public HeroDefinition Hero { get; }
        public HeroDefinition Elite { get; }
        public int CoreHealth { get; }
        public int HeroCount { get; }
        public SuitEffectRules SuitEffects { get; }
        public decimal GoldMultiplier { get; }
        public decimal CoreDamageFactor { get; }

        public decimal GetHandMultiplier(PokerHand hand) => _handMultipliers[(int)hand];
        internal ZoneLayout GetZone(int roomIndex) => _roomZones[roomIndex];

        internal long GetZoneDamage(ZoneLayout zone, PokerHand hand, ZoneSuitCounts suits, decimal curse, HeroDefinition target) =>
            CombatMath.AttackDamage(zone.HandDamage[(int)hand] * target.DamageTaken,
                SuitEffects.GetZoneSpadeMultiplier(suits.Spades), SuitEffects.GetWeaknessMultiplier(suits.Hearts) + curse);

        public ZonePreview? PreviewZone(int zoneIndex, IRandomSource random)
        {
            if (zoneIndex < 0 || zoneIndex >= _zones.Length || _zones[zoneIndex] == null) return null;
            var zone = _zones[zoneIndex];
            var samples = zone.Rooms.Any(room => room.Pool != null) ? 256 : 1;
            var generator = new CardGenerator(Cards, random);
            var cards = new List<CardData>(CompleteZoneSize);
            var excluded = new HashSet<string>(StringComparer.Ordinal);
            var counts = new int[_handMultipliers.Length];
            var handDamageTotal = 0L;
            var damageTotal = 0m;
            var minimum = long.MaxValue;
            var maximum = 0L;
            for (var sample = 0; sample < samples; sample++)
            {
                cards.Clear();
                excluded.Clear();
                excluded.UnionWith(zone.ReservedCards);
                var copied = false;
                var suits = default(ZoneSuitCounts);
                var curse = 0m;
                var damage = 0L;
                foreach (var room in zone.Rooms)
                {
                    var card = DungeonCombat.DrawZoneCard(room, cards, generator, excluded, ref copied);
                    cards.Add(card);
                    suits = suits.WithCard(card.Suit);
                    if (room.Effect.Kind == RoomEffectKind.Curse) curse += room.Effect.Amount;
                    damage += CombatMath.AttackDamage(room.EffectiveAttack * Hero.DamageTaken,
                        SuitEffects.GetRoomSpadeMultiplier(card.Suit), SuitEffects.GetWeaknessMultiplier(suits.Hearts) + curse);
                }
                if (zone.IsComplete)
                {
                    var hand = PokerEvaluator.Evaluate(cards, copied);
                    counts[(int)hand]++;
                    var handDamage = GetZoneDamage(zone, hand, suits, curse, Hero);
                    handDamageTotal += handDamage;
                    damage += handDamage;
                }
                minimum = Math.Min(minimum, damage);
                maximum = Math.Max(maximum, damage);
                damageTotal += damage;
            }
            var highest = counts.Max();
            var probabilities = Array.AsReadOnly(counts.Select(count => (decimal)count / samples).ToArray());
            return new ZonePreview((PokerHand)Array.IndexOf(counts, highest), (decimal)highest / samples,
                (decimal)handDamageTotal / samples, samples > 1, probabilities, minimum, damageTotal / samples, maximum);
        }

        private void ValidateRoomDamage(ZoneLayout zone)
        {
            for (var index = 0; index < zone.Rooms.Length; index++)
            {
                var room = zone.Rooms[index];
                var damage = room.EffectiveAttack;
                CombatMath.AttackDamage(damage, 1, SuitEffects.GetWeaknessMultiplier(index + 1) + zone.Curse);
                CombatMath.AttackDamage(damage, SuitEffects.GetRoomSpadeMultiplier(CardSuit.Spades),
                    SuitEffects.GetWeaknessMultiplier(index) + zone.Curse);
                if (room.Effect.Kind == RoomEffectKind.Burn || room.Effect.Kind == RoomEffectKind.Poison)
                {
                    CombatMath.AttackDamage(damage * room.Effect.Amount, SuitEffects.GetRoomSpadeMultiplier(CardSuit.Spades),
                        SuitEffects.GetWeaknessMultiplier(zone.Rooms.Length) + zone.Curse);
                }
                if (room.Effect.Kind == RoomEffectKind.Explosion)
                {
                    var baseExplosion = damage * room.Effect.Amount * HeroCount;
                    CombatMath.AttackDamage(baseExplosion, 1, SuitEffects.GetWeaknessMultiplier(index + 1) + zone.Curse);
                    CombatMath.AttackDamage(baseExplosion, SuitEffects.GetRoomSpadeMultiplier(CardSuit.Spades),
                        SuitEffects.GetWeaknessMultiplier(index) + zone.Curse);
                }
            }
        }

        private void ValidateHandDamage(decimal baseDamage, decimal curse)
        {
            for (var spades = 0; spades <= CompleteZoneSize; spades++)
            {
                CombatMath.AttackDamage(baseDamage, SuitEffects.GetZoneSpadeMultiplier(spades),
                    SuitEffects.GetWeaknessMultiplier(CompleteZoneSize - spades) + curse);
            }
        }

        private void ValidateCards(ZoneLayout zone)
        {
            var fixedRooms = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var room in zone.Rooms)
            {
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
                zone.ReservedCards.Add(cardId);
            }

            var previousPools = new List<string[]>();
            foreach (var room in zone.Rooms)
            {
                if (room.Pool == null)
                {
                    continue;
                }

                var candidates = room.Pool.GetPositiveCandidates()
                    .Select(card => ValidateCandidate(room, card))
                    .Where(cardId => !zone.ReservedCards.Contains(cardId)).ToArray();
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

        internal sealed class ZoneLayout
        {
            public ZoneLayout(int index, int startRoom, int endRoom, RoomDefinition[] rooms)
            {
                Index = index;
                StartRoom = startRoom;
                EndRoom = endRoom;
                Rooms = rooms;
                Strength = rooms.Sum(room => room.EffectiveAttack);
                Curse = rooms.Where(room => room.Effect.Kind == RoomEffectKind.Curse).Sum(room => room.Effect.Amount);
            }

            public int Index { get; }
            public int StartRoom { get; }
            public int EndRoom { get; }
            public RoomDefinition[] Rooms { get; }
            public decimal Strength { get; }
            public decimal Curse { get; }
            public bool IsComplete => Rooms.Length == CompleteZoneSize;
            public HashSet<string> ReservedCards { get; } = new HashSet<string>(StringComparer.Ordinal);
            public decimal[] HandDamage { get; } = new decimal[Enum.GetValues(typeof(PokerHand)).Length];
        }
    }

    public readonly struct ZonePreview
    {
        internal ZonePreview(PokerHand likelyHand, decimal probability, decimal expectedDamage, bool estimated,
            IReadOnlyList<decimal> probabilities, long minimum, decimal average, long maximum)
        {
            LikelyHand = likelyHand;
            Probability = probability;
            ExpectedDamage = expectedDamage;
            Estimated = estimated;
            Probabilities = probabilities;
            MinimumDamage = minimum;
            AverageDamage = average;
            MaximumDamage = maximum;
        }

        public PokerHand LikelyHand { get; }
        public decimal Probability { get; }
        public decimal ExpectedDamage { get; }
        public bool Estimated { get; }
        public IReadOnlyList<decimal> Probabilities { get; }
        public long MinimumDamage { get; }
        public decimal AverageDamage { get; }
        public long MaximumDamage { get; }
    }

    public sealed class RoomDefinition
    {
        public RoomDefinition(string id, int baseAttack, decimal rarityMultiplier, string cardId, RoomEffect effect = default)
            : this(id, baseAttack, rarityMultiplier, effect)
        {
            FixedCardId = RequireId(cardId, nameof(cardId));
        }

        public RoomDefinition(string id, int baseAttack, decimal rarityMultiplier, string poolId, WeightedCardPool pool,
            RoomEffect effect = default)
            : this(id, baseAttack, rarityMultiplier, effect)
        {
            PoolId = RequireId(poolId, nameof(poolId));
            Pool = pool ?? throw new ArgumentNullException(nameof(pool));
        }

        private RoomDefinition(string id, int baseAttack, decimal rarityMultiplier, RoomEffect effect)
        {
            Id = RequireId(id, nameof(id));
            if (baseAttack <= 0 || rarityMultiplier <= 0)
            {
                throw new ArgumentException($"Room '{id}' requires positive attack and rarity multiplier.");
            }
            BaseAttack = baseAttack;
            EffectiveAttack = baseAttack * rarityMultiplier;
            Effect = effect;
        }

        public string Id { get; }
        public int BaseAttack { get; }
        public decimal EffectiveAttack { get; }
        public RoomEffect Effect { get; }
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
        public HeroDefinition(long health, int coreDamage, long baseGold, bool isChampion = false, decimal damageTaken = 1m,
            string championName = "성기사", bool isGrandChampion = false)
        {
            if (health <= 0 || coreDamage <= 0 || baseGold < 0 || damageTaken <= 0 || damageTaken > 1)
            {
                throw new ArgumentException("Hero health and core damage must be positive, and base gold cannot be negative.");
            }
            Health = health;
            CoreDamage = coreDamage;
            BaseGold = baseGold;
            IsChampion = isChampion;
            DamageTaken = damageTaken;
            ChampionName = championName;
            IsGrandChampion = isChampion && isGrandChampion;
        }

        public long Health { get; }
        public int CoreDamage { get; }
        public long BaseGold { get; }
        public bool IsChampion { get; }
        public bool IsGrandChampion { get; }
        public decimal DamageTaken { get; }
        public string ChampionName { get; }
    }
}
