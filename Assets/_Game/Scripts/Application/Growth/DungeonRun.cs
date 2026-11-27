using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Application.Combat;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Poker;

namespace PokerDungeon.Application.Growth
{
    public enum GrowthResult
    {
        Success,
        Unavailable,
        InsufficientGold,
        InvalidLayout,
        NoReforgeCandidate,
        Limit
    }

    public sealed class DungeonRun
    {
        private readonly DungeonDefinition _template;
        private readonly Func<DungeonDefinition, int, DungeonCombat> _createCombat;
        private readonly IRandomSource _shopRandom;
        private readonly CardReforge _reforge;
        private readonly List<RoomInstance> _rooms;
        private readonly int[] _slots;
        private readonly ShopOffer[] _offers;
        private readonly decimal[] _handMultipliers;
        private readonly int[] _handLevels;
        private int _battleNumber;

        public DungeonRun(DungeonDefinition template, GrowthRules rules, IReadOnlyList<RoomInstance> startingRooms,
            Func<DungeonDefinition, int, DungeonCombat> createCombat, IRandomSource shopRandom, IRandomSource reforgeRandom)
        {
            _template = template ?? throw new ArgumentNullException(nameof(template));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _createCombat = createCombat ?? throw new ArgumentNullException(nameof(createCombat));
            _shopRandom = shopRandom ?? throw new ArgumentNullException(nameof(shopRandom));
            _reforge = new CardReforge(template.Cards, reforgeRandom);
            if (startingRooms == null || startingRooms.Count != template.Rooms.Count)
            {
                throw new ArgumentException("Starting rooms must match the dungeon layout.", nameof(startingRooms));
            }

            _rooms = new List<RoomInstance>(startingRooms);
            _slots = new int[_rooms.Count];
            for (var i = 0; i < _slots.Length; i++)
            {
                if (_rooms[i] == null || _rooms[i].Id != i + 1)
                {
                    throw new ArgumentException("Starting room IDs must be consecutive from one.", nameof(startingRooms));
                }
                _slots[i] = _rooms[i].Id;
            }
            Rooms = _rooms.AsReadOnly();
            _offers = new ShopOffer[rules.ShopSlots];
            Offers = Array.AsReadOnly(_offers);
            _handMultipliers = ((PokerHand[])Enum.GetValues(typeof(PokerHand))).Select(template.GetHandMultiplier).ToArray();
            _handLevels = new int[_handMultipliers.Length];
            Gold = rules.StartingGold;
            CoreHealth = template.CoreHealth;
            DrawOffers();
        }

        public GrowthRules Rules { get; }
        public IReadOnlyList<RoomInstance> Rooms { get; }
        public IReadOnlyList<ShopOffer> Offers { get; }
        public int SlotCount => _slots.Length;
        public long Gold { get; private set; }
        public int CoreHealth { get; private set; }
        public int MaxCoreHealth => _template.CoreHealth;
        public bool CanManage => ActiveCombat == null && CoreHealth > 0;
        public DungeonCombat ActiveCombat { get; private set; }

        public RoomInstance GetRoomAt(int slot) => _rooms[_slots[slot] - 1];
        public int GetSlot(int roomId) => Array.IndexOf(_slots, roomId);
        public decimal GetRoomAttack(RoomInstance room) => room.BaseAttack * Rules.Rarities[(int)room.Rarity].AttackMultiplier;
        public int GetPromotionPrice(RoomInstance room) => Rules.Rarities[(int)room.Rarity].PromotionPrice;
        public long GetReforgePrice(RoomInstance room) => Rules.ReforgeBasePrice + (long)Rules.ReforgePriceStep * room.ReforgeCount;
        public decimal GetHandMultiplier(PokerHand hand) => _handMultipliers[(int)hand];
        public int GetHandLevel(PokerHand hand) => _handLevels[(int)hand];
        public long GetHandPrice(PokerHand hand) => Rules.HandBasePrice + (long)Rules.HandPriceStep * GetHandLevel(hand);

        public bool TryStartCombat(out DungeonDefinition definition)
        {
            definition = null;
            if (!CanManage)
            {
                return false;
            }
            definition = BuildDefinition();
            ActiveCombat = _createCombat(definition, _battleNumber);
            _battleNumber++;
            return true;
        }

        public bool TrySettleCombat()
        {
            if (ActiveCombat == null || !ActiveCombat.IsFinished)
            {
                return false;
            }
            Gold += Math.Min(long.MaxValue - Gold, ActiveCombat.Gold);
            CoreHealth = ActiveCombat.CoreHealth;
            ActiveCombat = null;
            return true;
        }

        public GrowthResult TryBuy(int slot, ShopOffer offer)
        {
            if (!CanManage || slot < 0 || slot >= _offers.Length || offer == null || !ReferenceEquals(_offers[slot], offer))
            {
                return GrowthResult.Unavailable;
            }
            if (Gold < offer.Price)
            {
                return GrowthResult.InsufficientGold;
            }
            _rooms.Add(offer.Room.Purchase(_rooms.Count + 1));
            _offers[slot] = null;
            Gold -= offer.Price;
            return GrowthResult.Success;
        }

        public GrowthResult TryRefreshShop()
        {
            if (!CanManage)
            {
                return GrowthResult.Unavailable;
            }
            var price = Rules.ShopRefreshPrice;
            if (Gold < price)
            {
                return GrowthResult.InsufficientGold;
            }
            DrawOffers();
            Gold -= price;
            return GrowthResult.Success;
        }

        public GrowthResult TryPlace(int roomId, int slot)
        {
            if (!CanManage || !IsOwned(roomId) || GetSlot(roomId) >= 0 || slot < 0 || slot >= SlotCount)
            {
                return GrowthResult.Unavailable;
            }
            var room = _rooms[roomId - 1];
            if (!CanUseRoom(room, slot))
            {
                return GrowthResult.InvalidLayout;
            }
            _slots[slot] = roomId;
            return GrowthResult.Success;
        }

        public GrowthResult TryPromote(int roomId)
        {
            if (!CanManage || !IsOwned(roomId))
            {
                return GrowthResult.Unavailable;
            }
            var room = _rooms[roomId - 1];
            if (room.Rarity == RoomRarity.Mythic)
            {
                return GrowthResult.Limit;
            }
            var price = GetPromotionPrice(room);
            if (Gold < price)
            {
                return GrowthResult.InsufficientGold;
            }
            var promoted = room.Promote();
            if (!CanUseRoom(promoted, GetSlot(roomId)))
            {
                return GrowthResult.Limit;
            }
            _rooms[roomId - 1] = promoted;
            Gold -= price;
            return GrowthResult.Success;
        }

        public GrowthResult TryReforge(int roomId)
        {
            if (!CanManage || !IsOwned(roomId))
            {
                return GrowthResult.Unavailable;
            }
            var room = _rooms[roomId - 1];
            var price = GetReforgePrice(room);
            if (Gold < price)
            {
                return GrowthResult.InsufficientGold;
            }
            if (room.ReforgeCount == int.MaxValue)
            {
                return GrowthResult.Limit;
            }

            var slot = GetSlot(roomId);
            var excluded = new HashSet<string>(StringComparer.Ordinal);
            if (slot >= 0)
            {
                for (var i = 0; i < SlotCount; i++)
                {
                    var fixedCard = GetRoomAt(i).FixedCardId;
                    if (i != slot && fixedCard != null)
                    {
                        excluded.Add(fixedCard);
                    }
                }
            }
            var updated = room.Pool == null
                ? _reforge.FixedOptions(room, excluded).FirstOrDefault(option => CanUseRoom(option, slot))
                : _reforge.WeightedOption(room, excluded);
            if (updated == null || (room.Pool != null && !CanUseRoom(updated, slot)))
            {
                return GrowthResult.NoReforgeCandidate;
            }
            _rooms[roomId - 1] = updated;
            Gold -= price;
            return GrowthResult.Success;
        }

        public GrowthResult TryUpgradeHand(PokerHand hand)
        {
            var index = (int)hand;
            if (!CanManage || index < 0 || index >= _handLevels.Length)
            {
                return GrowthResult.Unavailable;
            }
            var price = GetHandPrice(hand);
            if (Gold < price)
            {
                return GrowthResult.InsufficientGold;
            }
            decimal multiplier;
            try
            {
                multiplier = _handMultipliers[index] * Rules.HandUpgradeFactor;
                BuildDefinition(hand: hand, multiplier: multiplier);
            }
            catch (OverflowException)
            {
                return GrowthResult.Limit;
            }
            _handMultipliers[index] = multiplier;
            _handLevels[index]++;
            Gold -= price;
            return GrowthResult.Success;
        }

        private bool IsOwned(int id) => id > 0 && id <= _rooms.Count;

        private void DrawOffers()
        {
            var offers = new ShopOffer[_offers.Length];
            for (var i = 0; i < offers.Length; i++)
            {
                var template = Rules.ShopRooms[_shopRandom.NextInt(Rules.ShopRooms.Count)];
                var rarity = Rules.DrawRarity(_shopRandom);
                var cardId = template.Pool == null
                    ? _template.Cards.Cards[_shopRandom.NextInt(_template.Cards.Count)].CardId : null;
                var room = new RoomInstance(0, template.Name, rarity, template.BaseAttack, cardId, template.PoolId, template.Pool);
                offers[i] = new ShopOffer(room, template.BasePrice + (long)(int)rarity * Rules.ShopRarityPrice);
            }
            Array.Copy(offers, _offers, offers.Length);
        }

        private bool CanUseRoom(RoomInstance room, int slot)
        {
            if (slot < 0)
            {
                return true;
            }
            try
            {
                BuildDefinition(room, slot);
                return true;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is OverflowException)
            {
                return false;
            }
        }

        private DungeonDefinition BuildDefinition(RoomInstance room = null, int slot = -1,
            PokerHand? hand = null, decimal multiplier = 0)
        {
            var rooms = new RoomDefinition[SlotCount];
            for (var i = 0; i < rooms.Length; i++)
            {
                rooms[i] = (i == slot ? room : GetRoomAt(i)).ForCombat(Rules);
            }
            return _template.WithGrowth(rooms, key => key == hand ? multiplier : GetHandMultiplier(key), CoreHealth);
        }
    }
}
