using System;
using PokerDungeon.Application.Combat;
using PokerDungeon.Domain.Cards;

namespace PokerDungeon.Application.Growth
{
    public sealed class RoomInstance
    {
        public RoomInstance(int id, string name, RoomRarity rarity, RoomDefinition room)
            : this(id, name, rarity, room.BaseAttack, room.FixedCardId, room.PoolId, room.Pool, 0)
        {
        }

        internal RoomInstance(int id, string name, RoomRarity rarity, int baseAttack,
            string fixedCardId, string poolId, WeightedCardPool pool, int reforgeCount = 0)
        {
            if (string.IsNullOrWhiteSpace(name) || rarity < RoomRarity.Common || rarity > RoomRarity.Mythic)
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
        }

        public int Id { get; }
        public string Name { get; }
        public RoomRarity Rarity { get; }
        public int BaseAttack { get; }
        public string FixedCardId { get; }
        public string PoolId { get; }
        public WeightedCardPool Pool { get; }
        public int ReforgeCount { get; }

        internal RoomInstance Purchase(int id)
            => new RoomInstance(id, Name, Rarity, BaseAttack, FixedCardId, PoolId, Pool);

        internal RoomInstance Promote()
            => new RoomInstance(Id, Name, Rarity + 1, BaseAttack, FixedCardId, PoolId, Pool, ReforgeCount);

        internal RoomInstance Reforge(string card)
            => new RoomInstance(Id, Name, Rarity, BaseAttack, card, null, null, checked(ReforgeCount + 1));

        internal RoomInstance Reforge(WeightedCardPool pool)
            => new RoomInstance(Id, Name, Rarity, BaseAttack, null, PoolId, pool, checked(ReforgeCount + 1));

        internal RoomDefinition ForCombat(GrowthRules rules)
        {
            var id = Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var multiplier = rules.Rarities[(int)Rarity].AttackMultiplier;
            return Pool == null ? new RoomDefinition(id, BaseAttack, multiplier, FixedCardId)
                : new RoomDefinition(id, BaseAttack, multiplier, PoolId, Pool);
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
