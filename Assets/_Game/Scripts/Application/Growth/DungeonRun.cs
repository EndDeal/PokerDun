using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Application.Combat;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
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
        Limit,
        HandFull
    }

    public sealed partial class DungeonRun
    {
        public const int HandCapacity = 5;
        private readonly DungeonDefinition _template;
        private readonly Func<DungeonDefinition, int, int?, DungeonCombat> _createCombat;
        private readonly IRandomSource _shopRandom;
        private readonly CardReforge _reforge;
        private readonly IRandomSource _reforgeRandom;
        private readonly CampaignRules _campaign;
        private readonly IRandomSource _relicRandom;
        private readonly PrestigeBonuses _permanent;
        private readonly List<RelicDefinition> _ownedRelics = new List<RelicDefinition>();
        private readonly List<RelicDefinition> _relicChoices = new List<RelicDefinition>();
        private readonly List<DungeonWave> _waves = new List<DungeonWave>();
        private readonly Queue<(RoomRarity Rarity, decimal Luck)> _pendingBossRewards =
            new Queue<(RoomRarity Rarity, decimal Luck)>();
        private readonly List<RoomInstance> _rooms;
        private readonly List<int> _slots;
        private readonly decimal[] _handMultipliers;
        private readonly int[] _handLevels;
        private int _battleNumber;
        private int? _runSeed;
        private int _nextRound;
        private bool _prestigeSettled;
        private int _automatedRound;
        private long _bankedGold;
        private int _lastRoomId;
        private bool _merchantReforgeUsed;
        private bool _merchantPromotionUsed;
        private int _grandChampionBonusesCredited;

        public DungeonRun(DungeonDefinition template, GrowthRules rules, IReadOnlyList<RoomInstance> startingRooms,
            Func<DungeonDefinition, int, int?, DungeonCombat> createCombat, IRandomSource shopRandom, IRandomSource reforgeRandom,
            CampaignRules campaign = null, IRandomSource relicRandom = null, PrestigeBonuses permanent = default, int? runSeed = null)
        {
            _template = template ?? throw new ArgumentNullException(nameof(template));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _createCombat = createCombat ?? throw new ArgumentNullException(nameof(createCombat));
            _runSeed = runSeed;
            _shopRandom = shopRandom ?? throw new ArgumentNullException(nameof(shopRandom));
            _reforge = new CardReforge(template.Cards, reforgeRandom);
            _reforgeRandom = reforgeRandom;
            _campaign = campaign;
            _permanent = permanent;
            _relicRandom = campaign == null ? null : relicRandom ?? throw new ArgumentNullException(nameof(relicRandom));
            OwnedRelics = _ownedRelics.AsReadOnly();
            RelicChoices = _relicChoices.AsReadOnly();
            ActiveWaves = _waves.AsReadOnly();
            if (startingRooms == null || (startingRooms.Count != 0 && startingRooms.Count != template.Rooms.Count))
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
            _lastRoomId = _rooms.Count;
            _handMultipliers = ((PokerHand[])Enum.GetValues(typeof(PokerHand))).Select(template.GetHandMultiplier).ToArray();
            _handLevels = new int[_handMultipliers.Length];
            _bankedGold = (long)rules.StartingGold + permanent.Gold;
            CoreHealth = template.CoreHealth;
        }

        public GrowthRules Rules { get; }
        public IReadOnlyList<RoomInstance> Rooms { get; }
        public int SlotCount => _slots.Count;
        public int HandCount => _rooms.Count - _slots.Count(id => id != 0);
        public bool HasPlacedRooms => _slots.Any(id => id != 0);
        public int ZoneCount => (SlotCount - 1) / DungeonDefinition.CompleteZoneSize + 1;
        public long ExpansionPrice => Rules.ExpansionBasePrice +
            (long)Rules.ExpansionPriceStep * Math.Max(0, SlotCount - DungeonDefinition.CompleteZoneSize);
        public long Gold => _waves.Aggregate(_bankedGold, (gold, wave) =>
            gold + Math.Min(long.MaxValue - gold, wave.Combat.Gold));
        public long SpendableGold => _bankedGold;
        public int CoreHealth { get; private set; }
        public int MaxCoreHealth => _template.CoreHealth;
        public int Round { get; private set; } = 1;
        public int NextRound => _nextRound == 0 ? Round : _nextRound;
        public int ChampionsDefeated { get; private set; }
        public int GrandChampionsDefeated { get; private set; }
        public int HeroesDefeated { get; private set; }
        public int DrawCount { get; private set; }
        public long CurrentDrawPrice => Rules.DrawPrice + (long)Rules.DrawPriceStep * DrawCount;
        public decimal CloverWeightBonus { get; private set; }
        public bool CanManage => CoreHealth > 0 && RelicChoices.Count == 0;
        public bool CanStartCombat => CanManage && HasPlacedRooms && NextRound < int.MaxValue && _battleNumber < int.MaxValue;
        public bool CanExpand => CanManage && !IsZoneOccupied(SlotCount / DungeonDefinition.CompleteZoneSize);
        public bool AutomationUnlocked => _permanent.AutomationUnlocked;
        public IReadOnlyList<DungeonWave> ActiveWaves { get; }
        public DungeonCombat ActiveCombat => _waves.Count == 0 ? null : _waves[0].Combat;
        public bool IsZoneOccupied(int zone) =>
            _waves.Any(wave => !wave.Combat.IsFinished && wave.Combat.ZoneIndex == zone);
        public bool CanEditSlot(int slot) => CanManage &&
            (slot < 0 || (slot < SlotCount && !IsZoneOccupied(slot / DungeonDefinition.CompleteZoneSize)));
        public IReadOnlyList<RelicDefinition> OwnedRelics { get; }
        public IReadOnlyList<RelicDefinition> RelicChoices { get; }
        public ShopOffer MerchantRoom { get; private set; }
        public RelicDefinition MerchantRelic { get; private set; }
        public bool HasMerchant { get; private set; }
        public bool HasPendingBossReward => _pendingBossRewards.Count > 0;
        public bool HasMerchantReforge => HasMerchant && !_merchantReforgeUsed;
        public bool HasMerchantPromotion => HasMerchant && !_merchantPromotionUsed;
        public int MerchantReforgePrice => _campaign?.MerchantReforgePrice ?? 0;

        public RoomInstance GetRoom(int id) => id > 0 ? _rooms.Find(room => room.Id == id) : null;
        public RoomInstance GetRoomAt(int slot) => GetRoom(_slots[slot]);
        public int GetSlot(int roomId) => roomId > 0 ? _slots.IndexOf(roomId) : -1;
        public decimal GetRoomAttack(RoomInstance room) =>
            (room.BaseAttack + (decimal)_permanent.Attack) * room.GetAttackScale(Rules) * (1 + RelicBonus(RelicEffect.Attack));
        public int GetPromotionPrice(RoomInstance room) => Rules.Rarities[(int)room.Rarity].PromotionPrice;
        public long GetMerchantPromotionPrice(RoomInstance room) =>
            Math.Max(1, (long)GetPromotionPrice(room) * (100 - (_campaign?.MerchantPromotionDiscount ?? 0)) / 100);
        public long GetSalePrice(RoomInstance room)
        {
            var raritySalePrice = Rules.Rarities[(int)room.Rarity].SalePrice;
            return raritySalePrice > 0 ? raritySalePrice : room.SalePrice;
        }

        public long GetReforgePrice(RoomInstance room)
        {
            var rarityReforgePrice = Rules.Rarities[(int)room.Rarity].ReforgePrice;
            var basePrice = rarityReforgePrice > 0 ? rarityReforgePrice : Rules.ReforgeBasePrice;
            return basePrice + (long)Rules.ReforgePriceStep * room.ReforgeCount;
        }
        public decimal GetHandMultiplier(PokerHand hand) => _handMultipliers[(int)hand];
        public int GetHandLevel(PokerHand hand) => _handLevels[(int)hand];
        public long GetHandPrice(PokerHand hand) => Rules.HandBasePrice + (long)Rules.HandPriceStep * GetHandLevel(hand);

        public bool TryStartCombat(out DungeonDefinition definition)
        {
            definition = null;
            if (!CanStartCombat)
            {
                return false;
            }
            var round = NextRound;
            definition = BuildDefinition(round: round);
            _waves.Add(new DungeonWave(round, _battleNumber, _createCombat(definition, _battleNumber, _runSeed)));
            _battleNumber++;
            _nextRound = round + 1;
            CloverWeightBonus = 0;
            CloseMerchant();
            OfferPendingBossReward();
            return true;
        }

        public int GetNextCombatSlot(DungeonWave wave)
        {
            var battle = wave.Combat;
            if (battle.IsFinished || battle.Step == 0) return -1;
            if (!battle.NeedsNextZone)
                return battle.Definition.RoomSlots[battle.RoomIndex + 1];
            var first = (battle.ZoneIndex + 1) * DungeonDefinition.CompleteZoneSize;
            for (var slot = first; slot < SlotCount; slot++)
                if (_slots[slot] != 0) return slot;
            return -1;
        }

        public bool TryAdvanceWave(DungeonWave wave)
        {
            if (!_waves.Contains(wave) || wave.Combat.IsFinished) return false;
            wave.Combat.AdvanceWithLayout(wave.Combat.NeedsNextZone ? BuildDefinition(round: wave.Round) : null, CoreHealth);
            return true;
        }

        public bool TrySettleCombat() => _waves.Count > 0 && TrySettleCombat(_waves[0]);

        public bool TrySettleCombat(DungeonWave wave)
        {
            if (wave == null || !wave.Combat.IsFinished || !_waves.Remove(wave)) return false;
            var battle = wave.Combat;
            _bankedGold += Math.Min(long.MaxValue - _bankedGold, battle.Gold);
            foreach (var hit in battle.Events.Where(item => item.Kind == CombatEventKind.CoreHit))
                CoreHealth = (int)CombatMath.RemainingHealth(CoreHealth, hit.Amount);
            var kills = battle.Heroes.Count(hero => hero.Outcome == HeroOutcome.Killed);
            HeroesDefeated = (int)Math.Min(int.MaxValue, (long)HeroesDefeated + kills);
            if (CoreHealth == 0)
            {
                Round = Math.Max(Round, wave.Round);
                _waves.Clear();
                _pendingBossRewards.Clear();
                _relicChoices.Clear();
                CloseMerchant();
                return true;
            }
            Round = _waves.Count == 0 ? NextRound : _waves[0].Round;
            CloverWeightBonus = Math.Min(int.MaxValue, CloverWeightBonus + battle.CloverWeightBonus);
            if (_campaign != null && battle.IsChampionRound && kills == 1)
            {
                if (battle.IsGrandChampionRound) GrandChampionsDefeated++;
                else ChampionsDefeated++;
                var rarity = battle.IsGrandChampionRound ? _campaign.GrandChampionRelicRarity : RoomRarity.Common;
                _pendingBossRewards.Enqueue((rarity, CloverWeightBonus));
                OfferPendingBossReward();
            }
            return true;
        }

        private void OfferPendingBossReward()
        {
            if (HasMerchant || _relicChoices.Count != 0 || !HasPendingBossReward) return;
            var reward = _pendingBossRewards.Dequeue();
            CloverWeightBonus = Math.Max(CloverWeightBonus, reward.Luck);
            PrepareRelicReward(reward.Rarity);
        }

        public bool TryAdvanceBossReward()
        {
            if (!CanManage || !HasMerchant || !HasPendingBossReward) return false;
            CloseMerchant();
            OfferPendingBossReward();
            return true;
        }

        private void CloseMerchant()
        {
            HasMerchant = false;
            MerchantRoom = null;
            MerchantRelic = null;
        }

        public long CollectGrandChampionBonus(PrestigeProgress progress, PrestigeRules rules)
        {
            if (CoreHealth == 0 || _prestigeSettled || _grandChampionBonusesCredited == GrandChampionsDefeated)
                return 0;
            var reward = rules.GrandChampionBonus(GrandChampionsDefeated - _grandChampionBonusesCredited);
            _grandChampionBonusesCredited = GrandChampionsDefeated;
            return progress.CreditStones(reward);
        }

        public bool TrySettlePrestige(PrestigeProgress progress, PrestigeRules rules, out long reward)
        {
            reward = 0;
            if (CoreHealth != 0 || ActiveCombat != null || _prestigeSettled) return false;
            reward = rules.Reward(Round, ChampionsDefeated, HeroesDefeated,
                GrandChampionsDefeated - _grandChampionBonusesCredited);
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
            if (!_permanent.AutomationUnlocked || !CanManage || NextRound <= 1 || _automatedRound == NextRound) return;
            _automatedRound = NextRound;
            if (GetRoom(settings.PromoteRoom) != null) TryPromote(settings.PromoteRoom);
            var room = GetRoom(settings.ReforgeRoom);
            if (room != null && settings.TargetCard != null)
            {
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
            if (!_permanent.AutomationUnlocked || !settings.ChooseRelic || _relicChoices.Count == 0) return;
            var selected = _relicChoices.FirstOrDefault(item => item.Effect == settings.RelicPriority) ?? _relicChoices[0];
            TryChooseRelic(selected);
        }

        public GrowthResult TryBuyMerchantRoom(ShopOffer offer)
        {
            if (!CanManage || !HasMerchant || offer == null || !ReferenceEquals(offer, MerchantRoom))
                return GrowthResult.Unavailable;
            var result = CheckAcquisition(offer.Price);
            if (result == GrowthResult.Success)
            {
                AcquireRoom(offer.Room, offer.Price);
                MerchantRoom = null;
            }
            return result;
        }

        public GrowthResult TryBuyMerchantRelic(RelicDefinition relic)
        {
            if (!CanManage || !HasMerchant || relic == null || !ReferenceEquals(relic, MerchantRelic))
                return GrowthResult.Unavailable;
            if (SpendableGold < relic.Price) return GrowthResult.InsufficientGold;
            AcquireRelic(relic);
            _bankedGold -= relic.Price;
            MerchantRelic = null;
            return GrowthResult.Success;
        }

        private void PrepareRelicReward(RoomRarity minimumRarity)
        {
            var available = GetUnownedRelics().Where(relic => relic.Rarity >= minimumRarity).ToList();
            while (_relicChoices.Count < 3 && available.Count > 0)
            {
                var picked = DrawWeightedRelic(available);
                _relicChoices.Add(picked);
                available.Remove(picked);
            }
            if (_relicChoices.Count == 0) OpenMerchant();
        }

        private void OpenMerchant()
        {
            var room = _campaign.MerchantRoom ?? Rules.ShopRooms[_relicRandom.NextInt(Rules.ShopRooms.Count)];
            var card = room.Pool == null ? _template.Cards.Cards[_relicRandom.NextInt(_template.Cards.Count)].CardId : null;
            var rarity = Rules.DrawRarity(_relicRandom, CloverWeightBonus, _campaign.MerchantRarity);
            var price = room.BasePrice + (long)(rarity - _campaign.MerchantRarity) * Rules.MerchantRarityPrice;
            MerchantRoom = new ShopOffer(new RoomInstance(0, room.Name, rarity, room.BaseAttack,
                card, room.PoolId, room.Pool, effect: room.Effect), price);
            var available = GetUnownedRelics();
            MerchantRelic = available.Count == 0 ? null : DrawWeightedRelic(available);
            HasMerchant = true;
            _merchantReforgeUsed = false;
            _merchantPromotionUsed = false;
        }

        private RelicDefinition DrawWeightedRelic(List<RelicDefinition> pool)
        {
            var total = 0m;
            var weights = new decimal[pool.Count];
            for (var i = 0; i < pool.Count; i++)
            {
                var baseWeight = Math.Max(1, Rules.Rarities[(int)pool[i].Rarity].ShopWeight);
                var weight = pool[i].Rarity > RoomRarity.Common ? baseWeight * (1 + CloverWeightBonus) : (decimal)baseWeight;
                weights[i] = weight;
                total += weight;
            }
            var roll = _relicRandom.NextInt(int.MaxValue) * total / int.MaxValue;
            for (var i = 0; i < pool.Count; i++)
            {
                roll -= weights[i];
                if (roll < 0) return pool[i];
            }
            return pool[pool.Count - 1];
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

        public GrowthResult TryDrawRoom(out RoomInstance room)
        {
            room = null;
            if (!CanManage || ActiveCombat != null) return GrowthResult.Unavailable;
            var price = CurrentDrawPrice;
            var result = CheckAcquisition(price);
            if (result != GrowthResult.Success) return result;
            var template = Rules.ShopRooms[_shopRandom.NextInt(Rules.ShopRooms.Count)];
            var rarity = Rules.DrawRarity(_shopRandom, CloverWeightBonus);
            var card = template.Pool == null
                ? _template.Cards.Cards[_shopRandom.NextInt(_template.Cards.Count)].CardId : null;
            var drawn = new RoomInstance(0, template.Name, rarity, template.BaseAttack, card, template.PoolId,
                template.Pool, effect: template.Effect);
            room = AcquireRoom(drawn, price);
            if (DrawCount < int.MaxValue) DrawCount++;
            return GrowthResult.Success;
        }

        private GrowthResult CheckAcquisition(long price)
        {
            if (HandCount >= HandCapacity) return GrowthResult.HandFull;
            if (_lastRoomId == int.MaxValue) return GrowthResult.Limit;
            return SpendableGold < price ? GrowthResult.InsufficientGold : GrowthResult.Success;
        }

        private RoomInstance AcquireRoom(RoomInstance template, long price)
        {
            var room = template.Purchase(++_lastRoomId, price);
            _rooms.Add(room);
            _bankedGold -= price;
            return room;
        }

        public GrowthResult TrySell(int roomId, out long refund)
        {
            refund = 0;
            var room = GetRoom(roomId);
            if (room == null || CoreHealth <= 0) return GrowthResult.Unavailable;
            var slot = GetSlot(roomId);
            if (!CanUseRoom(null, slot)) return GrowthResult.InvalidLayout;
            if (slot >= 0) _slots[slot] = 0;
            _rooms.Remove(room);
            refund = Math.Min(long.MaxValue - Gold, GetSalePrice(room));
            _bankedGold += refund;
            return GrowthResult.Success;
        }

        public GrowthResult TryStow(int roomId)
        {
            var slot = GetSlot(roomId);
            if (slot < 0 || !CanEditSlot(slot)) return GrowthResult.Unavailable;
            if (HandCount >= HandCapacity) return GrowthResult.HandFull;
            if (!CanUseRoom(null, slot)) return GrowthResult.InvalidLayout;
            _slots[slot] = 0;
            return GrowthResult.Success;
        }

        public GrowthResult TryPlace(int roomId, int slot)
        {
            var room = GetRoom(roomId);
            if (room == null || slot < 0 || !CanEditSlot(slot))
            {
                return GrowthResult.Unavailable;
            }
            var origin = GetSlot(roomId);
            if (origin == slot || !CanEditSlot(origin))
            {
                return GrowthResult.Unavailable;
            }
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
            if (!CanExpand) return GrowthResult.Unavailable;
            if (SlotCount >= Rules.MaxSlots) return GrowthResult.Limit;
            var price = ExpansionPrice;
            if (SpendableGold < price) return GrowthResult.InsufficientGold;

            _slots.Add(0);
            _bankedGold -= price;
            return GrowthResult.Success;
        }

        public GrowthResult TryPromote(int roomId)
        {
            var room = GetRoom(roomId);
            if (room == null || !CanEditSlot(GetSlot(roomId))) return GrowthResult.Unavailable;
            return Promote(room, GetPromotionPrice(room));
        }

        public GrowthResult TryMerchantPromote(int roomId)
        {
            var room = GetRoom(roomId);
            if (!HasMerchantPromotion || room == null || !CanEditSlot(GetSlot(roomId))) return GrowthResult.Unavailable;
            var result = Promote(room, GetMerchantPromotionPrice(room));
            if (result == GrowthResult.Success) _merchantPromotionUsed = true;
            return result;
        }

        private GrowthResult Promote(RoomInstance room, long price)
        {
            if (room.Rarity == RoomRarity.Mythic)
            {
                return GrowthResult.Limit;
            }
            if (SpendableGold < price)
            {
                return GrowthResult.InsufficientGold;
            }
            if (price > long.MaxValue - room.InvestedGold) return GrowthResult.Limit;
            var promoted = room.Promote();
            if (!CanUseRoom(promoted, GetSlot(room.Id)))
            {
                return GrowthResult.Limit;
            }
            _rooms[_rooms.IndexOf(room)] = promoted.AddInvestment(price);
            _bankedGold -= price;
            return GrowthResult.Success;
        }

        public GrowthResult TryReforge(int roomId)
        {
            var room = GetRoom(roomId);
            if (room == null || !CanEditSlot(GetSlot(roomId))) return GrowthResult.Unavailable;
            return Reforge(room, GetReforgePrice(room), suitOnly: false);
        }

        public GrowthResult TryMerchantReforge(int roomId)
        {
            var room = GetRoom(roomId);
            if (!HasMerchantReforge || room?.FixedCardId == null || !CanEditSlot(GetSlot(roomId))) return GrowthResult.Unavailable;
            var result = Reforge(room, MerchantReforgePrice, suitOnly: true);
            if (result == GrowthResult.Success) _merchantReforgeUsed = true;
            return result;
        }

        private GrowthResult Reforge(RoomInstance room, long price, bool suitOnly)
        {
            if (SpendableGold < price)
            {
                return GrowthResult.InsufficientGold;
            }
            if (room.ReforgeCount == int.MaxValue || price > long.MaxValue - room.InvestedGold)
            {
                return GrowthResult.Limit;
            }

            var slot = GetSlot(room.Id);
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
                ? _reforge.FixedOptions(room, excluded, suitOnly).FirstOrDefault(option => CanUseRoom(option, slot))
                : _reforge.WeightedOption(room, excluded);
            if (updated == null || (room.Pool != null && !CanUseRoom(updated, slot)))
            {
                return GrowthResult.NoReforgeCandidate;
            }
            _rooms[_rooms.IndexOf(room)] = updated.AddInvestment(price);
            _bankedGold -= price;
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
            if (SpendableGold < price)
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
            _bankedGold -= price;
            return GrowthResult.Success;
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
            PokerHand? hand = null, decimal multiplier = 0, int round = 0)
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
            var (hero, count, elite) = _campaign?.GetWave(round == 0 ? NextRound : round, _template.Hero, _template.HeroCount) ??
                (_template.Hero, _template.HeroCount, _template.Elite);
            var basis = _template.SuitEffects;
            var suitFactor = 1 + _permanent.Suits;
            var suits = new SuitEffectRules(
                basis.SpadeBonus * suitFactor + RelicBonus(RelicEffect.Spade), basis.DiamondBonus * suitFactor + RelicBonus(RelicEffect.Diamond),
                basis.HeartWeakness * suitFactor + RelicBonus(RelicEffect.Heart), (int)Math.Min(SuitEffectRules.BasisPointsPerUnit,
                    basis.CloverWeightBasisPoints * suitFactor + RelicBonus(RelicEffect.Clover) * SuitEffectRules.BasisPointsPerUnit));
            var handFactor = (1 + _permanent.Hand) * (1 + RelicBonus(RelicEffect.HandDamage));
            return new DungeonDefinition(rooms, _template.Cards,
                key => (key == hand ? multiplier : GetHandMultiplier(key)) * handFactor, hero, Math.Max(1, CoreHealth),
                count, suits, occupied, SlotCount, 1 + RelicBonus(RelicEffect.Gold),
                Math.Max(0, 1 - RelicBonus(RelicEffect.CoreGuard)), elite);
        }
    }

    public sealed class DungeonWave
    {
        internal DungeonWave(int round, int battleNumber, DungeonCombat combat)
        {
            Round = round;
            BattleNumber = battleNumber;
            Combat = combat;
        }

        public int Round { get; }
        public DungeonCombat Combat { get; }
        internal int BattleNumber { get; }
    }
}
