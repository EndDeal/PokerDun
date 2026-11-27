using System;
using System.Collections.Generic;
using PokerDungeon.Application.Combat;
using PokerDungeon.Application.Growth;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Infrastructure.Random;
using UnityEngine;

namespace PokerDungeon.Infrastructure.Data
{
    [CreateAssetMenu(fileName = "BasicDungeonData", menuName = "PokerDungeon/Basic Dungeon Data")]
    public sealed class BasicDungeonDataAsset : ScriptableObject
    {
        private const int CloverSeedSalt = 0x434C4F56;
        private const int ShopSeedSalt = 0x53484F50;
        private const int ReforgeSeedSalt = 0x52454647;

        [SerializeField] private PokerDataAsset _pokerData;
        [SerializeField] private RoomRow[] _rooms = Array.Empty<RoomRow>();
        [SerializeField] private int _heroHealth = 90;
        [SerializeField] private int _heroCount = 3;
        [SerializeField] private int _spawnInterval = 2;
        [SerializeField] private int _coreHealth = 40;
        [SerializeField] private int _coreDamage = 20;
        [SerializeField] private int _baseGold = 10;
        [SerializeField, Min(0f)] private float _spadeBonus = 0.1f;
        [SerializeField] private float _diamondBonus = 0.2f;
        [SerializeField, Min(0f)] private float _heartWeakness = 0.05f;
        [SerializeField, Range(0, SuitEffectRules.FullChanceBasisPoints)] private int _cloverChanceBasisPoints = 500;
        [SerializeField] private int _seed = 42;
        [Header("성장 검증 설정")]
        [SerializeField] private RarityRow[] _rarities = {
            new RarityRow(1f, 10, 65), new RarityRow(1.25f, 20, 22), new RarityRow(1.6f, 36, 9),
            new RarityRow(2.1f, 60, 3), new RarityRow(2.8f, 100, 1), new RarityRow(3.7f, 0, 1)
        };
        [SerializeField] private ShopRoomRow[] _shopRooms = {
            new ShopRoomRow { Name = "가시의 방", BaseAttack = 10, BasePrice = 12 }
        };
        [SerializeField, Range(3, 4)] private int _shopSlots = 3;
        [SerializeField] private int _shopRefreshPrice = 6;
        [SerializeField] private int _shopRarityPrice = 5;
        [SerializeField] private int _reforgeBasePrice = 6;
        [SerializeField] private int _reforgePriceStep = 4;
        [SerializeField] private int _handBasePrice = 10;
        [SerializeField] private int _handPriceStep = 8;
        [SerializeField] private float _handUpgradeBonus = 0.2f;
        [SerializeField] private int _startingGold;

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
                    _cloverChanceBasisPoints);
                return new DungeonDefinition(rooms, poker.Cards, hand => (decimal)poker.GetBaseMultiplier(hand),
                    new HeroDefinition(_heroHealth, _coreDamage, _baseGold), _coreHealth, _heroCount, _spawnInterval, suits);
            }
            catch (Exception exception) when (exception is ArgumentException ||
                                              exception is InvalidOperationException ||
                                              exception is OverflowException)
            {
                throw new InvalidOperationException($"Invalid dungeon data '{name}': {exception.Message}", exception);
            }
        }

        public DungeonCombat CreateCombat(DungeonDefinition definition, int battleNumber = 0)
        {
            var seed = unchecked(_seed + battleNumber * 7919);
            return new DungeonCombat(definition,
                heroId => new SeededRandomSource(unchecked(seed + heroId - 1)),
                heroId => new SeededRandomSource(unchecked((seed * 397) ^ heroId ^ CloverSeedSalt)));
        }

        public DungeonRun CreateRun(DungeonDefinition definition)
        {
            var growth = LoadGrowthRules(_pokerData.Load());
            var rooms = new RoomInstance[definition.Rooms.Count];
            for (var i = 0; i < rooms.Length; i++)
            {
                var row = _rooms[i];
                rooms[i] = new RoomInstance(i + 1, string.IsNullOrWhiteSpace(row.Name) ? "가시의 방" : row.Name,
                    row.Rarity, definition.Rooms[i]);
            }
            return new DungeonRun(definition, growth, rooms, CreateCombat, new SeededRandomSource(_seed ^ ShopSeedSalt),
                new SeededRandomSource(_seed ^ ReforgeSeedSalt));
        }

        private GrowthRules LoadGrowthRules(PokerData poker)
        {
            var tiers = Array.ConvertAll(_rarities,
                row => new RarityRule((decimal)row.AttackMultiplier, row.PromotionPrice, row.ShopWeight));
            var offers = Array.ConvertAll(_shopRooms, row => string.IsNullOrWhiteSpace(row.PoolId)
                ? new ShopRoom(row.Name, row.BaseAttack, row.BasePrice)
                : new ShopRoom(row.Name, row.BaseAttack, row.BasePrice, row.PoolId, poker.GetCardPool(row.PoolId)));
            return new GrowthRules(tiers, offers, _shopSlots, _shopRefreshPrice, _shopRarityPrice,
                _reforgeBasePrice, _reforgePriceStep, _handBasePrice, _handPriceStep, (decimal)_handUpgradeBonus, _startingGold);
        }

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
            var multiplier = growth.Rarities[(int)row.Rarity].AttackMultiplier;
            if (hasFixedCard)
            {
                return new RoomDefinition(row.Id, row.BaseAttack, multiplier, row.FixedCardId);
            }

            return new RoomDefinition(row.Id, row.BaseAttack, multiplier,
                row.PoolId, poker.GetCardPool(row.PoolId));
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
        }

        [Serializable]
        private struct RarityRow
        {
            public RarityRow(float attackMultiplier, int promotionPrice, int shopWeight)
            {
                AttackMultiplier = attackMultiplier;
                PromotionPrice = promotionPrice;
                ShopWeight = shopWeight;
            }

            public float AttackMultiplier;
            public int PromotionPrice;
            public int ShopWeight;
        }

        [Serializable]
        private struct ShopRoomRow
        {
            public string Name;
            public int BaseAttack;
            public int BasePrice;
            public string PoolId;
        }
    }
}
