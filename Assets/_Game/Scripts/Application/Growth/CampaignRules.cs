using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Application.Combat;
using PokerDungeon.Domain.Combat;

namespace PokerDungeon.Application.Growth
{
    public enum RelicEffect
    {
        Attack, Gold, HandDamage, Spade, Diamond, Heart, Clover, CoreGuard, CoreRestore
    }

    public sealed class RelicDefinition
    {
        public RelicDefinition(string id, string name, string description, RelicEffect effect, decimal value, int price,
            RoomRarity rarity = RoomRarity.Common)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(description) ||
                !Enum.IsDefined(typeof(RelicEffect), effect) || !Enum.IsDefined(typeof(RoomRarity), rarity) || value <= 0 || price <= 0)
            {
                throw new ArgumentException($"Invalid relic data '{id}'.");
            }
            Id = id;
            Name = name;
            Description = description;
            Effect = effect;
            Value = value;
            Price = price;
            Rarity = rarity;
        }

        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public RelicEffect Effect { get; }
        public decimal Value { get; }
        public int Price { get; }
        public RoomRarity Rarity { get; }
    }

    public sealed class CampaignRules
    {
        public CampaignRules(int healthStep, int goldStep, int coreDamageStep, HeroDefinition champion, int championHealthStep,
            IReadOnlyList<RelicDefinition> relics, ShopRoom merchantRoom, RoomRarity merchantRarity, HeroDefinition alternate = null,
            int normalStartingHealth = 0, int merchantReforgePrice = 10, int merchantPromotionDiscount = 50,
            decimal eliteHealthMultiplier = 1m, HeroDefinition grandChampion = null,
            RoomRarity grandChampionRelicRarity = RoomRarity.Rare)
        {
            if (healthStep < 0 || goldStep < 0 || coreDamageStep < 0 || championHealthStep < 0 || champion == null ||
                !champion.IsChampion || (alternate != null && !alternate.IsChampion) ||
                (grandChampion != null && !grandChampion.IsChampion) ||
                !Enum.IsDefined(typeof(RoomRarity), grandChampionRelicRarity) ||
                relics == null || relics.Any(relic => relic == null) ||
                relics.Select(relic => relic.Id).Distinct(StringComparer.Ordinal).Count() != relics.Count ||
                merchantRoom == null || !Enum.IsDefined(typeof(RoomRarity), merchantRarity) || normalStartingHealth < 0 ||
                merchantReforgePrice <= 0 || merchantPromotionDiscount < 1 || merchantPromotionDiscount > 99 ||
                eliteHealthMultiplier < 1)
            {
                throw new ArgumentException("Invalid campaign wave, relic catalog or merchant stock.");
            }
            HealthStep = healthStep;
            GoldStep = goldStep;
            CoreDamageStep = coreDamageStep;
            Champion = champion;
            ChampionHealthStep = championHealthStep;
            Relics = Array.AsReadOnly(relics.ToArray());
            MerchantRoom = merchantRoom;
            MerchantRarity = merchantRarity;
            AlternateChampion = alternate;
            GrandChampion = grandChampion;
            GrandChampionRelicRarity = grandChampionRelicRarity;
            NormalStartingHealth = normalStartingHealth;
            MerchantReforgePrice = merchantReforgePrice;
            MerchantPromotionDiscount = merchantPromotionDiscount;
            EliteHealthMultiplier = eliteHealthMultiplier;
        }

        public IReadOnlyList<RelicDefinition> Relics { get; }
        public ShopRoom MerchantRoom { get; }
        public RoomRarity MerchantRarity { get; }
        public RoomRarity GrandChampionRelicRarity { get; }
        public int MerchantReforgePrice { get; }
        public int MerchantPromotionDiscount { get; }
        private int HealthStep { get; }
        private int GoldStep { get; }
        private int CoreDamageStep { get; }
        private int ChampionHealthStep { get; }
        private HeroDefinition Champion { get; }
        private HeroDefinition AlternateChampion { get; }
        private HeroDefinition GrandChampion { get; }
        private int NormalStartingHealth { get; }
        private decimal EliteHealthMultiplier { get; }

        public (HeroDefinition Hero, int Count, HeroDefinition Elite) GetWave(int round, HeroDefinition normal, int baseCount)
        {
            var cycle = (round - 1) / 5;
            if (round % 5 == 0)
            {
                var isGrand = round % 25 == 0 && GrandChampion != null;
                var source = isGrand ? GrandChampion : cycle % 2 == 1 ? AlternateChampion ?? Champion : Champion;
                var grandIndex = round / 25 - 1;
                var boss = new HeroDefinition(
                    Scale(source.Health, isGrand ? ChampionHealthStep * 2L : ChampionHealthStep, isGrand ? grandIndex : cycle),
                    (int)Math.Min(int.MaxValue, Scale(source.CoreDamage, CoreDamageStep, cycle)),
                    Scale(source.BaseGold, GoldStep * 5L, cycle),
                    true, source.DamageTaken, source.ChampionName, isGrand);
                return (boss, 1, null);
            }
            var hero = new HeroDefinition(Scale(NormalStartingHealth == 0 ? normal.Health : NormalStartingHealth, HealthStep, round - 1),
                (int)Math.Min(int.MaxValue, Scale(normal.CoreDamage, CoreDamageStep, cycle)),
                Scale(normal.BaseGold, GoldStep, round - 1));
            var count = (int)Math.Min(int.MaxValue, Scale(baseCount, 1, cycle));
            var cycleRound = (round - 1) % 5 + 1;
            var elite = count > 1 && cycleRound >= 3 && EliteHealthMultiplier > 1
                ? new HeroDefinition(CombatMath.RoundAmount(hero.Health * EliteHealthMultiplier),
                    hero.CoreDamage, hero.BaseGold) : null;
            return (hero, count, elite);
        }

        private static long Scale(long baseValue, long step, int count) =>
            Math.Min(long.MaxValue - baseValue, step * count) + baseValue;
    }
}
