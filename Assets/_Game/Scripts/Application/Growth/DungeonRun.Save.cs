using System;
using System.Globalization;
using System.Linq;
using PokerDungeon.Application.Combat;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;

namespace PokerDungeon.Application.Growth
{
    [Serializable]
    public sealed class DungeonRunSnapshot
    {
        public long Gold;
        public int CoreHealth;
        public int Round;
        public int ChampionsDefeated;
        public int HeroesDefeated;
        public int BattleNumber;
        public int AutomatedRound;
        public bool PrestigeSettled;
        public long ShopRandom;
        public long ReforgeRandom;
        public long RelicRandom;
        public int[] Slots;
        public RoomSnapshot[] Rooms;
        public OfferSnapshot[] Offers;
        public int[] HandLevels;
        public string[] HandMultipliers;
        public string[] OwnedRelics;
        public string[] RelicChoices;
        public bool HasMerchant;
        public OfferSnapshot MerchantRoom;
        public string MerchantRelic;
    }

    [Serializable]
    public sealed class OfferSnapshot
    {
        public long Price;
        public RoomSnapshot Room;
    }

    [Serializable]
    public sealed class RoomSnapshot
    {
        public int Id;
        public string Name;
        public int Rarity;
        public int BaseAttack;
        public string FixedCard;
        public string PoolId;
        public PoolCardSnapshot[] Pool;
        public int ReforgeCount;
        public int Effect;
        public string EffectAmount;
    }

    [Serializable]
    public sealed class PoolCardSnapshot
    {
        public string Id;
        public int Weight;
    }

    public sealed partial class DungeonRun
    {
        public DungeonRunSnapshot Capture()
        {
            if (ActiveCombat != null) throw new InvalidOperationException("Save snapshots require a round boundary.");
            return new DungeonRunSnapshot
            {
                Gold = Gold, CoreHealth = CoreHealth, Round = Round, ChampionsDefeated = ChampionsDefeated,
                HeroesDefeated = HeroesDefeated, BattleNumber = _battleNumber, AutomatedRound = _automatedRound,
                PrestigeSettled = _prestigeSettled, ShopRandom = RandomState(_shopRandom),
                ReforgeRandom = RandomState(_reforgeRandom), RelicRandom = RandomState(_relicRandom),
                Slots = _slots.ToArray(), Rooms = _rooms.Select(CaptureRoom).ToArray(), Offers = _offers.Select(CaptureOffer).ToArray(),
                HandLevels = (int[])_handLevels.Clone(), HandMultipliers = _handMultipliers.Select(Encode).ToArray(),
                OwnedRelics = OwnedRelics.Select(relic => relic.Id).ToArray(),
                RelicChoices = RelicChoices.Select(relic => relic.Id).ToArray(), HasMerchant = HasMerchant,
                MerchantRoom = CaptureOffer(MerchantRoom), MerchantRelic = MerchantRelic?.Id
            };
        }

        // Called only on a newly created run. The caller discards the instance if validation fails.
        public void Restore(DungeonRunSnapshot save)
        {
            if (save == null || save.Gold < 0 || save.CoreHealth < 0 || save.CoreHealth > MaxCoreHealth ||
                save.Round < 1 || save.BattleNumber < 0 || save.ChampionsDefeated < 0 || save.HeroesDefeated < 0 ||
                save.Slots == null || save.Slots.Length < _template.SlotCount || save.Slots.Length > Rules.MaxSlots ||
                save.Rooms == null || save.Rooms.Length < _template.Rooms.Count || save.Offers?.Length != _offers.Length ||
                save.HandLevels?.Length != _handLevels.Length || save.HandMultipliers?.Length != _handMultipliers.Length)
                throw new ArgumentException("Saved dungeon dimensions or progress are invalid.");

            var rooms = save.Rooms.Select(LoadRoom).ToArray();
            if (rooms.Where((room, index) => room.Id != index + 1).Any() ||
                save.Slots.Any(id => id < 0 || id > rooms.Length) ||
                save.Slots.Where(id => id > 0).Distinct().Count() != save.Slots.Count(id => id > 0) ||
                save.Slots.All(id => id == 0) || save.HandLevels.Any(level => level < 0))
                throw new ArgumentException("Saved rooms or hand levels are invalid.");
            var multipliers = save.HandMultipliers.Select(Decode).ToArray();
            if (multipliers.Any(value => value <= 0)) throw new ArgumentException("Saved hand multipliers are invalid.");

            _rooms.Clear();
            _rooms.AddRange(rooms);
            _slots.Clear();
            _slots.AddRange(save.Slots);
            Array.Copy(save.Offers.Select(LoadOffer).ToArray(), _offers, _offers.Length);
            Array.Copy(save.HandLevels, _handLevels, _handLevels.Length);
            Array.Copy(multipliers, _handMultipliers, _handMultipliers.Length);
            _ownedRelics.AddRange((save.OwnedRelics ?? Array.Empty<string>()).Select(LoadRelic));
            _relicChoices.AddRange((save.RelicChoices ?? Array.Empty<string>()).Select(LoadRelic));
            MerchantRoom = LoadOffer(save.MerchantRoom);
            MerchantRelic = string.IsNullOrEmpty(save.MerchantRelic) ? null : LoadRelic(save.MerchantRelic);
            var relics = _ownedRelics.Concat(_relicChoices).Concat(MerchantRelic == null
                ? Array.Empty<RelicDefinition>() : new[] { MerchantRelic }).ToArray();
            if (relics.Distinct().Count() != relics.Length || RelicChoices.Count > 3)
                throw new ArgumentException("Saved relic choices contain duplicates.");

            Gold = save.Gold;
            Round = save.Round;
            CoreHealth = save.CoreHealth;
            ChampionsDefeated = save.ChampionsDefeated;
            HeroesDefeated = save.HeroesDefeated;
            _battleNumber = save.BattleNumber;
            _automatedRound = save.AutomatedRound;
            _prestigeSettled = save.PrestigeSettled;
            HasMerchant = save.HasMerchant;
            RestoreRandom(_shopRandom, save.ShopRandom);
            RestoreRandom(_reforgeRandom, save.ReforgeRandom);
            RestoreRandom(_relicRandom, save.RelicRandom);
            if (CoreHealth > 0) BuildDefinition();
        }

        public DungeonDefinition InspectLayout() => BuildDefinition();

        private static long RandomState(IRandomSource source) => (source as ISnapshotRandomSource)?.State ?? 0;

        private static void RestoreRandom(IRandomSource source, long state)
        {
            if (source is ISnapshotRandomSource snapshot) snapshot.State = state;
        }

        private static OfferSnapshot CaptureOffer(ShopOffer offer) => offer == null
            ? new OfferSnapshot() : new OfferSnapshot { Price = offer.Price, Room = CaptureRoom(offer.Room) };

        private static RoomSnapshot CaptureRoom(RoomInstance room) => new RoomSnapshot
        {
            Id = room.Id, Name = room.Name, Rarity = (int)room.Rarity, BaseAttack = room.BaseAttack,
            FixedCard = room.FixedCardId, PoolId = room.PoolId, ReforgeCount = room.ReforgeCount,
            Effect = (int)room.Effect.Kind, EffectAmount = Encode(room.Effect.Amount),
            Pool = room.Pool?.GetEntries().Select(entry => new PoolCardSnapshot { Id = entry.CardId, Weight = entry.Weight }).ToArray()
        };

        private ShopOffer LoadOffer(OfferSnapshot offer) => offer == null || offer.Price == 0
            ? null : offer.Price > 0 ? new ShopOffer(LoadRoom(offer.Room), offer.Price)
                : throw new ArgumentException("Invalid saved offer price.");

        private RoomInstance LoadRoom(RoomSnapshot room)
        {
            if (room == null || room.BaseAttack <= 0 || room.ReforgeCount < 0)
                throw new ArgumentException("Invalid saved room.");
            var hasPool = room.Pool != null && room.Pool.Length > 0;
            if (hasPool == !string.IsNullOrWhiteSpace(room.FixedCard) || (hasPool && string.IsNullOrWhiteSpace(room.PoolId)))
                throw new ArgumentException("Invalid saved card settings.");
            var pool = hasPool ? new WeightedCardPool(_template.Cards,
                room.Pool.Select(card => new CardPoolEntry(card.Id, card.Weight)).ToArray()) : null;
            var fixedCard = hasPool ? null : _template.Cards.GetCard(room.FixedCard).CardId;
            return new RoomInstance(room.Id, room.Name, (RoomRarity)room.Rarity, room.BaseAttack, fixedCard,
                hasPool ? room.PoolId : null, pool, room.ReforgeCount,
                new RoomEffect((RoomEffectKind)room.Effect, Decode(room.EffectAmount)));
        }

        private RelicDefinition LoadRelic(string id) =>
            _campaign?.Relics.FirstOrDefault(relic => relic.Id == id) ?? throw new ArgumentException($"Unknown relic '{id}'.");

        private static string Encode(decimal value) => value.ToString(CultureInfo.InvariantCulture);
        private static decimal Decode(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);
    }
}
