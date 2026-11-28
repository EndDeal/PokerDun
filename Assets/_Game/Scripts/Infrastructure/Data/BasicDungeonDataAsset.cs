using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Application.Combat;
using PokerDungeon.Application.Growth;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Infrastructure.Random;
using UnityEngine;

namespace PokerDungeon.Infrastructure.Data
{
    [CreateAssetMenu(fileName = "BasicDungeonData", menuName = "PokerDungeon/Basic Dungeon Data")]
    public sealed class BasicDungeonDataAsset : ScriptableObject
    {
        private const int ShopSeedSalt = 0x53484F50;
        private const int ReforgeSeedSalt = 0x52454647;
        private const int RelicSeedSalt = 0x52454C49;

        [SerializeField] private PokerDataAsset _pokerData;
        [SerializeField] private RoomRow[] _rooms = Array.Empty<RoomRow>();
        [SerializeField] private int _heroHealth = 90;
        [SerializeField] private int _heroCount = 3;
        [SerializeField] private int _coreHealth = 40;
        [SerializeField] private int _coreDamage = 20;
        [SerializeField] private int _baseGold = 10;
        [SerializeField, Min(0f)] private float _spadeBonus = 0.1f;
        [SerializeField] private float _diamondBonus = 0.2f;
        [SerializeField, Min(0f)] private float _heartWeakness = 0.05f;
        [SerializeField, Range(0, SuitEffectRules.BasisPointsPerUnit)] private int _cloverWeightBasisPoints = 1000;
        [SerializeField, Range(0.20f, 0.30f)] private float _weightedRoomBonus = 0.20f;
        [SerializeField] private int _seed = 42;
        [Header("성장 검증 설정")]
        [SerializeField] private RarityRow[] _rarities = {
            new RarityRow(1f, 10, 65, 5, 6), new RarityRow(1.25f, 20, 22, 14, 10), new RarityRow(1.6f, 36, 9, 28, 16),
            new RarityRow(2.1f, 60, 3, 52, 24), new RarityRow(2.8f, 100, 1, 90, 36), new RarityRow(3.7f, 0, 1, 150, 50)
        };
        [SerializeField] private ShopRoomRow[] _shopRooms = {
            new ShopRoomRow { Name = "가시의 방", BaseAttack = 10, BasePrice = 12 }
        };
        [SerializeField] private int _drawPrice = 10;
        [SerializeField] private int _drawPriceStep = 2;
        [SerializeField] private int _merchantRarityPrice = 5;
        [SerializeField] private int _reforgeBasePrice = 6;
        [SerializeField] private int _reforgePriceStep = 4;
        [SerializeField] private int _handBasePrice = 10;
        [SerializeField] private int _handPriceStep = 8;
        [SerializeField] private float _handUpgradeBonus = 0.2f;
        [SerializeField] private int _startingGold = 36;
        [SerializeField] private int _maxSlots = 15;
        [SerializeField] private int _expansionBasePrice = 30;
        [SerializeField] private int _expansionPriceStep = 12;
        [Header("라운드와 유물 검증 설정")]
        [SerializeField] private int _firstWaveHealth = 24;
        [SerializeField, Min(1)] private float _eliteHealthMultiplier = 1.5f;
        [SerializeField] private int _roundHealthStep = 10;
        [SerializeField] private int _roundGoldStep = 2;
        [SerializeField] private int _cycleCoreDamageStep = 3;
        [SerializeField] private int _championHealth = 190;
        [SerializeField] private int _championHealthStep = 75;
        [SerializeField] private int _championCoreDamage = 28;
        [SerializeField] private int _championGold = 36;
        [SerializeField] private float _championDamageTaken = 0.85f;
        [SerializeField] private int _berserkerHealth = 220;
        [SerializeField] private int _berserkerCoreDamage = 40;
        [SerializeField] private int _grandChampionHealth = 420;
        [SerializeField] private int _grandChampionCoreDamage = 50;
        [SerializeField] private int _grandChampionGold = 90;
        [SerializeField] private float _grandChampionDamageTaken = 0.75f;
        [SerializeField] private RoomRarity _grandChampionRelicRarity = RoomRarity.Rare;
        [SerializeField] private RelicRow[] _relics = Array.Empty<RelicRow>();
        [SerializeField] private RoomRarity _merchantRarity = RoomRarity.Uncommon;
        [SerializeField] private int _merchantReforgePrice = 10;
        [SerializeField] private int _merchantPromotionDiscount = 50;
        [Header("초월 검증 설정")]
        [SerializeField] private int _roundsPerStone = 3;
        [SerializeField] private int _championStoneReward = 3;
        [SerializeField] private int _grandChampionStoneReward = 5;
        [SerializeField] private int _killsPerStone = 12;
        [SerializeField] private int _prestigeBasePrice = 1;
        [SerializeField] private int _prestigePriceStep = 1;
        [SerializeField] private int _prestigeGoldStep = 10;
        [SerializeField] private int _prestigeAttackStep = 1;
        [SerializeField] private float _prestigeSuitStep = 0.1f;
        [SerializeField] private float _prestigeHandStep = 0.1f;
        [SerializeField] private int _automationUnlockPrice = 20;

        public DungeonDefinition LoadDefinition()
        {
            if (_pokerData == null)
            {
                throw new InvalidOperationException($"Missing poker data on '{name}'.");
            }

            try
            {
                var poker = _pokerData.Load();
                var growth = LoadGrowthRules(poker);
                var rooms = new List<RoomDefinition>(_rooms.Length);
                foreach (var row in _rooms)
                {
                    rooms.Add(LoadRoom(poker, growth, row));
                }
                var suits = new SuitEffectRules((decimal)_spadeBonus, (decimal)_diamondBonus, (decimal)_heartWeakness,
                    _cloverWeightBasisPoints);
                return new DungeonDefinition(rooms, poker.Cards, hand => (decimal)poker.GetBaseMultiplier(hand),
                    new HeroDefinition(_heroHealth, _coreDamage, _baseGold), _coreHealth, _heroCount, suits);
            }
            catch (Exception exception) when (exception is ArgumentException ||
                                              exception is InvalidOperationException ||
                                              exception is OverflowException)
            {
                throw new InvalidOperationException($"Invalid dungeon data '{name}': {exception.Message}", exception);
            }
        }

        public DungeonCombat CreateCombat(DungeonDefinition definition, int battleNumber = 0, int? runSeed = null)
        {
            var seed = unchecked((runSeed ?? _seed) + battleNumber * 7919);
            return new DungeonCombat(definition, new SeededRandomSource(seed));
        }

        public PrestigeRules LoadPrestigeRules() => new PrestigeRules(_roundsPerStone, _championStoneReward,
            _killsPerStone, _prestigeBasePrice, _prestigePriceStep, _prestigeGoldStep, _prestigeAttackStep,
            (decimal)_prestigeSuitStep, (decimal)_prestigeHandStep, _grandChampionStoneReward, _automationUnlockPrice);

        public DungeonRun CreateRun(DungeonDefinition definition, PrestigeBonuses permanent = default, int? runSeed = null)
        {
            var effectiveSeed = runSeed ?? _seed;
            var poker = _pokerData.Load();
            var growth = LoadGrowthRules(poker);
            var campaign = new CampaignRules(_roundHealthStep, _roundGoldStep, _cycleCoreDamageStep,
                new HeroDefinition(_championHealth, _championCoreDamage, _championGold, true, (decimal)_championDamageTaken),
                _championHealthStep, Array.ConvertAll(_relics, row => new RelicDefinition(row.Id, row.Name, row.Description,
                    row.Effect, (decimal)row.Value, row.Price, row.Rarity)), null, _merchantRarity,
                new HeroDefinition(_berserkerHealth, _berserkerCoreDamage, _championGold, true, 1m, "광전사"),
                _firstWaveHealth, _merchantReforgePrice, _merchantPromotionDiscount, (decimal)_eliteHealthMultiplier,
                new HeroDefinition(_grandChampionHealth, _grandChampionCoreDamage, _grandChampionGold, true,
                    (decimal)_grandChampionDamageTaken, "용사"),
                _grandChampionRelicRarity);
            return new DungeonRun(definition, growth, Array.Empty<RoomInstance>(), CreateCombat,
                new SnapshotRandomSource(effectiveSeed ^ ShopSeedSalt),
                new SnapshotRandomSource(effectiveSeed ^ ReforgeSeedSalt), campaign,
                new SnapshotRandomSource(effectiveSeed ^ RelicSeedSalt), permanent, runSeed);
        }

        private GrowthRules LoadGrowthRules(PokerData poker)
        {
            var tiers = Array.ConvertAll(_rarities,
                row => new RarityRule((decimal)row.AttackMultiplier, row.PromotionPrice, row.ShopWeight, row.SalePrice, row.ReforgePrice));
            var offers = Array.ConvertAll(_shopRooms, row => LoadShopRoom(poker, row));
            return new GrowthRules(tiers, offers, _drawPrice, _merchantRarityPrice,
                _reforgeBasePrice, _reforgePriceStep, _handBasePrice, _handPriceStep, (decimal)_handUpgradeBonus, _startingGold,
                _maxSlots, _expansionBasePrice, _expansionPriceStep, (decimal)_weightedRoomBonus, _drawPriceStep);
        }

        private static ShopRoom LoadShopRoom(PokerData poker, ShopRoomRow row) => string.IsNullOrWhiteSpace(row.PoolId)
            ? new ShopRoom(row.Name, row.BaseAttack, row.BasePrice, effect: new RoomEffect(row.Effect, (decimal)row.EffectAmount))
            : new ShopRoom(row.Name, row.BaseAttack, row.BasePrice, row.PoolId, LoadCompactPool(poker, row.PoolId),
                new RoomEffect(row.Effect, (decimal)row.EffectAmount));

        private static RoomDefinition LoadRoom(PokerData poker, GrowthRules growth, RoomRow row)
        {
            var hasFixedCard = !string.IsNullOrWhiteSpace(row.FixedCardId);
            var hasPool = !string.IsNullOrWhiteSpace(row.PoolId);
            if (hasFixedCard == hasPool)
            {
                throw new ArgumentException($"Room '{row.Id}' requires exactly one fixed card or weighted pool.");
            }
            if (row.Rarity < RoomRarity.Common || row.Rarity > RoomRarity.Mythic)
            {
                throw new ArgumentException($"Room '{row.Id}' has invalid rarity '{row.Rarity}'.");
            }
            var rarity = growth.Rarities[(int)row.Rarity].AttackMultiplier;
            var multiplier = rarity * (hasPool ? 1 + growth.WeightedRoomBonus : 1);
            var effect = new RoomEffect(row.Effect, (decimal)row.EffectAmount).Scale(row.Effect == RoomEffectKind.Curse
                ? multiplier : rarity);
            if (hasFixedCard)
            {
                return new RoomDefinition(row.Id, row.BaseAttack, multiplier, row.FixedCardId, effect);
            }

            return new RoomDefinition(row.Id, row.BaseAttack, multiplier,
                row.PoolId, LoadCompactPool(poker, row.PoolId), effect);
        }

        private static WeightedCardPool LoadCompactPool(PokerData poker, string id)
        {
            var pool = poker.GetCardPool(id);
            var candidates = pool.GetPositiveCandidates().Count();
            if (candidates < 3 || candidates > 4)
                throw new ArgumentException($"Room pool '{id}' requires three or four positive-weight candidates.");
            return pool;
        }

        [Serializable]
        private struct RoomRow
        {
            public string Id;
            public string Name;
            public int BaseAttack;
            public RoomRarity Rarity;
            public string FixedCardId;
            public string PoolId;
            public RoomEffectKind Effect;
            public float EffectAmount;
        }

        [Serializable]
        private struct RarityRow
        {
            public RarityRow(float attackMultiplier, int promotionPrice, int shopWeight, int salePrice = 0, int reforgePrice = 0)
            {
                AttackMultiplier = attackMultiplier;
                PromotionPrice = promotionPrice;
                ShopWeight = shopWeight;
                SalePrice = salePrice;
                ReforgePrice = reforgePrice;
            }

            public float AttackMultiplier;
            public int PromotionPrice;
            public int ShopWeight;
            public int SalePrice;
            public int ReforgePrice;
        }

        [Serializable]
        private struct ShopRoomRow
        {
            public string Name;
            public int BaseAttack;
            public int BasePrice;
            public string PoolId;
            public RoomEffectKind Effect;
            public float EffectAmount;
        }

        [Serializable]
        private struct RelicRow
        {
            public string Id;
            public string Name;
            public string Description;
            public RelicEffect Effect;
            public float Value;
            public int Price;
            public RoomRarity Rarity;
        }
    }
}
