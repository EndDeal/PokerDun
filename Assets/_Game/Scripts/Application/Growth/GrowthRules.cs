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
        public RarityRule(
            decimal attackMultiplier,
            int promotionPrice,
            int shopWeight,
            int salePrice = 0,
            int reforgePrice = 0)
        {
            if (salePrice < 0) throw new ArgumentOutOfRangeException(nameof(salePrice));
            if (reforgePrice < 0) throw new ArgumentOutOfRangeException(nameof(reforgePrice));
            AttackMultiplier = attackMultiplier;
            PromotionPrice = promotionPrice;
            ShopWeight = shopWeight;
            SalePrice = salePrice;
            ReforgePrice = reforgePrice;
        }

        public decimal AttackMultiplier { get; }
        public int PromotionPrice { get; }
        public int ShopWeight { get; }
        public int SalePrice { get; }
        public int ReforgePrice { get; }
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
        public const int MaximumDungeonSlots = 50;
        private readonly int[] _rarityBounds;

        public GrowthRules(IReadOnlyList<RarityRule> rarities, IReadOnlyList<ShopRoom> shopRooms,
            int drawPrice, int merchantRarityPrice, int reforgeBasePrice, int reforgePriceStep,
            int handBasePrice, int handPriceStep, decimal handUpgradeBonus, int startingGold,
            int maxSlots = 15, int expansionBasePrice = 30, int expansionPriceStep = 12, decimal weightedRoomBonus = 0,
            int drawPriceStep = 0)
        {
            if (rarities == null || rarities.Count != (int)RoomRarity.Mythic + 1 || shopRooms == null ||
                shopRooms.Count == 0 || shopRooms.Any(room => room == null))
            {
                throw new ArgumentException("Growth data requires all six rarities and at least one shop room.");
            }
            if (drawPrice <= 0 || drawPriceStep < 0 || merchantRarityPrice < 0 ||
                reforgeBasePrice <= 0 || reforgePriceStep <= 0 || handBasePrice <= 0 || handPriceStep <= 0 ||
                handUpgradeBonus <= 0 || startingGold < 0 || maxSlots < 5 || maxSlots > MaximumDungeonSlots ||
                expansionBasePrice <= 0 || expansionPriceStep < 0 ||
                weightedRoomBonus < 0)
            {
                throw new ArgumentException("Growth data has an invalid price, bonus or shop slot count.");
            }

            Rarities = Array.AsReadOnly(rarities.ToArray());
            ShopRooms = Array.AsReadOnly(shopRooms.ToArray());
            DrawPrice = drawPrice;
            DrawPriceStep = drawPriceStep;
            MerchantRarityPrice = merchantRarityPrice;
            ReforgeBasePrice = reforgeBasePrice;
            ReforgePriceStep = reforgePriceStep;
            HandBasePrice = handBasePrice;
            HandPriceStep = handPriceStep;
            HandUpgradeFactor = 1 + handUpgradeBonus;
            StartingGold = startingGold;
            MaxSlots = maxSlots;
            ExpansionBasePrice = expansionBasePrice;
            ExpansionPriceStep = expansionPriceStep;
            WeightedRoomBonus = weightedRoomBonus;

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
        public int DrawPrice { get; }
        public int DrawPriceStep { get; }
        public int MerchantRarityPrice { get; }
        public int ReforgeBasePrice { get; }
        public int ReforgePriceStep { get; }
        public int HandBasePrice { get; }
        public int HandPriceStep { get; }
        public decimal HandUpgradeFactor { get; }
        public int StartingGold { get; }
        public int MaxSlots { get; }
        public int ExpansionBasePrice { get; }
        public int ExpansionPriceStep { get; }
        public decimal WeightedRoomBonus { get; }

        internal RoomRarity DrawRarity(IRandomSource random, decimal bonus = 0, RoomRarity minimum = RoomRarity.Common)
        {
            if (bonus == 0 && minimum == RoomRarity.Common)
            {
                var baseRoll = random.NextInt(_rarityBounds[_rarityBounds.Length - 1]);
                return (RoomRarity)Array.FindIndex(_rarityBounds, bound => baseRoll < bound);
            }

            var index = (int)minimum;
            var baseWeight = Rarities[index].ShopWeight;
            var higherWeight = _rarityBounds[_rarityBounds.Length - 1] - _rarityBounds[index];
            if (higherWeight == 0) return minimum;

            var roll = random.NextInt(int.MaxValue) * (baseWeight + higherWeight * (1 + bonus)) / int.MaxValue;
            if (roll < baseWeight) return minimum;
            roll = (roll - baseWeight) / (1 + bonus);
            for (var i = index + 1; i < Rarities.Count; i++)
            {
                roll -= Rarities[i].ShopWeight;
                if (roll < 0) return (RoomRarity)i;
            }
            return minimum;
        }
    }
}
