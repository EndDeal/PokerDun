using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;

namespace PokerDungeon.Application.Growth
{
    public enum RoomRarity
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary,
        Mythic
    }

    public readonly struct RarityRule
    {
        public RarityRule(decimal attackMultiplier, int promotionPrice, int shopWeight)
        {
            AttackMultiplier = attackMultiplier;
            PromotionPrice = promotionPrice;
            ShopWeight = shopWeight;
        }

        public decimal AttackMultiplier { get; }
        public int PromotionPrice { get; }
        public int ShopWeight { get; }
    }

    public sealed class ShopRoom
    {
        public ShopRoom(string name, int baseAttack, int basePrice, string poolId = null, WeightedCardPool pool = null,
            RoomEffect effect = default)
        {
            if (string.IsNullOrWhiteSpace(name) || baseAttack <= 0 || basePrice <= 0 || (pool == null) != (poolId == null))
            {
                throw new ArgumentException("A shop room requires a name, positive attack and price, and a valid card pool reference.");
            }
            Name = name;
            BaseAttack = baseAttack;
            BasePrice = basePrice;
            PoolId = poolId;
            Pool = pool;
            Effect = effect;
        }

        public string Name { get; }
        public int BaseAttack { get; }
        public int BasePrice { get; }
        public string PoolId { get; }
        public WeightedCardPool Pool { get; }
        public RoomEffect Effect { get; }
    }

    public sealed class GrowthRules
    {
        private readonly int[] _rarityBounds;

        public GrowthRules(IReadOnlyList<RarityRule> rarities, IReadOnlyList<ShopRoom> shopRooms,
            int shopSlots, int shopRefreshPrice, int shopRarityPrice, int reforgeBasePrice, int reforgePriceStep,
            int handBasePrice, int handPriceStep, decimal handUpgradeBonus, int startingGold,
            int maxSlots = 15, int expansionBasePrice = 30, int expansionPriceStep = 12)
        {
            if (rarities == null || rarities.Count != (int)RoomRarity.Mythic + 1 || shopRooms == null ||
                shopRooms.Count == 0 || shopRooms.Any(room => room == null))
            {
                throw new ArgumentException("Growth data requires all six rarities and at least one shop room.");
            }
            if (shopSlots < 3 || shopSlots > 4 || shopRefreshPrice <= 0 || shopRarityPrice < 0 ||
                reforgeBasePrice <= 0 || reforgePriceStep <= 0 || handBasePrice <= 0 || handPriceStep <= 0 ||
                handUpgradeBonus <= 0 || startingGold < 0 || maxSlots < 5 || expansionBasePrice <= 0 || expansionPriceStep < 0)
            {
                throw new ArgumentException("Growth data has an invalid price, bonus or shop slot count.");
            }

            Rarities = Array.AsReadOnly(rarities.ToArray());
            ShopRooms = Array.AsReadOnly(shopRooms.ToArray());
            ShopSlots = shopSlots;
            ShopRefreshPrice = shopRefreshPrice;
            ShopRarityPrice = shopRarityPrice;
            ReforgeBasePrice = reforgeBasePrice;
            ReforgePriceStep = reforgePriceStep;
            HandBasePrice = handBasePrice;
            HandPriceStep = handPriceStep;
            HandUpgradeFactor = 1 + handUpgradeBonus;
            StartingGold = startingGold;
            MaxSlots = maxSlots;
            ExpansionBasePrice = expansionBasePrice;
            ExpansionPriceStep = expansionPriceStep;

            _rarityBounds = new int[Rarities.Count];
            var weight = 0;
            for (var i = 0; i < Rarities.Count; i++)
            {
                var rule = Rarities[i];
                if (rule.AttackMultiplier <= 0 || rule.ShopWeight < 0 ||
                    (i > 0 && rule.AttackMultiplier <= Rarities[i - 1].AttackMultiplier) ||
                    (i < (int)RoomRarity.Mythic && (rule.PromotionPrice <= 0 ||
                        (i > 0 && rule.PromotionPrice <= Rarities[i - 1].PromotionPrice))))
                {
                    throw new ArgumentException($"Invalid growth data for rarity '{(RoomRarity)i}'.");
                }
                _rarityBounds[i] = weight = checked(weight + rule.ShopWeight);
            }
            if (weight == 0)
            {
                throw new ArgumentException("At least one shop rarity must have positive weight.");
            }
        }

        public IReadOnlyList<RarityRule> Rarities { get; }
        public IReadOnlyList<ShopRoom> ShopRooms { get; }
        public int ShopSlots { get; }
        public int ShopRefreshPrice { get; }
        public int ShopRarityPrice { get; }
        public int ReforgeBasePrice { get; }
        public int ReforgePriceStep { get; }
        public int HandBasePrice { get; }
        public int HandPriceStep { get; }
        public decimal HandUpgradeFactor { get; }
        public int StartingGold { get; }
        public int MaxSlots { get; }
        public int ExpansionBasePrice { get; }
        public int ExpansionPriceStep { get; }

        internal RoomRarity DrawRarity(IRandomSource random)
        {
            var roll = random.NextInt(_rarityBounds[_rarityBounds.Length - 1]);
            return (RoomRarity)Array.FindIndex(_rarityBounds, bound => roll < bound);
        }
    }
}
