using System;
using PokerDungeon.Application.Combat;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;

namespace PokerDungeon.Application.Growth
{
    public sealed class RoomInstance
    {
        public RoomInstance(int id, string name, RoomRarity rarity, RoomDefinition room, RoomEffect effect = default)
            : this(id, name, rarity, room.BaseAttack, room.FixedCardId, room.PoolId, room.Pool, 0, effect)
        {
        }

        internal RoomInstance(int id, string name, RoomRarity rarity, int baseAttack,
            string fixedCardId, string poolId, WeightedCardPool pool, int reforgeCount = 0, RoomEffect effect = default,
            long investedGold = 0)
        {
            if (string.IsNullOrWhiteSpace(name) || rarity < RoomRarity.Common || rarity > RoomRarity.Mythic || investedGold < 0)
            {
                throw new ArgumentException("A room requires a name and a valid rarity.");
            }
            Id = id;
            Name = name;
            Rarity = rarity;
            BaseAttack = baseAttack;
            FixedCardId = fixedCardId;
            PoolId = poolId;
            Pool = pool;
            ReforgeCount = reforgeCount;
            Effect = effect;
            InvestedGold = investedGold;
        }

        public int Id { get; }
        public string Name { get; }
        public RoomRarity Rarity { get; }
        public int BaseAttack { get; }
        public string FixedCardId { get; }
        public string PoolId { get; }
        public WeightedCardPool Pool { get; }
        public int ReforgeCount { get; }
        public RoomEffect Effect { get; }
        public long InvestedGold { get; }
        public long SalePrice => InvestedGold / 2;

        internal RoomInstance Purchase(int id, long price)
            => new RoomInstance(id, Name, Rarity, BaseAttack, FixedCardId, PoolId, Pool, effect: Effect, investedGold: price);

        internal RoomInstance Promote()
            => new RoomInstance(Id, Name, Rarity + 1, BaseAttack, FixedCardId, PoolId, Pool, ReforgeCount, Effect, InvestedGold);

        internal RoomInstance Reforge(string card)
            => new RoomInstance(Id, Name, Rarity, BaseAttack, card, null, null, checked(ReforgeCount + 1), Effect, InvestedGold);

        internal RoomInstance Reforge(WeightedCardPool pool)
            => new RoomInstance(Id, Name, Rarity, BaseAttack, null, PoolId, pool, checked(ReforgeCount + 1), Effect, InvestedGold);

        internal RoomInstance AddInvestment(long price)
            => new RoomInstance(Id, Name, Rarity, BaseAttack, FixedCardId, PoolId, Pool, ReforgeCount, Effect,
                checked(InvestedGold + price));

        internal decimal GetAttackScale(GrowthRules rules) =>
            rules.Rarities[(int)Rarity].AttackMultiplier * (Pool == null ? 1 : 1 + rules.WeightedRoomBonus);

        internal RoomDefinition ForCombat(GrowthRules rules, decimal attackFactor = 1m, int startingAttack = 0)
        {
            var id = Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var multiplier = GetAttackScale(rules) * attackFactor;
            var attack = checked(BaseAttack + startingAttack);
            var effect = Effect.Scale(Effect.Kind == RoomEffectKind.Curse ? GetAttackScale(rules) :
                rules.Rarities[(int)Rarity].AttackMultiplier);
            return Pool == null ? new RoomDefinition(id, attack, multiplier, FixedCardId, effect)
                : new RoomDefinition(id, attack, multiplier, PoolId, Pool, effect);
        }
    }

    public sealed class ShopOffer
    {
        internal ShopOffer(RoomInstance room, long price)
        {
            Room = room;
            Price = price;
        }

        public RoomInstance Room { get; }
        public long Price { get; }
    }
}
