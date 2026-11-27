using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Application.Combat;

namespace PokerDungeon.Application.Growth
{
    public enum RelicEffect
    {
        Attack, Gold, HandDamage, Spade, Diamond, Heart, Clover, CoreGuard, CoreRestore
    }

    public sealed class RelicDefinition
    {
        public RelicDefinition(string id, string name, string description, RelicEffect effect, decimal value, int price)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(description) ||
                !Enum.IsDefined(typeof(RelicEffect), effect) || value <= 0 || price <= 0)
            {
                throw new ArgumentException($"Invalid relic data '{id}'.");
            }
            Id = id;
            Name = name;
            Description = description;
            Effect = effect;
            Value = value;
            Price = price;
        }

        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public RelicEffect Effect { get; }
        public decimal Value { get; }
        public int Price { get; }
    }

    public sealed class CampaignRules
    {
        public CampaignRules(int healthStep, int goldStep, int coreDamageStep, HeroDefinition champion, int championHealthStep,
            IReadOnlyList<RelicDefinition> relics, ShopRoom merchantRoom, RoomRarity merchantRarity, HeroDefinition alternate = null)
        {
            if (healthStep < 0 || goldStep < 0 || coreDamageStep < 0 || championHealthStep < 0 || champion == null ||
                !champion.IsChampion || (alternate != null && !alternate.IsChampion) || relics == null || relics.Any(relic => relic == null) ||
                relics.Select(relic => relic.Id).Distinct(StringComparer.Ordinal).Count() != relics.Count ||
                merchantRoom == null || !Enum.IsDefined(typeof(RoomRarity), merchantRarity))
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
        }

        public IReadOnlyList<RelicDefinition> Relics { get; }
        public ShopRoom MerchantRoom { get; }
        public RoomRarity MerchantRarity { get; }
        private int HealthStep { get; }
        private int GoldStep { get; }
        private int CoreDamageStep { get; }
        private int ChampionHealthStep { get; }
        private HeroDefinition Champion { get; }
        private HeroDefinition AlternateChampion { get; }

        public (HeroDefinition Hero, int Count) GetWave(int round, HeroDefinition normal, int baseCount)
        {
            var cycle = (round - 1) / 5;
            if (round % 5 == 0)
            {
                var source = cycle % 2 == 1 ? AlternateChampion ?? Champion : Champion;
                var boss = new HeroDefinition(Scale(source.Health, ChampionHealthStep, cycle),
                    Scale(source.CoreDamage, CoreDamageStep, cycle), Scale(source.BaseGold, GoldStep * 5L, cycle),
                    true, source.DamageTaken, source.ChampionName);
                return (boss, 1);
            }
            var hero = new HeroDefinition(Scale(normal.Health, HealthStep, round - 1),
                Scale(normal.CoreDamage, CoreDamageStep, cycle), Scale(normal.BaseGold, GoldStep, round - 1));
            return (hero, Scale(baseCount, 1, cycle));
        }

        private static int Scale(int baseValue, long step, int count) =>
            (int)Math.Min(int.MaxValue, baseValue + step * count);
    }
}
