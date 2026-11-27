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

    public sealed partial class DungeonRun
    {
        private readonly DungeonDefinition _template;
        private readonly Func<DungeonDefinition, int, DungeonCombat> _createCombat;
        private readonly IRandomSource _shopRandom;
        private readonly CardReforge _reforge;
        private readonly IRandomSource _reforgeRandom;
        private readonly CampaignRules _campaign;
        private readonly IRandomSource _relicRandom;
        private readonly PrestigeBonuses _permanent;
        private readonly List<RelicDefinition> _ownedRelics = new List<RelicDefinition>();
        private readonly List<RelicDefinition> _relicChoices = new List<RelicDefinition>();
        private readonly List<RoomInstance> _rooms;
        private readonly List<int> _slots;
        private readonly ShopOffer[] _offers;
        private readonly decimal[] _handMultipliers;
        private readonly int[] _handLevels;
        private int _battleNumber;
        private bool _prestigeSettled;
        private int _automatedRound;

        public DungeonRun(DungeonDefinition template, GrowthRules rules, IReadOnlyList<RoomInstance> startingRooms,
            Func<DungeonDefinition, int, DungeonCombat> createCombat, IRandomSource shopRandom, IRandomSource reforgeRandom,
            CampaignRules campaign = null, IRandomSource relicRandom = null, PrestigeBonuses permanent = default)
        {
            _template = template ?? throw new ArgumentNullException(nameof(template));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _createCombat = createCombat ?? throw new ArgumentNullException(nameof(createCombat));
            _shopRandom = shopRandom ?? throw new ArgumentNullException(nameof(shopRandom));
            _reforge = new CardReforge(template.Cards, reforgeRandom);
            _reforgeRandom = reforgeRandom;
            _campaign = campaign;
            _permanent = permanent;
            _relicRandom = campaign == null ? null : relicRandom ?? throw new ArgumentNullException(nameof(relicRandom));
            OwnedRelics = _ownedRelics.AsReadOnly();
            RelicChoices = _relicChoices.AsReadOnly();
            if (startingRooms == null || startingRooms.Count != template.Rooms.Count)
            {
                throw new ArgumentException("Starting rooms must match the dungeon layout.", nameof(startingRooms));
            }

            _rooms = new List<RoomInstance>(startingRooms);
            var initialSlots = (int)Math.Min(rules.MaxSlots, (long)template.SlotCount + permanent.Slots);
            _slots = Enumerable.Repeat(0, Math.Max(template.SlotCount, initialSlots)).ToList();
            for (var i = 0; i < _rooms.Count; i++)
            {
                if (_rooms[i] == null || _rooms[i].Id != i + 1)
                {
                    throw new ArgumentException("Starting room IDs must be consecutive from one.", nameof(startingRooms));
                }
                _slots[template.RoomSlots[i]] = _rooms[i].Id;
            }
            Rooms = _rooms.AsReadOnly();
            _offers = new ShopOffer[rules.ShopSlots];
            Offers = Array.AsReadOnly(_offers);
            _handMultipliers = ((PokerHand[])Enum.GetValues(typeof(PokerHand))).Select(template.GetHandMultiplier).ToArray();
            _handLevels = new int[_handMultipliers.Length];
            Gold = (long)rules.StartingGold + permanent.Gold;
            CoreHealth = template.CoreHealth;
            DrawOffers();
        }

        public GrowthRules Rules { get; }
        public IReadOnlyList<RoomInstance> Rooms { get; }
        public IReadOnlyList<ShopOffer> Offers { get; }
        public int SlotCount => _slots.Count;
        public int ZoneCount => (SlotCount - 1) / DungeonDefinition.CompleteZoneSize + 1;
        public long ExpansionPrice => Rules.ExpansionBasePrice +
            (long)Rules.ExpansionPriceStep * Math.Max(0, SlotCount - DungeonDefinition.CompleteZoneSize);
        public long Gold { get; private set; }
        public int CoreHealth { get; private set; }
        public int MaxCoreHealth => _template.CoreHealth;
        public int Round { get; private set; } = 1;
        public int ChampionsDefeated { get; private set; }
        public int HeroesDefeated { get; private set; }
        public bool CanManage => ActiveCombat == null && CoreHealth > 0 && RelicChoices.Count == 0;
        public DungeonCombat ActiveCombat { get; private set; }
        public IReadOnlyList<RelicDefinition> OwnedRelics { get; }
        public IReadOnlyList<RelicDefinition> RelicChoices { get; }
        public ShopOffer MerchantRoom { get; private set; }
        public RelicDefinition MerchantRelic { get; private set; }
        public bool HasMerchant { get; private set; }

        public RoomInstance GetRoomAt(int slot) => _slots[slot] == 0 ? null : _rooms[_slots[slot] - 1];
        public int GetSlot(int roomId) => roomId > 0 ? _slots.IndexOf(roomId) : -1;
        public decimal GetRoomAttack(RoomInstance room) =>
            (room.BaseAttack + (decimal)_permanent.Attack) * Rules.Rarities[(int)room.Rarity].AttackMultiplier;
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
            MerchantRoom = null;
            MerchantRelic = null;
            HasMerchant = false;
            return true;
        }

        public bool TrySettleCombat()
        {
            if (ActiveCombat == null || !ActiveCombat.IsFinished)
            {
                return false;
            }
            var battle = ActiveCombat;
            Gold += Math.Min(long.MaxValue - Gold, battle.Gold);
            CoreHealth = battle.CoreHealth;
            var kills = battle.Heroes.Count(hero => hero.Outcome == HeroOutcome.Killed);
            HeroesDefeated = (int)Math.Min(int.MaxValue, (long)HeroesDefeated + kills);
            ActiveCombat = null;
            if (CoreHealth > 0)
            {
                Round++;
                if (_campaign != null && battle.IsChampionRound && kills == 1)
                {
                    ChampionsDefeated++;
                    PrepareRelicReward();
                }
            }
            return true;
        }

        public bool TrySettlePrestige(PrestigeProgress progress, PrestigeRules rules, out long reward)
        {
            reward = 0;
            if (CoreHealth != 0 || ActiveCombat != null || _prestigeSettled) return false;
            reward = rules.Reward(Round, ChampionsDefeated, HeroesDefeated);
            progress.CreditCollapse(Round, reward);
            _prestigeSettled = true;
            return true;
        }

        public GrowthResult TryChooseRelic(RelicDefinition relic)
        {
            if (!_relicChoices.Contains(relic)) return GrowthResult.Unavailable;
            _relicChoices.Clear();
            AcquireRelic(relic);
            OpenMerchant();
            return GrowthResult.Success;
        }

        public void AutomateMaintenance(AutomationSettings settings)
        {
            if (!CanManage || Round <= 1 || _automatedRound == Round) return;
            _automatedRound = Round;
            if (IsOwned(settings.PromoteRoom)) TryPromote(settings.PromoteRoom);
            if (IsOwned(settings.ReforgeRoom) && settings.TargetCard != null)
            {
                var room = _rooms[settings.ReforgeRoom - 1];
                var slot = GetSlot(room.Id);
                var occupied = slot >= 0 && Enumerable.Range(0, SlotCount).Any(index => index != slot &&
                    index / DungeonDefinition.CompleteZoneSize == slot / DungeonDefinition.CompleteZoneSize &&
                    GetRoomAt(index)?.FixedCardId == settings.TargetCard);
                if (room.FixedCardId != null && room.FixedCardId != settings.TargetCard && !occupied)
                    TryReforge(room.Id);
            }
        }

        public void AutomateRelic(AutomationSettings settings)
        {
            if (!settings.ChooseRelic || _relicChoices.Count == 0) return;
            var selected = _relicChoices.FirstOrDefault(item => item.Effect == settings.RelicPriority) ?? _relicChoices[0];
            TryChooseRelic(selected);
        }

        public GrowthResult TryBuyMerchantRoom(ShopOffer offer)
        {
            if (!CanManage || !HasMerchant || offer == null || !ReferenceEquals(offer, MerchantRoom))
                return GrowthResult.Unavailable;
            if (Gold < offer.Price) return GrowthResult.InsufficientGold;
            _rooms.Add(offer.Room.Purchase(_rooms.Count + 1));
            Gold -= offer.Price;
            MerchantRoom = null;
            return GrowthResult.Success;
        }

        public GrowthResult TryBuyMerchantRelic(RelicDefinition relic)
        {
            if (!CanManage || !HasMerchant || relic == null || !ReferenceEquals(relic, MerchantRelic))
                return GrowthResult.Unavailable;
            if (Gold < relic.Price) return GrowthResult.InsufficientGold;
            AcquireRelic(relic);
            Gold -= relic.Price;
            MerchantRelic = null;
            return GrowthResult.Success;
        }

        private void PrepareRelicReward()
        {
            var available = GetUnownedRelics();
            while (_relicChoices.Count < 3 && available.Count > 0)
            {
                var index = _relicRandom.NextInt(available.Count);
                _relicChoices.Add(available[index]);
                available.RemoveAt(index);
            }
            if (_relicChoices.Count == 0) OpenMerchant();
        }

        private void OpenMerchant()
        {
            var room = _campaign.MerchantRoom;
            var card = room.Pool == null ? _template.Cards.Cards[_relicRandom.NextInt(_template.Cards.Count)].CardId : null;
            MerchantRoom = new ShopOffer(new RoomInstance(0, room.Name, _campaign.MerchantRarity, room.BaseAttack,
                card, room.PoolId, room.Pool, effect: room.Effect), room.BasePrice);
            var available = GetUnownedRelics();
            MerchantRelic = available.Count == 0 ? null : available[_relicRandom.NextInt(available.Count)];
            HasMerchant = true;
        }

        private List<RelicDefinition> GetUnownedRelics() =>
            _campaign.Relics.Where(relic => !_ownedRelics.Contains(relic)).ToList();

        private void AcquireRelic(RelicDefinition relic)
        {
            _ownedRelics.Add(relic);
            if (relic.Effect == RelicEffect.CoreRestore)
            {
                CoreHealth = (int)Math.Min(MaxCoreHealth, CoreHealth + relic.Value);
            }
        }

        private decimal RelicBonus(RelicEffect effect) => _ownedRelics.Where(relic => relic.Effect == effect).Sum(relic => relic.Value);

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
            if (!CanManage || !IsOwned(roomId) || slot < 0 || slot >= SlotCount)
            {
                return GrowthResult.Unavailable;
            }
            var origin = GetSlot(roomId);
            if (origin == slot)
            {
                return GrowthResult.Unavailable;
            }
            var room = _rooms[roomId - 1];
            if (!CanUseRoom(room, slot, origin))
            {
                return GrowthResult.InvalidLayout;
            }
            if (origin >= 0)
            {
                _slots[origin] = _slots[slot];
            }
            _slots[slot] = roomId;
            return GrowthResult.Success;
        }

        public GrowthResult TryExpand()
        {
            if (!CanManage) return GrowthResult.Unavailable;
            if (SlotCount >= Rules.MaxSlots) return GrowthResult.Limit;
            var price = ExpansionPrice;
            if (Gold < price) return GrowthResult.InsufficientGold;

            _slots.Add(0);
            Gold -= price;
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
                var zoneStart = slot / DungeonDefinition.CompleteZoneSize * DungeonDefinition.CompleteZoneSize;
                var zoneEnd = Math.Min(SlotCount, zoneStart + DungeonDefinition.CompleteZoneSize);
                for (var i = zoneStart; i < zoneEnd; i++)
                {
                    var fixedCard = GetRoomAt(i)?.FixedCardId;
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
                var room = new RoomInstance(0, template.Name, rarity, template.BaseAttack, cardId, template.PoolId, template.Pool,
                    effect: template.Effect);
                offers[i] = new ShopOffer(room, template.BasePrice + (long)(int)rarity * Rules.ShopRarityPrice);
            }
            Array.Copy(offers, _offers, offers.Length);
        }

        private bool CanUseRoom(RoomInstance room, int slot, int origin = -1)
        {
            if (slot < 0)
            {
                return true;
            }
            try
            {
                BuildDefinition(room, slot, origin);
                return true;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is OverflowException)
            {
                return false;
            }
        }

        private DungeonDefinition BuildDefinition(RoomInstance room = null, int slot = -1, int origin = -1,
            PokerHand? hand = null, decimal multiplier = 0)
        {
            var rooms = new List<RoomDefinition>(SlotCount);
            var occupied = new List<int>(SlotCount);
            var attackFactor = 1 + RelicBonus(RelicEffect.Attack);
            for (var i = 0; i < SlotCount; i++)
            {
                var item = i == slot ? room : i == origin ? GetRoomAt(slot) : GetRoomAt(i);
                if (item != null)
                {
                    rooms.Add(item.ForCombat(Rules, attackFactor, _permanent.Attack));
                    occupied.Add(i);
                }
            }
            var (hero, count) = _campaign?.GetWave(Round, _template.Hero, _template.HeroCount) ??
                (_template.Hero, _template.HeroCount);
            var basis = _template.SuitEffects;
            var suitFactor = 1 + _permanent.Suits;
            var suits = new PokerDungeon.Domain.Combat.SuitEffectRules(
                basis.SpadeBonus * suitFactor + RelicBonus(RelicEffect.Spade), basis.DiamondBonus * suitFactor + RelicBonus(RelicEffect.Diamond),
                basis.HeartWeakness * suitFactor + RelicBonus(RelicEffect.Heart), (int)Math.Min(10_000,
                    basis.CloverChanceBasisPoints * suitFactor + RelicBonus(RelicEffect.Clover) * 10_000));
            var handFactor = (1 + _permanent.Hand) * (1 + RelicBonus(RelicEffect.HandDamage));
            return new DungeonDefinition(rooms, _template.Cards,
                key => (key == hand ? multiplier : GetHandMultiplier(key)) * handFactor, hero, CoreHealth,
                count, _template.SpawnInterval, suits, occupied, SlotCount, 1 + RelicBonus(RelicEffect.Gold),
                Math.Max(0, 1 - RelicBonus(RelicEffect.CoreGuard)));
        }
    }
}
